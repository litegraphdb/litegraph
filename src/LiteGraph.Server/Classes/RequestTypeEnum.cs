namespace LiteGraph.Server.Classes
{
    using System.Runtime.Serialization;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Request type.
    /// </summary>
    public enum RequestTypeEnum
    {
        #region General

        /// <summary>
        /// Root
        /// </summary>
        [EnumMember(Value = "Root")]
        Root,
        /// <summary>
        /// Loopback
        /// </summary>
        [EnumMember(Value = "Loopback")]
        Loopback,
        /// <summary>
        /// Favicon
        /// </summary>
        [EnumMember(Value = "Favicon")]
        Favicon,
        /// <summary>
        /// Unknown
        /// </summary>
        [EnumMember(Value = "Unknown")]
        Unknown,
        /// <summary>
        /// TokenCreate.
        /// </summary>
        [EnumMember(Value = "TokenCreate")]
        TokenCreate,
        /// <summary>
        /// TokenDetailsRead.
        /// </summary>
        [EnumMember(Value = "TokenDetailsRead")]
        TokenDetailsRead,
        /// <summary>
        /// TokenTenantsRead.
        /// </summary>
        [EnumMember(Value = "TokenTenantsRead")]
        TokenTenantsRead,

        #endregion

        #region Admin

        /// <summary>
        /// FlushDatabase.
        /// </summary>
        [EnumMember(Value = "FlushDatabase")]
        FlushDatabase,

        /// <summary>
        /// Backup.
        /// </summary>
        [EnumMember(Value = "Backup")]
        Backup,
        /// <summary>
        /// BackupExists.
        /// </summary>
        [EnumMember(Value = "BackupExists")]
        BackupExists,
        /// <summary>
        /// BackupRead.
        /// </summary>
        [EnumMember(Value = "BackupRead")]
        BackupRead,
        /// <summary>
        /// BackupReadAll.
        /// </summary>
        [EnumMember(Value = "BackupReadAll")]
        BackupReadAll,
        /// <summary>
        /// BackupDelete.
        /// </summary>
        [EnumMember(Value = "BackupDelete")]
        BackupDelete,

        #endregion

        #region Tenants

        /// <summary>
        /// TenantCreate
        /// </summary>
        [EnumMember(Value = "TenantCreate")]
        TenantCreate,
        /// <summary>
        /// TenantOnboard
        /// </summary>
        [EnumMember(Value = "TenantOnboard")]
        TenantOnboard,
        /// <summary>
        /// TenantDelete
        /// </summary>
        [EnumMember(Value = "TenantDelete")]
        TenantDelete,
        /// <summary>
        /// TenantExists
        /// </summary>
        [EnumMember(Value = "TenantExists")]
        TenantExists,
        /// <summary>
        /// TenantRead
        /// </summary>
        [EnumMember(Value = "TenantRead")]
        TenantRead,
        /// <summary>
        /// TenantReadAll
        /// </summary>
        [EnumMember(Value = "TenantReadAll")]
        TenantReadAll,
        /// <summary>
        /// TenantEnumerate
        /// </summary>
        [EnumMember(Value = "TenantEnumerate")]
        TenantEnumerate,
        /// <summary>
        /// TenantUpdate
        /// </summary>
        [EnumMember(Value = "TenantUpdate")]
        TenantUpdate,
        /// <summary>
        /// TenantStatistics
        /// </summary>
        [EnumMember(Value = "TenantStatistics")]
        TenantStatistics,

        #endregion

        #region Users

        /// <summary>
        /// UserCreate
        /// </summary>
        [EnumMember(Value = "UserCreate")]
        UserCreate,
        /// <summary>
        /// UserDelete
        /// </summary>
        [EnumMember(Value = "UserDelete")]
        UserDelete,
        /// <summary>
        /// UserExists
        /// </summary>
        [EnumMember(Value = "UserExists")]
        UserExists,
        /// <summary>
        /// UserRead
        /// </summary>
        [EnumMember(Value = "UserRead")]
        UserRead,
        /// <summary>
        /// UserReadAll
        /// </summary>
        [EnumMember(Value = "UserReadAll")]
        UserReadAll,
        /// <summary>
        /// UserEnumerate
        /// </summary>
        [EnumMember(Value = "UserEnumerate")]
        UserEnumerate,
        /// <summary>
        /// UserReadTenants
        /// </summary>
        [EnumMember(Value = "UserReadTenants")]
        UserReadTenants,
        /// <summary>
        /// UserUpdate
        /// </summary>
        [EnumMember(Value = "UserUpdate")]
        UserUpdate,

        #endregion

        #region Credentials

        /// <summary>
        /// CredentialCreate
        /// </summary>
        [EnumMember(Value = "CredentialCreate")]
        CredentialCreate,
        /// <summary>
        /// CredentialDelete
        /// </summary>
        [EnumMember(Value = "CredentialDelete")]
        CredentialDelete,
        /// <summary>
        /// CredentialExists
        /// </summary>
        [EnumMember(Value = "CredentialExists")]
        CredentialExists,
        /// <summary>
        /// CredentialRead
        /// </summary>
        [EnumMember(Value = "CredentialRead")]
        CredentialRead,
        /// <summary>
        /// CredentialReadAll
        /// </summary>
        [EnumMember(Value = "CredentialReadAll")]
        CredentialReadAll,
        /// <summary>
        /// CredentialEnumerate
        /// </summary>
        [EnumMember(Value = "CredentialEnumerate")]
        CredentialEnumerate,
        /// <summary>
        /// CredentialUpdate
        /// </summary>
        [EnumMember(Value = "CredentialUpdate")]
        CredentialUpdate,
        /// <summary>
        /// CredentialReadByBearerToken
        /// </summary>
        [EnumMember(Value = "CredentialReadByBearerToken")]
        CredentialReadByBearerToken,
        /// <summary>
        /// CredentialDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "CredentialDeleteAllInTenant")]
        CredentialDeleteAllInTenant,
        /// <summary>
        /// CredentialDeleteByUser
        /// </summary>
        [EnumMember(Value = "CredentialDeleteByUser")]
        CredentialDeleteByUser,

        #endregion

        #region Authorization

        /// <summary>
        /// AuthorizationRoleCreate
        /// </summary>
        [EnumMember(Value = "AuthorizationRoleCreate")]
        AuthorizationRoleCreate,
        /// <summary>
        /// AuthorizationRoleDelete
        /// </summary>
        [EnumMember(Value = "AuthorizationRoleDelete")]
        AuthorizationRoleDelete,
        /// <summary>
        /// AuthorizationRoleRead
        /// </summary>
        [EnumMember(Value = "AuthorizationRoleRead")]
        AuthorizationRoleRead,
        /// <summary>
        /// AuthorizationRoleReadAll
        /// </summary>
        [EnumMember(Value = "AuthorizationRoleReadAll")]
        AuthorizationRoleReadAll,
        /// <summary>
        /// AuthorizationRoleUpdate
        /// </summary>
        [EnumMember(Value = "AuthorizationRoleUpdate")]
        AuthorizationRoleUpdate,
        /// <summary>
        /// UserRoleAssignmentCreate
        /// </summary>
        [EnumMember(Value = "UserRoleAssignmentCreate")]
        UserRoleAssignmentCreate,
        /// <summary>
        /// UserRoleAssignmentDelete
        /// </summary>
        [EnumMember(Value = "UserRoleAssignmentDelete")]
        UserRoleAssignmentDelete,
        /// <summary>
        /// UserRoleAssignmentRead
        /// </summary>
        [EnumMember(Value = "UserRoleAssignmentRead")]
        UserRoleAssignmentRead,
        /// <summary>
        /// UserRoleAssignmentReadAll
        /// </summary>
        [EnumMember(Value = "UserRoleAssignmentReadAll")]
        UserRoleAssignmentReadAll,
        /// <summary>
        /// UserRoleAssignmentUpdate
        /// </summary>
        [EnumMember(Value = "UserRoleAssignmentUpdate")]
        UserRoleAssignmentUpdate,
        /// <summary>
        /// CredentialScopeAssignmentCreate
        /// </summary>
        [EnumMember(Value = "CredentialScopeAssignmentCreate")]
        CredentialScopeAssignmentCreate,
        /// <summary>
        /// CredentialScopeAssignmentDelete
        /// </summary>
        [EnumMember(Value = "CredentialScopeAssignmentDelete")]
        CredentialScopeAssignmentDelete,
        /// <summary>
        /// CredentialScopeAssignmentRead
        /// </summary>
        [EnumMember(Value = "CredentialScopeAssignmentRead")]
        CredentialScopeAssignmentRead,
        /// <summary>
        /// CredentialScopeAssignmentReadAll
        /// </summary>
        [EnumMember(Value = "CredentialScopeAssignmentReadAll")]
        CredentialScopeAssignmentReadAll,
        /// <summary>
        /// CredentialScopeAssignmentUpdate
        /// </summary>
        [EnumMember(Value = "CredentialScopeAssignmentUpdate")]
        CredentialScopeAssignmentUpdate,
        /// <summary>
        /// UserEffectivePermissionsRead
        /// </summary>
        [EnumMember(Value = "UserEffectivePermissionsRead")]
        UserEffectivePermissionsRead,
        /// <summary>
        /// CredentialEffectivePermissionsRead
        /// </summary>
        [EnumMember(Value = "CredentialEffectivePermissionsRead")]
        CredentialEffectivePermissionsRead,

        #endregion

        #region Labels

        /// <summary>
        /// LabelCreate
        /// </summary>
        [EnumMember(Value = "LabelCreate")]
        LabelCreate,
        /// <summary>
        /// LabelCreateMany
        /// </summary>
        [EnumMember(Value = "LabelCreateMany")]
        LabelCreateMany,
        /// <summary>
        /// LabelDelete
        /// </summary>
        [EnumMember(Value = "LabelDelete")]
        LabelDelete,
        /// <summary>
        /// LabelDeleteMany
        /// </summary>
        [EnumMember(Value = "LabelDeleteMany")]
        LabelDeleteMany,
        /// <summary>
        /// LabelExists
        /// </summary>
        [EnumMember(Value = "LabelExists")]
        LabelExists,
        /// <summary>
        /// LabelRead
        /// </summary>
        [EnumMember(Value = "LabelRead")]
        LabelRead,
        /// <summary>
        /// LabelReadAll
        /// </summary>
        [EnumMember(Value = "LabelReadAll")]
        LabelReadAll,
        /// <summary>
        /// LabelEnumerate
        /// </summary>
        [EnumMember(Value = "LabelEnumerate")]
        LabelEnumerate,
        /// <summary>
        /// LabelUpdate
        /// </summary>
        [EnumMember(Value = "LabelUpdate")]
        LabelUpdate,
        /// <summary>
        /// LabelReadAllInTenant
        /// </summary>
        [EnumMember(Value = "LabelReadAllInTenant")]
        LabelReadAllInTenant,
        /// <summary>
        /// LabelReadAllInGraph
        /// </summary>
        [EnumMember(Value = "LabelReadAllInGraph")]
        LabelReadAllInGraph,
        /// <summary>
        /// LabelReadManyGraph
        /// </summary>
        [EnumMember(Value = "LabelReadManyGraph")]
        LabelReadManyGraph,
        /// <summary>
        /// LabelReadManyNode
        /// </summary>
        [EnumMember(Value = "LabelReadManyNode")]
        LabelReadManyNode,
        /// <summary>
        /// LabelReadManyEdge
        /// </summary>
        [EnumMember(Value = "LabelReadManyEdge")]
        LabelReadManyEdge,
        /// <summary>
        /// LabelDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "LabelDeleteAllInTenant")]
        LabelDeleteAllInTenant,
        /// <summary>
        /// LabelDeleteAllInGraph
        /// </summary>
        [EnumMember(Value = "LabelDeleteAllInGraph")]
        LabelDeleteAllInGraph,
        /// <summary>
        /// LabelDeleteGraphLabels
        /// </summary>
        [EnumMember(Value = "LabelDeleteGraphLabels")]
        LabelDeleteGraphLabels,
        /// <summary>
        /// LabelDeleteNodeLabels
        /// </summary>
        [EnumMember(Value = "LabelDeleteNodeLabels")]
        LabelDeleteNodeLabels,
        /// <summary>
        /// LabelDeleteEdgeLabels
        /// </summary>
        [EnumMember(Value = "LabelDeleteEdgeLabels")]
        LabelDeleteEdgeLabels,

        #endregion

        #region Vectors

        /// <summary>
        /// VectorCreate
        /// </summary>
        [EnumMember(Value = "VectorCreate")]
        VectorCreate,
        /// <summary>
        /// VectorCreateMany
        /// </summary>
        [EnumMember(Value = "VectorCreateMany")]
        VectorCreateMany,
        /// <summary>
        /// VectorDelete
        /// </summary>
        [EnumMember(Value = "VectorDelete")]
        VectorDelete,
        /// <summary>
        /// VectorDeleteMany
        /// </summary>
        [EnumMember(Value = "VectorDeleteMany")]
        VectorDeleteMany,
        /// <summary>
        /// VectorExists
        /// </summary>
        [EnumMember(Value = "VectorExists")]
        VectorExists,
        /// <summary>
        /// VectorRead
        /// </summary>
        [EnumMember(Value = "VectorRead")]
        VectorRead,
        /// <summary>
        /// VectorReadAll
        /// </summary>
        [EnumMember(Value = "VectorReadAll")]
        VectorReadAll,
        /// <summary>
        /// VectorEnumerate
        /// </summary>
        [EnumMember(Value = "VectorEnumerate")]
        VectorEnumerate,
        /// <summary>
        /// VectorSearch
        /// </summary>
        [EnumMember(Value = "VectorSearch")]
        VectorSearch,
        /// <summary>
        /// VectorUpdate
        /// </summary>
        [EnumMember(Value = "VectorUpdate")]
        VectorUpdate,
        /// <summary>
        /// VectorReadAllInTenant
        /// </summary>
        [EnumMember(Value = "VectorReadAllInTenant")]
        VectorReadAllInTenant,
        /// <summary>
        /// VectorReadAllInGraph
        /// </summary>
        [EnumMember(Value = "VectorReadAllInGraph")]
        VectorReadAllInGraph,
        /// <summary>
        /// VectorReadManyGraph
        /// </summary>
        [EnumMember(Value = "VectorReadManyGraph")]
        VectorReadManyGraph,
        /// <summary>
        /// VectorReadManyNode
        /// </summary>
        [EnumMember(Value = "VectorReadManyNode")]
        VectorReadManyNode,
        /// <summary>
        /// VectorReadManyEdge
        /// </summary>
        [EnumMember(Value = "VectorReadManyEdge")]
        VectorReadManyEdge,
        /// <summary>
        /// VectorDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "VectorDeleteAllInTenant")]
        VectorDeleteAllInTenant,
        /// <summary>
        /// VectorDeleteAllInGraph
        /// </summary>
        [EnumMember(Value = "VectorDeleteAllInGraph")]
        VectorDeleteAllInGraph,
        /// <summary>
        /// VectorDeleteGraphVectors
        /// </summary>
        [EnumMember(Value = "VectorDeleteGraphVectors")]
        VectorDeleteGraphVectors,
        /// <summary>
        /// VectorDeleteNodeVectors
        /// </summary>
        [EnumMember(Value = "VectorDeleteNodeVectors")]
        VectorDeleteNodeVectors,
        /// <summary>
        /// VectorDeleteEdgeVectors
        /// </summary>
        [EnumMember(Value = "VectorDeleteEdgeVectors")]
        VectorDeleteEdgeVectors,

        #endregion

        #region Tags

        /// <summary>
        /// TagCreate
        /// </summary>
        [EnumMember(Value = "TagCreate")]
        TagCreate,
        /// <summary>
        /// TagCreateMany
        /// </summary>
        [EnumMember(Value = "TagCreateMany")]
        TagCreateMany,
        /// <summary>
        /// TagDelete
        /// </summary>
        [EnumMember(Value = "TagDelete")]
        TagDelete,
        /// <summary>
        /// TagDeleteMany
        /// </summary>
        [EnumMember(Value = "TagDeleteMany")]
        TagDeleteMany,
        /// <summary>
        /// TagExists
        /// </summary>
        [EnumMember(Value = "TagExists")]
        TagExists,
        /// <summary>
        /// TagRead
        /// </summary>
        [EnumMember(Value = "TagRead")]
        TagRead,
        /// <summary>
        /// TagReadAll
        /// </summary>
        [EnumMember(Value = "TagReadAll")]
        TagReadAll,
        /// <summary>
        /// TagEnumerate
        /// </summary>
        [EnumMember(Value = "TagEnumerate")]
        TagEnumerate,
        /// <summary>
        /// TagUpdate
        /// </summary>
        [EnumMember(Value = "TagUpdate")]
        TagUpdate,
        /// <summary>
        /// TagReadAllInTenant
        /// </summary>
        [EnumMember(Value = "TagReadAllInTenant")]
        TagReadAllInTenant,
        /// <summary>
        /// TagReadAllInGraph
        /// </summary>
        [EnumMember(Value = "TagReadAllInGraph")]
        TagReadAllInGraph,
        /// <summary>
        /// TagReadManyGraph
        /// </summary>
        [EnumMember(Value = "TagReadManyGraph")]
        TagReadManyGraph,
        /// <summary>
        /// TagReadManyNode
        /// </summary>
        [EnumMember(Value = "TagReadManyNode")]
        TagReadManyNode,
        /// <summary>
        /// TagReadManyEdge
        /// </summary>
        [EnumMember(Value = "TagReadManyEdge")]
        TagReadManyEdge,
        /// <summary>
        /// TagDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "TagDeleteAllInTenant")]
        TagDeleteAllInTenant,
        /// <summary>
        /// TagDeleteAllInGraph
        /// </summary>
        [EnumMember(Value = "TagDeleteAllInGraph")]
        TagDeleteAllInGraph,
        /// <summary>
        /// TagDeleteGraphTags
        /// </summary>
        [EnumMember(Value = "TagDeleteGraphTags")]
        TagDeleteGraphTags,
        /// <summary>
        /// TagDeleteNodeTags
        /// </summary>
        [EnumMember(Value = "TagDeleteNodeTags")]
        TagDeleteNodeTags,
        /// <summary>
        /// TagDeleteEdgeTags
        /// </summary>
        [EnumMember(Value = "TagDeleteEdgeTags")]
        TagDeleteEdgeTags,

        #endregion

        #region Graphs

        /// <summary>
        /// GraphCreate
        /// </summary>
        [EnumMember(Value = "GraphCreate")]
        GraphCreate,
        /// <summary>
        /// GraphDelete
        /// </summary>
        [EnumMember(Value = "GraphDelete")]
        GraphDelete,
        /// <summary>
        /// GraphExistence
        /// </summary>
        [EnumMember(Value = "GraphExistence")]
        GraphExistence,
        /// <summary>
        /// GraphQuery
        /// </summary>
        [EnumMember(Value = "GraphQuery")]
        GraphQuery,
        /// <summary>
        /// GraphTransaction
        /// </summary>
        [EnumMember(Value = "GraphTransaction")]
        GraphTransaction,
        /// <summary>
        /// GraphExists
        /// </summary>
        [EnumMember(Value = "GraphExists")]
        GraphExists,
        /// <summary>
        /// GraphExport
        /// </summary>
        [EnumMember(Value = "GraphExport")]
        GraphExport,
        /// <summary>
        /// GraphRead
        /// </summary>
        [EnumMember(Value = "GraphRead")]
        GraphRead,
        /// <summary>
        /// GraphReadAll
        /// </summary>
        [EnumMember(Value = "GraphReadAll")]
        GraphReadAll,
        /// <summary>
        /// GraphEnumerate
        /// </summary>
        [EnumMember(Value = "GraphEnumerate")]
        GraphEnumerate,
        /// <summary>
        /// GraphReadFirst
        /// </summary>
        [EnumMember(Value = "GraphReadFirst")]
        GraphReadFirst,
        /// <summary>
        /// GraphSearch
        /// </summary>
        [EnumMember(Value = "GraphSearch")]
        GraphSearch,
        /// <summary>
        /// GraphUpdate
        /// </summary>
        [EnumMember(Value = "GraphUpdate")]
        GraphUpdate,
        /// <summary>
        /// GraphStatistics
        /// </summary>
        [EnumMember(Value = "GraphStatistics")]
        GraphStatistics,
        /// <summary>
        /// GraphVectorIndexConfig
        /// </summary>
        [EnumMember(Value = "GraphVectorIndexConfig")]
        GraphVectorIndexConfig,
        /// <summary>
        /// GraphVectorIndexStats
        /// </summary>
        [EnumMember(Value = "GraphVectorIndexStats")]
        GraphVectorIndexStats,
        /// <summary>
        /// GraphVectorIndexEnable
        /// </summary>
        [EnumMember(Value = "GraphVectorIndexEnable")]
        GraphVectorIndexEnable,
        /// <summary>
        /// GraphVectorIndexDisable
        /// </summary>
        [EnumMember(Value = "GraphVectorIndexDisable")]
        GraphVectorIndexDisable,
        /// <summary>
        /// GraphVectorIndexRebuild
        /// </summary>
        [EnumMember(Value = "GraphVectorIndexRebuild")]
        GraphVectorIndexRebuild,
        /// <summary>
        /// GraphSubgraph
        /// </summary>
        [EnumMember(Value = "GraphSubgraph")]
        GraphSubgraph,
        /// <summary>
        /// GraphSubgraphStatistics
        /// </summary>
        [EnumMember(Value = "GraphSubgraphStatistics")]
        GraphSubgraphStatistics,
        /// <summary>
        /// GraphAlgorithm
        /// </summary>
        [EnumMember(Value = "GraphAlgorithm")]
        GraphAlgorithm,
        /// <summary>
        /// GraphProjectionExport
        /// </summary>
        [EnumMember(Value = "GraphProjectionExport")]
        GraphProjectionExport,
        /// <summary>
        /// GraphAlgorithmImport
        /// </summary>
        [EnumMember(Value = "GraphAlgorithmImport")]
        GraphAlgorithmImport,
        /// <summary>
        /// GraphAlgorithmEmbeddings
        /// </summary>
        [EnumMember(Value = "GraphAlgorithmEmbeddings")]
        GraphAlgorithmEmbeddings,
        /// <summary>
        /// GraphExportJsonl
        /// </summary>
        [EnumMember(Value = "GraphExportJsonl")]
        GraphExportJsonl,
        /// <summary>
        /// GraphExportSubgraphJsonl
        /// </summary>
        [EnumMember(Value = "GraphExportSubgraphJsonl")]
        GraphExportSubgraphJsonl,
        /// <summary>
        /// GraphImportJsonl
        /// </summary>
        [EnumMember(Value = "GraphImportJsonl")]
        GraphImportJsonl,
        /// <summary>
        /// GraphImportJsonlNew
        /// </summary>
        [EnumMember(Value = "GraphImportJsonlNew")]
        GraphImportJsonlNew,
        /// <summary>
        /// GraphReadAllInTenant
        /// </summary>
        [EnumMember(Value = "GraphReadAllInTenant")]
        GraphReadAllInTenant,
        /// <summary>
        /// GraphDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "GraphDeleteAllInTenant")]
        GraphDeleteAllInTenant,

        #endregion

        #region Nodes

        /// <summary>
        /// NodeCreate
        /// </summary>
        [EnumMember(Value = "NodeCreate")]
        NodeCreate,
        /// <summary>
        /// NodeCreateMany
        /// </summary>
        [EnumMember(Value = "NodeCreateMany")]
        NodeCreateMany,
        /// <summary>
        /// NodeDelete
        /// </summary>
        [EnumMember(Value = "NodeDelete")]
        NodeDelete,
        /// <summary>
        /// NodeDeleteAll
        /// </summary>
        [EnumMember(Value = "NodeDeleteAll")]
        NodeDeleteAll,
        /// <summary>
        /// NodeDeleteMany
        /// </summary>
        [EnumMember(Value = "NodeDeleteMany")]
        NodeDeleteMany,
        /// <summary>
        /// NodeExists
        /// </summary>
        [EnumMember(Value = "NodeExists")]
        NodeExists,
        /// <summary>
        /// NodeRead
        /// </summary>
        [EnumMember(Value = "NodeRead")]
        NodeRead,
        /// <summary>
        /// NodeReadAll
        /// </summary>
        [EnumMember(Value = "NodeReadAll")]
        NodeReadAll,
        /// <summary>
        /// NodeEnumerate
        /// </summary>
        [EnumMember(Value = "NodeEnumerate")]
        NodeEnumerate,
        /// <summary>
        /// NodeReadFirst
        /// </summary>
        [EnumMember(Value = "NodeReadFirst")]
        NodeReadFirst,
        /// <summary>
        /// NodeSearch
        /// </summary>
        [EnumMember(Value = "NodeSearch")]
        NodeSearch,
        /// <summary>
        /// NodeUpdate
        /// </summary>
        [EnumMember(Value = "NodeUpdate")]
        NodeUpdate,
        /// <summary>
        /// NodeReadAllInTenant
        /// </summary>
        [EnumMember(Value = "NodeReadAllInTenant")]
        NodeReadAllInTenant,
        /// <summary>
        /// NodeReadAllInGraph
        /// </summary>
        [EnumMember(Value = "NodeReadAllInGraph")]
        NodeReadAllInGraph,
        /// <summary>
        /// NodeReadMostConnected
        /// </summary>
        [EnumMember(Value = "NodeReadMostConnected")]
        NodeReadMostConnected,
        /// <summary>
        /// NodeReadLeastConnected
        /// </summary>
        [EnumMember(Value = "NodeReadLeastConnected")]
        NodeReadLeastConnected,
        /// <summary>
        /// NodeDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "NodeDeleteAllInTenant")]
        NodeDeleteAllInTenant,

        #endregion

        #region Edges

        /// <summary>
        /// EdgeBetween
        /// </summary>
        [EnumMember(Value = "EdgeBetween")]
        EdgeBetween,
        /// <summary>
        /// EdgesAmongNodes
        /// </summary>
        [EnumMember(Value = "EdgesAmongNodes")]
        EdgesAmongNodes,
        /// <summary>
        /// EdgeCreate
        /// </summary>
        [EnumMember(Value = "EdgeCreate")]
        EdgeCreate,
        /// <summary>
        /// EdgeCreateMany
        /// </summary>
        [EnumMember(Value = "EdgeCreateMany")]
        EdgeCreateMany,
        /// <summary>
        /// EdgeDelete
        /// </summary>
        [EnumMember(Value = "EdgeDelete")]
        EdgeDelete,
        /// <summary>
        /// EdgeDeleteAll
        /// </summary>
        [EnumMember(Value = "EdgeDeleteAll")]
        EdgeDeleteAll,
        /// <summary>
        /// EdgeDeleteMany
        /// </summary>
        [EnumMember(Value = "EdgeDeleteMany")]
        EdgeDeleteMany,
        /// <summary>
        /// EdgeExists
        /// </summary>
        [EnumMember(Value = "EdgeExists")]
        EdgeExists,
        /// <summary>
        /// EdgeRead
        /// </summary>
        [EnumMember(Value = "EdgeRead")]
        EdgeRead,
        /// <summary>
        /// EdgeReadAll
        /// </summary>
        [EnumMember(Value = "EdgeReadAll")]
        EdgeReadAll,
        /// <summary>
        /// EdgeEnumerate
        /// </summary>
        [EnumMember(Value = "EdgeEnumerate")]
        EdgeEnumerate,
        /// <summary>
        /// EdgeReadFirst
        /// </summary>
        [EnumMember(Value = "EdgeReadFirst")]
        EdgeReadMany,
        /// <summary>
        /// EdgeSearch
        /// </summary>
        [EnumMember(Value = "EdgeSearch")]
        EdgeSearch,
        /// <summary>
        /// EdgeUpdate
        /// </summary>
        [EnumMember(Value = "EdgeUpdate")]
        EdgeUpdate,
        /// <summary>
        /// EdgeReadAllInTenant
        /// </summary>
        [EnumMember(Value = "EdgeReadAllInTenant")]
        EdgeReadAllInTenant,
        /// <summary>
        /// EdgeReadAllInGraph
        /// </summary>
        [EnumMember(Value = "EdgeReadAllInGraph")]
        EdgeReadAllInGraph,
        /// <summary>
        /// EdgeDeleteAllInTenant
        /// </summary>
        [EnumMember(Value = "EdgeDeleteAllInTenant")]
        EdgeDeleteAllInTenant,
        /// <summary>
        /// EdgeDeleteNodeEdges
        /// </summary>
        [EnumMember(Value = "EdgeDeleteNodeEdges")]
        EdgeDeleteNodeEdges,
        /// <summary>
        /// EdgeDeleteNodeEdgesMany
        /// </summary>
        [EnumMember(Value = "EdgeDeleteNodeEdgesMany")]
        EdgeDeleteNodeEdgesMany,

        #endregion

        #region Topology

        /// <summary>
        /// EdgesFromNode
        /// </summary>
        [EnumMember(Value = "EdgesFromNode")]
        EdgesFromNode,
        /// <summary>
        /// EdgesToNode
        /// </summary>
        [EnumMember(Value = "EdgesToNode")]
        EdgesToNode,
        /// <summary>
        /// AllEdgesToNode
        /// </summary>
        [EnumMember(Value = "AllEdgesToNode")]
        AllEdgesToNode,
        /// <summary>
        /// NodeChildren
        /// </summary>
        [EnumMember(Value = "NodeChildren")]
        NodeChildren,
        /// <summary>
        /// NodeParents
        /// </summary>
        [EnumMember(Value = "NodeParents")]
        NodeParents,
        /// <summary>
        /// NodeNeighbors
        /// </summary>
        [EnumMember(Value = "NodeNeighbors")]
        NodeNeighbors,
        /// <summary>
        /// GetRoutes
        /// </summary>
        [EnumMember(Value = "GetRoutes")]
        GetRoutes,
        /// <summary>
        /// SettingsRead
        /// </summary>
        [EnumMember(Value = "SettingsRead")]
        SettingsRead,
        /// <summary>
        /// SettingsUpdate
        /// </summary>
        [EnumMember(Value = "SettingsUpdate")]
        SettingsUpdate,
        /// <summary>
        /// SettingsRestart
        /// </summary>
        [EnumMember(Value = "SettingsRestart")]
        SettingsRestart,
        /// <summary>
        /// ClusterNodesRead
        /// </summary>
        [EnumMember(Value = "ClusterNodesRead")]
        ClusterNodesRead,
        /// <summary>
        /// ClusterRestart
        /// </summary>
        [EnumMember(Value = "ClusterRestart")]
        ClusterRestart,
        /// <summary>
        /// ClusterNodeRead
        /// </summary>
        [EnumMember(Value = "ClusterNodeRead")]
        ClusterNodeRead,
        /// <summary>
        /// ClusterNodeRestart
        /// </summary>
        [EnumMember(Value = "ClusterNodeRestart")]
        ClusterNodeRestart,
        /// <summary>
        /// ClusterNodeDelete
        /// </summary>
        [EnumMember(Value = "ClusterNodeDelete")]
        ClusterNodeDelete,
        /// <summary>
        /// ClusterLocksRead
        /// </summary>
        [EnumMember(Value = "ClusterLocksRead")]
        ClusterLocksRead,
        /// <summary>
        /// ClusterJobsRead
        /// </summary>
        [EnumMember(Value = "ClusterJobsRead")]
        ClusterJobsRead,

        #endregion

        #region Chat

        /// <summary>
        /// ChatEndpointCreate
        /// </summary>
        [EnumMember(Value = "ChatEndpointCreate")]
        ChatEndpointCreate,
        /// <summary>
        /// ChatEndpointReadAll
        /// </summary>
        [EnumMember(Value = "ChatEndpointReadAll")]
        ChatEndpointReadAll,
        /// <summary>
        /// ChatEndpointRead
        /// </summary>
        [EnumMember(Value = "ChatEndpointRead")]
        ChatEndpointRead,
        /// <summary>
        /// ChatEndpointExists
        /// </summary>
        [EnumMember(Value = "ChatEndpointExists")]
        ChatEndpointExists,
        /// <summary>
        /// ChatEndpointUpdate
        /// </summary>
        [EnumMember(Value = "ChatEndpointUpdate")]
        ChatEndpointUpdate,
        /// <summary>
        /// ChatEndpointDelete
        /// </summary>
        [EnumMember(Value = "ChatEndpointDelete")]
        ChatEndpointDelete,
        /// <summary>
        /// ChatEndpointTest
        /// </summary>
        [EnumMember(Value = "ChatEndpointTest")]
        ChatEndpointTest,
        /// <summary>
        /// ChatEndpointPreload
        /// </summary>
        [EnumMember(Value = "ChatEndpointPreload")]
        ChatEndpointPreload,
        /// <summary>
        /// ChatEndpointHealthReadAll
        /// </summary>
        [EnumMember(Value = "ChatEndpointHealthReadAll")]
        ChatEndpointHealthReadAll,
        /// <summary>
        /// ChatEndpointHealthRead
        /// </summary>
        [EnumMember(Value = "ChatEndpointHealthRead")]
        ChatEndpointHealthRead,
        /// <summary>
        /// ChatCompletion
        /// </summary>
        [EnumMember(Value = "ChatCompletion")]
        ChatCompletion,
        /// <summary>
        /// ChatModelsReadAll
        /// </summary>
        [EnumMember(Value = "ChatModelsReadAll")]
        ChatModelsReadAll,
        /// <summary>
        /// ChatGraphCompletionOpenAI
        /// </summary>
        [EnumMember(Value = "ChatGraphCompletionOpenAI")]
        ChatGraphCompletionOpenAI,
        /// <summary>
        /// ChatGraphCompletionOllama
        /// </summary>
        [EnumMember(Value = "ChatGraphCompletionOllama")]
        ChatGraphCompletionOllama,
        /// <summary>
        /// ChatGraphModelsReadAll
        /// </summary>
        [EnumMember(Value = "ChatGraphModelsReadAll")]
        ChatGraphModelsReadAll,
        /// <summary>
        /// ChatThreadCreate
        /// </summary>
        [EnumMember(Value = "ChatThreadCreate")]
        ChatThreadCreate,
        /// <summary>
        /// ChatThreadReadAll
        /// </summary>
        [EnumMember(Value = "ChatThreadReadAll")]
        ChatThreadReadAll,
        /// <summary>
        /// ChatThreadRead
        /// </summary>
        [EnumMember(Value = "ChatThreadRead")]
        ChatThreadRead,
        /// <summary>
        /// ChatThreadUpdate
        /// </summary>
        [EnumMember(Value = "ChatThreadUpdate")]
        ChatThreadUpdate,
        /// <summary>
        /// ChatThreadDelete
        /// </summary>
        [EnumMember(Value = "ChatThreadDelete")]
        ChatThreadDelete,
        /// <summary>
        /// ChatThreadTurnsRead
        /// </summary>
        [EnumMember(Value = "ChatThreadTurnsRead")]
        ChatThreadTurnsRead,
        /// <summary>
        /// ChatFeedbackCreate
        /// </summary>
        [EnumMember(Value = "ChatFeedbackCreate")]
        ChatFeedbackCreate,
        /// <summary>
        /// ChatFeedbackReadAll
        /// </summary>
        [EnumMember(Value = "ChatFeedbackReadAll")]
        ChatFeedbackReadAll,
        /// <summary>
        /// ChatFeedbackRead
        /// </summary>
        [EnumMember(Value = "ChatFeedbackRead")]
        ChatFeedbackRead,
        /// <summary>
        /// ChatFeedbackDelete
        /// </summary>
        [EnumMember(Value = "ChatFeedbackDelete")]
        ChatFeedbackDelete,
        /// <summary>
        /// ChatSettingsRead
        /// </summary>
        [EnumMember(Value = "ChatSettingsRead")]
        ChatSettingsRead,
        /// <summary>
        /// ChatSettingsUpdate
        /// </summary>
        [EnumMember(Value = "ChatSettingsUpdate")]
        ChatSettingsUpdate

        #endregion
    }
}
