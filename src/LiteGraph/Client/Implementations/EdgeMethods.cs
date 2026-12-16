namespace LiteGraph.Client.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Caching;
    using ExpressionTree;
    using LiteGraph.Client.Interfaces;
    using LiteGraph.GraphRepositories;
    using LiteGraph.Helpers;

    /// <summary>
    /// Edge methods.
    /// Client implementations are responsible for input validation and cross-cutting logic.
    /// </summary>
    public class EdgeMethods : IEdgeMethods
    {
        #region Public-Members

        #endregion

        #region Private-Members

        private LiteGraphClient _Client = null;
        private GraphRepositoryBase _Repo = null;
        private LRUCache<Guid, Edge> _EdgeCache = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Edge methods.
        /// </summary>
        /// <param name="client">LiteGraph client.</param>
        /// <param name="repo">Graph repository.</param>
        /// <param name="cache">Cache.</param>
        public EdgeMethods(LiteGraphClient client, GraphRepositoryBase repo, LRUCache<Guid, Edge> cache)
        {
            _Client = client ?? throw new ArgumentNullException(nameof(client));
            _Repo = repo ?? throw new ArgumentNullException(nameof(repo));
            _EdgeCache = cache;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<Edge> Create(Edge edge, CancellationToken token = default)
        {
            if (edge == null) throw new ArgumentNullException(nameof(edge));
            token.ThrowIfCancellationRequested();

            await _Client.ValidateTenantExists(edge.TenantGUID, token).ConfigureAwait(false);
            await _Client.ValidateGraphExists(edge.TenantGUID, edge.GraphGUID, token).ConfigureAwait(false);
            await _Client.ValidateNodeExists(edge.TenantGUID, edge.To, token).ConfigureAwait(false);
            await _Client.ValidateNodeExists(edge.TenantGUID, edge.From, token).ConfigureAwait(false);
            _Client.ValidateLabels(edge.Labels);
            _Client.ValidateTags(edge.Tags);
            _Client.ValidateVectors(edge.Vectors);

            Edge created = await _Repo.Edge.Create(edge, token).ConfigureAwait(false);
            List<LabelMetadata> createdLabels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Repo.Label.ReadMany(edge.TenantGUID, edge.GraphGUID, null, edge.GUID, null,token: token).WithCancellation(token).ConfigureAwait(false))
            {
                createdLabels.Add(label);
            }
            created.Labels = LabelMetadata.ToListString(createdLabels);
            List<TagMetadata> createdTags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Repo.Tag.ReadMany(edge.TenantGUID, edge.GraphGUID, null, edge.GUID, null, null, token: token).WithCancellation(token).ConfigureAwait(false))
            {
                createdTags.Add(tag);
            }
            created.Tags = TagMetadata.ToNameValueCollection(createdTags);
            List<VectorMetadata> createdVectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Repo.Vector.ReadManyEdge(edge.TenantGUID, edge.GraphGUID, edge.GUID, token: token).WithCancellation(token).ConfigureAwait(false))
            {
                createdVectors.Add(vector);
            }
            created.Vectors = createdVectors;
            _Client.Logging.Log(SeverityEnum.Info, "created edge " + created.GUID + " in graph " + created.GraphGUID);
            _EdgeCache?.AddReplace(created.GUID, created);
            return created;
        }

        /// <inheritdoc />
        public async Task<List<Edge>> CreateMany(Guid tenantGuid, Guid graphGuid, List<Edge> edges, CancellationToken token = default)
        {
            return await CreateMany(tenantGuid, graphGuid, edges, BulkCreateReturnModeEnum.Full, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<List<Edge>> CreateMany(Guid tenantGuid, Guid graphGuid, List<Edge> edges, BulkCreateReturnModeEnum returnMode, CancellationToken token = default)
        {
            if (edges == null) throw new ArgumentNullException(nameof(edges));
            token.ThrowIfCancellationRequested();

            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);
            List<Edge> created = await _Repo.Edge.CreateMany(tenantGuid, graphGuid, edges, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Info, "created " + created.Count + " edges(s) in graph " + graphGuid);

            if (returnMode == BulkCreateReturnModeEnum.Full)
            {
                await PopulateEdges(created, true, true, token).ConfigureAwait(false);
            }

            foreach (Edge edge in created)
            {
                _EdgeCache?.AddReplace(edge.GUID, edge);
            }

            return created;
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadAllInTenant(
            Guid tenantGuid,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateTenantExists(tenantGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadAllInTenant(tenantGuid, order, skip, token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadAllInGraph(
            Guid tenantGuid,
            Guid graphGuid,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadAllInGraph(tenantGuid, graphGuid, order, skip, token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public IAsyncEnumerable<Edge> ReadMany(
            Guid tenantGuid,
            Guid graphGuid,
            string name = null,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr expr = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            CancellationToken token = default)
        {
            return ReadMany(tenantGuid, graphGuid, name, labels, tags, expr, (string)null, order, skip, includeData, includeSubordinates, token);
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadMany(
            Guid tenantGuid,
            Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr expr,
            string dataQuery,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            if (order == EnumerationOrderEnum.Relevance)
            {
                List<Edge> ranked = await RankEdges(tenantGuid, graphGuid, name, labels, tags, expr, dataQuery, token).ConfigureAwait(false);
                foreach (Edge rankedEdge in ranked.Skip(skip))
                    yield return await PopulateEdge(rankedEdge, includeSubordinates, includeData, token).ConfigureAwait(false);
                yield break;
            }

            await foreach (Edge obj in _Repo.Edge.ReadMany(tenantGuid, graphGuid, name, labels, tags, expr, dataQuery, order, skip, token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public Task<Edge> ReadFirst(
            Guid tenantGuid,
            Guid graphGuid,
            string name = null,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr expr = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            bool includeData = false,
            bool includeSubordinates = false,
            CancellationToken token = default)
        {
            return ReadFirst(tenantGuid, graphGuid, name, labels, tags, expr, (string)null, order, includeData, includeSubordinates, token);
        }

        /// <inheritdoc />
        public async Task<Edge> ReadFirst(
            Guid tenantGuid,
            Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr expr,
            string dataQuery,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            bool includeData = false,
            bool includeSubordinates = false,
            CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            if (order == EnumerationOrderEnum.Relevance)
            {
                Edge best = (await RankEdges(tenantGuid, graphGuid, name, labels, tags, expr, dataQuery, token).ConfigureAwait(false)).FirstOrDefault();
                return best == null ? null : await PopulateEdge(best, includeSubordinates, includeData, token).ConfigureAwait(false);
            }

            Edge obj = await _Repo.Edge.ReadFirst(tenantGuid, graphGuid, name, labels, tags, expr, dataQuery, order, token).ConfigureAwait(false);

            if (obj != null) return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            return null;
        }

        /// <inheritdoc />
        public async Task<Edge> ReadByGuid(
            Guid tenantGuid, 
            Guid graphGuid, 
            Guid edgeGuid,
            bool includeData = false,
            bool includeSubordinates = false,
            CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            Edge obj = await _Repo.Edge.ReadByGuid(tenantGuid, edgeGuid, token).ConfigureAwait(false);
            if (obj == null) return null;

            return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadByGuids(
            Guid tenantGuid, 
            List<Guid> guids,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            _Client.Logging.Log(SeverityEnum.Debug, "retrieving edges");

            await foreach (Edge obj in _Repo.Edge.ReadByGuids(tenantGuid, guids, token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async Task<EnumerationResult<Edge>> Enumerate(EnumerationRequest query = null, CancellationToken token = default)
        {
            if (query == null) query = new EnumerationRequest();
            if (query.Ordering == EnumerationOrderEnum.Relevance) return await EnumerateEdgesByRelevance(query, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();

            EnumerationResult<Edge> er = await _Repo.Edge.Enumerate(query, token).ConfigureAwait(false);

            if (er != null
                && er.Objects != null
                && er.Objects.Count > 0)
            {
                await PopulateEdges(er.Objects, query.IncludeSubordinates, query.IncludeData, token).ConfigureAwait(false);
            }

            return er;
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadNodeEdges(
            Guid tenantGuid,
            Guid graphGuid,
            Guid nodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadNodeEdges(tenantGuid, graphGuid, nodeGuid, labels, tags, edgeFilter, order, skip, token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadEdgesFromNode(
            Guid tenantGuid,
            Guid graphGuid,
            Guid nodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadEdgesFromNode(tenantGuid, graphGuid, nodeGuid, labels, tags, edgeFilter, order, skip, token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadEdgesToNode(
            Guid tenantGuid,
            Guid graphGuid,
            Guid nodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadEdgesToNode(
                tenantGuid,
                graphGuid,
                nodeGuid,
                labels,
                tags,
                edgeFilter,
                order,
                skip,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadEdgesBetweenNodes(
            Guid tenantGuid,
            Guid graphGuid,
            Guid fromNodeGuid,
            Guid toNodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            bool includeData = false,
            bool includeSubordinates = false,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (order == EnumerationOrderEnum.MostConnected
                || order == EnumerationOrderEnum.LeastConnected)
                throw new ArgumentException("Connectedness enumeration orders are only available to node retrieval within a graph.");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadEdgesBetweenNodes(
                tenantGuid,
                graphGuid,
                fromNodeGuid,
                toNodeGuid,
                labels,
                tags,
                edgeFilter,
                order,
                skip,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, includeSubordinates, includeData, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async IAsyncEnumerable<Edge> ReadEdgesAmongNodes(
            Guid tenantGuid,
            Guid graphGuid,
            List<Guid> nodeGuids,
            int maxResults = EdgesAmongNodesRequest.DefaultMaxResults,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            if (nodeGuids == null || nodeGuids.Count < 1)
                throw new ArgumentException("At least one node GUID is required.", nameof(nodeGuids));

            List<Guid> distinct = nodeGuids.Distinct().ToList();
            if (distinct.Count > EdgesAmongNodesRequest.MaximumNodeGuids)
                throw new ArgumentOutOfRangeException(nameof(nodeGuids), "At most " + EdgesAmongNodesRequest.MaximumNodeGuids + " distinct node GUIDs are permitted; " + distinct.Count + " were supplied.");

            if (maxResults < 1 || maxResults > EdgesAmongNodesRequest.MaximumMaxResults)
                throw new ArgumentOutOfRangeException(nameof(maxResults), "MaxResults must be between 1 and " + EdgesAmongNodesRequest.MaximumMaxResults + ".");

            token.ThrowIfCancellationRequested();
            await _Client.ValidateTenantExists(tenantGuid, token).ConfigureAwait(false);
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);

            await foreach (Edge obj in _Repo.Edge.ReadEdgesAmongNodes(
                tenantGuid,
                graphGuid,
                distinct,
                maxResults,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                yield return await PopulateEdge(obj, false, false, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async Task<Edge> Update(Edge edge, CancellationToken token = default)
        {
            if (edge == null) throw new ArgumentNullException(nameof(edge));
            token.ThrowIfCancellationRequested();

            await _Client.ValidateTenantExists(edge.TenantGUID, token).ConfigureAwait(false);
            await _Client.ValidateGraphExists(edge.TenantGUID, edge.GraphGUID, token).ConfigureAwait(false);
            await _Client.ValidateNodeExists(edge.TenantGUID, edge.To, token).ConfigureAwait(false);
            await _Client.ValidateNodeExists(edge.TenantGUID, edge.From, token).ConfigureAwait(false);
            _Client.ValidateLabels(edge.Labels);
            _Client.ValidateTags(edge.Tags);
            _Client.ValidateVectors(edge.Vectors);

            Edge updated = await _Repo.Edge.Update(edge, token).ConfigureAwait(false);
            List<LabelMetadata> updatedLabels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Repo.Label.ReadMany(edge.TenantGUID, edge.GraphGUID, null, edge.GUID, null, EnumerationOrderEnum.CreatedDescending, 0, token).WithCancellation(token).ConfigureAwait(false))
            {
                updatedLabels.Add(label);
            }
            updated.Labels = LabelMetadata.ToListString(updatedLabels);
            List<TagMetadata> updatedTags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Repo.Tag.ReadMany(edge.TenantGUID, edge.GraphGUID, null, edge.GUID, null, null, token: token).WithCancellation(token).ConfigureAwait(false))
            {
                updatedTags.Add(tag);
            }
            updated.Tags = TagMetadata.ToNameValueCollection(updatedTags);
            List<VectorMetadata> updatedVectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Repo.Vector.ReadManyEdge(edge.TenantGUID, edge.GraphGUID, edge.GUID, token: token).WithCancellation(token).ConfigureAwait(false))
            {
                updatedVectors.Add(vector);
            }
            updated.Vectors = updatedVectors;
            _Client.Logging.Log(SeverityEnum.Debug, "updated edge " + updated.GUID + " in graph " + updated.GraphGUID);
            _EdgeCache?.AddReplace(updated.GUID, updated);
            return updated;
        }

        /// <inheritdoc />
        public async Task DeleteByGuid(Guid tenantGuid, Guid graphGuid, Guid edgeGuid, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            await _Client.ValidateEdgeExists(tenantGuid, edgeGuid, token).ConfigureAwait(false);
            await _Repo.Edge.DeleteByGuid(tenantGuid, graphGuid, edgeGuid, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Debug, "deleted edge " + edgeGuid + " in graph " + graphGuid);
            _EdgeCache?.TryRemove(edgeGuid, out _);
        }

        /// <inheritdoc />
        public async Task DeleteAllInTenant(Guid tenantGuid, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            await _Client.ValidateTenantExists(tenantGuid, token).ConfigureAwait(false);
            await _Repo.Edge.DeleteAllInTenant(tenantGuid, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Info, "deleted edges in tenant " + tenantGuid);
            _EdgeCache?.Clear();
        }

        /// <inheritdoc />
        public async Task DeleteAllInGraph(Guid tenantGuid, Guid graphGuid, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);
            await _Repo.Edge.DeleteAllInGraph(tenantGuid, graphGuid, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Info, "deleted edges in graph " + graphGuid);
            _EdgeCache?.Clear();
        }

        /// <inheritdoc />
        public async Task DeleteMany(Guid tenantGuid, Guid graphGuid, List<Guid> edgeGuids, CancellationToken token = default)
        {
            if (edgeGuids == null || edgeGuids.Count < 1) return;
            token.ThrowIfCancellationRequested();

            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);
            await _Repo.Edge.DeleteMany(tenantGuid, graphGuid, edgeGuids, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Info, "deleted " + edgeGuids.Count + " edge(s) in graph " + graphGuid);

            foreach (Guid edgeGuid in edgeGuids)
            {
                _EdgeCache?.TryRemove(edgeGuid, out _);
            }
        }

        /// <inheritdoc />
        public async Task DeleteNodeEdges(Guid tenantGuid, Guid graphGuid, Guid nodeGuid, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);
            await _Client.ValidateNodeExists(tenantGuid, nodeGuid, token).ConfigureAwait(false);
            await _Repo.Edge.DeleteNodeEdges(tenantGuid, graphGuid, nodeGuid, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Info, "deleted edges for node " + nodeGuid);
            _EdgeCache?.Clear();
        }

        /// <inheritdoc />
        public async Task DeleteNodeEdges(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, CancellationToken token = default)
        {
            if (nodeGuids == null || nodeGuids.Count < 1) return;
            token.ThrowIfCancellationRequested();

            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);
            await _Repo.Edge.DeleteNodeEdges(tenantGuid, graphGuid, nodeGuids, token).ConfigureAwait(false);
            _Client.Logging.Log(SeverityEnum.Info, "deleted edges for " + nodeGuids.Count + " node(s)");
            _EdgeCache?.Clear();
        }

        /// <inheritdoc />
        public async Task<bool> ExistsByGuid(Guid tenantGuid, Guid graphGuid, Guid edgeGuid, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            await _Client.ValidateGraphExists(tenantGuid, graphGuid, token).ConfigureAwait(false);
            return await _Repo.Edge.ExistsByGuid(tenantGuid, edgeGuid, token).ConfigureAwait(false);
        }

        #endregion

        #region Internal-Methods

        internal async Task<Edge> PopulateEdge(Edge obj, bool includeSubordinates, bool includeData, CancellationToken token = default)
        {
            if (obj == null) return null;

            if (includeSubordinates)
            {
                List<LabelMetadata> allLabels = new List<LabelMetadata>();
                await foreach (LabelMetadata label in _Repo.Label.ReadMany(obj.TenantGUID, obj.GraphGUID, null, obj.GUID, null, token: token).WithCancellation(token).ConfigureAwait(false))
                {
                    allLabels.Add(label);
                }
                if (allLabels.Count > 0) obj.Labels = LabelMetadata.ToListString(allLabels);

                List<TagMetadata> allTags = new List<TagMetadata>();
                await foreach (TagMetadata tag in _Repo.Tag.ReadMany(obj.TenantGUID, obj.GraphGUID, null, obj.GUID, null, null, token: token).WithCancellation(token).ConfigureAwait(false))
                {
                    allTags.Add(tag);
                }
                if (allTags != null) obj.Tags = TagMetadata.ToNameValueCollection(allTags);

                List<VectorMetadata> allVectors = new List<VectorMetadata>();
                await foreach (VectorMetadata vector in _Repo.Vector.ReadManyEdge(obj.TenantGUID, obj.GraphGUID, obj.GUID, token: token).WithCancellation(token).ConfigureAwait(false))
                {
                    allVectors.Add(vector);
                }
                obj.Vectors = allVectors;
            }

            if (!includeData) obj.Data = null;
            return obj;
        }

        #endregion

        #region Private-Methods

        private async Task<List<Edge>> RankEdges(
            Guid tenantGuid, Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr expr,
            string dataQuery,
            CancellationToken token)
        {
            DataTextRanker.ValidateRelevanceRequest(dataQuery);
            DataQuery parsed = DataQuery.Parse(dataQuery);
            long collectionSize = await _Repo.Edge.GetRecordCount(tenantGuid, graphGuid, null, null, null, EnumerationOrderEnum.CreatedDescending, null, token).ConfigureAwait(false);

            return await DataTextRanker.RankAsync<Edge>(
                parsed,
                _Repo.Edge.ReadDataTextMatches(tenantGuid, graphGuid, name, labels, tags, expr, dataQuery, _Client.MaxRelevanceCandidates + 1, token),
                o => o.Data,
                o => o.GUID,
                (o, score) => o.TextScore = score,
                (term, ct) => _Repo.Edge.CountDataTextMatches(tenantGuid, graphGuid, term, ct),
                collectionSize,
                _Client.MaxRelevanceCandidates,
                _Client.Serializer,
                token).ConfigureAwait(false);
        }

        private async Task<EnumerationResult<Edge>> EnumerateEdgesByRelevance(EnumerationRequest query, CancellationToken token)
        {
            if (query.TenantGUID == null || query.GraphGUID == null) throw new ArgumentException("Relevance ordering requires TenantGUID and GraphGUID.", nameof(query));
            await _Client.ValidateGraphExists(query.TenantGUID.Value, query.GraphGUID.Value, token).ConfigureAwait(false);
            List<Edge> ranked = await RankEdges(query.TenantGUID.Value, query.GraphGUID.Value, null, query.Labels, query.Tags, query.Expr, query.DataQuery, token).ConfigureAwait(false);
            List<Edge> page = DataTextRanker.Page(ranked, query, o => o.GUID, out EnumerationResult<Edge> result);
            if (page.Count > 0) await PopulateEdges(page, query.IncludeSubordinates, query.IncludeData, token).ConfigureAwait(false);
            return result;
        }

        private async Task PopulateEdges(List<Edge> edges, bool includeSubordinates, bool includeData, CancellationToken token)
        {
            if (edges == null || edges.Count < 1) return;

            foreach (Edge edge in edges)
            {
                token.ThrowIfCancellationRequested();
                if (edge == null) continue;
                if (!includeData) edge.Data = null;
            }

            if (!includeSubordinates) return;

            List<Edge> materialized = edges.Where(e => e != null).ToList();
            if (materialized.Count < 1) return;

            if (materialized.Count == 1)
            {
                await PopulateEdge(materialized[0], true, true, token).ConfigureAwait(false);
                if (!includeData) materialized[0].Data = null;
                return;
            }

            foreach (IGrouping<(Guid TenantGuid, Guid GraphGuid), Edge> group in materialized.GroupBy(edge => (edge.TenantGUID, edge.GraphGUID)))
            {
                token.ThrowIfCancellationRequested();

                Dictionary<Guid, List<LabelMetadata>> labelsByEdge = group.ToDictionary(edge => edge.GUID, _ => new List<LabelMetadata>());
                Dictionary<Guid, List<TagMetadata>> tagsByEdge = group.ToDictionary(edge => edge.GUID, _ => new List<TagMetadata>());
                Dictionary<Guid, List<VectorMetadata>> vectorsByEdge = group.ToDictionary(edge => edge.GUID, _ => new List<VectorMetadata>());
                List<Guid> edgeGuids = group.Select(edge => edge.GUID).ToList();

                await foreach (LabelMetadata label in _Repo.Label.ReadManyForEdges(group.Key.TenantGuid, group.Key.GraphGuid, edgeGuids, token).WithCancellation(token).ConfigureAwait(false))
                {
                    if (label?.EdgeGUID == null) continue;
                    if (labelsByEdge.TryGetValue(label.EdgeGUID.Value, out List<LabelMetadata> labels)) labels.Add(label);
                }

                await foreach (TagMetadata tag in _Repo.Tag.ReadManyForEdges(group.Key.TenantGuid, group.Key.GraphGuid, edgeGuids, token).WithCancellation(token).ConfigureAwait(false))
                {
                    if (tag?.EdgeGUID == null) continue;
                    if (tagsByEdge.TryGetValue(tag.EdgeGUID.Value, out List<TagMetadata> tags)) tags.Add(tag);
                }

                await foreach (VectorMetadata vector in _Repo.Vector.ReadManyForEdges(group.Key.TenantGuid, group.Key.GraphGuid, edgeGuids, token).WithCancellation(token).ConfigureAwait(false))
                {
                    if (vector?.EdgeGUID == null) continue;
                    if (vectorsByEdge.TryGetValue(vector.EdgeGUID.Value, out List<VectorMetadata> vectors)) vectors.Add(vector);
                }

                foreach (Edge edge in group)
                {
                    edge.Labels = LabelMetadata.ToListString(labelsByEdge[edge.GUID]);
                    edge.Tags = TagMetadata.ToNameValueCollection(tagsByEdge[edge.GUID]);
                    edge.Vectors = vectorsByEdge[edge.GUID];
                }
            }
        }

        #endregion
    }
}
