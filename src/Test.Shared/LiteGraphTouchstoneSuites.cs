namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.GraphRepositories;
    using LiteGraph.GraphRepositories.Postgresql;
    using LiteGraph.GraphRepositories.Sqlite;
    using LiteGraph.McpServer;
    using LiteGraph.Serialization;
    using Touchstone.Core;
    using Voltaic.Core;
    using Voltaic.Mcp;

    /// <summary>
    /// Shared Touchstone suites for the LiteGraph automated tests.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region Private-Members

        private static LiteGraphClient? _Client = null;
        private static Guid _TenantGuid = Guid.Empty;
        private static Guid _UserGuid = Guid.Empty;
        private static Guid _CredentialGuid = Guid.Empty;
        private static Guid _GraphGuid = Guid.Empty;
        private static Guid _Node1Guid = Guid.Empty;
        private static Guid _Node2Guid = Guid.Empty;
        private static Guid _Node3Guid = Guid.Empty;
        private static Guid _EdgeGuid = Guid.Empty;
        private static Guid _LabelGuid = Guid.Empty;
        private static Guid _TagGuid = Guid.Empty;
        private static Guid _VectorGuid = Guid.Empty;
        private static Guid _McpTestTenantGuid = Guid.Empty;
        private static Guid _McpTestGraphGuid = Guid.Empty;
        private static Guid _McpTestNode1Guid = Guid.Empty;
        private static Guid _McpTestNode2Guid = Guid.Empty;
        private static Guid _McpTestEdgeGuid = Guid.Empty;
        private static Guid _McpTestCredentialGuid = Guid.Empty;
        private static Guid _McpTestUserGuid = Guid.Empty;
        private static Guid _McpTestLabelGuid = Guid.Empty;
        private static Guid _McpTestTagGuid = Guid.Empty;
        private static Guid _McpTestVectorGuid = Guid.Empty;
        private static McpHttpClient? _McpClient = null;
        private static Serializer _McpSerializer = new Serializer();
        private static bool _PreserveMcpArtifactsOnCleanup = false;
        private static string? _PostgresqlSuiteConnectionString = null;
        private static string? _PostgresqlSuiteSchema = null;
        private static readonly (string CaseId, string DisplayName, Func<Task> ExecuteAsync)[] _CoreTestCases =
        {
            ("Tenant.Create", "Tenant.Create", TestTenantCreate),
            ("Tenant.ReadByGuid", "Tenant.ReadByGuid", TestTenantReadByGuid),
            ("Tenant.ExistsByGuid", "Tenant.ExistsByGuid", TestTenantExistsByGuid),
            ("Tenant.Update", "Tenant.Update", TestTenantUpdate),
            ("Tenant.ReadMany", "Tenant.ReadMany", TestTenantReadMany),
            ("Tenant.ReadByGuids", "Tenant.ReadByGuids", TestTenantReadByGuids),
            ("Tenant.Enumerate", "Tenant.Enumerate", TestTenantEnumerate),
            ("Tenant.GetStatistics", "Tenant.GetStatistics", TestTenantGetStatistics),
            ("User.Create", "User.Create", TestUserCreate),
            ("User.ReadByGuid", "User.ReadByGuid", TestUserReadByGuid),
            ("User.ReadByEmail", "User.ReadByEmail", TestUserReadByEmail),
            ("User.ExistsByGuid", "User.ExistsByGuid", TestUserExistsByGuid),
            ("User.ExistsByEmail", "User.ExistsByEmail", TestUserExistsByEmail),
            ("User.Update", "User.Update", TestUserUpdate),
            ("User.ReadAllInTenant", "User.ReadAllInTenant", TestUserReadAllInTenant),
            ("User.ReadMany", "User.ReadMany", TestUserReadMany),
            ("User.ReadByGuids", "User.ReadByGuids", TestUserReadByGuids),
            ("User.Enumerate", "User.Enumerate", TestUserEnumerate),
            ("Credential.Create", "Credential.Create", TestCredentialCreate),
            ("Credential.ReadByGuid", "Credential.ReadByGuid", TestCredentialReadByGuid),
            ("Credential.ReadByBearerToken", "Credential.ReadByBearerToken", TestCredentialReadByBearerToken),
            ("Credential.ExistsByGuid", "Credential.ExistsByGuid", TestCredentialExistsByGuid),
            ("Credential.Update", "Credential.Update", TestCredentialUpdate),
            ("Credential.ReadAllInTenant", "Credential.ReadAllInTenant", TestCredentialReadAllInTenant),
            ("Credential.ReadMany", "Credential.ReadMany", TestCredentialReadMany),
            ("Credential.ReadByGuids", "Credential.ReadByGuids", TestCredentialReadByGuids),
            ("Credential.Enumerate", "Credential.Enumerate", TestCredentialEnumerate),
            ("Graph.Create", "Graph.Create", TestGraphCreate),
            ("Graph.ReadByGuid", "Graph.ReadByGuid", TestGraphReadByGuid),
            ("Graph.ExistsByGuid", "Graph.ExistsByGuid", TestGraphExistsByGuid),
            ("Graph.Update", "Graph.Update", TestGraphUpdate),
            ("Graph.ReadAllInTenant", "Graph.ReadAllInTenant", TestGraphReadAllInTenant),
            ("Graph.ReadMany", "Graph.ReadMany", TestGraphReadMany),
            ("Graph.ReadFirst", "Graph.ReadFirst", TestGraphReadFirst),
            ("Graph.ReadByGuids", "Graph.ReadByGuids", TestGraphReadByGuids),
            ("Graph.Enumerate", "Graph.Enumerate", TestGraphEnumerate),
            ("Graph.GetStatistics", "Graph.GetStatistics", TestGraphGetStatistics),
            ("Node.Create", "Node.Create", TestNodeCreate),
            ("Node.CreateMany", "Node.CreateMany", TestNodeCreateMany),
            ("Node.ReadByGuid", "Node.ReadByGuid", TestNodeReadByGuid),
            ("Node.ExistsByGuid", "Node.ExistsByGuid", TestNodeExistsByGuid),
            ("Node.Update", "Node.Update", TestNodeUpdate),
            ("Node.ReadAllInTenant", "Node.ReadAllInTenant", TestNodeReadAllInTenant),
            ("Node.ReadAllInGraph", "Node.ReadAllInGraph", TestNodeReadAllInGraph),
            ("Node.ReadMany", "Node.ReadMany", TestNodeReadMany),
            ("Node.ReadFirst", "Node.ReadFirst", TestNodeReadFirst),
            ("Node.ReadByGuids", "Node.ReadByGuids", TestNodeReadByGuids),
            ("Node.Enumerate", "Node.Enumerate", TestNodeEnumerate),
            ("Node.ReadMostConnected", "Node.ReadMostConnected", TestNodeReadMostConnected),
            ("Node.ReadLeastConnected", "Node.ReadLeastConnected", TestNodeReadLeastConnected),
            ("Edge.Create", "Edge.Create", TestEdgeCreate),
            ("Edge.CreateMany", "Edge.CreateMany", TestEdgeCreateMany),
            ("Edge.ReadByGuid", "Edge.ReadByGuid", TestEdgeReadByGuid),
            ("Edge.ExistsByGuid", "Edge.ExistsByGuid", TestEdgeExistsByGuid),
            ("Edge.Update", "Edge.Update", TestEdgeUpdate),
            ("Edge.ReadAllInTenant", "Edge.ReadAllInTenant", TestEdgeReadAllInTenant),
            ("Edge.ReadAllInGraph", "Edge.ReadAllInGraph", TestEdgeReadAllInGraph),
            ("Algorithm.DegreeCentrality", "Algorithm.DegreeCentrality", TestAlgorithmDegreeCentrality),
            ("Algorithm.PageRank", "Algorithm.PageRank", TestAlgorithmPageRank),
            ("Algorithm.Closeness", "Algorithm.Closeness", TestAlgorithmCloseness),
            ("Algorithm.Eigenvector", "Algorithm.Eigenvector", TestAlgorithmEigenvector),
            ("Algorithm.Betweenness", "Algorithm.Betweenness", TestAlgorithmBetweenness),
            ("Algorithm.Clustering", "Algorithm.Clustering", TestAlgorithmClustering),
            ("Algorithm.KCore", "Algorithm.KCore", TestAlgorithmKCore),
            ("Algorithm.Components", "Algorithm.Components", TestAlgorithmComponents),
            ("Algorithm.StronglyConnectedComponents", "Algorithm.StronglyConnectedComponents", TestAlgorithmStronglyConnectedComponents),
            ("Algorithm.Louvain", "Algorithm.Louvain", TestAlgorithmLouvain),
            ("Algorithm.DslCall", "Algorithm.DslCall", TestAlgorithmDslCall),
            ("Algorithm.ResultCache", "Algorithm.ResultCache", TestAlgorithmResultCache),
            ("Algorithm.ExportProjection", "Algorithm.ExportProjection", TestAlgorithmExportProjection),
            ("Algorithm.ImportResults", "Algorithm.ImportResults", TestAlgorithmImportResults),
            ("Edge.ReadMany", "Edge.ReadMany", TestEdgeReadMany),
            ("Edge.ReadFirst", "Edge.ReadFirst", TestEdgeReadFirst),
            ("Edge.ReadByGuids", "Edge.ReadByGuids", TestEdgeReadByGuids),
            ("Edge.Enumerate", "Edge.Enumerate", TestEdgeEnumerate),
            ("Edge.ReadNodeEdges", "Edge.ReadNodeEdges", TestEdgeReadNodeEdges),
            ("Edge.ReadEdgesFromNode", "Edge.ReadEdgesFromNode", TestEdgeReadEdgesFromNode),
            ("Edge.ReadEdgesToNode", "Edge.ReadEdgesToNode", TestEdgeReadEdgesToNode),
            ("Edge.ReadEdgesBetweenNodes", "Edge.ReadEdgesBetweenNodes", TestEdgeReadEdgesBetweenNodes),
            ("Node.ReadParents", "Node.ReadParents", TestNodeReadParents),
            ("Node.ReadChildren", "Node.ReadChildren", TestNodeReadChildren),
            ("Node.ReadNeighbors", "Node.ReadNeighbors", TestNodeReadNeighbors),
            ("Label.Create", "Label.Create", TestLabelCreate),
            ("Label.CreateMany", "Label.CreateMany", TestLabelCreateMany),
            ("Label.ReadByGuid", "Label.ReadByGuid", TestLabelReadByGuid),
            ("Label.ExistsByGuid", "Label.ExistsByGuid", TestLabelExistsByGuid),
            ("Label.Update", "Label.Update", TestLabelUpdate),
            ("Label.ReadAllInTenant", "Label.ReadAllInTenant", TestLabelReadAllInTenant),
            ("Label.ReadAllInGraph", "Label.ReadAllInGraph", TestLabelReadAllInGraph),
            ("Label.ReadMany", "Label.ReadMany", TestLabelReadMany),
            ("Label.ReadManyGraph", "Label.ReadManyGraph", TestLabelReadManyGraph),
            ("Label.ReadManyNode", "Label.ReadManyNode", TestLabelReadManyNode),
            ("Label.ReadManyEdge", "Label.ReadManyEdge", TestLabelReadManyEdge),
            ("Label.ReadByGuids", "Label.ReadByGuids", TestLabelReadByGuids),
            ("Label.Enumerate", "Label.Enumerate", TestLabelEnumerate),
            ("Tag.Create", "Tag.Create", TestTagCreate),
            ("Tag.CreateMany", "Tag.CreateMany", TestTagCreateMany),
            ("Tag.ReadByGuid", "Tag.ReadByGuid", TestTagReadByGuid),
            ("Tag.ExistsByGuid", "Tag.ExistsByGuid", TestTagExistsByGuid),
            ("Tag.Update", "Tag.Update", TestTagUpdate),
            ("Tag.ReadAllInTenant", "Tag.ReadAllInTenant", TestTagReadAllInTenant),
            ("Tag.ReadAllInGraph", "Tag.ReadAllInGraph", TestTagReadAllInGraph),
            ("Tag.ReadMany", "Tag.ReadMany", TestTagReadMany),
            ("Tag.ReadManyGraph", "Tag.ReadManyGraph", TestTagReadManyGraph),
            ("Tag.ReadManyNode", "Tag.ReadManyNode", TestTagReadManyNode),
            ("Tag.ReadManyEdge", "Tag.ReadManyEdge", TestTagReadManyEdge),
            ("Tag.ReadByGuids", "Tag.ReadByGuids", TestTagReadByGuids),
            ("Tag.Enumerate", "Tag.Enumerate", TestTagEnumerate),
            ("Vector.Create", "Vector.Create", TestVectorCreate),
            ("Vector.CreateMany", "Vector.CreateMany", TestVectorCreateMany),
            ("Vector.ReadByGuid", "Vector.ReadByGuid", TestVectorReadByGuid),
            ("Vector.ExistsByGuid", "Vector.ExistsByGuid", TestVectorExistsByGuid),
            ("Vector.Update", "Vector.Update", TestVectorUpdate),
            ("Vector.ReadAllInTenant", "Vector.ReadAllInTenant", TestVectorReadAllInTenant),
            ("Vector.ReadAllInGraph", "Vector.ReadAllInGraph", TestVectorReadAllInGraph),
            ("Vector.ReadMany", "Vector.ReadMany", TestVectorReadMany),
            ("Vector.ReadManyGraph", "Vector.ReadManyGraph", TestVectorReadManyGraph),
            ("Vector.ReadManyNode", "Vector.ReadManyNode", TestVectorReadManyNode),
            ("Vector.ReadManyEdge", "Vector.ReadManyEdge", TestVectorReadManyEdge),
            ("Vector.ReadByGuids", "Vector.ReadByGuids", TestVectorReadByGuids),
            ("Vector.Enumerate", "Vector.Enumerate", TestVectorEnumerate),
            ("Vector.Search", "Vector.Search", TestVectorSearch),
            ("Batch.Existence.EmptySiblingFilters", "Batch.Existence.EmptySiblingFilters", TestBatchExistenceEmptySiblingFilters),
            ("Batch.Existence.LargePayload", "Batch.Existence.LargePayload", TestBatchExistenceLargePayload),
            ("Enumeration.Tenants.Skip", "Enumeration.Tenants.Skip", TestEnumerationTenantsSkip),
            ("Enumeration.Tenants.ContinuationToken", "Enumeration.Tenants.ContinuationToken", TestEnumerationTenantsContinuationToken),
            ("Enumeration.Graphs.Paginated", "Enumeration.Graphs.Paginated", TestEnumerationGraphsPaginated),
            ("Enumeration.Nodes.Paginated", "Enumeration.Nodes.Paginated", TestEnumerationNodesPaginated),
            ("Tenant.GetStatisticsAll", "Tenant.GetStatisticsAll", TestTenantGetStatisticsAll),
            ("Negative.Tenant.CreateNull", "Negative.Tenant.CreateNull", TestNegativeTenantCreateNull),
            ("Negative.Tenant.UpdateNull", "Negative.Tenant.UpdateNull", TestNegativeTenantUpdateNull),
            ("Negative.Tenant.ReadNonExistent", "Negative.Tenant.ReadNonExistent", TestNegativeTenantReadNonExistent),
            ("Negative.Tenant.DeleteWithDependents", "Negative.Tenant.DeleteWithDependents", TestNegativeTenantDeleteWithDependents),
            ("Negative.Graph.ReadNonExistent", "Negative.Graph.ReadNonExistent", TestNegativeGraphReadNonExistent),
            ("Negative.Node.CreateNull", "Negative.Node.CreateNull", TestNegativeNodeCreateNull),
            ("Negative.Node.CreateInvalidGraph", "Negative.Node.CreateInvalidGraph", TestNegativeNodeCreateInvalidGraph),
            ("Negative.Node.ReadNonExistent", "Negative.Node.ReadNonExistent", TestNegativeNodeReadNonExistent),
            ("Negative.Edge.CreateNull", "Negative.Edge.CreateNull", TestNegativeEdgeCreateNull),
            ("Negative.Edge.CreateInvalidGraph", "Negative.Edge.CreateInvalidGraph", TestNegativeEdgeCreateInvalidGraph),
            ("Negative.Edge.ReadNonExistent", "Negative.Edge.ReadNonExistent", TestNegativeEdgeReadNonExistent)
        };
        private static readonly (string CaseId, string DisplayName, Func<Task> ExecuteAsync)[] _McpTestCases =
        {
            ("MCP.Tenant.Create", "MCP.Tenant.Create", TestMcpTenantCreate),
            ("MCP.Tenant.Get", "MCP.Tenant.Get", TestMcpTenantGet),
            ("MCP.Tenant.All", "MCP.Tenant.All", TestMcpTenantAll),
            ("MCP.Tenant.Update", "MCP.Tenant.Update", TestMcpTenantUpdate),
            ("MCP.Tenant.Enumerate", "MCP.Tenant.Enumerate", TestMcpTenantEnumerate),
            ("MCP.Tenant.Exists", "MCP.Tenant.Exists", TestMcpTenantExists),
            ("MCP.Tenant.Statistics", "MCP.Tenant.Statistics", TestMcpTenantStatistics),
            ("MCP.Tenant.GetMany", "MCP.Tenant.GetMany", TestMcpTenantGetMany),
            ("MCP.Admin.Backup", "MCP.Admin.Backup", TestMcpAdminBackup),
            ("MCP.Admin.Backups", "MCP.Admin.Backups", TestMcpAdminBackups),
            ("MCP.Admin.BackupRead", "MCP.Admin.BackupRead", TestMcpAdminBackupRead),
            ("MCP.Admin.BackupExists", "MCP.Admin.BackupExists", TestMcpAdminBackupExists),
            ("MCP.Admin.BackupDelete", "MCP.Admin.BackupDelete", TestMcpAdminBackupDelete),
            ("MCP.Admin.Flush", "MCP.Admin.Flush", TestMcpAdminFlush),
            ("MCP.Cluster.Status", "MCP.Cluster.Status", TestMcpClusterStatus),
            ("MCP.Cluster.Nodes", "MCP.Cluster.Nodes", TestMcpClusterNodes),
            ("MCP.Cluster.Node", "MCP.Cluster.Node", TestMcpClusterNode),
            ("MCP.User.Create", "MCP.User.Create", TestMcpUserCreate),
            ("MCP.User.Get", "MCP.User.Get", TestMcpUserGet),
            ("MCP.User.All", "MCP.User.All", TestMcpUserAll),
            ("MCP.User.Update", "MCP.User.Update", TestMcpUserUpdate),
            ("MCP.User.Enumerate", "MCP.User.Enumerate", TestMcpUserEnumerate),
            ("MCP.User.Exists", "MCP.User.Exists", TestMcpUserExists),
            ("MCP.User.GetMany", "MCP.User.GetMany", TestMcpUserGetMany),
            ("MCP.Credential.Create", "MCP.Credential.Create", TestMcpCredentialCreate),
            ("MCP.Credential.Get", "MCP.Credential.Get", TestMcpCredentialGet),
            ("MCP.Credential.All", "MCP.Credential.All", TestMcpCredentialAll),
            ("MCP.Credential.Update", "MCP.Credential.Update", TestMcpCredentialUpdate),
            ("MCP.Credential.Enumerate", "MCP.Credential.Enumerate", TestMcpCredentialEnumerate),
            ("MCP.Credential.Exists", "MCP.Credential.Exists", TestMcpCredentialExists),
            ("MCP.Credential.GetMany", "MCP.Credential.GetMany", TestMcpCredentialGetMany),
            ("MCP.Credential.GetByBearerToken", "MCP.Credential.GetByBearerToken", TestMcpCredentialGetByBearerToken),
            ("MCP.Credential.DeleteAllInTenant", "MCP.Credential.DeleteAllInTenant", TestMcpCredentialDeleteAllInTenant),
            ("MCP.Credential.DeleteByUser", "MCP.Credential.DeleteByUser", TestMcpCredentialDeleteByUser),
            ("MCP.Graph.Create", "MCP.Graph.Create", TestMcpGraphCreate),
            ("MCP.Graph.Get", "MCP.Graph.Get", TestMcpGraphGet),
            ("MCP.Graph.All", "MCP.Graph.All", TestMcpGraphAll),
            ("MCP.Graph.ReadAllInTenant", "MCP.Graph.ReadAllInTenant", TestMcpGraphReadAllInTenant),
            ("MCP.Graph.Update", "MCP.Graph.Update", TestMcpGraphUpdate),
            ("MCP.Graph.Enumerate", "MCP.Graph.Enumerate", TestMcpGraphEnumerate),
            ("MCP.Graph.Exists", "MCP.Graph.Exists", TestMcpGraphExists),
            ("MCP.Graph.Statistics", "MCP.Graph.Statistics", TestMcpGraphStatistics),
            ("MCP.Graph.GetMany", "MCP.Graph.GetMany", TestMcpGraphGetMany),
            ("MCP.Graph.Search", "MCP.Graph.Search", TestMcpGraphSearch),
            ("MCP.Graph.ReadFirst", "MCP.Graph.ReadFirst", TestMcpGraphReadFirst),
            ("MCP.Graph.Query", "MCP.Graph.Query", TestMcpGraphQuery),
            ("MCP.Graph.Transaction", "MCP.Graph.Transaction", TestMcpGraphTransaction),
            ("MCP.Node.Create", "MCP.Node.Create", TestMcpNodeCreate),
            ("MCP.Node.Get", "MCP.Node.Get", TestMcpNodeGet),
            ("MCP.Node.All", "MCP.Node.All", TestMcpNodeAll),
            ("MCP.Node.Parents", "MCP.Node.Parents", TestMcpNodeParents),
            ("MCP.Node.Children", "MCP.Node.Children", TestMcpNodeChildren),
            ("MCP.Node.Neighbors", "MCP.Node.Neighbors", TestMcpNodeNeighbors),
            ("MCP.Node.CreateMany", "MCP.Node.CreateMany", TestMcpNodeCreateMany),
            ("MCP.Node.GetMany", "MCP.Node.GetMany", TestMcpNodeGetMany),
            ("MCP.Node.Update", "MCP.Node.Update", TestMcpNodeUpdate),
            ("MCP.Node.Delete", "MCP.Node.Delete", TestMcpNodeDelete),
            ("MCP.Node.Exists", "MCP.Node.Exists", TestMcpNodeExists),
            ("MCP.Node.Search", "MCP.Node.Search", TestMcpNodeSearch),
            ("MCP.Node.ReadFirst", "MCP.Node.ReadFirst", TestMcpNodeReadFirst),
            ("MCP.Node.Enumerate", "MCP.Node.Enumerate", TestMcpNodeEnumerate),
            ("MCP.Node.ReadAllInTenant", "MCP.Node.ReadAllInTenant", TestMcpNodeReadAllInTenant),
            ("MCP.Node.ReadAllInGraph", "MCP.Node.ReadAllInGraph", TestMcpNodeReadAllInGraph),
            ("MCP.Node.ReadMostConnected", "MCP.Node.ReadMostConnected", TestMcpNodeReadMostConnected),
            ("MCP.Node.ReadLeastConnected", "MCP.Node.ReadLeastConnected", TestMcpNodeReadLeastConnected),
            ("MCP.Node.DeleteAllInTenant", "MCP.Node.DeleteAllInTenant", TestMcpNodeDeleteAllInTenant),
            ("MCP.Edge.Create", "MCP.Edge.Create", TestMcpEdgeCreate),
            ("MCP.Edge.Get", "MCP.Edge.Get", TestMcpEdgeGet),
            ("MCP.Edge.All", "MCP.Edge.All", TestMcpEdgeAll),
            ("MCP.Edge.Update", "MCP.Edge.Update", TestMcpEdgeUpdate),
            ("MCP.Edge.Enumerate", "MCP.Edge.Enumerate", TestMcpEdgeEnumerate),
            ("MCP.Edge.Exists", "MCP.Edge.Exists", TestMcpEdgeExists),
            ("MCP.Edge.GetMany", "MCP.Edge.GetMany", TestMcpEdgeGetMany),
            ("MCP.Edge.CreateMany", "MCP.Edge.CreateMany", TestMcpEdgeCreateMany),
            ("MCP.Edge.NodeEdges", "MCP.Edge.NodeEdges", TestMcpEdgeNodeEdges),
            ("MCP.Edge.FromNode", "MCP.Edge.FromNode", TestMcpEdgeFromNode),
            ("MCP.Edge.ToNode", "MCP.Edge.ToNode", TestMcpEdgeToNode),
            ("MCP.Edge.BetweenNodes", "MCP.Edge.BetweenNodes", TestMcpEdgeBetweenNodes),
            ("MCP.Edge.Search", "MCP.Edge.Search", TestMcpEdgeSearch),
            ("MCP.Edge.ReadFirst", "MCP.Edge.ReadFirst", TestMcpEdgeReadFirst),
            ("MCP.Edge.DeleteAllInGraph", "MCP.Edge.DeleteAllInGraph", TestMcpEdgeDeleteAllInGraph),
            ("MCP.Edge.ReadAllInTenant", "MCP.Edge.ReadAllInTenant", TestMcpEdgeReadAllInTenant),
            ("MCP.Edge.ReadAllInGraph", "MCP.Edge.ReadAllInGraph", TestMcpEdgeReadAllInGraph),
            ("MCP.Edge.DeleteAllInTenant", "MCP.Edge.DeleteAllInTenant", TestMcpEdgeDeleteAllInTenant),
            ("MCP.Edge.DeleteNodeEdgesMany", "MCP.Edge.DeleteNodeEdgesMany", TestMcpEdgeDeleteNodeEdgesMany),
            ("MCP.Label.Create", "MCP.Label.Create", TestMcpLabelCreate),
            ("MCP.Label.Get", "MCP.Label.Get", TestMcpLabelGet),
            ("MCP.Label.All", "MCP.Label.All", TestMcpLabelAll),
            ("MCP.Label.Update", "MCP.Label.Update", TestMcpLabelUpdate),
            ("MCP.Label.Enumerate", "MCP.Label.Enumerate", TestMcpLabelEnumerate),
            ("MCP.Label.Exists", "MCP.Label.Exists", TestMcpLabelExists),
            ("MCP.Label.GetMany", "MCP.Label.GetMany", TestMcpLabelGetMany),
            ("MCP.Label.CreateMany", "MCP.Label.CreateMany", TestMcpLabelCreateMany),
            ("MCP.Label.DeleteMany", "MCP.Label.DeleteMany", TestMcpLabelDeleteMany),
            ("MCP.Label.Delete", "MCP.Label.Delete", TestMcpLabelDelete),
            ("MCP.Label.ReadAllInTenant", "MCP.Label.ReadAllInTenant", TestMcpLabelReadAllInTenant),
            ("MCP.Label.ReadAllInGraph", "MCP.Label.ReadAllInGraph", TestMcpLabelReadAllInGraph),
            ("MCP.Label.ReadManyGraph", "MCP.Label.ReadManyGraph", TestMcpLabelReadManyGraph),
            ("MCP.Label.ReadManyNode", "MCP.Label.ReadManyNode", TestMcpLabelReadManyNode),
            ("MCP.Label.ReadManyEdge", "MCP.Label.ReadManyEdge", TestMcpLabelReadManyEdge),
            ("MCP.Label.DeleteAllInTenant", "MCP.Label.DeleteAllInTenant", TestMcpLabelDeleteAllInTenant),
            ("MCP.Label.DeleteAllInGraph", "MCP.Label.DeleteAllInGraph", TestMcpLabelDeleteAllInGraph),
            ("MCP.Label.DeleteGraphLabels", "MCP.Label.DeleteGraphLabels", TestMcpLabelDeleteGraphLabels),
            ("MCP.Label.DeleteNodeLabels", "MCP.Label.DeleteNodeLabels", TestMcpLabelDeleteNodeLabels),
            ("MCP.Label.DeleteEdgeLabels", "MCP.Label.DeleteEdgeLabels", TestMcpLabelDeleteEdgeLabels),
            ("MCP.Tag.Create", "MCP.Tag.Create", TestMcpTagCreate),
            ("MCP.Tag.Get", "MCP.Tag.Get", TestMcpTagGet),
            ("MCP.Tag.ReadMany", "MCP.Tag.ReadMany", TestMcpTagReadMany),
            ("MCP.Tag.Update", "MCP.Tag.Update", TestMcpTagUpdate),
            ("MCP.Tag.Enumerate", "MCP.Tag.Enumerate", TestMcpTagEnumerate),
            ("MCP.Tag.Exists", "MCP.Tag.Exists", TestMcpTagExists),
            ("MCP.Tag.GetMany", "MCP.Tag.GetMany", TestMcpTagGetMany),
            ("MCP.Tag.CreateMany", "MCP.Tag.CreateMany", TestMcpTagCreateMany),
            ("MCP.Tag.DeleteMany", "MCP.Tag.DeleteMany", TestMcpTagDeleteMany),
            ("MCP.Tag.Delete", "MCP.Tag.Delete", TestMcpTagDelete),
            ("MCP.Tag.ReadAllInTenant", "MCP.Tag.ReadAllInTenant", TestMcpTagReadAllInTenant),
            ("MCP.Tag.ReadAllInGraph", "MCP.Tag.ReadAllInGraph", TestMcpTagReadAllInGraph),
            ("MCP.Tag.ReadManyGraph", "MCP.Tag.ReadManyGraph", TestMcpTagReadManyGraph),
            ("MCP.Tag.ReadManyNode", "MCP.Tag.ReadManyNode", TestMcpTagReadManyNode),
            ("MCP.Tag.ReadManyEdge", "MCP.Tag.ReadManyEdge", TestMcpTagReadManyEdge),
            ("MCP.Tag.DeleteAllInTenant", "MCP.Tag.DeleteAllInTenant", TestMcpTagDeleteAllInTenant),
            ("MCP.Tag.DeleteAllInGraph", "MCP.Tag.DeleteAllInGraph", TestMcpTagDeleteAllInGraph),
            ("MCP.Tag.DeleteGraphTags", "MCP.Tag.DeleteGraphTags", TestMcpTagDeleteGraphTags),
            ("MCP.Tag.DeleteNodeTags", "MCP.Tag.DeleteNodeTags", TestMcpTagDeleteNodeTags),
            ("MCP.Tag.DeleteEdgeTags", "MCP.Tag.DeleteEdgeTags", TestMcpTagDeleteEdgeTags),
            ("MCP.Vector.Create", "MCP.Vector.Create", TestMcpVectorCreate),
            ("MCP.Vector.Get", "MCP.Vector.Get", TestMcpVectorGet),
            ("MCP.Vector.All", "MCP.Vector.All", TestMcpVectorAll),
            ("MCP.Vector.ReadAllInTenant", "MCP.Vector.ReadAllInTenant", TestMcpVectorReadAllInTenant),
            ("MCP.Vector.ReadAllInGraph", "MCP.Vector.ReadAllInGraph", TestMcpVectorReadAllInGraph),
            ("MCP.Vector.ReadManyGraph", "MCP.Vector.ReadManyGraph", TestMcpVectorReadManyGraph),
            ("MCP.Vector.ReadManyNode", "MCP.Vector.ReadManyNode", TestMcpVectorReadManyNode),
            ("MCP.Vector.ReadManyEdge", "MCP.Vector.ReadManyEdge", TestMcpVectorReadManyEdge),
            ("MCP.Vector.Update", "MCP.Vector.Update", TestMcpVectorUpdate),
            ("MCP.Vector.Enumerate", "MCP.Vector.Enumerate", TestMcpVectorEnumerate),
            ("MCP.Vector.Exists", "MCP.Vector.Exists", TestMcpVectorExists),
            ("MCP.Vector.GetMany", "MCP.Vector.GetMany", TestMcpVectorGetMany),
            ("MCP.Vector.CreateMany", "MCP.Vector.CreateMany", TestMcpVectorCreateMany),
            ("MCP.Vector.DeleteMany", "MCP.Vector.DeleteMany", TestMcpVectorDeleteMany),
            ("MCP.Vector.Search", "MCP.Vector.Search", TestMcpVectorSearch),
            ("MCP.Algorithm.Run", "MCP.Algorithm.Run", TestMcpAlgorithmRun),
            ("MCP.Algorithm.Export", "MCP.Algorithm.Export", TestMcpAlgorithmExport),
            ("MCP.Algorithm.Import", "MCP.Algorithm.Import", TestMcpAlgorithmImport),
            ("MCP.Vector.Delete", "MCP.Vector.Delete", TestMcpVectorDelete),
            ("MCP.Vector.DeleteAllInTenant", "MCP.Vector.DeleteAllInTenant", TestMcpVectorDeleteAllInTenant),
            ("MCP.Vector.DeleteAllInGraph", "MCP.Vector.DeleteAllInGraph", TestMcpVectorDeleteAllInGraph),
            ("MCP.Vector.DeleteGraphVectors", "MCP.Vector.DeleteGraphVectors", TestMcpVectorDeleteGraphVectors),
            ("MCP.Vector.DeleteNodeVectors", "MCP.Vector.DeleteNodeVectors", TestMcpVectorDeleteNodeVectors),
            ("MCP.Vector.DeleteEdgeVectors", "MCP.Vector.DeleteEdgeVectors", TestMcpVectorDeleteEdgeVectors),
            ("MCP.Credential.Delete", "MCP.Credential.Delete", TestMcpCredentialDelete),
            ("MCP.User.Delete", "MCP.User.Delete", TestMcpUserDelete),
            ("MCP.Graph.DeleteAllInTenant", "MCP.Graph.DeleteAllInTenant", TestMcpGraphDeleteAllInTenant),
            ("MCP.Graph.Delete", "MCP.Graph.Delete", TestMcpGraphDelete),
            ("MCP.Tenant.Delete", "MCP.Tenant.Delete", TestMcpTenantDelete)
        };
        #endregion

        #region Constructors-and-Factories

        #endregion

        #region Public-Methods

        /// <summary>
        /// All Touchstone suites for the automated test harness.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor>
                {
                    CreateLegacyExecutionSuite(
                        suiteId: "Database.InMemory",
                        displayName: "Full automated suite against the in-memory sqlite repository",
                        databaseFilename: "test-automated-memory.db",
                        inMemory: true),
                    CreateLegacyExecutionSuite(
                        suiteId: "Database.OnDisk",
                        displayName: "Full automated suite against the on-disk sqlite repository",
                        databaseFilename: "test-automated-disk.db",
                        inMemory: false),
                    CreateMcpExecutionSuite(),
                    CreateRouteAuthenticationSuite(),
                    CreateImprovementFoundationSuite(),
                    CreateImportExportSuite(),
                    CreateAccountsSuite(),
                    CreateAuthorizationSuite(),
                    CreateObservabilitySuite(),
                    CreateVectorSearchSuite(),
                    CreateVectorIndexImplementationSuite(),
                    CreateVectorIndexSearchSuite(),
                    CreateChatStorageSuite(),
                    CreateChatRestSuite(),
                    CreateMcpProtocolSuite(),
                    CreateOnboardingSuite(),
                    CreateScaleOutSuite(),
                    CreateDataTextSearchSuite(),
                    CreateResultLoadingSuite(),
                    CreateEdgesAmongNodesSuite(),
                    CreateCacheTenantSuite(),
                    CreatePaginationSuite(),
                    CreateWriteContentionSuite(),
                    CreateAotSerializationSuite(),
                    CreateAotServerSuite()
                };

                if (!String.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable)))
                    suites.Insert(2, CreatePostgresqlExecutionSuite());

                return suites;
            }
        }

        #endregion

        #region Private-Methods

        private static TestSuiteDescriptor CreateLegacyExecutionSuite(
            string suiteId,
            string displayName,
            string databaseFilename,
            bool inMemory)
        {
            string databaseModePrefix = inMemory ? "InMemory" : "OnDisk";

            return new TestSuiteDescriptor(
                suiteId: suiteId,
                displayName: displayName,
                cases: CreateCaseDescriptors(suiteId, _CoreTestCases, displayNamePrefix: databaseModePrefix),
                beforeSuiteAsync: ct => InitializeLegacySuiteAsync(databaseFilename, inMemory, ct),
                afterSuiteAsync: CleanupLegacySuiteAsync);
        }

        private static TestSuiteDescriptor CreatePostgresqlExecutionSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "Database.Postgresql",
                displayName: "Full automated suite against the PostgreSQL repository",
                cases: CreateCaseDescriptors("Database.Postgresql", _CoreTestCases, displayNamePrefix: "Postgresql"),
                beforeSuiteAsync: InitializePostgresqlSuiteAsync,
                afterSuiteAsync: CleanupPostgresqlSuiteAsync);
        }

        private static TestSuiteDescriptor CreateRouteAuthenticationSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "Routes.Authentication",
                displayName: "REST route authentication parity",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "Routes.Authentication",
                        caseId: "ParitySnapshot",
                        displayName: "Pre-auth and post-auth route buckets remain stable",
                        executeAsync: ValidateRouteAuthenticationParityAsync)
                });
        }

        private static TestSuiteDescriptor CreateMcpExecutionSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "Mcp.Server",
                displayName: "Shared MCP server compatibility suite",
                cases: CreateCaseDescriptors("Mcp.Server", _McpTestCases, ExecuteMcpCaseAsync),
                beforeSuiteAsync: InitializeMcpSuiteAsync,
                afterSuiteAsync: CleanupMcpSuiteAsync);
        }

        private static IReadOnlyList<TestCaseDescriptor> CreateCaseDescriptors(
            string suiteId,
            IReadOnlyList<(string CaseId, string DisplayName, Func<Task> ExecuteAsync)> cases,
            Func<Func<Task>, CancellationToken, Task>? executeWrapper = null,
            string? displayNamePrefix = null)
        {
            List<TestCaseDescriptor> descriptors = new List<TestCaseDescriptor>(cases.Count);

            foreach ((string CaseId, string DisplayName, Func<Task> ExecuteAsync) testCase in cases)
            {
                string displayName = String.IsNullOrEmpty(displayNamePrefix)
                    ? testCase.DisplayName
                    : displayNamePrefix + "." + testCase.DisplayName;

                descriptors.Add(
                    new TestCaseDescriptor(
                        suiteId: suiteId,
                        caseId: testCase.CaseId,
                        displayName: displayName,
                        executeAsync: ct => executeWrapper != null
                            ? executeWrapper(testCase.ExecuteAsync, ct)
                            : ExecuteCaseAsync(testCase.ExecuteAsync, ct)));
            }

            return descriptors;
        }

        private static async Task ExecuteCaseAsync(Func<Task> executeAsync, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await executeAsync().ConfigureAwait(false);
        }

        private static async Task ExecuteMcpCaseAsync(Func<Task> executeAsync, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await executeAsync().ConfigureAwait(false);
            }
            catch
            {
                _PreserveMcpArtifactsOnCleanup = true;
                throw;
            }
        }

        private static async ValueTask InitializeLegacySuiteAsync(
            string databaseFilename,
            bool inMemory,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Cleanup().ConfigureAwait(false);
            ResetTestState();

            _Client = new LiteGraphClient(new SqliteGraphRepository(databaseFilename, inMemory));
            _Client.InitializeRepository();
        }

        private static async ValueTask CleanupLegacySuiteAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Cleanup().ConfigureAwait(false);
        }

        private static async ValueTask InitializePostgresqlSuiteAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Cleanup().ConfigureAwait(false);
            ResetTestState();

            string? connectionString = Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable);
            if (String.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("PostgreSQL suite requires " + PostgresqlTestConnectionStringEnvironmentVariable + ".");

            _PostgresqlSuiteConnectionString = connectionString;
            _PostgresqlSuiteSchema = "litegraph_test_" + Guid.NewGuid().ToString("N");

            GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings
            {
                Type = DatabaseTypeEnum.Postgresql,
                ConnectionString = connectionString,
                Schema = _PostgresqlSuiteSchema
            });

            _Client = new LiteGraphClient(repo);
            _Client.InitializeRepository();
        }

        private static async ValueTask CleanupPostgresqlSuiteAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _Client?.Dispose();
            _Client = null;
            ResetTestState();

            await DropPostgresqlSchemaAsync(_PostgresqlSuiteConnectionString, _PostgresqlSuiteSchema, cancellationToken).ConfigureAwait(false);
            _PostgresqlSuiteConnectionString = null;
            _PostgresqlSuiteSchema = null;
        }

        private static async ValueTask InitializeMcpSuiteAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _PreserveMcpArtifactsOnCleanup = false;
            await CleanupMcpServer().ConfigureAwait(false);
            ResetTestState();
        }

        private static async ValueTask CleanupMcpSuiteAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await CleanupMcpServer(deleteArtifacts: !_PreserveMcpArtifactsOnCleanup).ConfigureAwait(false);
        }

        private static Task ValidateRouteAuthenticationParityAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string restHandlerPath = ResolveRepositoryFile("src", "LiteGraph.Server", "API", "REST", "RestServiceHandler.cs");
            Regex routeRegex = new Regex(
                "_Webserver\\.Routes\\.(PreAuthentication|PostAuthentication)\\.(Static|Parameter)\\.Add\\(HttpMethod\\.([A-Z]+),\\s+\"([^\"]+)\"",
                RegexOptions.Compiled);

            HashSet<string> preAuthenticationRoutes = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> postAuthenticationRoutes = new HashSet<string>(StringComparer.Ordinal);

            foreach (string line in File.ReadLines(restHandlerPath))
            {
                Match match = routeRegex.Match(line);
                if (!match.Success) continue;

                string entry = match.Groups[3].Value + " " + match.Groups[4].Value;

                if (String.Equals(match.Groups[1].Value, "PreAuthentication", StringComparison.Ordinal))
                {
                    preAuthenticationRoutes.Add(entry);
                }
                else
                {
                    postAuthenticationRoutes.Add(entry);
                }
            }

            HashSet<string> expectedPreAuthenticationRoutes = new HashSet<string>(StringComparer.Ordinal)
            {
                "HEAD /",
                "GET /",
                "GET /favicon.ico",
                "GET /v1.0/token/tenants",
                "GET /v1.0/health/live",
                "GET /v1.0/health/ready"
            };

            string[] criticalAuthenticatedRoutes =
            {
                "GET /v1.0/token",
                "GET /v1.0/token/details",
                "GET /v1.0/backups",
                "GET /v1.0/cluster/nodes",
                "POST /v1.0/cluster/restart",
                "PUT /v1.0/tenants",
                "GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}",
                "PUT /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/vectorindex/enable",
                "GET /v1.0/tenants/{tenantGuid}/roles",
                "PUT /v1.0/tenants/{tenantGuid}/roles",
                "GET /v1.0/tenants/{tenantGuid}/users/{userGuid}/roles",
                "GET /v1.0/tenants/{tenantGuid}/credentials/{credentialGuid}/scopes",
                "POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/query",
                "POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/transaction",
                "GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}",
                "POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/edges",
                "POST /v2.0/tenants/{tenantGuid}/graphs/{graphGuid}/labels",
                "POST /v2.0/tenants/{tenantGuid}/graphs/{graphGuid}/tags",
                "POST /v2.0/tenants/{tenantGuid}/graphs/{graphGuid}/vectors",
                "POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/vectors/search",
                "POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/routes",
                "GET /v1.0/settings",
                "PUT /v1.0/settings",
                "POST /v1.0/settings/restart"
            };

            AssertEqual(expectedPreAuthenticationRoutes.Count, preAuthenticationRoutes.Count, "Unauthenticated route count");
            AssertTrue(expectedPreAuthenticationRoutes.SetEquals(preAuthenticationRoutes), "Unauthenticated route set");

            // v8.0 added the SystemAdmin-only settings routes (GET/PUT /v1.0/settings, POST /v1.0/settings/restart)
            // to the authenticated bucket, alongside the v7.1 JSONL import/export routes.
            // v9.0 added four graph-algorithm routes: POST .../algorithms, POST .../algorithms/import,
            // GET .../export/projection, and POST .../algorithms/embeddings.
            // v10.0 added GET /v1.0/cluster/nodes, POST /v1.0/cluster/restart, GET/DELETE /v1.0/cluster/nodes/{nodeId},
            // POST /v1.0/cluster/nodes/{nodeId}/restart, GET /v1.0/cluster/locks, and GET /v1.0/cluster/jobs.
            // v10.2 added GET /v1.0/security/default-credentials.
            // v10.4 added POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/among.
            AssertEqual(221, postAuthenticationRoutes.Count, "Authenticated route count");
            AssertFalse(preAuthenticationRoutes.Overlaps(postAuthenticationRoutes), "Route auth buckets should not overlap");

            foreach (string route in criticalAuthenticatedRoutes)
            {
                AssertTrue(postAuthenticationRoutes.Contains(route), "Authenticated route retained: " + route);
            }

            return Task.CompletedTask;
        }

        private static string ResolveRepositoryFile(params string[] relativeParts)
        {
            DirectoryInfo? current = new DirectoryInfo(AppContext.BaseDirectory);

            while (current != null)
            {
                string candidate = current.FullName;
                foreach (string part in relativeParts)
                {
                    candidate = Path.Combine(candidate, part);
                }

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }

            throw new FileNotFoundException("Unable to locate repository file: " + Path.Combine(relativeParts));
        }

        private static void ResetTestState()
        {
            _TenantGuid = Guid.Empty;
            _UserGuid = Guid.Empty;
            _CredentialGuid = Guid.Empty;
            _GraphGuid = Guid.Empty;
            _Node1Guid = Guid.Empty;
            _Node2Guid = Guid.Empty;
            _Node3Guid = Guid.Empty;
            _EdgeGuid = Guid.Empty;
            _LabelGuid = Guid.Empty;
            _TagGuid = Guid.Empty;
            _VectorGuid = Guid.Empty;

            _McpTestTenantGuid = Guid.Empty;
            _McpTestGraphGuid = Guid.Empty;
            _McpTestNode1Guid = Guid.Empty;
            _McpTestNode2Guid = Guid.Empty;
            _McpTestEdgeGuid = Guid.Empty;
            _McpTestCredentialGuid = Guid.Empty;
            _McpTestUserGuid = Guid.Empty;
            _McpTestLabelGuid = Guid.Empty;
            _McpTestTagGuid = Guid.Empty;
            _McpTestVectorGuid = Guid.Empty;
        }

        private static async Task Cleanup()
        {
            try
            {
                await CleanupMcpServer();
                _Client?.Dispose();
                _Client = null;

                if (File.Exists("test-automated-memory.db"))
                {
                    File.Delete("test-automated-memory.db");
                }

                if (File.Exists("test-automated-disk.db"))
                {
                    File.Delete("test-automated-disk.db");
                }
            }
            catch (Exception)
            {
            }
        }

        private static async Task DropPostgresqlSchemaAsync(string? connectionString, string? schema, CancellationToken cancellationToken)
        {
            if (String.IsNullOrWhiteSpace(connectionString) || String.IsNullOrWhiteSpace(schema)) return;

            try
            {
                await using Npgsql.NpgsqlConnection connection = new Npgsql.NpgsqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                await using Npgsql.NpgsqlCommand command = connection.CreateCommand();
                command.CommandText = "DROP SCHEMA IF EXISTS " + QuotePostgresqlIdentifier(schema) + " CASCADE;";
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        private static string QuotePostgresqlIdentifier(string identifier)
        {
            return "\"" + identifier.Replace("\"", "\"\"") + "\"";
        }

        // ========================================
        // Tenant Tests
        // ========================================

        private static async Task TestTenantCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TenantMetadata tenant = new TenantMetadata
            {
                Name = "Test Tenant",
                // No email field in TenantMetadata
            };

            TenantMetadata? created = await _Client.Tenant.Create(tenant).ConfigureAwait(false);

            AssertNotNull(created, "Created tenant");
            AssertNotEmpty(created.GUID, "Tenant GUID");
            AssertEqual(tenant.Name, created.Name, "Tenant Name");
            // ContactEmail not available
            AssertNotNull(created.CreatedUtc, "Tenant CreatedUtc");

            _TenantGuid = created.GUID;
        }

        private static async Task TestTenantReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TenantMetadata? tenant = await _Client.Tenant.ReadByGuid(_TenantGuid).ConfigureAwait(false);

            AssertNotNull(tenant, "Tenant");
            AssertEqual(_TenantGuid, tenant.GUID, "Tenant GUID");
            AssertEqual("Test Tenant", tenant.Name, "Tenant Name");
        }

        private static async Task TestTenantExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Tenant.ExistsByGuid(_TenantGuid).ConfigureAwait(false);
            AssertTrue(exists, "Tenant exists");

            bool notExists = await _Client.Tenant.ExistsByGuid(Guid.NewGuid()).ConfigureAwait(false);
            AssertFalse(notExists, "Non-existent tenant");
        }

        private static async Task TestTenantUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TenantMetadata? tenant = await _Client.Tenant.ReadByGuid(_TenantGuid).ConfigureAwait(false);
            AssertNotNull(tenant, "Tenant");

            tenant.Name = "Updated Tenant";
            TenantMetadata? updated = await _Client.Tenant.Update(tenant).ConfigureAwait(false);

            AssertNotNull(updated, "Updated tenant");
            AssertEqual("Updated Tenant", updated.Name, "Updated Name");
        }

        private static async Task TestTenantReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TenantMetadata> tenants = new List<TenantMetadata>();
            await foreach (TenantMetadata tenant in _Client.Tenant.ReadMany())
            {
                tenants.Add(tenant);
            }

            AssertTrue(tenants.Count > 0, "Tenants count");
            AssertNotNull(tenants[0].GUID, "First tenant GUID");
        }

        private static async Task TestTenantReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _TenantGuid };
            List<TenantMetadata> tenants = new List<TenantMetadata>();

            await foreach (TenantMetadata tenant in _Client.Tenant.ReadByGuids(guids))
            {
                tenants.Add(tenant);
            }

            AssertEqual(1, tenants.Count, "Tenants count");
            AssertEqual(_TenantGuid, tenants[0].GUID, "Tenant GUID");
        }

        private static async Task TestTenantEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                MaxResults = 10
            };

            EnumerationResult<TenantMetadata>? result = await _Client.Tenant.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
            AssertTrue(result.Objects.Count > 0, "Results count");
        }

        private static async Task TestTenantGetStatistics()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TenantStatistics? stats = await _Client.Tenant.GetStatistics(_TenantGuid).ConfigureAwait(false);

            AssertNotNull(stats, "Statistics");
            // TenantStatistics doesn't have a TenantGUID property, just verify it's not null
        }

        // ========================================
        // User Tests
        // ========================================

        private static async Task TestUserCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            UserMaster user = new UserMaster
            {
                TenantGUID = _TenantGuid,
                Email = "user@example.com",
                Password = "password123",
                FirstName = "Test",
                LastName = "User"
            };

            UserMaster? created = await _Client.User.Create(user).ConfigureAwait(false);

            AssertNotNull(created, "Created user");
            AssertNotEmpty(created.GUID, "User GUID");
            AssertEqual(user.Email, created.Email, "User Email");
            AssertEqual(user.FirstName, created.FirstName, "User FirstName");
            AssertEqual(user.LastName, created.LastName, "User LastName");

            _UserGuid = created.GUID;
        }

        private static async Task TestUserReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            UserMaster? user = await _Client.User.ReadByGuid(_TenantGuid, _UserGuid).ConfigureAwait(false);

            AssertNotNull(user, "User");
            AssertEqual(_UserGuid, user.GUID, "User GUID");
            AssertEqual("user@example.com", user.Email, "User Email");
        }

        private static async Task TestUserReadByEmail()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            UserMaster? user = await _Client.User.ReadByEmail(_TenantGuid, "user@example.com").ConfigureAwait(false);

            AssertNotNull(user, "User");
            AssertEqual(_UserGuid, user.GUID, "User GUID");
        }

        private static async Task TestUserExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.User.ExistsByGuid(_TenantGuid, _UserGuid).ConfigureAwait(false);
            AssertTrue(exists, "User exists");

            bool notExists = await _Client.User.ExistsByGuid(_TenantGuid, Guid.NewGuid()).ConfigureAwait(false);
            AssertFalse(notExists, "Non-existent user");
        }

        private static async Task TestUserExistsByEmail()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.User.ExistsByEmail(_TenantGuid, "user@example.com").ConfigureAwait(false);
            AssertTrue(exists, "User exists by email");

            bool notExists = await _Client.User.ExistsByEmail(_TenantGuid, "nonexistent@example.com").ConfigureAwait(false);
            AssertFalse(notExists, "Non-existent user by email");
        }

        private static async Task TestUserUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            UserMaster? user = await _Client.User.ReadByGuid(_TenantGuid, _UserGuid).ConfigureAwait(false);
            AssertNotNull(user, "User");

            user.FirstName = "Updated";
            UserMaster? updated = await _Client.User.Update(user).ConfigureAwait(false);

            AssertNotNull(updated, "Updated user");
            AssertEqual("Updated", updated.FirstName, "Updated FirstName");
        }

        private static async Task TestUserReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<UserMaster> users = new List<UserMaster>();
            await foreach (UserMaster user in _Client.User.ReadAllInTenant(_TenantGuid))
            {
                users.Add(user);
            }

            AssertTrue(users.Count > 0, "Users count");
        }

        private static async Task TestUserReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<UserMaster> users = new List<UserMaster>();
            await foreach (UserMaster user in _Client.User.ReadMany(_TenantGuid, "user@example.com"))
            {
                users.Add(user);
            }

            AssertTrue(users.Count > 0, "Users count");
        }

        private static async Task TestUserReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _UserGuid };
            List<UserMaster> users = new List<UserMaster>();

            await foreach (UserMaster user in _Client.User.ReadByGuids(_TenantGuid, guids))
            {
                users.Add(user);
            }

            AssertEqual(1, users.Count, "Users count");
        }

        private static async Task TestUserEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                MaxResults = 10
            };

            EnumerationResult<UserMaster>? result = await _Client.User.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        // ========================================
        // Credential Tests
        // ========================================

        private static async Task TestCredentialCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Credential credential = new Credential
            {
                TenantGUID = _TenantGuid,
                UserGUID = _UserGuid,
                BearerToken = Guid.NewGuid().ToString(),
                Active = true
            };

            Credential? created = await _Client.Credential.Create(credential).ConfigureAwait(false);

            AssertNotNull(created, "Created credential");
            AssertNotEmpty(created.GUID, "Credential GUID");
            AssertEqual(credential.BearerToken, created.BearerToken, "Credential BearerToken");
            AssertEqual(credential.Active, created.Active, "Credential Active");

            _CredentialGuid = created.GUID;
        }

        private static async Task TestCredentialReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Credential? credential = await _Client.Credential.ReadByGuid(_TenantGuid, _CredentialGuid).ConfigureAwait(false);

            AssertNotNull(credential, "Credential");
            AssertEqual(_CredentialGuid, credential.GUID, "Credential GUID");
        }

        private static async Task TestCredentialReadByBearerToken()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Credential? original = await _Client.Credential.ReadByGuid(_TenantGuid, _CredentialGuid).ConfigureAwait(false);
            AssertNotNull(original, "Original credential");

            Credential? credential = await _Client.Credential.ReadByBearerToken(original.BearerToken).ConfigureAwait(false);

            AssertNotNull(credential, "Credential by bearer token");
            AssertEqual(_CredentialGuid, credential.GUID, "Credential GUID");
        }

        private static async Task TestCredentialExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Credential.ExistsByGuid(_TenantGuid, _CredentialGuid).ConfigureAwait(false);
            AssertTrue(exists, "Credential exists");
        }

        private static async Task TestCredentialUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Credential? credential = await _Client.Credential.ReadByGuid(_TenantGuid, _CredentialGuid).ConfigureAwait(false);
            AssertNotNull(credential, "Credential");

            credential.Active = false;
            Credential? updated = await _Client.Credential.Update(credential).ConfigureAwait(false);

            AssertNotNull(updated, "Updated credential");
            AssertFalse(updated.Active, "Updated Active status");
        }

        private static async Task TestCredentialReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Credential> credentials = new List<Credential>();
            await foreach (Credential credential in _Client.Credential.ReadAllInTenant(_TenantGuid))
            {
                credentials.Add(credential);
            }

            AssertTrue(credentials.Count > 0, "Credentials count");
        }

        private static async Task TestCredentialReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Credential> credentials = new List<Credential>();
            await foreach (Credential credential in _Client.Credential.ReadMany(_TenantGuid, _UserGuid, null))
            {
                credentials.Add(credential);
            }

            AssertTrue(credentials.Count > 0, "Credentials count");
        }

        private static async Task TestCredentialReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _CredentialGuid };
            List<Credential> credentials = new List<Credential>();

            await foreach (Credential credential in _Client.Credential.ReadByGuids(_TenantGuid, guids))
            {
                credentials.Add(credential);
            }

            AssertEqual(1, credentials.Count, "Credentials count");
        }

        private static async Task TestCredentialEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                MaxResults = 10
            };

            EnumerationResult<Credential>? result = await _Client.Credential.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        // ========================================
        // Graph Tests
        // ========================================

        private static async Task TestGraphCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Graph graph = new Graph
            {
                TenantGUID = _TenantGuid,
                Name = "Test Graph",
                Data = "{ \"description\": \"Test graph data\" }"
            };

            Graph? created = await _Client.Graph.Create(graph).ConfigureAwait(false);

            AssertNotNull(created, "Created graph");
            AssertNotEmpty(created.GUID, "Graph GUID");
            AssertEqual(graph.Name, created.Name, "Graph Name");
            AssertNotNull(created.CreatedUtc, "Graph CreatedUtc");

            _GraphGuid = created.GUID;
        }

        private static async Task TestGraphReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Graph? graph = await _Client.Graph.ReadByGuid(_TenantGuid, _GraphGuid, true, false).ConfigureAwait(false);

            AssertNotNull(graph, "Graph");
            AssertEqual(_GraphGuid, graph.GUID, "Graph GUID");
            AssertEqual("Test Graph", graph.Name, "Graph Name");
            AssertNotNull(graph.Data, "Graph Data");
        }

        private static async Task TestGraphExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Graph.ExistsByGuid(_TenantGuid, _GraphGuid).ConfigureAwait(false);
            AssertTrue(exists, "Graph exists");
        }

        private static async Task TestGraphUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Graph? graph = await _Client.Graph.ReadByGuid(_TenantGuid, _GraphGuid).ConfigureAwait(false);
            AssertNotNull(graph, "Graph");

            graph.Name = "Updated Graph";
            Graph? updated = await _Client.Graph.Update(graph).ConfigureAwait(false);

            AssertNotNull(updated, "Updated graph");
            AssertEqual("Updated Graph", updated.Name, "Updated Name");
        }

        private static async Task TestGraphReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Graph> graphs = new List<Graph>();
            await foreach (Graph graph in _Client.Graph.ReadAllInTenant(_TenantGuid))
            {
                graphs.Add(graph);
            }

            AssertTrue(graphs.Count > 0, "Graphs count");
        }

        private static async Task TestGraphReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Graph> graphs = new List<Graph>();
            await foreach (Graph graph in _Client.Graph.ReadMany(_TenantGuid))
            {
                graphs.Add(graph);
            }

            AssertTrue(graphs.Count > 0, "Graphs count");
        }

        private static async Task TestGraphReadFirst()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Graph? graph = await _Client.Graph.ReadFirst(_TenantGuid).ConfigureAwait(false);

            AssertNotNull(graph, "First graph");
        }

        private static async Task TestGraphReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _GraphGuid };
            List<Graph> graphs = new List<Graph>();

            await foreach (Graph graph in _Client.Graph.ReadByGuids(_TenantGuid, guids))
            {
                graphs.Add(graph);
            }

            AssertEqual(1, graphs.Count, "Graphs count");
        }

        private static async Task TestGraphEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                MaxResults = 10
            };

            EnumerationResult<Graph>? result = await _Client.Graph.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        private static async Task TestGraphGetStatistics()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            GraphStatistics? stats = await _Client.Graph.GetStatistics(_TenantGuid, _GraphGuid).ConfigureAwait(false);

            AssertNotNull(stats, "Statistics");
        }

        // ========================================
        // Node Tests
        // ========================================

        private static async Task TestNodeCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Node node = new Node
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                Name = "Test Node",
                Data = "{ \"type\": \"test\" }"
            };

            Node? created = await _Client.Node.Create(node).ConfigureAwait(false);

            AssertNotNull(created, "Created node");
            AssertNotEmpty(created.GUID, "Node GUID");
            AssertEqual(node.Name, created.Name, "Node Name");

            _Node1Guid = created.GUID;
        }

        private static async Task TestNodeCreateMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> nodes = new List<Node>
            {
                new Node
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    Name = "Node 2",
                    Data = "{ \"type\": \"test2\" }",
                    Labels = new List<string> { "BulkNodeLabel" },
                    Tags = new NameValueCollection { { "BulkNodeKey", "BulkNodeValue" } },
                    Vectors = new List<VectorMetadata>
                    {
                        new VectorMetadata
                        {
                            Model = "test-model",
                            Dimensionality = 3,
                            Content = "bulk node vector",
                            Vectors = new List<float> { 1.1f, 1.2f, 1.3f }
                        }
                    }
                },
                new Node
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    Name = "Node 3",
                    Data = "{ \"type\": \"test3\" }"
                }
            };

            List<Node>? created = await _Client.Node.CreateMany(_TenantGuid, _GraphGuid, nodes).ConfigureAwait(false);

            AssertNotNull(created, "Created nodes");
            AssertEqual(2, created.Count, "Nodes count");
            Node bulkNode = created.FirstOrDefault(n => n.Name == "Node 2") ?? throw new InvalidOperationException("Bulk node not found.");
            Node siblingNode = created.FirstOrDefault(n => n.Name == "Node 3") ?? throw new InvalidOperationException("Sibling node not found.");
            AssertNotNull(bulkNode, "Bulk node");
            AssertNotNull(siblingNode, "Sibling node");
            AssertNotEmpty(bulkNode.GUID, "Node1 GUID");
            AssertNotEmpty(siblingNode.GUID, "Node2 GUID");
            AssertTrue(bulkNode.Labels != null && bulkNode.Labels.Contains("BulkNodeLabel"), "Bulk node full labels");
            AssertTrue(bulkNode.Tags != null && bulkNode.Tags["BulkNodeKey"] == "BulkNodeValue", "Bulk node full tags");
            AssertTrue(bulkNode.Vectors != null && bulkNode.Vectors.Count == 1, "Bulk node full vectors");

            _Node2Guid = bulkNode.GUID;
            _Node3Guid = siblingNode.GUID;

            List<Node> minimalNodes = new List<Node>
            {
                new Node
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    Name = "Node Minimal",
                    Data = "{ \"type\": \"minimal\" }",
                    Labels = new List<string> { "MinimalNodeLabel" },
                    Tags = new NameValueCollection { { "MinimalNodeKey", "MinimalNodeValue" } },
                    Vectors = new List<VectorMetadata>
                    {
                        new VectorMetadata
                        {
                            Model = "test-model",
                            Dimensionality = 3,
                            Content = "minimal node vector",
                            Vectors = new List<float> { 2.1f, 2.2f, 2.3f }
                        }
                    }
                }
            };

            List<Node>? minimalCreated = await _Client.Node.CreateMany(_TenantGuid, _GraphGuid, minimalNodes, BulkCreateReturnModeEnum.Minimal).ConfigureAwait(false);
            AssertNotNull(minimalCreated, "Minimal created nodes");
            AssertEqual(1, minimalCreated.Count, "Minimal nodes count");
            AssertNotEmpty(minimalCreated[0].GUID, "Minimal node GUID");
            AssertTrue(minimalCreated[0].Labels == null || minimalCreated[0].Labels.Count == 0, "Minimal node labels omitted");
            AssertTrue(minimalCreated[0].Tags == null || minimalCreated[0].Tags.Count == 0, "Minimal node tags omitted");
            AssertTrue(minimalCreated[0].Vectors == null || minimalCreated[0].Vectors.Count == 0, "Minimal node vectors omitted");

            Node? hydratedMinimal = await _Client.Node.ReadByGuid(_TenantGuid, _GraphGuid, minimalCreated[0].GUID, true, true).ConfigureAwait(false);
            AssertNotNull(hydratedMinimal, "Hydrated minimal node");
            AssertTrue(hydratedMinimal.Labels != null && hydratedMinimal.Labels.Contains("MinimalNodeLabel"), "Minimal node persisted labels");
            AssertTrue(hydratedMinimal.Tags != null && hydratedMinimal.Tags["MinimalNodeKey"] == "MinimalNodeValue", "Minimal node persisted tags");
            AssertTrue(hydratedMinimal.Vectors != null && hydratedMinimal.Vectors.Count == 1, "Minimal node persisted vectors");
        }

        private static async Task TestNodeReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Node? node = await _Client.Node.ReadByGuid(_TenantGuid, _GraphGuid, _Node1Guid, true, false).ConfigureAwait(false);

            AssertNotNull(node, "Node");
            AssertEqual(_Node1Guid, node.GUID, "Node GUID");
            AssertEqual("Test Node", node.Name, "Node Name");
            AssertNotNull(node.Data, "Node Data");
        }

        private static async Task TestNodeExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Node.ExistsByGuid(_TenantGuid, _Node1Guid).ConfigureAwait(false);
            AssertTrue(exists, "Node exists");
        }

        private static async Task TestNodeUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Node? node = await _Client.Node.ReadByGuid(_TenantGuid, _GraphGuid, _Node1Guid).ConfigureAwait(false);
            AssertNotNull(node, "Node");

            node.Name = "Updated Node";
            Node? updated = await _Client.Node.Update(node).ConfigureAwait(false);

            AssertNotNull(updated, "Updated node");
            AssertEqual("Updated Node", updated.Name, "Updated Name");
        }

        private static async Task TestNodeReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> nodes = new List<Node>();
            await foreach (Node node in _Client.Node.ReadAllInTenant(_TenantGuid))
            {
                nodes.Add(node);
            }

            AssertTrue(nodes.Count >= 3, "Nodes count");
        }

        private static async Task TestNodeReadAllInGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> nodes = new List<Node>();
            await foreach (Node node in _Client.Node.ReadAllInGraph(_TenantGuid, _GraphGuid))
            {
                nodes.Add(node);
            }

            AssertTrue(nodes.Count >= 3, "Nodes count");
        }

        private static async Task TestNodeReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> nodes = new List<Node>();
            await foreach (Node node in _Client.Node.ReadMany(_TenantGuid, _GraphGuid))
            {
                nodes.Add(node);
            }

            AssertTrue(nodes.Count >= 3, "Nodes count");
        }

        private static async Task TestNodeReadFirst()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Node? node = await _Client.Node.ReadFirst(_TenantGuid, _GraphGuid).ConfigureAwait(false);

            AssertNotNull(node, "First node");
        }

        private static async Task TestNodeReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _Node1Guid, _Node2Guid };
            List<Node> nodes = new List<Node>();

            await foreach (Node node in _Client.Node.ReadByGuids(_TenantGuid, guids))
            {
                nodes.Add(node);
            }

            AssertEqual(2, nodes.Count, "Nodes count");
        }

        private static async Task TestNodeEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                MaxResults = 10
            };

            EnumerationResult<Node>? result = await _Client.Node.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        private static async Task TestNodeReadMostConnected()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> nodes = new List<Node>();
            await foreach (Node node in _Client.Node.ReadMostConnected(_TenantGuid, _GraphGuid))
            {
                nodes.Add(node);
                if (nodes.Count >= 5) break; // Limit results
            }

            // Should not throw
            AssertTrue(true, "Read most connected nodes");
        }

        private static async Task TestNodeReadLeastConnected()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> nodes = new List<Node>();
            await foreach (Node node in _Client.Node.ReadLeastConnected(_TenantGuid, _GraphGuid))
            {
                nodes.Add(node);
                if (nodes.Count >= 5) break; // Limit results
            }

            // Should not throw
            AssertTrue(true, "Read least connected nodes");
        }

        // ========================================
        // Edge Tests
        // ========================================

        private static async Task TestEdgeCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Edge edge = new Edge
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                From = _Node1Guid,
                To = _Node2Guid,
                Name = "Test Edge",
                Cost = 1,
                Data = "{ \"type\": \"connection\" }"
            };

            Edge? created = await _Client.Edge.Create(edge).ConfigureAwait(false);

            AssertNotNull(created, "Created edge");
            AssertNotEmpty(created.GUID, "Edge GUID");
            AssertEqual(edge.Name, created.Name, "Edge Name");
            AssertEqual(edge.Cost, created.Cost, "Edge Cost");

            _EdgeGuid = created.GUID;
        }

        private static async Task TestEdgeCreateMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>
            {
                new Edge
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    From = _Node2Guid,
                    To = _Node3Guid,
                    Name = "Edge 2-3",
                    Cost = 2,
                    Labels = new List<string> { "BulkEdgeLabel" },
                    Tags = new NameValueCollection { { "BulkEdgeKey", "BulkEdgeValue" } },
                    Vectors = new List<VectorMetadata>
                    {
                        new VectorMetadata
                        {
                            Model = "test-model",
                            Dimensionality = 3,
                            Content = "bulk edge vector",
                            Vectors = new List<float> { 3.1f, 3.2f, 3.3f }
                        }
                    }
                },
                new Edge
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    From = _Node3Guid,
                    To = _Node1Guid,
                    Name = "Edge 3-1",
                    Cost = 3
                }
            };

            List<Edge>? created = await _Client.Edge.CreateMany(_TenantGuid, _GraphGuid, edges).ConfigureAwait(false);

            AssertNotNull(created, "Created edges");
            AssertEqual(2, created.Count, "Edges count");
            Edge bulkEdge = created.FirstOrDefault(e => e.Name == "Edge 2-3") ?? throw new InvalidOperationException("Bulk edge not found.");
            AssertNotNull(bulkEdge, "Bulk edge");
            AssertTrue(bulkEdge.Labels != null && bulkEdge.Labels.Contains("BulkEdgeLabel"), "Bulk edge full labels");
            AssertTrue(bulkEdge.Tags != null && bulkEdge.Tags["BulkEdgeKey"] == "BulkEdgeValue", "Bulk edge full tags");
            AssertTrue(bulkEdge.Vectors != null && bulkEdge.Vectors.Count == 1, "Bulk edge full vectors");

            List<Edge> minimalEdges = new List<Edge>
            {
                new Edge
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    From = _Node2Guid,
                    To = _Node3Guid,
                    Name = "Edge Minimal",
                    Cost = 4,
                    Labels = new List<string> { "MinimalEdgeLabel" },
                    Tags = new NameValueCollection { { "MinimalEdgeKey", "MinimalEdgeValue" } },
                    Vectors = new List<VectorMetadata>
                    {
                        new VectorMetadata
                        {
                            Model = "test-model",
                            Dimensionality = 3,
                            Content = "minimal edge vector",
                            Vectors = new List<float> { 4.1f, 4.2f, 4.3f }
                        }
                    }
                }
            };

            List<Edge>? minimalCreated = await _Client.Edge.CreateMany(_TenantGuid, _GraphGuid, minimalEdges, BulkCreateReturnModeEnum.Minimal).ConfigureAwait(false);
            AssertNotNull(minimalCreated, "Minimal created edges");
            AssertEqual(1, minimalCreated.Count, "Minimal edges count");
            AssertNotEmpty(minimalCreated[0].GUID, "Minimal edge GUID");
            AssertTrue(minimalCreated[0].Labels == null || minimalCreated[0].Labels.Count == 0, "Minimal edge labels omitted");
            AssertTrue(minimalCreated[0].Tags == null || minimalCreated[0].Tags.Count == 0, "Minimal edge tags omitted");
            AssertTrue(minimalCreated[0].Vectors == null || minimalCreated[0].Vectors.Count == 0, "Minimal edge vectors omitted");

            Edge? hydratedMinimal = await _Client.Edge.ReadByGuid(_TenantGuid, _GraphGuid, minimalCreated[0].GUID, true, true).ConfigureAwait(false);
            AssertNotNull(hydratedMinimal, "Hydrated minimal edge");
            AssertTrue(hydratedMinimal.Labels != null && hydratedMinimal.Labels.Contains("MinimalEdgeLabel"), "Minimal edge persisted labels");
            AssertTrue(hydratedMinimal.Tags != null && hydratedMinimal.Tags["MinimalEdgeKey"] == "MinimalEdgeValue", "Minimal edge persisted tags");
            AssertTrue(hydratedMinimal.Vectors != null && hydratedMinimal.Vectors.Count == 1, "Minimal edge persisted vectors");
        }

        private static async Task TestEdgeReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Edge? edge = await _Client.Edge.ReadByGuid(_TenantGuid, _GraphGuid, _EdgeGuid, true, false).ConfigureAwait(false);

            AssertNotNull(edge, "Edge");
            AssertEqual(_EdgeGuid, edge.GUID, "Edge GUID");
            AssertEqual("Test Edge", edge.Name, "Edge Name");
        }

        private static async Task TestEdgeExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Edge.ExistsByGuid(_TenantGuid, _GraphGuid, _EdgeGuid).ConfigureAwait(false);
            AssertTrue(exists, "Edge exists");
        }

        private static async Task TestEdgeUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Edge? edge = await _Client.Edge.ReadByGuid(_TenantGuid, _GraphGuid, _EdgeGuid).ConfigureAwait(false);
            AssertNotNull(edge, "Edge");

            edge.Name = "Updated Edge";
            Edge? updated = await _Client.Edge.Update(edge).ConfigureAwait(false);

            AssertNotNull(updated, "Updated edge");
            AssertEqual("Updated Edge", updated.Name, "Updated Name");
        }

        private static async Task TestEdgeReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadAllInTenant(_TenantGuid))
            {
                edges.Add(edge);
            }

            AssertTrue(edges.Count >= 3, "Edges count");
        }

        private static async Task TestEdgeReadAllInGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadAllInGraph(_TenantGuid, _GraphGuid))
            {
                edges.Add(edge);
            }

            AssertTrue(edges.Count >= 3, "Edges count");
        }

        private static async Task TestEdgeReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadMany(_TenantGuid, _GraphGuid))
            {
                edges.Add(edge);
            }

            AssertTrue(edges.Count >= 3, "Edges count");
        }

        private static async Task TestEdgeReadFirst()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Edge? edge = await _Client.Edge.ReadFirst(_TenantGuid, _GraphGuid).ConfigureAwait(false);

            AssertNotNull(edge, "First edge");
        }

        private static async Task TestEdgeReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _EdgeGuid };
            List<Edge> edges = new List<Edge>();

            await foreach (Edge edge in _Client.Edge.ReadByGuids(_TenantGuid, guids))
            {
                edges.Add(edge);
            }

            AssertEqual(1, edges.Count, "Edges count");
        }

        private static async Task TestEdgeEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                MaxResults = 10
            };

            EnumerationResult<Edge>? result = await _Client.Edge.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        private static async Task TestEdgeReadNodeEdges()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadNodeEdges(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                edges.Add(edge);
            }

            AssertTrue(edges.Count >= 1, "Node edges count");
        }

        private static async Task TestEdgeReadEdgesFromNode()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadEdgesFromNode(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                edges.Add(edge);
            }

            // Should not throw
            AssertTrue(true, "Read edges from node");
        }

        private static async Task TestEdgeReadEdgesToNode()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadEdgesToNode(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                edges.Add(edge);
            }

            // Should not throw
            AssertTrue(true, "Read edges to node");
        }

        private static async Task TestEdgeReadEdgesBetweenNodes()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _Client.Edge.ReadEdgesBetweenNodes(_TenantGuid, _GraphGuid, _Node1Guid, _Node2Guid))
            {
                edges.Add(edge);
            }

            AssertTrue(edges.Count >= 1, "Edges between nodes");
        }

        // ========================================
        // Node Relationship Tests
        // ========================================

        private static async Task TestNodeReadParents()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> parents = new List<Node>();
            await foreach (Node node in _Client.Node.ReadParents(_TenantGuid, _GraphGuid, _Node2Guid))
            {
                parents.Add(node);
            }

            // Should not throw
            AssertTrue(true, "Read parent nodes");
        }

        private static async Task TestNodeReadChildren()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> children = new List<Node>();
            await foreach (Node node in _Client.Node.ReadChildren(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                children.Add(node);
            }

            // Should not throw
            AssertTrue(true, "Read child nodes");
        }

        private static async Task TestNodeReadNeighbors()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Node> neighbors = new List<Node>();
            await foreach (Node node in _Client.Node.ReadNeighbors(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                neighbors.Add(node);
            }

            // Should not throw
            AssertTrue(true, "Read neighbor nodes");
        }

        // ========================================
        // Label Tests
        // ========================================

        private static async Task TestLabelCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            LabelMetadata label = new LabelMetadata
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                NodeGUID = _Node1Guid,
                Label = "TestLabel"
            };

            LabelMetadata? created = await _Client.Label.Create(label).ConfigureAwait(false);

            AssertNotNull(created, "Created label");
            AssertNotEmpty(created.GUID, "Label GUID");
            AssertEqual(label.Label, created.Label, "Label value");

            _LabelGuid = created.GUID;
        }

        private static async Task TestLabelCreateMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>
            {
                new LabelMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    NodeGUID = _Node2Guid,
                    Label = "Label2"
                },
                new LabelMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    EdgeGUID = _EdgeGuid,
                    Label = "EdgeLabel"
                }
            };

            List<LabelMetadata>? created = await _Client.Label.CreateMany(_TenantGuid, labels).ConfigureAwait(false);

            AssertNotNull(created, "Created labels");
            AssertEqual(2, created.Count, "Labels count");

            List<LabelMetadata>? minimalCreated = await _Client.Label.CreateMany(_TenantGuid, new List<LabelMetadata>
            {
                new LabelMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    NodeGUID = _Node2Guid,
                    Label = "MinimalLabel"
                }
            }, BulkCreateReturnModeEnum.Minimal).ConfigureAwait(false);

            AssertNotNull(minimalCreated, "Minimal created labels");
            AssertEqual(1, minimalCreated.Count, "Minimal labels count");
            AssertEqual("MinimalLabel", minimalCreated[0].Label, "Minimal label value");
        }

        private static async Task TestLabelReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            LabelMetadata? label = await _Client.Label.ReadByGuid(_TenantGuid, _LabelGuid).ConfigureAwait(false);

            AssertNotNull(label, "Label");
            AssertEqual(_LabelGuid, label.GUID, "Label GUID");
        }

        private static async Task TestLabelExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Label.ExistsByGuid(_TenantGuid, _LabelGuid).ConfigureAwait(false);
            AssertTrue(exists, "Label exists");
        }

        private static async Task TestLabelUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            LabelMetadata? label = await _Client.Label.ReadByGuid(_TenantGuid, _LabelGuid).ConfigureAwait(false);
            AssertNotNull(label, "Label");

            label.Label = "UpdatedLabel";
            LabelMetadata? updated = await _Client.Label.Update(label).ConfigureAwait(false);

            AssertNotNull(updated, "Updated label");
            AssertEqual("UpdatedLabel", updated.Label, "Updated Label");
        }

        private static async Task TestLabelReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Client.Label.ReadAllInTenant(_TenantGuid))
            {
                labels.Add(label);
            }

            AssertTrue(labels.Count >= 3, "Labels count");
        }

        private static async Task TestLabelReadAllInGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Client.Label.ReadAllInGraph(_TenantGuid, _GraphGuid))
            {
                labels.Add(label);
            }

            AssertTrue(labels.Count >= 3, "Labels count");
        }

        private static async Task TestLabelReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Client.Label.ReadMany(_TenantGuid, _GraphGuid, null, null, null))
            {
                labels.Add(label);
            }

            AssertTrue(labels.Count >= 3, "Labels count");
        }

        private static async Task TestLabelReadManyGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Client.Label.ReadManyGraph(_TenantGuid, _GraphGuid))
            {
                labels.Add(label);
            }

            // Should not throw
            AssertTrue(true, "Read graph labels");
        }

        private static async Task TestLabelReadManyNode()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Client.Label.ReadManyNode(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                labels.Add(label);
            }

            AssertTrue(labels.Count >= 1, "Node labels count");
        }

        private static async Task TestLabelReadManyEdge()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<LabelMetadata> labels = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _Client.Label.ReadManyEdge(_TenantGuid, _GraphGuid, _EdgeGuid))
            {
                labels.Add(label);
            }

            AssertTrue(labels.Count >= 1, "Edge labels count");
        }

        private static async Task TestLabelReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _LabelGuid };
            List<LabelMetadata> labels = new List<LabelMetadata>();

            await foreach (LabelMetadata label in _Client.Label.ReadByGuids(_TenantGuid, guids))
            {
                labels.Add(label);
            }

            AssertEqual(1, labels.Count, "Labels count");
        }

        private static async Task TestLabelEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                MaxResults = 10
            };

            EnumerationResult<LabelMetadata>? result = await _Client.Label.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        // ========================================
        // Tag Tests
        // ========================================

        private static async Task TestTagCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TagMetadata tag = new TagMetadata
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                NodeGUID = _Node1Guid,
                Key = "TestKey",
                Value = "TestValue"
            };

            TagMetadata? created = await _Client.Tag.Create(tag).ConfigureAwait(false);

            AssertNotNull(created, "Created tag");
            AssertNotEmpty(created.GUID, "Tag GUID");
            AssertEqual(tag.Key, created.Key, "Tag Key");
            AssertEqual(tag.Value, created.Value, "Tag Value");

            _TagGuid = created.GUID;
        }

        private static async Task TestTagCreateMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>
            {
                new TagMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    NodeGUID = _Node2Guid,
                    Key = "Key2",
                    Value = "Value2"
                },
                new TagMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    EdgeGUID = _EdgeGuid,
                    Key = "EdgeKey",
                    Value = "EdgeValue"
                }
            };

            List<TagMetadata>? created = await _Client.Tag.CreateMany(_TenantGuid, tags).ConfigureAwait(false);

            AssertNotNull(created, "Created tags");
            AssertEqual(2, created.Count, "Tags count");

            List<TagMetadata>? minimalCreated = await _Client.Tag.CreateMany(_TenantGuid, new List<TagMetadata>
            {
                new TagMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    NodeGUID = _Node2Guid,
                    Key = "MinimalTagKey",
                    Value = "MinimalTagValue"
                }
            }, BulkCreateReturnModeEnum.Minimal).ConfigureAwait(false);

            AssertNotNull(minimalCreated, "Minimal created tags");
            AssertEqual(1, minimalCreated.Count, "Minimal tags count");
            AssertEqual("MinimalTagKey", minimalCreated[0].Key, "Minimal tag key");
        }

        private static async Task TestTagReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TagMetadata? tag = await _Client.Tag.ReadByGuid(_TenantGuid, _TagGuid).ConfigureAwait(false);

            AssertNotNull(tag, "Tag");
            AssertEqual(_TagGuid, tag.GUID, "Tag GUID");
        }

        private static async Task TestTagExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Tag.ExistsByGuid(_TenantGuid, _TagGuid).ConfigureAwait(false);
            AssertTrue(exists, "Tag exists");
        }

        private static async Task TestTagUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TagMetadata? tag = await _Client.Tag.ReadByGuid(_TenantGuid, _TagGuid).ConfigureAwait(false);
            AssertNotNull(tag, "Tag");

            tag.Value = "UpdatedValue";
            TagMetadata? updated = await _Client.Tag.Update(tag).ConfigureAwait(false);

            AssertNotNull(updated, "Updated tag");
            AssertEqual("UpdatedValue", updated.Value, "Updated Value");
        }

        private static async Task TestTagReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Client.Tag.ReadAllInTenant(_TenantGuid))
            {
                tags.Add(tag);
            }

            AssertTrue(tags.Count >= 3, "Tags count");
        }

        private static async Task TestTagReadAllInGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Client.Tag.ReadAllInGraph(_TenantGuid, _GraphGuid))
            {
                tags.Add(tag);
            }

            AssertTrue(tags.Count >= 3, "Tags count");
        }

        private static async Task TestTagReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Client.Tag.ReadMany(_TenantGuid, _GraphGuid, null, null, null, null))
            {
                tags.Add(tag);
            }

            AssertTrue(tags.Count >= 3, "Tags count");
        }

        private static async Task TestTagReadManyGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Client.Tag.ReadManyGraph(_TenantGuid, _GraphGuid))
            {
                tags.Add(tag);
            }

            // Should not throw
            AssertTrue(true, "Read graph tags");
        }

        private static async Task TestTagReadManyNode()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Client.Tag.ReadManyNode(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                tags.Add(tag);
            }

            AssertTrue(tags.Count >= 1, "Node tags count");
        }

        private static async Task TestTagReadManyEdge()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<TagMetadata> tags = new List<TagMetadata>();
            await foreach (TagMetadata tag in _Client.Tag.ReadManyEdge(_TenantGuid, _GraphGuid, _EdgeGuid))
            {
                tags.Add(tag);
            }

            AssertTrue(tags.Count >= 1, "Edge tags count");
        }

        private static async Task TestTagReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _TagGuid };
            List<TagMetadata> tags = new List<TagMetadata>();

            await foreach (TagMetadata tag in _Client.Tag.ReadByGuids(_TenantGuid, guids))
            {
                tags.Add(tag);
            }

            AssertEqual(1, tags.Count, "Tags count");
        }

        private static async Task TestTagEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                MaxResults = 10
            };

            EnumerationResult<TagMetadata>? result = await _Client.Tag.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        // ========================================
        // Vector Tests
        // ========================================

        private static async Task TestVectorCreate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            VectorMetadata vector = new VectorMetadata
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                NodeGUID = _Node1Guid,
                Model = "test-model",
                Dimensionality = 3,
                Content = "test content",
                Vectors = new List<float> { 1.0f, 2.0f, 3.0f }
            };

            VectorMetadata? created = await _Client.Vector.Create(vector).ConfigureAwait(false);

            AssertNotNull(created, "Created vector");
            AssertNotEmpty(created.GUID, "Vector GUID");
            AssertEqual(vector.Model, created.Model, "Vector Model");
            AssertEqual(vector.Dimensionality, created.Dimensionality, "Vector Dimensionality");
            AssertNotNull(created.Vectors, "Vector Vectors");
            AssertEqual(3, created.Vectors!.Count, "Vector Vectors count");

            _VectorGuid = created.GUID;

            VectorMetadata graphVector = new VectorMetadata
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                Model = "graph-model",
                Dimensionality = 3,
                Content = "graph vector",
                Vectors = new List<float> { 9.0f, 9.1f, 9.2f }
            };

            VectorMetadata? createdGraph = await _Client.Vector.Create(graphVector).ConfigureAwait(false);
            AssertNotNull(createdGraph, "Created graph-level vector");
        }

        private static async Task TestVectorCreateMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>
            {
                new VectorMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    NodeGUID = _Node2Guid,
                    Model = "test-model",
                    Dimensionality = 3,
                    Content = "test content 2",
                    Vectors = new List<float> { 4.0f, 5.0f, 6.0f }
                },
                new VectorMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    EdgeGUID = _EdgeGuid,
                    Model = "test-model",
                    Dimensionality = 3,
                    Content = "edge content",
                    Vectors = new List<float> { 7.0f, 8.0f, 9.0f }
                }
            };

            List<VectorMetadata>? created = await _Client.Vector.CreateMany(_TenantGuid, vectors).ConfigureAwait(false);

            AssertNotNull(created, "Created vectors");
            AssertEqual(2, created.Count, "Vectors count");

            List<VectorMetadata>? minimalCreated = await _Client.Vector.CreateMany(_TenantGuid, new List<VectorMetadata>
            {
                new VectorMetadata
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    NodeGUID = _Node2Guid,
                    Model = "test-model",
                    Dimensionality = 3,
                    Content = "minimal vector content",
                    Vectors = new List<float> { 10.0f, 11.0f, 12.0f }
                }
            }, BulkCreateReturnModeEnum.Minimal).ConfigureAwait(false);

            AssertNotNull(minimalCreated, "Minimal created vectors");
            AssertEqual(1, minimalCreated.Count, "Minimal vectors count");
            AssertEqual("minimal vector content", minimalCreated[0].Content, "Minimal vector content");
        }

        private static async Task TestVectorReadByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            VectorMetadata? vector = await _Client.Vector.ReadByGuid(_TenantGuid, _VectorGuid).ConfigureAwait(false);

            AssertNotNull(vector, "Vector");
            AssertEqual(_VectorGuid, vector.GUID, "Vector GUID");
            AssertNotNull(vector.Vectors, "Vector Vectors");
        }

        private static async Task TestVectorExistsByGuid()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            bool exists = await _Client.Vector.ExistsByGuid(_TenantGuid, _VectorGuid).ConfigureAwait(false);
            AssertTrue(exists, "Vector exists");
        }

        private static async Task TestVectorUpdate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            VectorMetadata? vector = await _Client.Vector.ReadByGuid(_TenantGuid, _VectorGuid).ConfigureAwait(false);
            AssertNotNull(vector, "Vector");

            vector.Content = "Updated content";
            VectorMetadata? updated = await _Client.Vector.Update(vector).ConfigureAwait(false);

            AssertNotNull(updated, "Updated vector");
            AssertEqual("Updated content", updated.Content, "Updated Content");
        }

        private static async Task TestVectorReadAllInTenant()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Client.Vector.ReadAllInTenant(_TenantGuid))
            {
                vectors.Add(vector);
            }

            AssertTrue(vectors.Count >= 3, "Vectors count");
        }

        private static async Task TestVectorReadAllInGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Client.Vector.ReadAllInGraph(_TenantGuid, _GraphGuid))
            {
                vectors.Add(vector);
            }

            AssertTrue(vectors.Count >= 3, "Vectors count");
        }

        private static async Task TestVectorReadMany()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Client.Vector.ReadMany(_TenantGuid, _GraphGuid, null, null))
            {
                vectors.Add(vector);
            }

            AssertTrue(vectors.Count >= 1, "Vectors count");
            AssertTrue(vectors.All(v => v.NodeGUID == null && v.EdgeGUID == null), "Vectors are graph-only");
        }

        private static async Task TestVectorReadManyGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Client.Vector.ReadManyGraph(_TenantGuid, _GraphGuid))
            {
                vectors.Add(vector);
            }

            AssertTrue(vectors.Count >= 1, "Graph vectors count");
            AssertTrue(vectors.All(v => v.NodeGUID == null && v.EdgeGUID == null), "All graph vectors");
        }

        private static async Task TestVectorReadManyNode()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Client.Vector.ReadManyNode(_TenantGuid, _GraphGuid, _Node1Guid))
            {
                vectors.Add(vector);
            }

            AssertTrue(vectors.Count >= 1, "Node vectors count");
        }

        private static async Task TestVectorReadManyEdge()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<VectorMetadata> vectors = new List<VectorMetadata>();
            await foreach (VectorMetadata vector in _Client.Vector.ReadManyEdge(_TenantGuid, _GraphGuid, _EdgeGuid))
            {
                vectors.Add(vector);
            }

            AssertTrue(vectors.Count >= 1, "Edge vectors count");
        }

        private static async Task TestVectorReadByGuids()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            List<Guid> guids = new List<Guid> { _VectorGuid };
            List<VectorMetadata> vectors = new List<VectorMetadata>();

            await foreach (VectorMetadata vector in _Client.Vector.ReadByGuids(_TenantGuid, guids))
            {
                vectors.Add(vector);
            }

            AssertEqual(1, vectors.Count, "Vectors count");
        }

        private static async Task TestVectorEnumerate()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                MaxResults = 10
            };

            EnumerationResult<VectorMetadata>? result = await _Client.Vector.Enumerate(request).ConfigureAwait(false);

            AssertNotNull(result, "Enumeration result");
            AssertNotNull(result.Objects, "Results");
        }

        private static async Task TestVectorSearch()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            VectorSearchRequest request = new VectorSearchRequest
            {
                TenantGUID = _TenantGuid,
                GraphGUID = _GraphGuid,
                Embeddings = new List<float> { 1.0f, 2.0f, 3.0f },
                TopK = 5
            };

            List<VectorSearchResult> results = new List<VectorSearchResult>();
            await foreach (VectorSearchResult result in _Client.Vector.Search(request))
            {
                results.Add(result);
            }

            // Should not throw
            AssertTrue(true, "Vector search");
        }

        private static async Task TestBatchExistenceEmptySiblingFilters()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            await VerifyBatchExistenceEmptySiblingFiltersAsync(
                _Node1Guid,
                _EdgeGuid,
                _VectorGuid,
                _Node1Guid,
                _Node2Guid,
                request => _Client.Batch.Existence(_TenantGuid, _GraphGuid, request)).ConfigureAwait(false);
        }

        private static async Task TestBatchExistenceLargePayload()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            await VerifyBatchExistenceLargePayloadAsync(
                _Node1Guid,
                _EdgeGuid,
                _VectorGuid,
                _Node1Guid,
                _Node2Guid,
                request => _Client.Batch.Existence(_TenantGuid, _GraphGuid, request)).ConfigureAwait(false);
        }

        private static async Task VerifyBatchExistenceEmptySiblingFiltersAsync(
            Guid nodeGuid,
            Guid edgeGuid,
            Guid vectorGuid,
            Guid fromNodeGuid,
            Guid toNodeGuid,
            Func<ExistenceRequest, Task<ExistenceResult>> executeAsync)
        {
            if (executeAsync == null) throw new ArgumentNullException(nameof(executeAsync));

            Guid missingNodeGuid = Guid.NewGuid();
            Guid missingEdgeGuid = Guid.NewGuid();
            Guid missingVectorGuid = Guid.NewGuid();
            EdgeBetween existingEdgeBetween = new EdgeBetween { From = fromNodeGuid, To = toNodeGuid };
            EdgeBetween missingEdgeBetween = new EdgeBetween { From = toNodeGuid, To = fromNodeGuid };

            ExistenceResult nodeResult = await executeAsync(new ExistenceRequest
            {
                Nodes = new List<Guid> { nodeGuid, missingNodeGuid },
                Edges = new List<Guid>(),
                Vectors = new List<Guid>(),
                EdgesBetween = new List<EdgeBetween>()
            }).ConfigureAwait(false);

            AssertNotNull(nodeResult, "Batch existence node result");
            AssertNotNull(nodeResult.ExistingNodes, "Existing nodes collection");
            AssertTrue(nodeResult.ExistingNodes.Contains(nodeGuid), "Existing node reported");
            AssertNotNull(nodeResult.MissingNodes, "Missing nodes collection");
            AssertTrue(nodeResult.MissingNodes.Contains(missingNodeGuid), "Missing node reported");
            AssertEmptyGuidExistence(nodeResult.ExistingEdges, nodeResult.MissingEdges, "edge");
            AssertEmptyGuidExistence(nodeResult.ExistingVectors, nodeResult.MissingVectors, "vector");
            AssertEmptyEdgeBetweenExistence(nodeResult.ExistingEdgesBetween, nodeResult.MissingEdgesBetween, "edge-between");

            ExistenceResult edgeResult = await executeAsync(new ExistenceRequest
            {
                Nodes = new List<Guid>(),
                Edges = new List<Guid> { edgeGuid, missingEdgeGuid },
                Vectors = new List<Guid>(),
                EdgesBetween = new List<EdgeBetween>()
            }).ConfigureAwait(false);

            AssertNotNull(edgeResult, "Batch existence edge result");
            AssertNotNull(edgeResult.ExistingEdges, "Existing edges collection");
            AssertTrue(edgeResult.ExistingEdges.Contains(edgeGuid), "Existing edge reported");
            AssertNotNull(edgeResult.MissingEdges, "Missing edges collection");
            AssertTrue(edgeResult.MissingEdges.Contains(missingEdgeGuid), "Missing edge reported");
            AssertEmptyGuidExistence(edgeResult.ExistingNodes, edgeResult.MissingNodes, "node");
            AssertEmptyGuidExistence(edgeResult.ExistingVectors, edgeResult.MissingVectors, "vector");
            AssertEmptyEdgeBetweenExistence(edgeResult.ExistingEdgesBetween, edgeResult.MissingEdgesBetween, "edge-between");

            ExistenceResult vectorResult = await executeAsync(new ExistenceRequest
            {
                Nodes = new List<Guid>(),
                Edges = new List<Guid>(),
                Vectors = new List<Guid> { vectorGuid, missingVectorGuid },
                EdgesBetween = new List<EdgeBetween>()
            }).ConfigureAwait(false);

            AssertNotNull(vectorResult, "Batch existence vector result");
            AssertNotNull(vectorResult.ExistingVectors, "Existing vectors collection");
            AssertTrue(vectorResult.ExistingVectors.Contains(vectorGuid), "Existing vector reported");
            AssertNotNull(vectorResult.MissingVectors, "Missing vectors collection");
            AssertTrue(vectorResult.MissingVectors.Contains(missingVectorGuid), "Missing vector reported");
            AssertEmptyGuidExistence(vectorResult.ExistingNodes, vectorResult.MissingNodes, "node");
            AssertEmptyGuidExistence(vectorResult.ExistingEdges, vectorResult.MissingEdges, "edge");
            AssertEmptyEdgeBetweenExistence(vectorResult.ExistingEdgesBetween, vectorResult.MissingEdgesBetween, "edge-between");

            ExistenceResult edgeBetweenResult = await executeAsync(new ExistenceRequest
            {
                Nodes = new List<Guid>(),
                Edges = new List<Guid>(),
                Vectors = new List<Guid>(),
                EdgesBetween = new List<EdgeBetween> { existingEdgeBetween, missingEdgeBetween }
            }).ConfigureAwait(false);

            AssertNotNull(edgeBetweenResult, "Batch existence edge-between result");
            AssertNotNull(edgeBetweenResult.ExistingEdgesBetween, "Existing edge-between collection");
            AssertTrue(ContainsEdgeBetween(edgeBetweenResult.ExistingEdgesBetween, existingEdgeBetween.From, existingEdgeBetween.To), "Existing edge-between reported");
            AssertNotNull(edgeBetweenResult.MissingEdgesBetween, "Missing edge-between collection");
            AssertTrue(ContainsEdgeBetween(edgeBetweenResult.MissingEdgesBetween, missingEdgeBetween.From, missingEdgeBetween.To), "Missing edge-between reported");
            AssertEmptyGuidExistence(edgeBetweenResult.ExistingNodes, edgeBetweenResult.MissingNodes, "node");
            AssertEmptyGuidExistence(edgeBetweenResult.ExistingEdges, edgeBetweenResult.MissingEdges, "edge");
            AssertEmptyGuidExistence(edgeBetweenResult.ExistingVectors, edgeBetweenResult.MissingVectors, "vector");
        }

        private static async Task VerifyBatchExistenceLargePayloadAsync(
            Guid nodeGuid,
            Guid edgeGuid,
            Guid vectorGuid,
            Guid fromNodeGuid,
            Guid toNodeGuid,
            Func<ExistenceRequest, Task<ExistenceResult>> executeAsync)
        {
            if (executeAsync == null) throw new ArgumentNullException(nameof(executeAsync));

            const int PayloadSize = 600;

            List<Guid> nodeGuids = new List<Guid> { nodeGuid };
            List<Guid> edgeGuids = new List<Guid> { edgeGuid };
            List<Guid> vectorGuids = new List<Guid> { vectorGuid };
            List<EdgeBetween> edgesBetween = new List<EdgeBetween>
            {
                new EdgeBetween { From = fromNodeGuid, To = toNodeGuid }
            };

            for (int i = 1; i < PayloadSize; i++)
            {
                nodeGuids.Add(Guid.NewGuid());
                edgeGuids.Add(Guid.NewGuid());
                vectorGuids.Add(Guid.NewGuid());
                edgesBetween.Add(new EdgeBetween { From = Guid.NewGuid(), To = Guid.NewGuid() });
            }

            ExistenceResult result = await executeAsync(new ExistenceRequest
            {
                Nodes = nodeGuids,
                Edges = edgeGuids,
                Vectors = vectorGuids,
                EdgesBetween = edgesBetween
            }).ConfigureAwait(false);

            AssertNotNull(result, "Large batch existence result");

            AssertNotNull(result.ExistingNodes, "Large batch existing nodes collection");
            AssertEqual(1, result.ExistingNodes!.Count, "Large batch existing nodes count");
            AssertTrue(result.ExistingNodes.Contains(nodeGuid), "Large batch existing node reported");
            AssertNotNull(result.MissingNodes, "Large batch missing nodes collection");
            AssertEqual(PayloadSize - 1, result.MissingNodes!.Count, "Large batch missing nodes count");

            AssertNotNull(result.ExistingEdges, "Large batch existing edges collection");
            AssertEqual(1, result.ExistingEdges!.Count, "Large batch existing edges count");
            AssertTrue(result.ExistingEdges.Contains(edgeGuid), "Large batch existing edge reported");
            AssertNotNull(result.MissingEdges, "Large batch missing edges collection");
            AssertEqual(PayloadSize - 1, result.MissingEdges!.Count, "Large batch missing edges count");

            AssertNotNull(result.ExistingVectors, "Large batch existing vectors collection");
            AssertEqual(1, result.ExistingVectors!.Count, "Large batch existing vectors count");
            AssertTrue(result.ExistingVectors.Contains(vectorGuid), "Large batch existing vector reported");
            AssertNotNull(result.MissingVectors, "Large batch missing vectors collection");
            AssertEqual(PayloadSize - 1, result.MissingVectors!.Count, "Large batch missing vectors count");

            AssertNotNull(result.ExistingEdgesBetween, "Large batch existing edges-between collection");
            AssertEqual(1, result.ExistingEdgesBetween!.Count, "Large batch existing edges-between count");
            AssertTrue(ContainsEdgeBetween(result.ExistingEdgesBetween, fromNodeGuid, toNodeGuid), "Large batch existing edge-between reported");
            AssertNotNull(result.MissingEdgesBetween, "Large batch missing edges-between collection");
            AssertEqual(PayloadSize - 1, result.MissingEdgesBetween!.Count, "Large batch missing edges-between count");
        }

        private static void AssertEmptyGuidExistence(List<Guid>? existing, List<Guid>? missing, string label)
        {
            AssertNotNull(existing, $"Existing {label}s collection");
            AssertEqual(0, existing!.Count, $"Existing {label}s count");
            AssertNotNull(missing, $"Missing {label}s collection");
            AssertEqual(0, missing!.Count, $"Missing {label}s count");
        }

        private static void AssertEmptyEdgeBetweenExistence(List<EdgeBetween>? existing, List<EdgeBetween>? missing, string label)
        {
            AssertNotNull(existing, $"Existing {label} collection");
            AssertEqual(0, existing!.Count, $"Existing {label} count");
            AssertNotNull(missing, $"Missing {label} collection");
            AssertEqual(0, missing!.Count, $"Missing {label} count");
        }

        private static bool ContainsEdgeBetween(List<EdgeBetween> edgesBetween, Guid fromGuid, Guid toGuid)
        {
            if (edgesBetween == null) return false;
            return edgesBetween.Any(edge => edge != null && edge.From == fromGuid && edge.To == toGuid);
        }

        // ========================================
        // Enumeration and Pagination Tests
        // ========================================

        private static async Task TestEnumerationTenantsSkip()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            // Create large set of tenants (50 total including existing)
            for (int i = 0; i < 50; i++)
            {
                TenantMetadata tenant = new TenantMetadata
                {
                    Name = $"Enum Tenant {i}"
                };
                await _Client.Tenant.Create(tenant).ConfigureAwait(false);
            }

            int pageSize = 7;
            int pageNumber = 0;
            long totalRetrieved = 0;
            long expectedTotal = 0;

            EnumerationRequest request = new EnumerationRequest
            {
                MaxResults = pageSize
            };

            // Full enumeration with pagination
            while (true)
            {
                EnumerationResult<TenantMetadata>? result = await _Client.Tenant.Enumerate(request).ConfigureAwait(false);

                // Validate EVERY property
                AssertNotNull(result, $"Page {pageNumber} result");
                AssertTrue(result.Success, $"Page {pageNumber} Success");
                AssertNotNull(result.Timestamp, $"Page {pageNumber} Timestamp");
                AssertEqual(pageSize, result.MaxResults, $"Page {pageNumber} MaxResults");
                AssertNotNull(result.Objects, $"Page {pageNumber} Objects");

                // Store total on first page
                if (pageNumber == 0)
                {
                    expectedTotal = result.TotalRecords;
                    AssertTrue(expectedTotal > 50, "Total records should be > 50");
                }
                else
                {
                    AssertEqual(expectedTotal, result.TotalRecords, $"Page {pageNumber} TotalRecords consistency");
                }

                // Validate page size
                if (!result.EndOfResults)
                {
                    AssertEqual(pageSize, result.Objects.Count, $"Page {pageNumber} should have {pageSize} records");
                    AssertNotNull(result.ContinuationToken, $"Page {pageNumber} should have continuation token");
                }
                else
                {
                    AssertTrue(result.Objects.Count <= pageSize, $"Last page should have <= {pageSize} records");
                    AssertTrue(result.ContinuationToken == null, $"Last page should not have continuation token");
                }

                // Validate RecordsRemaining: TotalRecords = (totalRetrieved + currentPage + remaining)
                long expectedRemaining = expectedTotal - totalRetrieved - result.Objects.Count;
                AssertEqual(expectedRemaining, result.RecordsRemaining, $"Page {pageNumber} RecordsRemaining");

                // Cross-validate: totalRetrieved + current page + remaining should equal total
                long calculatedTotal = totalRetrieved + result.Objects.Count + result.RecordsRemaining;
                AssertEqual(expectedTotal, calculatedTotal, $"Page {pageNumber} total consistency check");

                // Validate EndOfResults
                if (expectedRemaining == 0)
                {
                    AssertTrue(result.EndOfResults, $"Page {pageNumber} should be end of results");
                }
                else
                {
                    AssertFalse(result.EndOfResults, $"Page {pageNumber} should not be end of results");
                }

                totalRetrieved += result.Objects.Count;
                pageNumber++;

                if (result.EndOfResults) break;
                if (pageNumber > 100) throw new Exception("Safety limit exceeded");

                request.ContinuationToken = result.ContinuationToken;
            }

            AssertEqual(expectedTotal, totalRetrieved, "Total retrieved should match TotalRecords");
        }

        private static async Task TestEnumerationTenantsContinuationToken()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            int pageSize = 3;
            int pageNumber = 0;
            long totalRetrieved = 0;
            long expectedTotal = 0;
            Guid? continuationToken = null;

            // Full enumeration using continuation token
            do
            {
                EnumerationRequest request = new EnumerationRequest
                {
                    MaxResults = pageSize,
                    ContinuationToken = continuationToken
                };

                EnumerationResult<TenantMetadata>? result = await _Client.Tenant.Enumerate(request).ConfigureAwait(false);

                // Validate EVERY property
                AssertNotNull(result, $"Page {pageNumber} result");
                AssertTrue(result.Success, $"Page {pageNumber} Success");
                AssertNotNull(result.Timestamp, $"Page {pageNumber} Timestamp");
                AssertEqual(pageSize, result.MaxResults, $"Page {pageNumber} MaxResults");
                AssertNotNull(result.Objects, $"Page {pageNumber} Objects");

                // Store total on first page
                if (pageNumber == 0)
                {
                    expectedTotal = result.TotalRecords;
                }
                else
                {
                    AssertEqual(expectedTotal, result.TotalRecords, $"Page {pageNumber} TotalRecords consistency");
                }

                // Validate page size
                if (!result.EndOfResults)
                {
                    AssertEqual(pageSize, result.Objects.Count, $"Page {pageNumber} count");
                    AssertNotNull(result.ContinuationToken, $"Page {pageNumber} continuation token");
                }
                else
                {
                    AssertTrue(result.Objects.Count <= pageSize, $"Last page count");
                    AssertTrue(result.ContinuationToken == null, $"Last page continuation token");
                }

                // Validate RecordsRemaining: TotalRecords = (totalRetrieved + currentPage + remaining)
                long expectedRemaining = expectedTotal - totalRetrieved - result.Objects.Count;
                AssertEqual(expectedRemaining, result.RecordsRemaining, $"Page {pageNumber} RecordsRemaining");

                // Cross-validate: totalRetrieved + current page + remaining should equal total
                long calculatedTotal = totalRetrieved + result.Objects.Count + result.RecordsRemaining;
                AssertEqual(expectedTotal, calculatedTotal, $"Page {pageNumber} total consistency check");

                // Validate EndOfResults
                AssertEqual(expectedRemaining == 0, result.EndOfResults, $"Page {pageNumber} EndOfResults");

                totalRetrieved += result.Objects.Count;
                continuationToken = result.ContinuationToken;
                pageNumber++;

                if (pageNumber > 100) throw new Exception("Safety limit exceeded");
            }
            while (continuationToken.HasValue);

            AssertEqual(expectedTotal, totalRetrieved, "Total retrieved matches TotalRecords");
        }

        private static async Task TestEnumerationGraphsPaginated()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            // Create large set of graphs (75 additional)
            for (int i = 0; i < 75; i++)
            {
                Graph graph = new Graph
                {
                    TenantGUID = _TenantGuid,
                    Name = $"Enum Graph {i}"
                };
                await _Client.Graph.Create(graph).ConfigureAwait(false);
            }

            int pageSize = 10;
            int pageNumber = 0;
            long totalRetrieved = 0;
            long expectedTotal = 0;

            EnumerationRequest request = new EnumerationRequest
            {
                TenantGUID = _TenantGuid,
                MaxResults = pageSize
            };

            // Full enumeration with pagination
            while (true)
            {
                EnumerationResult<Graph>? result = await _Client.Graph.Enumerate(request).ConfigureAwait(false);

                // Validate EVERY property
                AssertNotNull(result, $"Page {pageNumber} result");
                AssertTrue(result.Success, $"Page {pageNumber} Success");
                AssertNotNull(result.Timestamp, $"Page {pageNumber} Timestamp");
                AssertEqual(pageSize, result.MaxResults, $"Page {pageNumber} MaxResults");
                AssertNotNull(result.Objects, $"Page {pageNumber} Objects");

                // Store total on first page
                if (pageNumber == 0)
                {
                    expectedTotal = result.TotalRecords;
                    AssertTrue(expectedTotal >= 75, "Total records should be >= 75");
                }
                else
                {
                    AssertEqual(expectedTotal, result.TotalRecords, $"Page {pageNumber} TotalRecords consistency");
                }

                // Validate page size
                if (!result.EndOfResults)
                {
                    AssertEqual(pageSize, result.Objects.Count, $"Page {pageNumber} count");
                    AssertNotNull(result.ContinuationToken, $"Page {pageNumber} continuation token");
                }
                else
                {
                    AssertTrue(result.Objects.Count <= pageSize, $"Last page count");
                    AssertTrue(result.ContinuationToken == null, $"Last page continuation token");
                }

                // Validate RecordsRemaining: TotalRecords = (totalRetrieved + currentPage + remaining)
                long expectedRemaining = expectedTotal - totalRetrieved - result.Objects.Count;
                AssertEqual(expectedRemaining, result.RecordsRemaining, $"Page {pageNumber} RecordsRemaining");

                // Cross-validate: totalRetrieved + current page + remaining should equal total
                long calculatedTotal = totalRetrieved + result.Objects.Count + result.RecordsRemaining;
                AssertEqual(expectedTotal, calculatedTotal, $"Page {pageNumber} total consistency check");

                // Validate EndOfResults
                AssertEqual(expectedRemaining == 0, result.EndOfResults, $"Page {pageNumber} EndOfResults");

                // Validate each graph object
                foreach (Graph graph in result.Objects)
                {
                    AssertNotEmpty(graph.GUID, "Graph GUID");
                    AssertNotNull(graph.Name, "Graph Name");
                    AssertEqual(_TenantGuid, graph.TenantGUID, "Graph TenantGUID");
                }

                totalRetrieved += result.Objects.Count;
                pageNumber++;

                if (result.EndOfResults) break;
                if (pageNumber > 100) throw new Exception("Safety limit exceeded");

                request.ContinuationToken = result.ContinuationToken;
            }

            AssertEqual(expectedTotal, totalRetrieved, "Total retrieved matches TotalRecords");
        }

        private static async Task TestEnumerationNodesPaginated()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            // Create large set of nodes (100 additional)
            for (int i = 0; i < 100; i++)
            {
                Node node = new Node
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    Name = $"Enum Node {i}"
                };
                await _Client.Node.Create(node).ConfigureAwait(false);
            }

            int pageSize = 8;
            int pageNumber = 0;
            long totalRetrieved = 0;
            long expectedTotal = 0;
            Guid? continuationToken = null;

            // Full enumeration using continuation token
            do
            {
                EnumerationRequest request = new EnumerationRequest
                {
                    TenantGUID = _TenantGuid,
                    GraphGUID = _GraphGuid,
                    MaxResults = pageSize,
                    ContinuationToken = continuationToken
                };

                EnumerationResult<Node>? result = await _Client.Node.Enumerate(request).ConfigureAwait(false);

                // Validate EVERY property
                AssertNotNull(result, $"Page {pageNumber} result");
                AssertTrue(result.Success, $"Page {pageNumber} Success");
                AssertNotNull(result.Timestamp, $"Page {pageNumber} Timestamp");
                AssertEqual(pageSize, result.MaxResults, $"Page {pageNumber} MaxResults");
                AssertNotNull(result.Objects, $"Page {pageNumber} Objects");

                // Store total on first page
                if (pageNumber == 0)
                {
                    expectedTotal = result.TotalRecords;
                    AssertTrue(expectedTotal >= 100, "Total records should be >= 100");
                }
                else
                {
                    AssertEqual(expectedTotal, result.TotalRecords, $"Page {pageNumber} TotalRecords consistency");
                }

                // Validate page size
                if (!result.EndOfResults)
                {
                    AssertEqual(pageSize, result.Objects.Count, $"Page {pageNumber} count");
                    AssertNotNull(result.ContinuationToken, $"Page {pageNumber} continuation token");
                }
                else
                {
                    AssertTrue(result.Objects.Count <= pageSize, $"Last page count");
                    AssertTrue(result.ContinuationToken == null, $"Last page continuation token");
                }

                // Validate RecordsRemaining: TotalRecords = (totalRetrieved + currentPage + remaining)
                long expectedRemaining = expectedTotal - totalRetrieved - result.Objects.Count;
                AssertEqual(expectedRemaining, result.RecordsRemaining, $"Page {pageNumber} RecordsRemaining");

                // Cross-validate: totalRetrieved + current page + remaining should equal total
                long calculatedTotal = totalRetrieved + result.Objects.Count + result.RecordsRemaining;
                AssertEqual(expectedTotal, calculatedTotal, $"Page {pageNumber} total consistency check");

                // Validate EndOfResults
                AssertEqual(expectedRemaining == 0, result.EndOfResults, $"Page {pageNumber} EndOfResults");

                // Validate each node object
                foreach (Node node in result.Objects)
                {
                    AssertNotEmpty(node.GUID, "Node GUID");
                    AssertNotNull(node.Name, "Node Name");
                    AssertEqual(_TenantGuid, node.TenantGUID, "Node TenantGUID");
                    AssertEqual(_GraphGuid, node.GraphGUID, "Node GraphGUID");
                }

                totalRetrieved += result.Objects.Count;
                continuationToken = result.ContinuationToken;
                pageNumber++;

                if (pageNumber > 100) throw new Exception("Safety limit exceeded");
            }
            while (continuationToken.HasValue);

            AssertEqual(expectedTotal, totalRetrieved, "Total retrieved matches TotalRecords");
        }

        // ========================================
        // MCP Server Tests
        // ========================================


        private static async Task InitializeMcpServer()
        {
            await EnsureMcpEnvironmentAsync().ConfigureAwait(false);

            if (_McpEnvironment == null)
            {
                throw new InvalidOperationException("MCP environment is null");
            }

            if (_McpClient == null)
            {
                _McpClient = await ConnectMcpClientWithRetryAsync(_McpEnvironment, CancellationToken.None).ConfigureAwait(false);
            }
        }

        private static async Task CleanupMcpServer(bool deleteArtifacts = true)
        {
            McpProcessEnvironment? environment = _McpEnvironment;

            try
            {
                _McpClient?.Dispose();
                _McpClient = null;

                if (environment != null)
                {
                    await StopManagedProcessAsync(environment.McpProcess).ConfigureAwait(false);
                    await StopManagedProcessAsync(environment.LiteGraphProcess).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _McpEnvironment = null;

                if (environment != null && deleteArtifacts)
                {
                    try
                    {
                        if (Directory.Exists(environment.ArtifactDirectory))
                        {
                            Directory.Delete(environment.ArtifactDirectory, true);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }

                await Task.Delay(200).ConfigureAwait(false);
            }
        }

        private static async Task TestMcpTenantCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string result = await CallMcpToolAsync<string>("tenant_create", new { name = "MCP Test Tenant" });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            TenantMetadata? tenant = _McpSerializer.DeserializeJson<TenantMetadata>(result);
            AssertNotNull(tenant, "Deserialized tenant should not be null");
            AssertNotEmpty(tenant!.GUID, "Tenant GUID");
            AssertEqual("MCP Test Tenant", tenant.Name, "Tenant name");
            _McpTestTenantGuid = tenant.GUID;
        }

        private static async Task TestMcpTenantGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty) throw new InvalidOperationException("Test tenant GUID is empty");

            string result = await CallMcpToolAsync<string>("tenant_get", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            TenantMetadata? tenant = _McpSerializer.DeserializeJson<TenantMetadata>(result);
            AssertNotNull(tenant, "Deserialized tenant should not be null");
            AssertEqual(_McpTestTenantGuid, tenant!.GUID, "Tenant GUID");
        }

        private static async Task TestMcpTenantAll()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string result = await CallMcpToolAsync<string>("tenant_all", new { });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TenantMetadata>? tenantsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TenantMetadata>>(result);
            AssertTrue(tenantsEnvelope == null || tenantsEnvelope.TotalRecords >= tenantsEnvelope.Objects.Count, "tenants envelope TotalRecords should cover returned objects");
            List<TenantMetadata>? tenants = tenantsEnvelope?.Objects;
            AssertNotNull(tenants, "Tenants list should not be null");
            AssertTrue(tenants!.Count > 0, "Should have at least one tenant");
        }

        private static async Task TestMcpTenantUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty) throw new InvalidOperationException("Test tenant GUID is empty");

            TenantMetadata updated = new TenantMetadata { GUID = _McpTestTenantGuid, Name = "Updated MCP Tenant" };
            string tenantJson = _McpSerializer.SerializeJson(updated, false);
            string result = await CallMcpToolAsync<string>("tenant_update", new { tenant = tenantJson });
            AssertNotNull(result, "Result should not be null");

            TenantMetadata? tenant = _McpSerializer.DeserializeJson<TenantMetadata>(result);
            AssertNotNull(tenant, "Deserialized tenant should not be null");
            AssertEqual("Updated MCP Tenant", tenant!.Name, "Updated tenant name");
        }

        private static async Task TestMcpTenantDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty) throw new InvalidOperationException("Test tenant GUID is empty");

            if (_McpTestGraphGuid != Guid.Empty)
            {
                bool graphDeleted = await CallMcpToolAsync<bool>("graph_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), force = false });
                AssertTrue(graphDeleted, "Graph delete should return true");
            }

            bool result = await CallMcpToolAsync<bool>("tenant_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), force = false });
            AssertTrue(result, "Tenant delete should return true");
        }

        private static async Task TestMcpTenantEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            EnumerationRequest query = new EnumerationRequest { MaxResults = 10 };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("tenant_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TenantMetadata>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<TenantMetadata>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertTrue(enumResult!.Success, "Enumeration should succeed");
        }

        private static async Task TestMcpTenantExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            string result = await CallMcpToolAsync<string>("tenant_exists", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
        }

        private static async Task TestMcpTenantStatistics()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("tenant_statistics", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            TenantStatistics? stats = _McpSerializer.DeserializeJson<TenantStatistics>(result);
            AssertNotNull(stats, "Statistics should not be null");
        }

        private static async Task TestMcpUserCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            if (_McpTestUserGuid != Guid.Empty)
            {
                string existingResult = await CallMcpToolAsync<string>("user_get", new { tenantGuid = _McpTestTenantGuid.ToString(), userGuid = _McpTestUserGuid.ToString() });
                if (existingResult != null && existingResult != "null")
                {
                    UserMaster? existing = _McpSerializer.DeserializeJson<UserMaster>(existingResult);
                    if (existing != null && existing.GUID == _McpTestUserGuid)
                    {
                        return;
                    }
                }
            }

            string uniqueEmail = $"mcp-test-user-{Guid.NewGuid()}@example.com";
            UserMaster user = new UserMaster
            {
                TenantGUID = _McpTestTenantGuid,
                Email = uniqueEmail,
                Password = "test123",
                FirstName = "MCP",
                LastName = "Test"
            };
            string userJson = _McpSerializer.SerializeJson(user, false);
            string result = await CallMcpToolAsync<string>("user_create", new { user = userJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            UserMaster? created = _McpSerializer.DeserializeJson<UserMaster>(result);
            AssertNotNull(created, "Deserialized user should not be null");
            AssertNotEmpty(created!.GUID, "User GUID");
            AssertEqual(uniqueEmail, created.Email, "User email");
            _McpTestUserGuid = created.GUID;
        }

        private static async Task TestMcpUserGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestUserGuid == Guid.Empty)
            {
                await TestMcpUserCreate();
            }

            string result = await CallMcpToolAsync<string>("user_get", new { tenantGuid = _McpTestTenantGuid.ToString(), userGuid = _McpTestUserGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            UserMaster? user = _McpSerializer.DeserializeJson<UserMaster>(result);
            AssertNotNull(user, "Deserialized user should not be null");
            AssertEqual(_McpTestUserGuid, user!.GUID, "User GUID");
        }

        private static async Task TestMcpUserAll()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            string result = await CallMcpToolAsync<string>("user_all", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<UserMaster>? usersEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<UserMaster>>(result);
            AssertTrue(usersEnvelope == null || usersEnvelope.TotalRecords >= usersEnvelope.Objects.Count, "users envelope TotalRecords should cover returned objects");
            List<UserMaster>? users = usersEnvelope?.Objects;
            AssertNotNull(users, "Users list should not be null");
            AssertTrue(users!.Count > 0, "Should have at least one user");
        }

        private static async Task TestMcpUserUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestUserGuid == Guid.Empty)
            {
                await TestMcpUserCreate();
            }

            UserMaster updated = new UserMaster
            {
                GUID = _McpTestUserGuid,
                TenantGUID = _McpTestTenantGuid,
                Email = "updated-mcp-user@example.com",
                FirstName = "Updated",
                LastName = "MCP",
                Active = false
            };
            string userJson = _McpSerializer.SerializeJson(updated, false);
            string result = await CallMcpToolAsync<string>("user_update", new { user = userJson });
            AssertNotNull(result, "Result should not be null");

            UserMaster? user = _McpSerializer.DeserializeJson<UserMaster>(result);
            AssertNotNull(user, "Deserialized user should not be null");
            AssertEqual("Updated", user!.FirstName, "Updated first name");
            AssertFalse(user.Active, "Updated Active status");
        }

        private static async Task TestMcpUserEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            EnumerationRequest query = new EnumerationRequest
            {
                TenantGUID = _McpTestTenantGuid,
                MaxResults = 10
            };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("user_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<UserMaster>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<UserMaster>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertTrue(enumResult!.Success, "Enumeration should succeed");
        }

        private static async Task TestMcpUserExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestUserGuid == Guid.Empty)
            {
                await TestMcpUserCreate();
            }

            string result = await CallMcpToolAsync<string>("user_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), userGuid = _McpTestUserGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
            AssertTrue(result == "true", "User should exist");
        }

        private static async Task TestMcpUserGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestUserGuid == Guid.Empty)
            {
                await TestMcpUserCreate();
            }

            string result = await CallMcpToolAsync<string>("user_getmany", new { tenantGuid = _McpTestTenantGuid.ToString(), userGuids = new[] { _McpTestUserGuid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<UserMaster>? usersEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<UserMaster>>(result);
            AssertTrue(usersEnvelope == null || usersEnvelope.TotalRecords >= usersEnvelope.Objects.Count, "users envelope TotalRecords should cover returned objects");
            List<UserMaster>? users = usersEnvelope?.Objects;
            AssertNotNull(users, "Users list should not be null");
            AssertTrue(users!.Count > 0, "Should have at least one user");
            AssertEqual(_McpTestUserGuid, users[0].GUID, "User GUID");
        }

        private static async Task TestMcpUserDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestUserGuid == Guid.Empty)
            {
                await TestMcpUserCreate();
            }

            bool result = await CallMcpToolAsync<bool>("user_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), userGuid = _McpTestUserGuid.ToString() });
            AssertTrue(result, "User delete should return true");
            _McpTestUserGuid = Guid.Empty;
        }

        private static async Task TestMcpCredentialCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestUserGuid == Guid.Empty)
            {
                await TestMcpUserCreate();
            }

            Credential credential = new Credential
            {
                TenantGUID = _McpTestTenantGuid,
                UserGUID = _McpTestUserGuid,
                Name = "MCP Test Credential",
                BearerToken = Guid.NewGuid().ToString(),
                Active = true
            };
            string credentialJson = _McpSerializer.SerializeJson(credential, false);
            string result = await CallMcpToolAsync<string>("credential_create", new { credential = credentialJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Credential? created = _McpSerializer.DeserializeJson<Credential>(result);
            AssertNotNull(created, "Deserialized credential should not be null");
            AssertNotEmpty(created!.GUID, "Credential GUID");
            AssertEqual("MCP Test Credential", created.Name, "Credential name");
            _McpTestCredentialGuid = created.GUID;
        }

        private static async Task TestMcpCredentialGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestCredentialGuid == Guid.Empty)
            {
                await TestMcpCredentialCreate();
            }

            string result = await CallMcpToolAsync<string>("credential_get", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Credential? credential = _McpSerializer.DeserializeJson<Credential>(result);
            AssertNotNull(credential, "Deserialized credential should not be null");
            AssertEqual(_McpTestCredentialGuid, credential!.GUID, "Credential GUID");
        }

        private static async Task TestMcpCredentialAll()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            string result = await CallMcpToolAsync<string>("credential_all", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Credential>? credentialsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Credential>>(result);
            AssertTrue(credentialsEnvelope == null || credentialsEnvelope.TotalRecords >= credentialsEnvelope.Objects.Count, "credentials envelope TotalRecords should cover returned objects");
            List<Credential>? credentials = credentialsEnvelope?.Objects;
            AssertNotNull(credentials, "Credentials list should not be null");
            AssertTrue(credentials!.Count > 0, "Should have at least one credential");
        }

        private static async Task TestMcpCredentialUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestCredentialGuid == Guid.Empty)
            {
                await TestMcpCredentialCreate();
            }

            Credential updated = new Credential
            {
                GUID = _McpTestCredentialGuid,
                TenantGUID = _McpTestTenantGuid,
                UserGUID = _McpTestUserGuid,
                Name = "Updated MCP Credential",
                Active = false
            };
            string credentialJson = _McpSerializer.SerializeJson(updated, false);
            string result = await CallMcpToolAsync<string>("credential_update", new { credential = credentialJson });
            AssertNotNull(result, "Result should not be null");

            Credential? credential = _McpSerializer.DeserializeJson<Credential>(result);
            AssertNotNull(credential, "Deserialized credential should not be null");
            AssertEqual("Updated MCP Credential", credential!.Name, "Updated credential name");
            AssertFalse(credential.Active, "Updated Active status");
        }

        private static async Task TestMcpCredentialEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            EnumerationRequest query = new EnumerationRequest
            {
                TenantGUID = _McpTestTenantGuid,
                MaxResults = 10
            };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("credential_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Credential>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<Credential>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertTrue(enumResult!.Success, "Enumeration should succeed");
        }

        private static async Task TestMcpCredentialExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestCredentialGuid == Guid.Empty)
            {
                await TestMcpCredentialCreate();
            }

            string result = await CallMcpToolAsync<string>("credential_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
            AssertTrue(result == "true", "Credential should exist");
        }

        private static async Task TestMcpCredentialGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestCredentialGuid == Guid.Empty)
            {
                await TestMcpCredentialCreate();
            }

            string result = await CallMcpToolAsync<string>("credential_getmany", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuids = new[] { _McpTestCredentialGuid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Credential>? credentialsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Credential>>(result);
            AssertTrue(credentialsEnvelope == null || credentialsEnvelope.TotalRecords >= credentialsEnvelope.Objects.Count, "credentials envelope TotalRecords should cover returned objects");
            List<Credential>? credentials = credentialsEnvelope?.Objects;
            AssertNotNull(credentials, "Credentials list should not be null");
            AssertTrue(credentials!.Count > 0, "Should have at least one credential");
            AssertEqual(_McpTestCredentialGuid, credentials[0].GUID, "Credential GUID");
        }

        private static async Task TestMcpCredentialGetByBearerToken()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestCredentialGuid == Guid.Empty)
                await TestMcpCredentialCreate();

            // Get the credential to retrieve its bearer token
            string getResult = await CallMcpToolAsync<string>("credential_get", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertNotNull(getResult, "Get result should not be null");
            AssertFalse(getResult == "null", "Get result should not be null string");

            Credential? credential = _McpSerializer.DeserializeJson<Credential>(getResult);
            AssertNotNull(credential, "Deserialized credential should not be null");
            AssertNotNull(credential!.BearerToken, "Bearer token should not be null");

            // Test ReadByBearerToken
            string result = await CallMcpToolAsync<string>("credential_getbybearertoken", new { bearerToken = credential.BearerToken });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Credential? foundCredential = _McpSerializer.DeserializeJson<Credential>(result);
            AssertNotNull(foundCredential, "Deserialized credential should not be null");
            AssertEqual(_McpTestCredentialGuid, foundCredential!.GUID, "Credential GUID");
            AssertEqual(credential.BearerToken, foundCredential.BearerToken, "Bearer token");
        }

        private static async Task TestMcpCredentialDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();

            if (_McpTestUserGuid == Guid.Empty)
                await TestMcpUserCreate();

            if (_McpTestCredentialGuid == Guid.Empty)
                await TestMcpCredentialCreate();

            string existsResult = await CallMcpToolAsync<string>("credential_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertTrue(existsResult == "true", "Credential should exist before deletion");

            bool deleteResult = await CallMcpToolAsync<bool>("credential_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(deleteResult, "Credential deleteallintenant should return true");

            string existsAfterResult = await CallMcpToolAsync<string>("credential_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertTrue(existsAfterResult == "false", "Credential should not exist after deletion");

            _McpTestCredentialGuid = Guid.Empty;
        }

        private static async Task TestMcpCredentialDeleteByUser()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestUserGuid == Guid.Empty)
                await TestMcpUserCreate();

            if (_McpTestCredentialGuid == Guid.Empty)
                await TestMcpCredentialCreate();

            string existsResult = await CallMcpToolAsync<string>("credential_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertTrue(existsResult == "true", "Credential should exist before deletion");

            bool deleteByUserResult = await CallMcpToolAsync<bool>("credential_deletebyuser", new { tenantGuid = _McpTestTenantGuid.ToString(), userGuid = _McpTestUserGuid.ToString() });
            AssertTrue(deleteByUserResult, "Credential deletebyuser should return true");

            string existsAfterResult = await CallMcpToolAsync<string>("credential_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertTrue(existsAfterResult == "false", "Credential should not exist after deletion");

            _McpTestCredentialGuid = Guid.Empty;
        }

        private static async Task TestMcpCredentialDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestCredentialGuid == Guid.Empty)
            {
                await TestMcpCredentialCreate();
            }

            bool result = await CallMcpToolAsync<bool>("credential_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), credentialGuid = _McpTestCredentialGuid.ToString() });
            AssertTrue(result, "Credential delete should return true");
            _McpTestCredentialGuid = Guid.Empty;
        }

        private static async Task TestMcpGraphCreate()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("graph_create", new { tenantGuid = _McpTestTenantGuid.ToString(), name = "MCP Test Graph" });
            AssertNotNull(result, "Result should not be null");

            Graph? graph = _McpSerializer.DeserializeJson<Graph>(result);
            AssertNotNull(graph, "Deserialized graph should not be null");
            AssertNotEmpty(graph!.GUID, "Graph GUID");
            AssertEqual("MCP Test Graph", graph.Name, "Graph name");
            _McpTestGraphGuid = graph.GUID;
        }

        private static async Task TestMcpGraphGet()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("graph_get", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Graph? graph = _McpSerializer.DeserializeJson<Graph>(result);
            AssertNotNull(graph, "Deserialized graph should not be null");
            AssertEqual(_McpTestGraphGuid, graph!.GUID, "Graph GUID");
        }

        private static async Task TestMcpGraphAll()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("graph_all", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Graph>? graphsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Graph>>(result);
            AssertTrue(graphsEnvelope == null || graphsEnvelope.TotalRecords >= graphsEnvelope.Objects.Count, "graphs envelope TotalRecords should cover returned objects");
            List<Graph>? graphs = graphsEnvelope?.Objects;
            AssertNotNull(graphs, "Graphs list should not be null");
        }

        private static async Task TestMcpGraphReadAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();

            string result = await CallMcpToolAsync<string>("graph_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Graph>? graphsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Graph>>(result);
            AssertTrue(graphsEnvelope == null || graphsEnvelope.TotalRecords >= graphsEnvelope.Objects.Count, "graphs envelope TotalRecords should cover returned objects");
            List<Graph>? graphs = graphsEnvelope?.Objects;
            AssertNotNull(graphs, "Graphs list should not be null");
            AssertTrue(graphs!.Count > 0, "Graphs list should contain entries");
        }

        private static async Task TestMcpGraphUpdate()
        {
            await InitializeMcpServer();

            string getResult = await CallMcpToolAsync<string>("graph_get", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(getResult, "Get result should not be null");
            AssertFalse(getResult == "null", "Graph should exist before update");

            Graph? existingGraph = _McpSerializer.DeserializeJson<Graph>(getResult);
            AssertNotNull(existingGraph, "Existing graph should not be null");
            existingGraph!.Name = "Updated MCP Graph";

            string graphJson = _McpSerializer.SerializeJson(existingGraph, false);
            string result = await CallMcpToolAsync<string>("graph_update", new { graph = graphJson });
            AssertNotNull(result, "Result should not be null");

            Graph? graph = _McpSerializer.DeserializeJson<Graph>(result);
            AssertNotNull(graph, "Deserialized graph should not be null");
            AssertEqual("Updated MCP Graph", graph!.Name, "Updated graph name");
        }

        private static async Task TestMcpGraphDelete()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            bool nodesDeleted = await CallMcpToolAsync<bool>("node_deleteall", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(nodesDeleted, "Node deleteall should return true");
            bool result = await CallMcpToolAsync<bool>("graph_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), force = false });
            AssertTrue(result, "Graph delete should return true");
            _McpTestGraphGuid = Guid.Empty;
        }

        private static async Task TestMcpGraphDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();

            string existingResult = await CallMcpToolAsync<string>("graph_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(existingResult, "Existing graphs result should not be null");
            EnumerationResult<Graph>? existingGraphsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Graph>>(existingResult);
            AssertTrue(existingGraphsEnvelope == null || existingGraphsEnvelope.TotalRecords >= existingGraphsEnvelope.Objects.Count, "existingGraphs envelope TotalRecords should cover returned objects");
            List<Graph>? existingGraphs = existingGraphsEnvelope?.Objects;
            AssertNotNull(existingGraphs, "Existing graphs list should not be null");
            AssertTrue(existingGraphs!.Count > 0, "Graphs should exist before delete all");

            bool tagsDeleted = await CallMcpToolAsync<bool>("tag_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(tagsDeleted, "tag/deleteallintenant should return true");
            bool labelsDeleted = await CallMcpToolAsync<bool>("label_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(labelsDeleted, "label/deleteallintenant should return true");
            bool edgesDeleted = await CallMcpToolAsync<bool>("edge_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(edgesDeleted, "edge/deleteallintenant should return true");
            bool nodesDeleted = await CallMcpToolAsync<bool>("node_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(nodesDeleted, "node/deleteallintenant should return true");

            bool deleteResult = await CallMcpToolAsync<bool>("graph_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(deleteResult, "graph/deleteallintenant should return true");

            string afterResult = await CallMcpToolAsync<string>("graph_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            EnumerationResult<Graph>? remainingGraphsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Graph>>(afterResult);
            AssertTrue(remainingGraphsEnvelope == null || remainingGraphsEnvelope.TotalRecords >= remainingGraphsEnvelope.Objects.Count, "remainingGraphs envelope TotalRecords should cover returned objects");
            List<Graph>? remainingGraphs = remainingGraphsEnvelope?.Objects;
            AssertTrue(remainingGraphs == null || remainingGraphs.Count == 0, "Graphs should not exist after delete all");

            _McpTestGraphGuid = Guid.Empty;
            _McpTestNode1Guid = Guid.Empty;
            _McpTestNode2Guid = Guid.Empty;
            _McpTestEdgeGuid = Guid.Empty;
            _McpTestLabelGuid = Guid.Empty;
            _McpTestTagGuid = Guid.Empty;
            _McpTestVectorGuid = Guid.Empty;
        }

        private static async Task TestMcpGraphEnumerate()
        {
            await InitializeMcpServer();

            EnumerationRequest query = new EnumerationRequest
            {
                TenantGUID = _McpTestTenantGuid,
                MaxResults = 10
            };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("graph_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Graph>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<Graph>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertTrue(enumResult!.Success, "Enumeration should succeed");
        }

        private static async Task TestMcpGraphExists()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            string result = await CallMcpToolAsync<string>("graph_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
        }

        private static async Task TestMcpGraphStatistics()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("graph_statistics", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            GraphStatistics? stats = _McpSerializer.DeserializeJson<GraphStatistics>(result);
            AssertNotNull(stats, "Statistics should not be null");
        }

        private static async Task TestMcpNodeCreate()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("node_create", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                name = "MCP Test Node 1"
            });
            AssertNotNull(result, "Result should not be null");

            Node? node = _McpSerializer.DeserializeJson<Node>(result);
            AssertNotNull(node, "Deserialized node should not be null");
            AssertNotEmpty(node!.GUID, "Node GUID");
            AssertEqual("MCP Test Node 1", node.Name, "Node name");
            _McpTestNode1Guid = node.GUID;

            result = await CallMcpToolAsync<string>("node_create", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                name = "MCP Test Node 2"
            });
            node = _McpSerializer.DeserializeJson<Node>(result);
            AssertNotNull(node, "Deserialized node 2 should not be null");
        }

        private static async Task TestMcpNodeGet()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("node_get", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = _McpTestNode1Guid.ToString()
            });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Node? node = _McpSerializer.DeserializeJson<Node>(result);
            AssertNotNull(node, "Deserialized node should not be null");
            AssertEqual(_McpTestNode1Guid, node!.GUID, "Node GUID");
        }

        private static async Task TestMcpNodeAll()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("node_all", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString()
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? nodesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(nodesEnvelope == null || nodesEnvelope.TotalRecords >= nodesEnvelope.Objects.Count, "nodes envelope TotalRecords should cover returned objects");
            List<Node>? nodes = nodesEnvelope?.Objects;
            AssertNotNull(nodes, "Nodes list should not be null");
        }

        private static async Task TestMcpNodeParents()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("node_parents", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = _McpTestNode1Guid.ToString()
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? parentsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(parentsEnvelope == null || parentsEnvelope.TotalRecords >= parentsEnvelope.Objects.Count, "parents envelope TotalRecords should cover returned objects");
            List<Node>? parents = parentsEnvelope?.Objects;
            AssertNotNull(parents, "Parents list should not be null");
        }

        private static async Task TestMcpNodeChildren()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("node_children", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = _McpTestNode1Guid.ToString()
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? childrenEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(childrenEnvelope == null || childrenEnvelope.TotalRecords >= childrenEnvelope.Objects.Count, "children envelope TotalRecords should cover returned objects");
            List<Node>? children = childrenEnvelope?.Objects;
            AssertNotNull(children, "Children list should not be null");
        }

        private static async Task TestMcpNodeNeighbors()
        {
            await InitializeMcpServer();

            string result = await CallMcpToolAsync<string>("node_neighbors", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = _McpTestNode1Guid.ToString()
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? neighborsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(neighborsEnvelope == null || neighborsEnvelope.TotalRecords >= neighborsEnvelope.Objects.Count, "neighbors envelope TotalRecords should cover returned objects");
            List<Node>? neighbors = neighborsEnvelope?.Objects;
            AssertNotNull(neighbors, "Neighbors list should not be null");
        }

        private static async Task TestMcpTenantGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            string result = await CallMcpToolAsync<string>("tenant_getmany", new { tenantGuids = new[] { _McpTestTenantGuid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TenantMetadata>? tenantsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TenantMetadata>>(result);
            AssertTrue(tenantsEnvelope == null || tenantsEnvelope.TotalRecords >= tenantsEnvelope.Objects.Count, "tenants envelope TotalRecords should cover returned objects");
            List<TenantMetadata>? tenants = tenantsEnvelope?.Objects;
            AssertNotNull(tenants, "Tenants list should not be null");
            AssertTrue(tenants!.Count > 0, "Should have at least one tenant");
        }

        private static async Task TestMcpGraphGetMany()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            string result = await CallMcpToolAsync<string>("graph_getmany", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuids = new[] { _McpTestGraphGuid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Graph>? graphsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Graph>>(result);
            AssertTrue(graphsEnvelope == null || graphsEnvelope.TotalRecords >= graphsEnvelope.Objects.Count, "graphs envelope TotalRecords should cover returned objects");
            List<Graph>? graphs = graphsEnvelope?.Objects;
            AssertNotNull(graphs, "Graphs list should not be null");
            AssertTrue(graphs!.Count > 0, "Should have at least one graph");
        }

        private static async Task TestMcpGraphSearch()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            SearchRequest req = new SearchRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 10 };
            string reqJson = _McpSerializer.SerializeJson(req, false);
            string result = await CallMcpToolAsync<string>("graph_search", new { searchRequest = reqJson });
            AssertNotNull(result, "Result should not be null");

            SearchResult? searchResult = _McpSerializer.DeserializeJson<SearchResult>(result);
            AssertNotNull(searchResult, "Search result should not be null");
        }

        private static async Task TestMcpGraphReadFirst()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            SearchRequest req = new SearchRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 1 };
            string reqJson = _McpSerializer.SerializeJson(req, false);
            string result = await CallMcpToolAsync<string>("graph_readfirst", new { searchRequest = reqJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Graph? graph = _McpSerializer.DeserializeJson<Graph>(result);
            AssertNotNull(graph, "Graph should not be null");
        }

        private static async Task TestMcpGraphQuery()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            GraphQueryRequest createRequest = new GraphQueryRequest
            {
                Query = "CREATE (n:Person { name: $name }) RETURN n",
                Parameters = new Dictionary<string, object>
                {
                    ["name"] = "MCP Query Node"
                },
                MaxResults = 5
            };

            string createRequestJson = _McpSerializer.SerializeJson(createRequest, false);
            string createResultJson = await CallMcpToolAsync<string>("graph_query", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                request = JsonSerializer.Deserialize<JsonElement>(createRequestJson)
            });

            AssertNotNull(createResultJson, "Create query result should not be null");
            GraphQueryResult? createResult = _McpSerializer.DeserializeJson<GraphQueryResult>(createResultJson);
            AssertNotNull(createResult, "Create query result should deserialize");
            AssertTrue(createResult!.Mutated, "Create query should mutate graph child objects");
            AssertEqual(1, createResult.RowCount, "Create query row count");
            AssertTrue(createResult.Nodes.Count == 1, "Create query should return one node");

            GraphQueryRequest matchRequest = new GraphQueryRequest
            {
                Query = "MATCH (n:Person) WHERE n.name = $name RETURN n LIMIT 5",
                Parameters = new Dictionary<string, object>
                {
                    ["name"] = "MCP Query Node"
                },
                MaxResults = 5
            };

            string matchRequestJson = _McpSerializer.SerializeJson(matchRequest, false);
            string matchResultJson = await CallMcpToolAsync<string>("graph_query", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                request = JsonSerializer.Deserialize<JsonElement>(matchRequestJson)
            });

            AssertNotNull(matchResultJson, "Match query result should not be null");
            GraphQueryResult? matchResult = _McpSerializer.DeserializeJson<GraphQueryResult>(matchResultJson);
            AssertNotNull(matchResult, "Match query result should deserialize");
            AssertFalse(matchResult!.Mutated, "Match query should not mutate graph child objects");
            AssertTrue(matchResult.RowCount >= 1, "Match query should return at least one row");
            AssertNotNull(matchResult.Plan, "Match query should include a plan summary");
        }

        private static async Task TestMcpGraphTransaction()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            Guid nodeGuid = Guid.NewGuid();
            TransactionRequest transaction = new TransactionRequest
            {
                Operations = new List<TransactionOperation>
                {
                    new TransactionOperation
                    {
                        OperationType = TransactionOperationTypeEnum.Create,
                        ObjectType = TransactionObjectTypeEnum.Node,
                        Payload = new Node
                        {
                            GUID = nodeGuid,
                            Name = "MCP Transaction Node"
                        }
                    }
                },
                MaxOperations = 5
            };

            string transactionJson = _McpSerializer.SerializeJson(transaction, false);
            string resultJson = await CallMcpToolAsync<string>("graph_transaction", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                request = JsonSerializer.Deserialize<JsonElement>(transactionJson)
            });

            AssertNotNull(resultJson, "Transaction result should not be null");
            TransactionResult? result = _McpSerializer.DeserializeJson<TransactionResult>(resultJson);
            AssertNotNull(result, "Transaction result should deserialize");
            AssertTrue(result!.Success, "Transaction should commit");
            AssertFalse(result.RolledBack, "Committed transaction should not roll back");
            AssertFalse(result.ValidationFailure, "Committed transaction should not be validation failure");
            AssertFalse(result.TransactionId == Guid.Empty, "Committed transaction should include transaction ID");
            AssertEqual(1, result.Operations.Count, "Transaction operation count");
            AssertEqual(nodeGuid, result.Operations[0].GUID.GetValueOrDefault(), "Created node GUID");

            Guid directNodeGuid = Guid.NewGuid();
            string directResultJson = await CallMcpToolAsync<string>("graph_transaction", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                maxOperations = 5,
                isolationLevel = "Serializable",
                operations = new object[]
                {
                    new
                    {
                        OperationType = "Create",
                        ObjectType = "Node",
                        Payload = new
                        {
                            GUID = directNodeGuid,
                            Name = "MCP Direct Transaction Node"
                        }
                    }
                }
            });

            TransactionResult? directResult = _McpSerializer.DeserializeJson<TransactionResult>(directResultJson);
            AssertNotNull(directResult, "Direct transaction result should deserialize");
            AssertTrue(directResult!.Success, "Direct transaction should commit");
            AssertEqual("Serializable", directResult.IsolationLevel, "Direct transaction isolation level");
            AssertEqual(directNodeGuid, directResult.Operations[0].GUID.GetValueOrDefault(), "Direct transaction created node GUID");

            string invalidResultJson = await CallMcpToolAsync<string>("graph_transaction", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                operations = new object[]
                {
                    new
                    {
                        OperationType = "Delete",
                        ObjectType = "Node"
                    }
                }
            });

            TransactionResult? invalidResult = _McpSerializer.DeserializeJson<TransactionResult>(invalidResultJson);
            AssertNotNull(invalidResult, "Invalid transaction result should deserialize");
            AssertFalse(invalidResult!.Success, "Invalid transaction should fail");
            AssertTrue(invalidResult.ValidationFailure, "Invalid transaction should report validation failure");
            AssertFalse(invalidResult.RolledBack, "Invalid transaction should not roll back before transaction start");
            AssertEqual(0, invalidResult.FailedOperationIndex.GetValueOrDefault(), "Invalid transaction failed operation index");

            string nodeJson = await CallMcpToolAsync<string>("node_get", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = nodeGuid.ToString()
            });

            Node? node = _McpSerializer.DeserializeJson<Node>(nodeJson);
            AssertNotNull(node, "Transaction-created node should be readable");
            AssertEqual("MCP Transaction Node", node!.Name, "Transaction-created node name");
        }

        private static async Task TestMcpNodeCreateMany()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            List<Node> nodes = new List<Node>
            {
                new Node { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, Name = "MCP Test Node Many 1" },
                new Node { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, Name = "MCP Test Node Many 2" }
            };
            string nodesJson = _McpSerializer.SerializeJson(nodes, false);
            string result = await CallMcpToolAsync<string>("node_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodes = nodesJson });
            AssertNotNull(result, "Result should not be null");

            List<Node>? created = _McpSerializer.DeserializeJson<List<Node>>(result);
            AssertNotNull(created, "Created nodes list should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 nodes");
        }

        private static async Task TestMcpNodeGetMany()
        {
            await InitializeMcpServer();
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            string result = await CallMcpToolAsync<string>("node_getmany", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuids = new[] { _McpTestNode1Guid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? nodesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(nodesEnvelope == null || nodesEnvelope.TotalRecords >= nodesEnvelope.Objects.Count, "nodes envelope TotalRecords should cover returned objects");
            List<Node>? nodes = nodesEnvelope?.Objects;
            AssertNotNull(nodes, "Nodes list should not be null");
            AssertTrue(nodes!.Count > 0, "Should have at least one node");
        }

        private static async Task TestMcpNodeUpdate()
        {
            await InitializeMcpServer();
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            // First get the node to update
            string getResult = await CallMcpToolAsync<string>("node_get", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            Node? node = _McpSerializer.DeserializeJson<Node>(getResult);
            AssertNotNull(node, "Node should not be null");

            node!.Name = "Updated MCP Node";
            string nodeJson = _McpSerializer.SerializeJson(node, false);
            string result = await CallMcpToolAsync<string>("node_update", new { node = nodeJson });
            AssertNotNull(result, "Result should not be null");

            Node? updated = _McpSerializer.DeserializeJson<Node>(result);
            AssertNotNull(updated, "Updated node should not be null");
            AssertEqual("Updated MCP Node", updated!.Name, "Updated node name");
        }

        private static async Task TestMcpNodeDelete()
        {
            await InitializeMcpServer();
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            // Create a temporary node to delete
            string createResult = await CallMcpToolAsync<string>("node_create", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), name = "Temp Node for Delete" });
            Node? tempNode = _McpSerializer.DeserializeJson<Node>(createResult);
            AssertNotNull(tempNode, "Temp node should not be null");

            bool result = await CallMcpToolAsync<bool>("node_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = tempNode!.GUID.ToString() });
            AssertTrue(result, "Node delete should return true");
        }

        private static async Task TestMcpNodeExists()
        {
            await InitializeMcpServer();
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            string result = await CallMcpToolAsync<string>("node_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
        }

        private static async Task TestMcpNodeSearch()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            SearchRequest req = new SearchRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 10 };
            string reqJson = _McpSerializer.SerializeJson(req, false);
            string result = await CallMcpToolAsync<string>("node_search", new { searchRequest = reqJson });
            AssertNotNull(result, "Result should not be null");

            SearchResult? searchResult = _McpSerializer.DeserializeJson<SearchResult>(result);
            AssertNotNull(searchResult, "Search result should not be null");
        }

        private static async Task TestMcpNodeReadFirst()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            SearchRequest req = new SearchRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 1 };
            string reqJson = _McpSerializer.SerializeJson(req, false);
            string result = await CallMcpToolAsync<string>("node_readfirst", new { searchRequest = reqJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Node? node = _McpSerializer.DeserializeJson<Node>(result);
            AssertNotNull(node, "Node should not be null");
        }

        private static async Task TestMcpNodeEnumerate()
        {
            await InitializeMcpServer();
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            EnumerationRequest query = new EnumerationRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 10 };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("node_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertTrue(enumResult!.Success, "Enumeration should succeed");
        }

        private static async Task TestMcpNodeReadAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            string result = await CallMcpToolAsync<string>("node_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? nodesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(nodesEnvelope == null || nodesEnvelope.TotalRecords >= nodesEnvelope.Objects.Count, "nodes envelope TotalRecords should cover returned objects");
            List<Node>? nodes = nodesEnvelope?.Objects;
            AssertNotNull(nodes, "Nodes list should not be null");
        }

        private static async Task TestMcpNodeReadAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            string result = await CallMcpToolAsync<string>("node_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? nodesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(nodesEnvelope == null || nodesEnvelope.TotalRecords >= nodesEnvelope.Objects.Count, "nodes envelope TotalRecords should cover returned objects");
            List<Node>? nodes = nodesEnvelope?.Objects;
            AssertNotNull(nodes, "Nodes list should not be null");
        }

        private static async Task TestMcpNodeReadMostConnected()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();
            if (_McpTestEdgeGuid == Guid.Empty)
                await TestMcpEdgeCreate();

            string result = await CallMcpToolAsync<string>("node_readmostconnected", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? nodesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(nodesEnvelope == null || nodesEnvelope.TotalRecords >= nodesEnvelope.Objects.Count, "nodes envelope TotalRecords should cover returned objects");
            List<Node>? nodes = nodesEnvelope?.Objects;
            AssertNotNull(nodes, "Nodes list should not be null");
        }

        private static async Task TestMcpNodeReadLeastConnected()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            string result = await CallMcpToolAsync<string>("node_readleastconnected", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Node>? nodesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Node>>(result);
            AssertTrue(nodesEnvelope == null || nodesEnvelope.TotalRecords >= nodesEnvelope.Objects.Count, "nodes envelope TotalRecords should cover returned objects");
            List<Node>? nodes = nodesEnvelope?.Objects;
            AssertNotNull(nodes, "Nodes list should not be null");
        }

        private static async Task TestMcpNodeDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            string existsResult = await CallMcpToolAsync<string>("node_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertTrue(existsResult == "true", "Node should exist before deletion");

            bool result = await CallMcpToolAsync<bool>("node_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(result, "node/deleteallintenant should return true");

            string existsAfterResult = await CallMcpToolAsync<string>("node_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertTrue(existsAfterResult == "false", "Node should not exist after deletion");

            _McpTestNode1Guid = Guid.Empty;
            _McpTestNode2Guid = Guid.Empty;
            _McpTestEdgeGuid = Guid.Empty;
        }

        private static async Task TestMcpEdgeCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }
            if (_McpTestNode2Guid == Guid.Empty)
            {
                string result = await CallMcpToolAsync<string>("node_create", new
                {
                    tenantGuid = _McpTestTenantGuid.ToString(),
                    graphGuid = _McpTestGraphGuid.ToString(),
                    name = "MCP Test Node 2"
                });
                Node? node2 = _McpSerializer.DeserializeJson<Node>(result);
                if (node2 != null)
                {
                    _McpTestNode2Guid = node2.GUID;
                }
            }

            Edge edge = new Edge
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                From = _McpTestNode1Guid,
                To = _McpTestNode2Guid,
                Name = "MCP Test Edge"
            };
            string edgeJson = _McpSerializer.SerializeJson(edge, false);
            string result2 = await CallMcpToolAsync<string>("edge_create", new { edge = edgeJson });
            AssertNotNull(result2, "Result should not be null");
            AssertFalse(result2 == "null", "Result should not be null string");

            Edge? created = _McpSerializer.DeserializeJson<Edge>(result2);
            AssertNotNull(created, "Deserialized edge should not be null");
            AssertNotEmpty(created!.GUID, "Edge GUID");
            AssertEqual("MCP Test Edge", created.Name, "Edge name");
            _McpTestEdgeGuid = created.GUID;
        }

        private static async Task TestMcpEdgeGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_get", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Edge? edge = _McpSerializer.DeserializeJson<Edge>(result);
            AssertNotNull(edge, "Deserialized edge should not be null");
            AssertEqual(_McpTestEdgeGuid, edge!.GUID, "Edge GUID");
        }

        private static async Task TestMcpEdgeAll()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_all", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
            AssertTrue(edges!.Count > 0, "Should have at least one edge");
        }

        private static async Task TestMcpEdgeUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            Edge updated = new Edge
            {
                GUID = _McpTestEdgeGuid,
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                From = _McpTestNode1Guid,
                To = _McpTestNode2Guid,
                Name = "Updated MCP Edge"
            };
            string edgeJson = _McpSerializer.SerializeJson(updated, false);
            string result = await CallMcpToolAsync<string>("edge_update", new { edge = edgeJson });
            AssertNotNull(result, "Result should not be null");

            Edge? edge = _McpSerializer.DeserializeJson<Edge>(result);
            AssertNotNull(edge, "Deserialized edge should not be null");
            AssertEqual("Updated MCP Edge", edge!.Name, "Updated edge name");
        }

        private static async Task TestMcpEdgeEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            EnumerationRequest query = new EnumerationRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 10 };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("edge_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertTrue(enumResult!.Success, "Enumeration should succeed");
        }

        private static async Task TestMcpEdgeExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
            AssertTrue(result == "true", "Edge should exist");
        }

        private static async Task TestMcpEdgeGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_getmany", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuids = new[] { _McpTestEdgeGuid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
            AssertTrue(edges!.Count > 0, "Should have at least one edge");
            AssertEqual(_McpTestEdgeGuid, edges[0].GUID, "Edge GUID");
        }

        private static async Task TestMcpEdgeCreateMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty || _McpTestNode2Guid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            List<Edge> edges = new List<Edge>
            {
                new Edge { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, From = _McpTestNode1Guid, To = _McpTestNode2Guid, Name = "MCP Test Edge Many 1" },
                new Edge { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, From = _McpTestNode2Guid, To = _McpTestNode1Guid, Name = "MCP Test Edge Many 2" }
            };
            string edgesJson = _McpSerializer.SerializeJson(edges, false);
            string result = await CallMcpToolAsync<string>("edge_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edges = edgesJson });
            AssertNotNull(result, "Result should not be null");

            List<Edge>? created = _McpSerializer.DeserializeJson<List<Edge>>(result);
            AssertNotNull(created, "Created edges list should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 edges");
        }

        private static async Task TestMcpEdgeNodeEdges()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_nodeedges", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
        }

        private static async Task TestMcpEdgeFromNode()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_fromnode", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
        }

        private static async Task TestMcpEdgeToNode()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode2Guid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_tonode", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode2Guid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
        }

        private static async Task TestMcpEdgeBetweenNodes()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode1Guid == Guid.Empty || _McpTestNode2Guid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_betweennodes", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), fromNodeGuid = _McpTestNode1Guid.ToString(), toNodeGuid = _McpTestNode2Guid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
        }

        private static async Task TestMcpEdgeSearch()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            SearchRequest req = new SearchRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 10 };
            string reqJson = _McpSerializer.SerializeJson(req, false);
            string result = await CallMcpToolAsync<string>("edge_search", new { request = reqJson });
            AssertNotNull(result, "Result should not be null");

            SearchResult? searchResult = _McpSerializer.DeserializeJson<SearchResult>(result);
            AssertNotNull(searchResult, "Search result should not be null");
        }

        private static async Task TestMcpEdgeReadFirst()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            SearchRequest req = new SearchRequest { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, MaxResults = 1 };
            string reqJson = _McpSerializer.SerializeJson(req, false);
            string result = await CallMcpToolAsync<string>("edge_readfirst", new { request = reqJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            Edge? edge = _McpSerializer.DeserializeJson<Edge>(result);
            AssertNotNull(edge, "Edge should not be null");
        }

        private static async Task TestMcpEdgeDeleteAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            // Verify edge exists before deletion
            string existsResult = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(existsResult == "true", "Edge should exist before deletion");

            // Delete all edges in graph
            bool result = await CallMcpToolAsync<bool>("edge_deleteallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "edge/deleteallingraph should return true");

            // Verify edge no longer exists
            string existsAfterResult = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(existsAfterResult == "false", "Edge should not exist after deletion");

            _McpTestEdgeGuid = Guid.Empty;
        }

        private static async Task TestMcpEdgeReadAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
            AssertTrue(edges!.Count >= 0, "Should return a list of edges");
        }

        private static async Task TestMcpEdgeReadAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            string result = await CallMcpToolAsync<string>("edge_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<Edge>? edgesEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<Edge>>(result);
            AssertTrue(edgesEnvelope == null || edgesEnvelope.TotalRecords >= edgesEnvelope.Objects.Count, "edges envelope TotalRecords should cover returned objects");
            List<Edge>? edges = edgesEnvelope?.Objects;
            AssertNotNull(edges, "Edges list should not be null");
            AssertTrue(edges!.Count >= 0, "Should return a list of edges");
        }

        private static async Task TestMcpEdgeDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            // Verify edge exists before deletion
            string existsResult = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(existsResult == "true", "Edge should exist before deletion");

            // Delete all edges in tenant
            bool result = await CallMcpToolAsync<bool>("edge_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(result, "edge/deleteallintenant should return true");

            // Verify edge no longer exists
            string existsAfterResult = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(existsAfterResult == "false", "Edge should not exist after deletion");

            _McpTestEdgeGuid = Guid.Empty;
        }

        private static async Task TestMcpEdgeDeleteNodeEdgesMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty || _McpTestNode2Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            // Verify edge exists before deletion
            string existsResult = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(existsResult == "true", "Edge should exist before deletion");

            // Delete edges for nodes
            bool result = await CallMcpToolAsync<bool>("edge_deletenodeedgesmany", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuids = new[] { _McpTestNode1Guid.ToString(), _McpTestNode2Guid.ToString() } });
            AssertTrue(result, "edge/deletenodeedgesmany should return true");

            // Verify edge no longer exists
            string existsAfterResult = await CallMcpToolAsync<string>("edge_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(existsAfterResult == "false", "Edge should not exist after deletion");

            _McpTestEdgeGuid = Guid.Empty;
        }

        private static async Task TestMcpLabelCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            LabelMetadata label = new LabelMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                Label = "MCP Test Label"
            };
            string labelJson = _McpSerializer.SerializeJson(label, false);
            string result = await CallMcpToolAsync<string>("label_create", new { label = labelJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            LabelMetadata? created = _McpSerializer.DeserializeJson<LabelMetadata>(result);
            AssertNotNull(created, "Deserialized label should not be null");
            AssertNotEmpty(created!.GUID, "Label GUID");
            AssertEqual("MCP Test Label", created.Label, "Label name");
            _McpTestLabelGuid = created.GUID;
        }

        private static async Task TestMcpLabelGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string result = await CallMcpToolAsync<string>("label_get", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuid = _McpTestLabelGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            LabelMetadata? label = _McpSerializer.DeserializeJson<LabelMetadata>(result);
            AssertNotNull(label, "Deserialized label should not be null");
            AssertEqual(_McpTestLabelGuid, label!.GUID, "Label GUID");
        }

        private static async Task TestMcpLabelAll()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            string result = await CallMcpToolAsync<string>("label_all", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
        }

        private static async Task TestMcpLabelUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string getResult = await CallMcpToolAsync<string>("label_get", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuid = _McpTestLabelGuid.ToString() });
            LabelMetadata? label = _McpSerializer.DeserializeJson<LabelMetadata>(getResult);
            AssertNotNull(label, "Label should not be null");

            label!.Label = "Updated MCP Label";
            string labelJson = _McpSerializer.SerializeJson(label, false);
            string result = await CallMcpToolAsync<string>("label_update", new { label = labelJson });
            AssertNotNull(result, "Result should not be null");

            LabelMetadata? updated = _McpSerializer.DeserializeJson<LabelMetadata>(result);
            AssertNotNull(updated, "Deserialized label should not be null");
            AssertEqual("Updated MCP Label", updated!.Label, "Updated label name");
        }

        private static async Task TestMcpLabelEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            EnumerationRequest query = new EnumerationRequest
            {
                TenantGUID = _McpTestTenantGuid,
                MaxResults = 10
            };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("label_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? enumerationResult = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertNotNull(enumerationResult, "Enumeration result should not be null");
        }

        private static async Task TestMcpLabelExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string result = await CallMcpToolAsync<string>("label_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuid = _McpTestLabelGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result.ToLower() == "true", "Label should exist");
        }

        private static async Task TestMcpLabelGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string result = await CallMcpToolAsync<string>("label_getmany", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuids = new[] { _McpTestLabelGuid.ToString() } });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
            AssertTrue(labels!.Count > 0, "Should have at least one label");
            AssertEqual(_McpTestLabelGuid, labels[0].GUID, "Label GUID");
        }

        private static async Task TestMcpLabelCreateMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            List<LabelMetadata> labels = new List<LabelMetadata>
            {
                new LabelMetadata { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, Label = "MCP Test Label 1" },
                new LabelMetadata { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, Label = "MCP Test Label 2" }
            };
            string labelsJson = _McpSerializer.SerializeJson(labels, false);
            string result = await CallMcpToolAsync<string>("label_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), labels = labelsJson });
            AssertNotNull(result, "Result should not be null");

            List<LabelMetadata>? created = _McpSerializer.DeserializeJson<List<LabelMetadata>>(result);
            AssertNotNull(created, "Created labels list should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 labels");
        }

        private static async Task TestMcpLabelDeleteMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            List<LabelMetadata> labels = new List<LabelMetadata>
            {
                new LabelMetadata { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, Label = "MCP Test Label Delete 1" },
                new LabelMetadata { TenantGUID = _McpTestTenantGuid, GraphGUID = _McpTestGraphGuid, Label = "MCP Test Label Delete 2" }
            };
            string labelsJson = _McpSerializer.SerializeJson(labels, false);
            string createResult = await CallMcpToolAsync<string>("label_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), labels = labelsJson });
            List<LabelMetadata>? created = _McpSerializer.DeserializeJson<List<LabelMetadata>>(createResult);
            AssertNotNull(created, "Created labels should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 labels");

            List<Guid> guidsToDelete = created.Select(l => l.GUID).ToList();
            bool deleteResult = await CallMcpToolAsync<bool>("label_deletemany", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuids = guidsToDelete.Select(g => g.ToString()).ToArray() });
            AssertTrue(deleteResult, "DeleteMany should return true");
        }

        private static async Task TestMcpLabelDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            bool result = await CallMcpToolAsync<bool>("label_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuid = _McpTestLabelGuid.ToString() });
            AssertTrue(result, "Delete should return true");
            _McpTestLabelGuid = Guid.Empty;
        }

        private static async Task TestMcpLabelReadAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string result = await CallMcpToolAsync<string>("label_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
            AssertTrue(labels!.Count >= 0, "Labels list should be returned");
        }

        private static async Task TestMcpLabelReadAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string result = await CallMcpToolAsync<string>("label_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
            AssertTrue(labels!.Count >= 0, "Labels list should be returned");
        }

        private static async Task TestMcpLabelReadManyGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            string result = await CallMcpToolAsync<string>("label_readmanygraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
        }

        private static async Task TestMcpLabelReadManyNode()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            LabelMetadata nodeLabel = new LabelMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Label = "Node Label"
            };
            string nodeLabelJson = _McpSerializer.SerializeJson(nodeLabel, false);
            await CallMcpToolAsync<string>("label_create", new { label = nodeLabelJson });

            string result = await CallMcpToolAsync<string>("label_readmanynode", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
            AssertTrue(labels!.Any(l => l.NodeGUID == _McpTestNode1Guid), "Node labels should be returned");
        }

        private static async Task TestMcpLabelReadManyEdge()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            LabelMetadata edgeLabel = new LabelMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                EdgeGUID = _McpTestEdgeGuid,
                Label = "Edge Label"
            };
            string edgeLabelJson = _McpSerializer.SerializeJson(edgeLabel, false);
            await CallMcpToolAsync<string>("label_create", new { label = edgeLabelJson });

            string result = await CallMcpToolAsync<string>("label_readmanyedge", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(result);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertNotNull(labels, "Labels list should not be null");
            AssertTrue(labels!.Any(l => l.EdgeGUID == _McpTestEdgeGuid), "Edge labels should be returned");
        }

        private static async Task TestMcpLabelDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            bool result = await CallMcpToolAsync<bool>("label_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(result, "Delete should return true");

            string existsResult = await CallMcpToolAsync<string>("label_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), labelGuid = _McpTestLabelGuid.ToString() });
            AssertEqual("false", existsResult, "Label should not exist after deletion");
            _McpTestLabelGuid = Guid.Empty;
        }

        private static async Task TestMcpLabelDeleteAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestLabelGuid == Guid.Empty)
            {
                await TestMcpLabelCreate();
            }

            bool result = await CallMcpToolAsync<bool>("label_deleteallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "Delete should return true");

            string readResult = await CallMcpToolAsync<string>("label_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(readResult);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertTrue(labels == null || labels.Count == 0, "Graph labels should be removed");
            _McpTestLabelGuid = Guid.Empty;
        }

        private static async Task TestMcpLabelDeleteGraphLabels()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            await TestMcpLabelCreate();

            bool result = await CallMcpToolAsync<bool>("label_deletegraphlabels", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "Delete should return true");

            string readResult = await CallMcpToolAsync<string>("label_readmanygraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(readResult);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertTrue(labels == null || labels.Count == 0, "Graph labels should be removed");
            _McpTestLabelGuid = Guid.Empty;
        }

        private static async Task TestMcpLabelDeleteNodeLabels()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            LabelMetadata nodeLabel = new LabelMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Label = "Node Label Delete"
            };
            string nodeLabelJson = _McpSerializer.SerializeJson(nodeLabel, false);
            await CallMcpToolAsync<string>("label_create", new { label = nodeLabelJson });

            bool result = await CallMcpToolAsync<bool>("label_deletenodelabels", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertTrue(result, "Delete should return true");

            string readResult = await CallMcpToolAsync<string>("label_readmanynode", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(readResult);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertTrue(labels == null || labels.Count == 0, "Node labels should be removed");
        }

        private static async Task TestMcpLabelDeleteEdgeLabels()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            LabelMetadata edgeLabel = new LabelMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                EdgeGUID = _McpTestEdgeGuid,
                Label = "Edge Label Delete"
            };
            string edgeLabelJson = _McpSerializer.SerializeJson(edgeLabel, false);
            await CallMcpToolAsync<string>("label_create", new { label = edgeLabelJson });

            bool result = await CallMcpToolAsync<bool>("label_deleteedgelabels", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(result, "Delete should return true");

            string readResult = await CallMcpToolAsync<string>("label_readmanyedge", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            EnumerationResult<LabelMetadata>? labelsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<LabelMetadata>>(readResult);
            AssertTrue(labelsEnvelope == null || labelsEnvelope.TotalRecords >= labelsEnvelope.Objects.Count, "labels envelope TotalRecords should cover returned objects");
            List<LabelMetadata>? labels = labelsEnvelope?.Objects;
            AssertTrue(labels == null || labels.Count == 0, "Edge labels should be removed");
        }

        private static async Task TestMcpTagCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();

            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();

            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            TagMetadata tag = new TagMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Key = "MCP Test Tag Key",
                Value = "MCP Test Tag Value"
            };
            string tagJson = _McpSerializer.SerializeJson(tag, false);
            string result = await CallMcpToolAsync<string>("tag_create", new { tag = tagJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            TagMetadata? created = _McpSerializer.DeserializeJson<TagMetadata>(result);
            AssertNotNull(created, "Deserialized tag should not be null");
            AssertNotEmpty(created!.GUID, "Tag GUID");
            AssertEqual("MCP Test Tag Key", created.Key, "Tag key");
            AssertEqual("MCP Test Tag Value", created.Value, "Tag value");
            _McpTestTagGuid = created.GUID;
        }

        private static async Task TestMcpTagGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
                await TestMcpTagCreate();

            string result = await CallMcpToolAsync<string>("tag_get", new { tenantGuid = _McpTestTenantGuid.ToString(), tagGuid = _McpTestTagGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            TagMetadata? tag = _McpSerializer.DeserializeJson<TagMetadata>(result);
            AssertNotNull(tag, "Deserialized tag should not be null");
            AssertEqual(_McpTestTagGuid, tag!.GUID, "Tag GUID");
        }

        private static async Task TestMcpTagReadMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
            {
                await TestMcpTagCreate();
            }

            string result = await CallMcpToolAsync<string>("tag_readmany", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                order = "CreatedDescending",
                skip = 0
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
            AssertTrue(tags!.Count >= 1, "Should have at least 1 tag");
        }

        private static async Task TestMcpTagUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
                await TestMcpTagCreate();

            TagMetadata tag = new TagMetadata
            {
                GUID = _McpTestTagGuid,
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Key = "MCP Test Tag Key Updated",
                Value = "MCP Test Tag Value Updated"
            };
            string tagJson = _McpSerializer.SerializeJson(tag, false);
            string result = await CallMcpToolAsync<string>("tag_update", new { tag = tagJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            TagMetadata? updated = _McpSerializer.DeserializeJson<TagMetadata>(result);
            AssertNotNull(updated, "Deserialized tag should not be null");
            AssertEqual("MCP Test Tag Key Updated", updated!.Key, "Tag key");
            AssertEqual("MCP Test Tag Value Updated", updated.Value, "Tag value");
        }

        private static async Task TestMcpTagEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
                await TestMcpTagCreate();

            EnumerationRequest query = new EnumerationRequest
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                MaxResults = 10
            };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("tag_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertNotNull(enumResult!.Objects, "Results should not be null");
        }

        private static async Task TestMcpTagExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
                await TestMcpTagCreate();

            string result = await CallMcpToolAsync<string>("tag_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), tagGuid = _McpTestTagGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result.ToLower() == "true", "Tag should exist");
        }

        private static async Task TestMcpTagGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
                await TestMcpTagCreate();

            string result = await CallMcpToolAsync<string>("tag_getmany", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                tagGuids = new[] { _McpTestTagGuid.ToString() }
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
            AssertTrue(tags!.Count >= 1, "Should have at least 1 tag");
            AssertEqual(_McpTestTagGuid, tags[0].GUID, "Tag GUID");
        }

        private static async Task TestMcpTagCreateMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();

            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();

            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            List<TagMetadata> tags = new List<TagMetadata>
            {
                new TagMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Key = "MCP Test Tag Key 1",
                    Value = "MCP Test Tag Value 1"
                },
                new TagMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Key = "MCP Test Tag Key 2",
                    Value = "MCP Test Tag Value 2"
                }
            };
            string tagsJson = _McpSerializer.SerializeJson(tags, false);
            string result = await CallMcpToolAsync<string>("tag_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), tags = tagsJson });
            AssertNotNull(result, "Result should not be null");

            List<TagMetadata>? created = _McpSerializer.DeserializeJson<List<TagMetadata>>(result);
            AssertNotNull(created, "Created tags should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 tags");

            List<Guid> guidsToDelete = created.Select(t => t.GUID).ToList();
            bool deleteManyResult = await CallMcpToolAsync<bool>("tag_deletemany", new { tenantGuid = _McpTestTenantGuid.ToString(), tagGuids = guidsToDelete.Select(g => g.ToString()).ToArray() });
            AssertTrue(deleteManyResult, "tag/deletemany should return true");
        }

        private static async Task TestMcpTagDeleteMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();

            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();

            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            List<TagMetadata> tags = new List<TagMetadata>
            {
                new TagMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Key = "MCP Test Tag Key Delete 1",
                    Value = "MCP Test Tag Value Delete 1"
                },
                new TagMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Key = "MCP Test Tag Key Delete 2",
                    Value = "MCP Test Tag Value Delete 2"
                }
            };
            string tagsJson = _McpSerializer.SerializeJson(tags, false);
            string createResult = await CallMcpToolAsync<string>("tag_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), tags = tagsJson });
            List<TagMetadata>? created = _McpSerializer.DeserializeJson<List<TagMetadata>>(createResult);
            AssertNotNull(created, "Created tags should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 tags");

            List<Guid> guidsToDelete = created.Select(t => t.GUID).ToList();
            bool deleteManyResult = await CallMcpToolAsync<bool>("tag_deletemany", new { tenantGuid = _McpTestTenantGuid.ToString(), tagGuids = guidsToDelete.Select(g => g.ToString()).ToArray() });
            AssertTrue(deleteManyResult, "tag/deletemany should return true");
        }

        private static async Task TestMcpTagDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTagGuid == Guid.Empty)
                await TestMcpTagCreate();

            bool result = await CallMcpToolAsync<bool>("tag_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), tagGuid = _McpTestTagGuid.ToString() });
            AssertTrue(result, "tag/delete should return true");
            _McpTestTagGuid = Guid.Empty;
        }

        private static async Task TestMcpTagReadAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();
            await TestMcpTagCreate();

            string result = await CallMcpToolAsync<string>("tag_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
        }

        private static async Task TestMcpTagReadAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            await TestMcpTagCreate();

            string result = await CallMcpToolAsync<string>("tag_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
        }

        private static async Task TestMcpTagReadManyGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            await TestMcpTagCreate();

            string result = await CallMcpToolAsync<string>("tag_readmanygraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
        }

        private static async Task TestMcpTagReadManyNode()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            TagMetadata nodeTag = new TagMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Key = "NodeTagKey",
                Value = "NodeTagValue"
            };
            string nodeTagJson = _McpSerializer.SerializeJson(nodeTag, false);
            await CallMcpToolAsync<string>("tag_create", new { tag = nodeTagJson });

            string result = await CallMcpToolAsync<string>("tag_readmanynode", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
            AssertTrue(tags!.Any(t => t.NodeGUID == _McpTestNode1Guid), "Node tags should include created tag");
        }

        private static async Task TestMcpTagReadManyEdge()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
                await TestMcpEdgeCreate();

            TagMetadata edgeTag = new TagMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                EdgeGUID = _McpTestEdgeGuid,
                Key = "EdgeTagKey",
                Value = "EdgeTagValue"
            };
            string edgeTagJson = _McpSerializer.SerializeJson(edgeTag, false);
            await CallMcpToolAsync<string>("tag_create", new { tag = edgeTagJson });

            string result = await CallMcpToolAsync<string>("tag_readmanyedge", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(result);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertNotNull(tags, "Tags list should not be null");
            AssertTrue(tags!.Any(t => t.EdgeGUID == _McpTestEdgeGuid), "Edge tags should include created tag");
        }

        private static async Task TestMcpTagDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();
            await TestMcpTagCreate();

            bool result = await CallMcpToolAsync<bool>("tag_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(result, "tag/deleteallintenant should return true");

            string readResult = await CallMcpToolAsync<string>("tag_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(readResult);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertTrue(tags == null || tags.Count == 0, "Tags should be removed");
            _McpTestTagGuid = Guid.Empty;
        }

        private static async Task TestMcpTagDeleteAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
                await TestMcpTenantCreate();
            if (_McpTestGraphGuid == Guid.Empty)
                await TestMcpGraphCreate();
            await TestMcpTagCreate();

            bool result = await CallMcpToolAsync<bool>("tag_deleteallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "tag/deleteallingraph should return true");

            string readResult = await CallMcpToolAsync<string>("tag_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(readResult);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertTrue(tags == null || tags.Count == 0, "Graph tags should be removed");
            _McpTestTagGuid = Guid.Empty;
        }

        private static async Task TestMcpTagDeleteGraphTags()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            await TestMcpTagCreate();

            bool result = await CallMcpToolAsync<bool>("tag_deletegraphlabels", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "tag/deletegraphlabels should return true");

            string readResult = await CallMcpToolAsync<string>("tag_readmanygraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(readResult);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertTrue(tags == null || tags.Count == 0, "Graph tags should be removed");
            _McpTestTagGuid = Guid.Empty;
        }

        private static async Task TestMcpTagDeleteNodeTags()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode1Guid == Guid.Empty)
                await TestMcpNodeCreate();

            TagMetadata nodeTag = new TagMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Key = "NodeTagDeleteKey",
                Value = "NodeTagDeleteValue"
            };
            string nodeTagJson = _McpSerializer.SerializeJson(nodeTag, false);
            await CallMcpToolAsync<string>("tag_create", new { tag = nodeTagJson });

            bool result = await CallMcpToolAsync<bool>("tag_deletenodelabels", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            AssertTrue(result, "tag/deletenodelabels should return true");

            string readResult = await CallMcpToolAsync<string>("tag_readmanynode", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), nodeGuid = _McpTestNode1Guid.ToString() });
            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(readResult);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertTrue(tags == null || tags.Count == 0, "Node tags should be removed");
        }

        private static async Task TestMcpTagDeleteEdgeTags()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
                await TestMcpEdgeCreate();

            TagMetadata edgeTag = new TagMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                EdgeGUID = _McpTestEdgeGuid,
                Key = "EdgeTagDeleteKey",
                Value = "EdgeTagDeleteValue"
            };
            string edgeTagJson = _McpSerializer.SerializeJson(edgeTag, false);
            await CallMcpToolAsync<string>("tag_create", new { tag = edgeTagJson });

            bool result = await CallMcpToolAsync<bool>("tag_deleteedgetags", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            AssertTrue(result, "tag/deleteedgetags should return true");

            string readResult = await CallMcpToolAsync<string>("tag_readmanyedge", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString(), edgeGuid = _McpTestEdgeGuid.ToString() });
            EnumerationResult<TagMetadata>? tagsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<TagMetadata>>(readResult);
            AssertTrue(tagsEnvelope == null || tagsEnvelope.TotalRecords >= tagsEnvelope.Objects.Count, "tags envelope TotalRecords should cover returned objects");
            List<TagMetadata>? tags = tagsEnvelope?.Objects;
            AssertTrue(tags == null || tags.Count == 0, "Edge tags should be removed");
        }

        private static async Task TestMcpVectorCreate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            VectorMetadata vector = new VectorMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Model = "test-model",
                Dimensionality = 3,
                Content = "MCP Test Vector Content",
                Vectors = new List<float> { 0.1f, 0.2f, 0.3f }
            };
            string vectorJson = _McpSerializer.SerializeJson(vector, false);
            string result = await CallMcpToolAsync<string>("vector_create", new { vector = vectorJson });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            VectorMetadata? created = _McpSerializer.DeserializeJson<VectorMetadata>(result);
            AssertNotNull(created, "Deserialized vector should not be null");
            AssertNotEmpty(created!.GUID, "Vector GUID");
            AssertEqual("MCP Test Vector Content", created.Content, "Vector content");
            _McpTestVectorGuid = created.GUID;

            VectorMetadata graphVector = new VectorMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                Model = "mcp-graph-model",
                Dimensionality = 3,
                Content = "MCP Graph Vector Content",
                Vectors = new List<float> { 0.7f, 0.8f, 0.9f }
            };
            string graphVectorJson = _McpSerializer.SerializeJson(graphVector, false);
            string graphResult = await CallMcpToolAsync<string>("vector_create", new { vector = graphVectorJson });
            AssertNotNull(graphResult, "MCP graph vector create result should not be null");
        }

        private static async Task TestMcpVectorGet()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_get", new { tenantGuid = _McpTestTenantGuid.ToString(), vectorGuid = _McpTestVectorGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertFalse(result == "null", "Result should not be null string");

            VectorMetadata? vector = _McpSerializer.DeserializeJson<VectorMetadata>(result);
            AssertNotNull(vector, "Deserialized vector should not be null");
            AssertEqual(_McpTestVectorGuid, vector!.GUID, "Vector GUID");
        }

        private static async Task TestMcpVectorAll()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_all", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
        }

        private static async Task TestMcpVectorReadAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_readallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
            AssertTrue(vectors!.Count >= 1, "Should return at least one vector");
        }

        private static async Task TestMcpVectorReadAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
        }

        private static async Task TestMcpVectorReadManyGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_readmanygraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
        }

        private static async Task TestMcpVectorReadManyNode()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>(
                "vector_readmanynode",
                new
                {
                    tenantGuid = _McpTestTenantGuid.ToString(),
                    graphGuid = _McpTestGraphGuid.ToString(),
                    nodeGuid = _McpTestNode1Guid.ToString()
                });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
            AssertTrue(vectors!.Any(v => v.NodeGUID == _McpTestNode1Guid), "Should include node vectors");
        }

        private static async Task TestMcpVectorReadManyEdge()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            VectorMetadata edgeVector = new VectorMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                EdgeGUID = _McpTestEdgeGuid,
                Model = "edge-vector",
                Dimensionality = 3,
                Content = "Edge Vector Content",
                Vectors = new List<float> { 0.1f, 0.2f, 0.3f }
            };
            string edgeVectorJson = _McpSerializer.SerializeJson(edgeVector, false);
            await CallMcpToolAsync<string>("vector_create", new { vector = edgeVectorJson });

            string result = await CallMcpToolAsync<string>(
                "vector_readmanyedge",
                new
                {
                    tenantGuid = _McpTestTenantGuid.ToString(),
                    graphGuid = _McpTestGraphGuid.ToString(),
                    edgeGuid = _McpTestEdgeGuid.ToString()
                });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
            AssertTrue(vectors!.Any(v => v.EdgeGUID == _McpTestEdgeGuid), "Should include edge vectors");
        }

        private static async Task TestMcpVectorUpdate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string getResult = await CallMcpToolAsync<string>("vector_get", new { tenantGuid = _McpTestTenantGuid.ToString(), vectorGuid = _McpTestVectorGuid.ToString() });
            VectorMetadata? vector = _McpSerializer.DeserializeJson<VectorMetadata>(getResult);
            AssertNotNull(vector, "Vector should not be null");

            vector!.Content = "Updated MCP Vector Content";
            string vectorJson = _McpSerializer.SerializeJson(vector, false);
            string result = await CallMcpToolAsync<string>("vector_update", new { vector = vectorJson });
            AssertNotNull(result, "Result should not be null");

            VectorMetadata? updated = _McpSerializer.DeserializeJson<VectorMetadata>(result);
            AssertNotNull(updated, "Deserialized vector should not be null");
            AssertEqual("Updated MCP Vector Content", updated!.Content, "Updated vector content");
        }

        private static async Task TestMcpVectorEnumerate()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            EnumerationRequest query = new EnumerationRequest
            {
                TenantGUID = _McpTestTenantGuid,
                MaxResults = 10
            };
            string queryJson = _McpSerializer.SerializeJson(query, false);
            string result = await CallMcpToolAsync<string>("vector_enumerate", new { query = queryJson });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? enumResult = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertNotNull(enumResult, "Enumeration result should not be null");
            AssertNotNull(enumResult!.Objects, "Objects should not be null");
        }

        private static async Task TestMcpVectorExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_exists", new { tenantGuid = _McpTestTenantGuid.ToString(), vectorGuid = _McpTestVectorGuid.ToString() });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result.ToLower() == "true", "Vector should exist");
        }

        private static async Task TestMcpVectorGetMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            string result = await CallMcpToolAsync<string>("vector_getmany", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                vectorGuids = new[] { _McpTestVectorGuid.ToString() }
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(result);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertNotNull(vectors, "Vectors list should not be null");
            AssertTrue(vectors!.Count >= 1, "Should have at least 1 vector");
            AssertEqual(_McpTestVectorGuid, vectors[0].GUID, "Vector GUID");
        }

        private static async Task TestMcpVectorCreateMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            List<VectorMetadata> vectors = new List<VectorMetadata>
            {
                new VectorMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Model = "test-model-1",
                    Dimensionality = 3,
                    Content = "MCP Test Vector Content 1",
                    Vectors = new List<float> { 0.1f, 0.2f, 0.3f }
                },
                new VectorMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Model = "test-model-2",
                    Dimensionality = 3,
                    Content = "MCP Test Vector Content 2",
                    Vectors = new List<float> { 0.4f, 0.5f, 0.6f }
                }
            };
            string vectorsJson = _McpSerializer.SerializeJson(vectors, false);
            string result = await CallMcpToolAsync<string>("vector_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), vectors = vectorsJson });
            AssertNotNull(result, "Result should not be null");

            List<VectorMetadata>? created = _McpSerializer.DeserializeJson<List<VectorMetadata>>(result);
            AssertNotNull(created, "Created vectors should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 vectors");

            List<Guid> guidsToDelete = created.Select(v => v.GUID).ToList();
            bool deleteManyResult = await CallMcpToolAsync<bool>("vector_deletemany", new { tenantGuid = _McpTestTenantGuid.ToString(), vectorGuids = guidsToDelete.Select(g => g.ToString()).ToArray() });
            AssertTrue(deleteManyResult, "vector/deletemany should return true");
        }

        private static async Task TestMcpVectorDeleteMany()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }

            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            List<VectorMetadata> vectors = new List<VectorMetadata>
            {
                new VectorMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Model = "test-model-delete-1",
                    Dimensionality = 3,
                    Content = "MCP Test Vector Content Delete 1",
                    Vectors = new List<float> { 0.1f, 0.2f, 0.3f }
                },
                new VectorMetadata
                {
                    TenantGUID = _McpTestTenantGuid,
                    GraphGUID = _McpTestGraphGuid,
                    NodeGUID = _McpTestNode1Guid,
                    Model = "test-model-delete-2",
                    Dimensionality = 3,
                    Content = "MCP Test Vector Content Delete 2",
                    Vectors = new List<float> { 0.4f, 0.5f, 0.6f }
                }
            };
            string vectorsJson = _McpSerializer.SerializeJson(vectors, false);
            string createResult = await CallMcpToolAsync<string>("vector_createmany", new { tenantGuid = _McpTestTenantGuid.ToString(), vectors = vectorsJson });
            List<VectorMetadata>? created = _McpSerializer.DeserializeJson<List<VectorMetadata>>(createResult);
            AssertNotNull(created, "Created vectors should not be null");
            AssertTrue(created!.Count == 2, "Should have created 2 vectors");

            List<Guid> guidsToDelete = created.Select(v => v.GUID).ToList();
            bool deleteManyResult = await CallMcpToolAsync<bool>("vector_deletemany", new { tenantGuid = _McpTestTenantGuid.ToString(), vectorGuids = guidsToDelete.Select(g => g.ToString()).ToArray() });
            AssertTrue(deleteManyResult, "vector/deletemany should return true");
        }

        private static async Task TestMcpVectorSearch()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            VectorSearchRequest searchRequest = new VectorSearchRequest
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                Domain = VectorSearchDomainEnum.Node,
                SearchType = VectorSearchTypeEnum.CosineSimilarity,
                TopK = 10,
                Embeddings = new List<float> { 0.1f, 0.2f, 0.3f }
            };
            string searchRequestJson = _McpSerializer.SerializeJson(searchRequest, false);
            string result = await CallMcpToolAsync<string>("vector_search", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                searchRequest = searchRequestJson
            });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<VectorSearchResult>? resultsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorSearchResult>>(result);
            AssertTrue(resultsEnvelope == null || resultsEnvelope.TotalRecords >= resultsEnvelope.Objects.Count, "results envelope TotalRecords should cover returned objects");
            List<VectorSearchResult>? results = resultsEnvelope?.Objects;
            AssertNotNull(results, "Search results should not be null");
        }

        private static async Task TestMcpVectorDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            bool result = await CallMcpToolAsync<bool>("vector_delete", new { tenantGuid = _McpTestTenantGuid.ToString(), vectorGuid = _McpTestVectorGuid.ToString() });
            AssertTrue(result, "vector/delete should return true");
            _McpTestVectorGuid = Guid.Empty;
        }

        private static async Task TestMcpVectorDeleteAllInTenant()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            bool result = await CallMcpToolAsync<bool>("vector_deleteallintenant", new { tenantGuid = _McpTestTenantGuid.ToString() });
            AssertTrue(result, "vector/deleteallintenant should return true");

            string readResult = await CallMcpToolAsync<string>("vector_all", new { tenantGuid = _McpTestTenantGuid.ToString() });
            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(readResult);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertTrue(vectors == null || vectors.Count == 0, "Tenant vectors should be removed");
            _McpTestVectorGuid = Guid.Empty;
        }

        private static async Task TestMcpVectorDeleteAllInGraph()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestVectorGuid == Guid.Empty)
            {
                await TestMcpVectorCreate();
            }

            bool result = await CallMcpToolAsync<bool>("vector_deleteallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "vector/deleteallingraph should return true");

            string readResult = await CallMcpToolAsync<string>("vector_readallingraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(readResult);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertTrue(vectors == null || vectors.Count == 0, "Graph vectors should be removed");
            _McpTestVectorGuid = Guid.Empty;
        }

        private static async Task TestMcpVectorDeleteGraphVectors()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestTenantGuid == Guid.Empty)
            {
                await TestMcpTenantCreate();
            }
            if (_McpTestGraphGuid == Guid.Empty)
            {
                await TestMcpGraphCreate();
            }

            VectorMetadata graphVector = new VectorMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                Model = "graph-vector",
                Dimensionality = 3,
                Content = "Graph level vector",
                Vectors = new List<float> { 0.5f, 0.6f, 0.7f }
            };
            string graphVectorJson = _McpSerializer.SerializeJson(graphVector, false);
            await CallMcpToolAsync<string>("vector_create", new { vector = graphVectorJson });

            bool result = await CallMcpToolAsync<bool>("vector_deletegraphvectors", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            AssertTrue(result, "vector/deletegraphvectors should return true");

            string readResult = await CallMcpToolAsync<string>("vector_readmanygraph", new { tenantGuid = _McpTestTenantGuid.ToString(), graphGuid = _McpTestGraphGuid.ToString() });
            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(readResult);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertTrue(vectors == null || !vectors.Any(v => v.NodeGUID == null && v.EdgeGUID == null), "Graph-level vectors should be removed");
        }

        private static async Task TestMcpVectorDeleteNodeVectors()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestNode1Guid == Guid.Empty)
            {
                await TestMcpNodeCreate();
            }

            VectorMetadata nodeVector = new VectorMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                NodeGUID = _McpTestNode1Guid,
                Model = "node-vector",
                Dimensionality = 3,
                Content = "Node vector",
                Vectors = new List<float> { 0.9f, 0.8f, 0.7f }
            };
            string nodeVectorJson = _McpSerializer.SerializeJson(nodeVector, false);
            await CallMcpToolAsync<string>("vector_create", new { vector = nodeVectorJson });

            bool result = await CallMcpToolAsync<bool>("vector_deletenodevectors", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = _McpTestNode1Guid.ToString()
            });
            AssertTrue(result, "vector/deletenodevectors should return true");

            string readResult = await CallMcpToolAsync<string>("vector_readmanynode", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                nodeGuid = _McpTestNode1Guid.ToString()
            });
            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(readResult);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertTrue(vectors == null || vectors.Count == 0, "Node vectors should be removed");
        }

        private static async Task TestMcpVectorDeleteEdgeVectors()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");
            if (_McpTestEdgeGuid == Guid.Empty)
            {
                await TestMcpEdgeCreate();
            }

            VectorMetadata edgeVector = new VectorMetadata
            {
                TenantGUID = _McpTestTenantGuid,
                GraphGUID = _McpTestGraphGuid,
                EdgeGUID = _McpTestEdgeGuid,
                Model = "edge-vector-delete",
                Dimensionality = 3,
                Content = "Edge vector delete",
                Vectors = new List<float> { 0.2f, 0.4f, 0.6f }
            };
            string edgeVectorJson = _McpSerializer.SerializeJson(edgeVector, false);
            await CallMcpToolAsync<string>("vector_create", new { vector = edgeVectorJson });

            bool result = await CallMcpToolAsync<bool>("vector_deleteedgevectors", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                edgeGuid = _McpTestEdgeGuid.ToString()
            });
            AssertTrue(result, "vector/deleteedgevectors should return true");

            string readResult = await CallMcpToolAsync<string>("vector_readmanyedge", new
            {
                tenantGuid = _McpTestTenantGuid.ToString(),
                graphGuid = _McpTestGraphGuid.ToString(),
                edgeGuid = _McpTestEdgeGuid.ToString()
            });
            EnumerationResult<VectorMetadata>? vectorsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<VectorMetadata>>(readResult);
            AssertTrue(vectorsEnvelope == null || vectorsEnvelope.TotalRecords >= vectorsEnvelope.Objects.Count, "vectors envelope TotalRecords should cover returned objects");
            List<VectorMetadata>? vectors = vectorsEnvelope?.Objects;
            AssertTrue(vectors == null || vectors.Count == 0, "Edge vectors should be removed");
        }

        private static async Task TestMcpAdminBackup()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string backupFilename = "test-backup-" + DateTime.UtcNow.Ticks + ".db";
            string result = await CallMcpToolAsync<string>("admin_backup", new { outputFilename = backupFilename });
            AssertTrue(string.IsNullOrEmpty(result), "Backup should return empty string on success");
        }

        private static async Task TestMcpAdminBackups()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string result = await CallMcpToolAsync<string>("admin_backups", new { });
            AssertNotNull(result, "Result should not be null");

            EnumerationResult<BackupFile>? backupsEnvelope = _McpSerializer.DeserializeJson<EnumerationResult<BackupFile>>(result);
            AssertTrue(backupsEnvelope == null || backupsEnvelope.TotalRecords >= backupsEnvelope.Objects.Count, "backups envelope TotalRecords should cover returned objects");
            List<BackupFile>? backups = backupsEnvelope?.Objects;
            AssertNotNull(backups, "Backups list should not be null");
        }

        private static async Task TestMcpAdminBackupRead()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            // First create a backup
            string backupFilename = "test-backup-read-" + DateTime.UtcNow.Ticks + ".db";
            await CallMcpToolAsync<string>("admin_backup", new { outputFilename = backupFilename });

            // Then read it
            string result = await CallMcpToolAsync<string>("admin_backupread", new { backupFilename = backupFilename });
            AssertNotNull(result, "Result should not be null");

            BackupFile? backup = _McpSerializer.DeserializeJson<BackupFile>(result);
            AssertNotNull(backup, "Backup file should not be null");
        }

        private static async Task TestMcpAdminBackupExists()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            // First create a backup
            string backupFilename = "test-backup-exists-" + DateTime.UtcNow.Ticks + ".db";
            await CallMcpToolAsync<string>("admin_backup", new { outputFilename = backupFilename });

            // Then check if it exists
            string result = await CallMcpToolAsync<string>("admin_backupexists", new { backupFilename = backupFilename });
            AssertNotNull(result, "Result should not be null");
            AssertTrue(result == "true" || result == "false", "Result should be 'true' or 'false'");
            AssertEqual("true", result, "Backup should exist");
        }

        private static async Task TestMcpAdminBackupDelete()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            // First create a backup
            string backupFilename = "test-backup-delete-" + DateTime.UtcNow.Ticks + ".db";
            await CallMcpToolAsync<string>("admin_backup", new { outputFilename = backupFilename });

            // Then delete it
            bool result = await CallMcpToolAsync<bool>("admin_backupdelete", new { backupFilename = backupFilename });
            AssertTrue(result, "Backup delete should return true");
        }

        private static async Task TestMcpAdminFlush()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string result = await CallMcpToolAsync<string>("admin_flush", new { });
            // Flush should return empty string on success
            AssertTrue(string.IsNullOrEmpty(result), "Flush should return empty string on success");
        }

        private static async Task TestMcpClusterStatus()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string result = await CallMcpToolAsync<string>("cluster_status", new { });
            using (JsonDocument doc = JsonDocument.Parse(result))
            {
                JsonElement root = doc.RootElement;
                AssertTrue(root.GetProperty("ClusterEnabled").ValueKind == JsonValueKind.False, "Test server is a single node");
                AssertEqual(1, root.GetProperty("NodesTotal").GetInt32(), "A single node lists itself");
                AssertTrue(root.GetProperty("NodesByState").TryGetProperty("Healthy", out JsonElement healthy) && healthy.GetInt32() == 1, "The node is healthy");
            }
        }

        private static async Task TestMcpClusterNodes()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string all = await CallMcpToolAsync<string>("cluster_nodes", new { });
            using (JsonDocument doc = JsonDocument.Parse(all))
            {
                JsonElement nodes = doc.RootElement.GetProperty("Nodes");
                AssertEqual(1, nodes.GetArrayLength(), "A single node lists itself");
                AssertEqual(doc.RootElement.GetProperty("AnsweredBy").GetString(), nodes[0].GetProperty("NodeId").GetString(), "The listed node answered");
            }

            string offline = await CallMcpToolAsync<string>("cluster_nodes", new { state = "Offline" });
            using (JsonDocument doc = JsonDocument.Parse(offline))
            {
                AssertEqual(0, doc.RootElement.GetProperty("Nodes").GetArrayLength(), "The state filter excludes the healthy node");
            }
        }

        private static async Task TestMcpClusterNode()
        {
            await InitializeMcpServer();
            if (_McpClient == null) throw new InvalidOperationException("MCP client is null");

            string all = await CallMcpToolAsync<string>("cluster_nodes", new { });
            string? nodeId;
            using (JsonDocument doc = JsonDocument.Parse(all))
            {
                nodeId = doc.RootElement.GetProperty("AnsweredBy").GetString();
            }

            string node = await CallMcpToolAsync<string>("cluster_node", new { nodeId = nodeId });
            using (JsonDocument doc = JsonDocument.Parse(node))
            {
                AssertEqual(nodeId, doc.RootElement.GetProperty("NodeId").GetString(), "The node is read by identifier");
            }

            string missing = await CallMcpToolAsync<string>("cluster_node", new { nodeId = "no-such-node" });
            AssertTrue(missing == null || missing.Trim() == "null", "An unknown node reads as null");
        }

        // ========================================
        // Assertion Helpers
        // ========================================

        // ========================================
        // Positive and negative edge-case tests
        // ========================================

        private static async Task TestTenantGetStatisticsAll()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Dictionary<Guid, TenantStatistics> stats = await _Client.Tenant.GetStatistics().ConfigureAwait(false);

            AssertNotNull(stats, "All-tenant statistics");
            AssertTrue(stats.ContainsKey(_TenantGuid), "Statistics include the created tenant");
            AssertNotNull(stats[_TenantGuid], "Created tenant statistics entry");
        }

        private static async Task TestNegativeTenantCreateNull()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            await AssertThrowsAsync<ArgumentNullException>(
                () => _Client.Tenant.Create(null!),
                "Creating a null tenant").ConfigureAwait(false);
        }

        private static async Task TestNegativeTenantUpdateNull()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            await AssertThrowsAsync<ArgumentNullException>(
                () => _Client.Tenant.Update(null!),
                "Updating a null tenant").ConfigureAwait(false);
        }

        private static async Task TestNegativeTenantReadNonExistent()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TenantMetadata? tenant = await _Client.Tenant.ReadByGuid(Guid.NewGuid()).ConfigureAwait(false);

            AssertNull(tenant, "Reading a non-existent tenant returns null");
        }

        private static async Task TestNegativeTenantDeleteWithDependents()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            TenantMetadata tenant = await _Client.Tenant.Create(new TenantMetadata
            {
                Name = "Dependent Tenant"
            }).ConfigureAwait(false);

            try
            {
                await _Client.Graph.Create(new Graph
                {
                    TenantGUID = tenant.GUID,
                    Name = "Dependent Graph"
                }).ConfigureAwait(false);

                await AssertThrowsAsync<InvalidOperationException>(
                    () => _Client.Tenant.DeleteByGuid(tenant.GUID, false),
                    "Deleting a tenant with dependents without force").ConfigureAwait(false);
            }
            finally
            {
                await _Client.Tenant.DeleteByGuid(tenant.GUID, true).ConfigureAwait(false);
            }
        }

        private static async Task TestNegativeGraphReadNonExistent()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            // Graph.ReadByGuid validates existence up front and throws (unlike Tenant/Node reads, which return null).
            await AssertThrowsAsync<ArgumentException>(
                () => _Client.Graph.ReadByGuid(_TenantGuid, Guid.NewGuid()),
                "Reading a non-existent graph throws").ConfigureAwait(false);
        }

        private static async Task TestNegativeNodeCreateNull()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            await AssertThrowsAsync<ArgumentNullException>(
                () => _Client.Node.Create(null!),
                "Creating a null node").ConfigureAwait(false);
        }

        private static async Task TestNegativeNodeCreateInvalidGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Node node = new Node
            {
                TenantGUID = _TenantGuid,
                GraphGUID = Guid.NewGuid(),
                Name = "Orphan Node"
            };

            await AssertThrowsAsync<ArgumentException>(
                () => _Client.Node.Create(node),
                "Creating a node in a non-existent graph").ConfigureAwait(false);
        }

        private static async Task TestNegativeNodeReadNonExistent()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Node? node = await _Client.Node.ReadByGuid(_TenantGuid, _GraphGuid, Guid.NewGuid()).ConfigureAwait(false);

            AssertNull(node, "Reading a non-existent node returns null");
        }

        private static async Task TestNegativeEdgeCreateNull()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            await AssertThrowsAsync<ArgumentNullException>(
                () => _Client.Edge.Create(null!),
                "Creating a null edge").ConfigureAwait(false);
        }

        private static async Task TestNegativeEdgeCreateInvalidGraph()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Edge edge = new Edge
            {
                TenantGUID = _TenantGuid,
                GraphGUID = Guid.NewGuid(),
                From = Guid.NewGuid(),
                To = Guid.NewGuid(),
                Name = "Orphan Edge",
                Cost = 1
            };

            await AssertThrowsAsync<ArgumentException>(
                () => _Client.Edge.Create(edge),
                "Creating an edge in a non-existent graph").ConfigureAwait(false);
        }

        private static async Task TestNegativeEdgeReadNonExistent()
        {
            if (_Client == null) throw new InvalidOperationException("Client is null");

            Edge? edge = await _Client.Edge.ReadByGuid(_TenantGuid, _GraphGuid, Guid.NewGuid()).ConfigureAwait(false);

            AssertNull(edge, "Reading a non-existent edge returns null");
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"Assertion failed: {message} (expected true, got false)");
            }
        }

        private static void AssertFalse(bool condition, string message)
        {
            if (condition)
            {
                throw new Exception($"Assertion failed: {message} (expected false, got true)");
            }
        }

        private static void AssertNotNull(object? obj, string message)
        {
            if (obj == null)
            {
                throw new Exception($"Assertion failed: {message} (expected not null, got null)");
            }
        }

        private static void AssertNotEmpty(Guid guid, string message)
        {
            if (guid == Guid.Empty)
            {
                throw new Exception($"Assertion failed: {message} (expected not empty, got empty GUID)");
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception($"Assertion failed: {message} (expected '{expected}', got '{actual}')");
            }
        }

        private static void AssertNull(object? obj, string message)
        {
            if (obj != null)
            {
                throw new Exception($"Assertion failed: {message} (expected null, got '{obj}')");
            }
        }

        private static async Task AssertThrowsAsync<TException>(Func<Task> action, string message)
            where TException : Exception
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (TException)
            {
                return;
            }
            catch (Exception ex)
            {
                throw new Exception($"Assertion failed: {message} (expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message})");
            }

            throw new Exception($"Assertion failed: {message} (expected {typeof(TException).Name}, but no exception was thrown)");
        }

        #endregion
    }

}
