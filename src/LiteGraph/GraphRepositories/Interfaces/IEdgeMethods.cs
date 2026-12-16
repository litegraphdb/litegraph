namespace LiteGraph.GraphRepositories.Interfaces
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Data;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using ExpressionTree;
    using LiteGraph;
    using LiteGraph.Serialization;

    /// <summary>
    /// Interface for edge methods.
    /// Graph repository base methods are responsible only for primitives, not input validation or cross-cutting.
    /// </summary>
    public interface IEdgeMethods
    {
        /// <summary>
        /// Create an edge between two nodes.
        /// </summary>
        /// <param name="edge">Edge.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edge.</returns>
        Task<Edge> Create(Edge edge, CancellationToken token = default);

        /// <summary>
        /// Create multiple edges.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="edges">Edges.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        Task<List<Edge>> CreateMany(Guid tenantGuid, Guid graphGuid, List<Edge> edges, CancellationToken token = default);

        /// <summary>
        /// Read all edges in a given tenant.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadAllInTenant(
            Guid tenantGuid,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Read all edges in a given graph.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadAllInGraph(
            Guid tenantGuid,
            Guid graphGuid,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Read edges.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="name">Name on which to search.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadMany(
            Guid tenantGuid,
            Guid graphGuid,
            string name = null,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Read edges.
        /// The default implementation supports only a null or whitespace dataQuery; implementations override it.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="name">Name on which to search.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="dataQuery">
        /// Full-text query over the string values in Data, or null for no text filter (see <see cref="LiteGraph.DataQuery"/> for syntax).
        /// Words are ANDed, "quoted phrases" match adjacent words, a trailing * matches a prefix, and uppercase OR matches either term.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        /// <exception cref="ArgumentException">Thrown when dataQuery is not a valid query.</exception>
        /// <exception cref="NotSupportedException">Thrown when dataQuery is not empty and the implementation cannot evaluate it.</exception>
        IAsyncEnumerable<Edge> ReadMany(
            Guid tenantGuid,
            Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr edgeFilter,
            string dataQuery,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default)
        {
            if (!String.IsNullOrWhiteSpace(dataQuery))
                throw new NotSupportedException("This implementation of ReadMany does not support DataQuery.");
            return ReadMany(tenantGuid, graphGuid, name, labels, tags, edgeFilter, order, skip, token);
        }

        /// <summary>
        /// Read first.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="name">Name on which to search.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edge.</returns>
        Task<Edge> ReadFirst(
            Guid tenantGuid,
            Guid graphGuid,
            string name = null,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            CancellationToken token = default);

        /// <summary>
        /// Read first.
        /// The default implementation supports only a null or whitespace dataQuery; implementations override it.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="name">Name on which to search.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="dataQuery">
        /// Full-text query over the string values in Data, or null for no text filter (see <see cref="LiteGraph.DataQuery"/> for syntax).
        /// Words are ANDed, "quoted phrases" match adjacent words, a trailing * matches a prefix, and uppercase OR matches either term.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edge.</returns>
        /// <exception cref="ArgumentException">Thrown when dataQuery is not a valid query.</exception>
        /// <exception cref="NotSupportedException">Thrown when dataQuery is not empty and the implementation cannot evaluate it.</exception>
        Task<Edge> ReadFirst(
            Guid tenantGuid,
            Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr edgeFilter,
            string dataQuery,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            CancellationToken token = default)
        {
            if (!String.IsNullOrWhiteSpace(dataQuery))
                throw new NotSupportedException("This implementation of ReadFirst does not support DataQuery.");
            return ReadFirst(tenantGuid, graphGuid, name, labels, tags, edgeFilter, order, token);
        }

        /// <summary>
        /// Read edge.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="guid">Edge GUID.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edge.</returns>
        Task<Edge> ReadByGuid(Guid tenantGuid, Guid guid, CancellationToken token = default);

        /// <summary>
        /// Read edges by GUIDs.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="guids">Edge GUIDs.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edge.</returns>
        IAsyncEnumerable<Edge> ReadByGuids(Guid tenantGuid, List<Guid> guids, CancellationToken token = default);

        /// <summary>
        /// Get edges connected to or initiated from a given node.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="nodeGuid">Node GUID.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags upon which to filter edges.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadNodeEdges(
            Guid tenantGuid,
            Guid graphGuid,
            Guid nodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Get edges from a given node.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="nodeGuid">Node GUID.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags upon which to filter edges.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadEdgesFromNode(
            Guid tenantGuid,
            Guid graphGuid,
            Guid nodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Get edges to a given node.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="nodeGuid">Node GUID.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags upon which to filter edges.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadEdgesToNode(
            Guid tenantGuid,
            Guid graphGuid,
            Guid nodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Get edges between two neighboring nodes.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="fromNodeGuid">From node GUID.</param>
        /// <param name="toNodeGuid">To node GUID.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags upon which to filter edges.</param>
        /// <param name="edgeFilter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="skip">The number of records to skip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadEdgesBetweenNodes(
            Guid tenantGuid,
            Guid graphGuid,
            Guid fromNodeGuid,
            Guid toNodeGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr edgeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            int skip = 0,
            CancellationToken token = default);

        /// <summary>
        /// Get the edges whose from and to nodes are both in a set of nodes, ordered by creation time (ascending) then GUID.
        /// Self-loops on a node in the set are included.
        /// Graph repository methods perform no input validation; the client removes duplicate GUIDs and enforces the limits
        /// on the number of node GUIDs and results.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="nodeGuids">Node GUIDs.  Null or empty returns no edges.</param>
        /// <param name="maxResults">Maximum number of edges to return.  Values less than one return no edges.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edges.</returns>
        IAsyncEnumerable<Edge> ReadEdgesAmongNodes(
            Guid tenantGuid,
            Guid graphGuid,
            List<Guid> nodeGuids,
            int maxResults,
            CancellationToken token = default);

        /// <summary>
        /// Enumerate objects.
        /// </summary>
        /// <param name="query">Enumeration query.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Enumeration result containing a page of objects.</returns>
        Task<EnumerationResult<Edge>> Enumerate(EnumerationRequest query, CancellationToken token = default);

        /// <summary>
        /// Count the edges in the graph that match a data text query on its own (no other filters).  Used for the
        /// document frequencies of TF-IDF relevance ranking.  The default implementation uses <see cref="Enumerate"/>.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="dataQuery">Data text query; required.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of matching edges.</returns>
        /// <exception cref="ArgumentException">Thrown when dataQuery is empty or invalid.</exception>
        async Task<long> CountDataTextMatches(
            Guid tenantGuid,
            Guid graphGuid,
            string dataQuery,
            CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(dataQuery)) throw new ArgumentException("A DataQuery is required.", nameof(dataQuery));
            EnumerationResult<Edge> result = await Enumerate(new EnumerationRequest { TenantGUID = tenantGuid, GraphGUID = graphGuid, DataQuery = dataQuery, MaxResults = 1 }, token).ConfigureAwait(false);
            return result.TotalRecords;
        }

        /// <summary>
        /// Read every edge that matches a data text query and the other filters in one pass, in GUID order, for TF-IDF
        /// relevance ranking.  Returns at most maxResults objects; callers ask for one more than they accept to detect overflow.
        /// The default implementation uses ReadMany and ignores maxResults.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="name">Name filter, or null.</param>
        /// <param name="labels">Labels, or null.</param>
        /// <param name="tags">Tags, or null.</param>
        /// <param name="edgeFilter">Expression filter on Data, or null.</param>
        /// <param name="dataQuery">Data text query; required.</param>
        /// <param name="maxResults">Maximum number of objects to return.  Minimum: 1.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Matching edges.</returns>
        /// <exception cref="ArgumentException">Thrown when dataQuery is empty or invalid.</exception>
        IAsyncEnumerable<Edge> ReadDataTextMatches(
            Guid tenantGuid,
            Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr edgeFilter,
            string dataQuery,
            int maxResults,
            CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(dataQuery)) throw new ArgumentException("A DataQuery is required.", nameof(dataQuery));
            return ReadMany(tenantGuid, graphGuid, name, labels, tags, edgeFilter, dataQuery, EnumerationOrderEnum.GuidAscending, 0, token);
        }

        /// <summary>
        /// Get the record count.  Optionally supply a marker object GUID to indicate that only records from that marker record should be counted.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="labels">Labels.</param>
        /// <param name="tags">Tags upon which to filter.</param>
        /// <param name="filter">
        /// Edge filter expression for Data JSON body.
        /// Expression left terms use LiteGraph JSON data paths relative to the Data object.
        /// For example, to retrieve the 'Name' property, use 'Name', OperatorEnum.Equals, '[name here]'.</param>
        /// <param name="order">Enumeration order.</param>
        /// <param name="markerGuid">Marker GUID.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of records.</returns>
        Task<int> GetRecordCount(
            Guid? tenantGuid,
            Guid? graphGuid,
            List<string> labels = null,
            NameValueCollection tags = null,
            Expr filter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            Guid? markerGuid = null,
            CancellationToken token = default);

        /// <summary>
        /// Update edge.
        /// </summary>
        /// <param name="edge">Edge.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Edge.</returns>
        Task<Edge> Update(Edge edge, CancellationToken token = default);

        /// <summary>
        /// Delete edge.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="edgeGuid">Edge GUID.</param>
        /// <param name="token">Cancellation token.</param>
        Task DeleteByGuid(Guid tenantGuid, Guid graphGuid, Guid edgeGuid, CancellationToken token = default);

        /// <summary>
        /// Delete all edges from a tenant.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="token">Cancellation token.</param>
        Task DeleteAllInTenant(Guid tenantGuid, CancellationToken token = default);

        /// <summary>
        /// Delete all edges from a graph.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="token">Cancellation token.</param>
        Task DeleteAllInGraph(Guid tenantGuid, Guid graphGuid, CancellationToken token = default);

        /// <summary>
        /// Delete all edges associated with a given node.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="nodeGuid">Node GUID.</param>
        /// <param name="token">Cancellation token.</param>
        Task DeleteNodeEdges(Guid tenantGuid, Guid graphGuid, Guid nodeGuid, CancellationToken token = default);

        /// <summary>
        /// Delete all edges associated with a set of given nodes.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="nodeGuids">Node GUIDs.</param>
        /// <param name="token">Cancellation token.</param>
        Task DeleteNodeEdges(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, CancellationToken token = default);

        /// <summary>
        /// Delete multiple edges from a graph.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="graphGuid">Graph GUID.</param>
        /// <param name="edgeGuids">Edge GUIDs.</param>
        /// <param name="token">Cancellation token.</param>
        Task DeleteMany(Guid tenantGuid, Guid graphGuid, List<Guid> edgeGuids, CancellationToken token = default);

        /// <summary>
        /// Check if an edge exists by GUID.
        /// </summary>
        /// <param name="tenantGuid">Tenant GUID.</param>
        /// <param name="edgeGuid">Edge GUID.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True if exists.</returns>
        Task<bool> ExistsByGuid(Guid tenantGuid, Guid edgeGuid, CancellationToken token = default);
    }
}
