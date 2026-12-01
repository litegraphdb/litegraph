namespace LiteGraph.Server.Services.Chat
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using LiteGraph;
    using LiteGraph.Serialization;
    using LiteGraph.Server.API.Agnostic;
    using LiteGraph.Server.Classes;

    /// <summary>
    /// The curated set of graph tools advertised to the model.
    /// Tool names mirror the MCP server's catalog; a parity test asserts alignment.
    /// The one deliberate divergence is vector/search, which accepts text here (the dispatcher embeds it)
    /// where the MCP tool accepts raw embeddings.
    /// </summary>
    internal static class ChatToolCatalog
    {
        #region Public-Methods

        /// <summary>
        /// Build the tool catalog against an agnostic service handler.
        /// </summary>
        /// <param name="handler">Agnostic service handler.</param>
        /// <returns>Tool definitions.</returns>
        internal static List<ChatToolDefinition> Build(ServiceHandler handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            List<ChatToolDefinition> tools = new List<ChatToolDefinition>();

            #region Graph-Read

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_all",
                Description = "Lists graphs in the tenant as a paginated enumeration result (Objects, TotalRecords, RecordsRemaining)",
                RequestType = RequestTypeEnum.GraphReadAllInTenant,
                Schema = SchemaOf(PaginationProperties()),
                Bind = (args, req) => { BindPagination(args, req); },
                Handler = handler.GraphReadAllInTenant
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_get",
                Description = "Reads a graph by GUID",
                RequestType = RequestTypeEnum.GraphRead,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "includeData": { "type": "boolean", "description": "Include graph data" },
                        "includeSubordinates": { "type": "boolean", "description": "Include labels, tags, vectors" }
                    }
                    """), "graphGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.IncludeData = GetBool(args, "includeData");
                    req.IncludeSubordinates = GetBool(args, "includeSubordinates");
                },
                Handler = handler.GraphRead
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_search",
                Description = "Searches graphs by name, labels, and words in their data",
                RequestType = RequestTypeEnum.GraphSearch,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "name": { "type": "string", "description": "Graph name filter" },
                        "labels": {
                            "type": "array",
                            "items": { "type": "string" },
                            "description": "Label filters"
                        },
                        "dataQuery": { "type": "string", "description": "Full-text query over string values in the data: words are ANDed, \"double quotes\" match a phrase, a trailing * matches a prefix, uppercase OR matches either term" },
                        "maxResults": { "type": "integer", "description": "Maximum results to return" }
                    }
                    """)),
                Bind = (args, req) => { req.SearchRequest = BindSearch(args); },
                Handler = handler.GraphSearch
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_statistics",
                Description = "Gets node, edge, label, tag, and vector counts for a graph",
                RequestType = RequestTypeEnum.GraphStatistics,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" }
                    }
                    """), "graphGuid"),
                Bind = (args, req) => { req.GraphGUID = GetGuid(args, "graphGuid"); },
                Handler = handler.GraphStatistics
            });

            #endregion

            #region Node-Read

            tools.Add(new ChatToolDefinition
            {
                Name = "node_readallingraph",
                Description = "Lists nodes in a graph as a paginated enumeration result (Objects, TotalRecords, RecordsRemaining)",
                RequestType = RequestTypeEnum.NodeReadAllInGraph,
                Schema = GraphScopedPagedSchema(),
                Bind = BindGraphScopedPaged,
                Handler = handler.NodeReadAllInGraph
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_get",
                Description = "Reads a node by GUID",
                RequestType = RequestTypeEnum.NodeRead,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "nodeGuid": { "type": "string", "description": "Node GUID" },
                        "includeData": { "type": "boolean", "description": "Include node data" },
                        "includeSubordinates": { "type": "boolean", "description": "Include labels, tags, vectors" }
                    }
                    """), "graphGuid", "nodeGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.NodeGUID = GetGuid(args, "nodeGuid");
                    req.IncludeData = GetBool(args, "includeData");
                    req.IncludeSubordinates = GetBool(args, "includeSubordinates");
                },
                Handler = handler.NodeRead
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_search",
                Description = "Searches nodes in a graph by name, labels, and words in their data",
                RequestType = RequestTypeEnum.NodeSearch,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "name": { "type": "string", "description": "Node name filter" },
                        "labels": {
                            "type": "array",
                            "items": { "type": "string" },
                            "description": "Label filters"
                        },
                        "dataQuery": { "type": "string", "description": "Full-text query over string values in the data: words are ANDed, \"double quotes\" match a phrase, a trailing * matches a prefix, uppercase OR matches either term" },
                        "maxResults": { "type": "integer", "description": "Maximum results to return" }
                    }
                    """), "graphGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.SearchRequest = BindSearch(args);
                },
                Handler = handler.NodeSearch
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_neighbors",
                Description = "Lists the neighbors of a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.NodeNeighbors,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.NodeNeighbors
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_children",
                Description = "Lists the child nodes of a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.NodeChildren,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.NodeChildren
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_parents",
                Description = "Lists the parent nodes of a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.NodeParents,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.NodeParents
            });

            #endregion

            #region Edge-Read

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_readallingraph",
                Description = "Lists edges in a graph as a paginated enumeration result (Objects, TotalRecords, RecordsRemaining)",
                RequestType = RequestTypeEnum.EdgeReadAllInGraph,
                Schema = GraphScopedPagedSchema(),
                Bind = BindGraphScopedPaged,
                Handler = handler.EdgeReadAllInGraph
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_get",
                Description = "Reads an edge by GUID",
                RequestType = RequestTypeEnum.EdgeRead,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "edgeGuid": { "type": "string", "description": "Edge GUID" }
                    }
                    """), "graphGuid", "edgeGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.EdgeGUID = GetGuid(args, "edgeGuid");
                },
                Handler = handler.EdgeRead
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_search",
                Description = "Searches edges in a graph by name, labels, and words in their data",
                RequestType = RequestTypeEnum.EdgeSearch,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "name": { "type": "string", "description": "Edge name filter" },
                        "labels": {
                            "type": "array",
                            "items": { "type": "string" },
                            "description": "Label filters"
                        },
                        "dataQuery": { "type": "string", "description": "Full-text query over string values in the data: words are ANDed, \"double quotes\" match a phrase, a trailing * matches a prefix, uppercase OR matches either term" },
                        "maxResults": { "type": "integer", "description": "Maximum results to return" }
                    }
                    """), "graphGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.SearchRequest = BindSearch(args);
                },
                Handler = handler.EdgeSearch
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_betweennodes",
                Description = "Lists edges between two nodes as a paginated enumeration result",
                RequestType = RequestTypeEnum.EdgeBetween,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "fromNodeGuid": { "type": "string", "description": "Source node GUID" },
                        "toNodeGuid": { "type": "string", "description": "Destination node GUID" },
                        "maxResults": { "type": "integer", "description": "Maximum results to return (default 1000)" },
                        "skip": { "type": "integer", "description": "Number of records to skip (default 0)" }
                    }
                    """), "graphGuid", "fromNodeGuid", "toNodeGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.FromGUID = GetGuid(args, "fromNodeGuid");
                    req.ToGUID = GetGuid(args, "toNodeGuid");
                    BindPagination(args, req);
                },
                Handler = handler.EdgesBetween
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_fromnode",
                Description = "Lists edges originating from a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.EdgesFromNode,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.EdgesFromNode
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_tonode",
                Description = "Lists edges terminating at a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.EdgesToNode,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.EdgesToNode
            });

            #endregion

            #region Vector-Search

            tools.Add(new ChatToolDefinition
            {
                Name = "vector_search",
                Description = "Semantic similarity search over graph vectors.  Provide natural-language text; the server embeds it and returns the most similar nodes with scores as a paginated enumeration result.",
                RequestType = RequestTypeEnum.VectorSearch,
                RequiresEmbedding = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID to search within" },
                        "text": { "type": "string", "description": "Natural-language text to search for" },
                        "topK": { "type": "integer", "description": "Number of results to return (default 8)" },
                        "minScore": { "type": "number", "description": "Minimum similarity score between -1 and 1" },
                        "maxResults": { "type": "integer", "description": "Maximum results to return (default 1000)" },
                        "skip": { "type": "integer", "description": "Number of records to skip (default 0)" }
                    }
                    """), "graphGuid", "text"),
                Bind = (args, req) =>
                {
                    VectorSearchRequest vsr = new VectorSearchRequest();
                    vsr.GraphGUID = GetGuid(args, "graphGuid");
                    req.GraphGUID = vsr.GraphGUID;
                    int? topK = GetInt(args, "topK");
                    if (topK != null) vsr.TopK = topK.Value;
                    double? minScore = GetDouble(args, "minScore");
                    if (minScore != null) vsr.MinimumScore = (float)minScore.Value;
                    req.VectorSearchRequest = vsr;
                    BindPagination(args, req);
                },
                Handler = handler.VectorSearch
            });

            #endregion

            #region Label-Tag-Read

            tools.Add(new ChatToolDefinition
            {
                Name = "label_readallingraph",
                Description = "Lists labels in a graph as a paginated enumeration result",
                RequestType = RequestTypeEnum.LabelReadAllInGraph,
                Schema = GraphScopedPagedSchema(),
                Bind = BindGraphScopedPaged,
                Handler = handler.LabelReadAllInGraph
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "label_readmanynode",
                Description = "Lists the labels attached to a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.LabelReadManyNode,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.LabelReadManyNode
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "label_readmanyedge",
                Description = "Lists the labels attached to an edge as a paginated enumeration result",
                RequestType = RequestTypeEnum.LabelReadManyEdge,
                Schema = EdgeTargetPagedSchema(),
                Bind = BindEdgeTargetPaged,
                Handler = handler.LabelReadManyEdge
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "tag_readallingraph",
                Description = "Lists tags in a graph as a paginated enumeration result",
                RequestType = RequestTypeEnum.TagReadAllInGraph,
                Schema = GraphScopedPagedSchema(),
                Bind = BindGraphScopedPaged,
                Handler = handler.TagReadAllInGraph
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "tag_readmanynode",
                Description = "Lists the tags attached to a node as a paginated enumeration result",
                RequestType = RequestTypeEnum.TagReadManyNode,
                Schema = NodeTargetPagedSchema(),
                Bind = BindNodeTargetPaged,
                Handler = handler.TagReadManyNode
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "tag_readmanyedge",
                Description = "Lists the tags attached to an edge as a paginated enumeration result",
                RequestType = RequestTypeEnum.TagReadManyEdge,
                Schema = EdgeTargetPagedSchema(),
                Bind = BindEdgeTargetPaged,
                Handler = handler.TagReadManyEdge
            });

            #endregion

            #region Mutations

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_create",
                Description = "Creates a new graph in LiteGraph",
                RequestType = RequestTypeEnum.GraphCreate,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "name": { "type": "string", "description": "Graph name" }
                    }
                    """), "name"),
                Bind = (args, req) => { req.Graph = new Graph { Name = GetString(args, "name") }; },
                Handler = handler.GraphCreate
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_update",
                Description = "Updates a graph.  Supply the full graph object; omitted fields are cleared.",
                RequestType = RequestTypeEnum.GraphUpdate,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "graph": { "type": "object", "description": "Full graph object" }
                    }
                    """), "graphGuid", "graph"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.Graph = GetObject<Graph>(args, "graph");
                    if (req.Graph != null && req.GraphGUID != null) req.Graph.GUID = req.GraphGUID.Value;
                },
                Handler = handler.GraphUpdate
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "graph_delete",
                Description = "Deletes a graph",
                RequestType = RequestTypeEnum.GraphDelete,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "force": { "type": "boolean", "description": "Delete contained nodes and edges as well" }
                    }
                    """), "graphGuid"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.Force = GetBool(args, "force");
                },
                Handler = handler.GraphDelete
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_create",
                Description = "Creates a node in a graph",
                RequestType = RequestTypeEnum.NodeCreate,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "node": { "type": "object", "description": "Node object with name, data, labels, tags" }
                    }
                    """), "graphGuid", "node"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.Node = GetObject<Node>(args, "node");
                },
                Handler = handler.NodeCreate
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_update",
                Description = "Updates a node.  Supply the full node object; omitted fields are cleared.",
                RequestType = RequestTypeEnum.NodeUpdate,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "nodeGuid": { "type": "string", "description": "Node GUID" },
                        "node": { "type": "object", "description": "Full node object" }
                    }
                    """), "graphGuid", "nodeGuid", "node"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.NodeGUID = GetGuid(args, "nodeGuid");
                    req.Node = GetObject<Node>(args, "node");
                    if (req.Node != null && req.NodeGUID != null) req.Node.GUID = req.NodeGUID.Value;
                },
                Handler = handler.NodeUpdate
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "node_delete",
                Description = "Deletes a node",
                RequestType = RequestTypeEnum.NodeDelete,
                Mutation = true,
                Schema = NodeTargetSchema(),
                Bind = BindNodeTarget,
                Handler = handler.NodeDelete
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_create",
                Description = "Creates an edge between two nodes",
                RequestType = RequestTypeEnum.EdgeCreate,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "edge": { "type": "object", "description": "Edge object with from, to, name, cost, data, labels, tags" }
                    }
                    """), "graphGuid", "edge"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.Edge = GetObject<Edge>(args, "edge");
                },
                Handler = handler.EdgeCreate
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_update",
                Description = "Updates an edge.  Supply the full edge object; omitted fields are cleared.",
                RequestType = RequestTypeEnum.EdgeUpdate,
                Mutation = true,
                Schema = SchemaOf(ParseProperties("""
                    {
                        "graphGuid": { "type": "string", "description": "Graph GUID" },
                        "edgeGuid": { "type": "string", "description": "Edge GUID" },
                        "edge": { "type": "object", "description": "Full edge object" }
                    }
                    """), "graphGuid", "edgeGuid", "edge"),
                Bind = (args, req) =>
                {
                    req.GraphGUID = GetGuid(args, "graphGuid");
                    req.EdgeGUID = GetGuid(args, "edgeGuid");
                    req.Edge = GetObject<Edge>(args, "edge");
                    if (req.Edge != null && req.EdgeGUID != null) req.Edge.GUID = req.EdgeGUID.Value;
                },
                Handler = handler.EdgeUpdate
            });

            tools.Add(new ChatToolDefinition
            {
                Name = "edge_delete",
                Description = "Deletes an edge",
                RequestType = RequestTypeEnum.EdgeDelete,
                Mutation = true,
                Schema = EdgeTargetSchema(),
                Bind = BindEdgeTarget,
                Handler = handler.EdgeDelete
            });

            #endregion

            return tools;
        }

        #endregion

        #region Private-Methods

        private static Serializer _Serializer = new Serializer();

        private static object SchemaOf(JsonElement properties, params string[] required)
        {
            // Property schemas are JSON text parsed once (anonymous objects cannot be serialized under Native AOT); the
            // schema is a dictionary so its JSON keeps the order type, properties, required.
            Dictionary<string, object> schema = new Dictionary<string, object>
            {
                { "type", "object" },
                { "properties", properties }
            };

            if (required != null && required.Length > 0) schema.Add("required", required);
            return schema;
        }

        private static JsonElement ParseProperties(string json)
        {
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                return document.RootElement.Clone();
            }
        }

        private static object NodeTargetSchema()
        {
            return SchemaOf(ParseProperties("""
                {
                    "graphGuid": { "type": "string", "description": "Graph GUID" },
                    "nodeGuid": { "type": "string", "description": "Node GUID" }
                }
                """), "graphGuid", "nodeGuid");
        }

        private static object EdgeTargetSchema()
        {
            return SchemaOf(ParseProperties("""
                {
                    "graphGuid": { "type": "string", "description": "Graph GUID" },
                    "edgeGuid": { "type": "string", "description": "Edge GUID" }
                }
                """), "graphGuid", "edgeGuid");
        }

        private static JsonElement PaginationProperties()
        {
            return ParseProperties("""
                {
                    "maxResults": { "type": "integer", "description": "Maximum results to return (default 1000)" },
                    "skip": { "type": "integer", "description": "Number of records to skip (default 0)" }
                }
                """);
        }

        private static object GraphScopedPagedSchema()
        {
            return SchemaOf(ParseProperties("""
                {
                    "graphGuid": { "type": "string", "description": "Graph GUID" },
                    "maxResults": { "type": "integer", "description": "Maximum results to return (default 1000)" },
                    "skip": { "type": "integer", "description": "Number of records to skip (default 0)" }
                }
                """), "graphGuid");
        }

        private static object NodeTargetPagedSchema()
        {
            return SchemaOf(ParseProperties("""
                {
                    "graphGuid": { "type": "string", "description": "Graph GUID" },
                    "nodeGuid": { "type": "string", "description": "Node GUID" },
                    "maxResults": { "type": "integer", "description": "Maximum results to return (default 1000)" },
                    "skip": { "type": "integer", "description": "Number of records to skip (default 0)" }
                }
                """), "graphGuid", "nodeGuid");
        }

        private static object EdgeTargetPagedSchema()
        {
            return SchemaOf(ParseProperties("""
                {
                    "graphGuid": { "type": "string", "description": "Graph GUID" },
                    "edgeGuid": { "type": "string", "description": "Edge GUID" },
                    "maxResults": { "type": "integer", "description": "Maximum results to return (default 1000)" },
                    "skip": { "type": "integer", "description": "Number of records to skip (default 0)" }
                }
                """), "graphGuid", "edgeGuid");
        }

        private static void BindNodeTarget(JsonElement? args, RequestContext req)
        {
            req.GraphGUID = GetGuid(args, "graphGuid");
            req.NodeGUID = GetGuid(args, "nodeGuid");
        }

        private static void BindEdgeTarget(JsonElement? args, RequestContext req)
        {
            req.GraphGUID = GetGuid(args, "graphGuid");
            req.EdgeGUID = GetGuid(args, "edgeGuid");
        }

        private static void BindGraphScopedPaged(JsonElement? args, RequestContext req)
        {
            req.GraphGUID = GetGuid(args, "graphGuid");
            BindPagination(args, req);
        }

        private static void BindNodeTargetPaged(JsonElement? args, RequestContext req)
        {
            BindNodeTarget(args, req);
            BindPagination(args, req);
        }

        private static void BindEdgeTargetPaged(JsonElement? args, RequestContext req)
        {
            BindEdgeTarget(args, req);
            BindPagination(args, req);
        }

        private static void BindPagination(JsonElement? args, RequestContext req)
        {
            int? maxResults = GetInt(args, "maxResults");
            if (maxResults != null && maxResults.Value >= 1 && maxResults.Value <= 1000) req.MaxKeys = maxResults.Value;

            int? skip = GetInt(args, "skip");
            if (skip != null && skip.Value >= 0) req.Skip = skip.Value;
        }

        private static SearchRequest BindSearch(JsonElement? args)
        {
            SearchRequest search = new SearchRequest();
            string name = GetString(args, "name");
            if (!String.IsNullOrEmpty(name)) search.Name = name;
            List<string> labels = GetStringList(args, "labels");
            if (labels != null && labels.Count > 0) search.Labels = labels;
            int? maxResults = GetInt(args, "maxResults");
            if (maxResults != null) search.MaxResults = maxResults.Value;
            string dataQuery = GetString(args, "dataQuery");
            if (!String.IsNullOrWhiteSpace(dataQuery))
            {
                // Text searches return the most relevant objects first, so a model reading the top results sees the best matches.
                search.DataQuery = dataQuery;
                search.Ordering = EnumerationOrderEnum.Relevance;
            }
            return search;
        }

        private static Guid? GetGuid(JsonElement? args, string name)
        {
            string val = GetString(args, name);
            if (String.IsNullOrEmpty(val)) return null;
            return Guid.Parse(val);
        }

        private static string GetString(JsonElement? args, string name)
        {
            if (args == null) return null;
            if (!args.Value.TryGetProperty(name, out JsonElement prop)) return null;
            if (prop.ValueKind != JsonValueKind.String) return null;
            return prop.GetString();
        }

        private static bool GetBool(JsonElement? args, string name)
        {
            if (args == null) return false;
            if (!args.Value.TryGetProperty(name, out JsonElement prop)) return false;
            return (prop.ValueKind == JsonValueKind.True);
        }

        private static int? GetInt(JsonElement? args, string name)
        {
            if (args == null) return null;
            if (!args.Value.TryGetProperty(name, out JsonElement prop)) return null;
            if (prop.ValueKind != JsonValueKind.Number) return null;
            return prop.GetInt32();
        }

        private static double? GetDouble(JsonElement? args, string name)
        {
            if (args == null) return null;
            if (!args.Value.TryGetProperty(name, out JsonElement prop)) return null;
            if (prop.ValueKind != JsonValueKind.Number) return null;
            return prop.GetDouble();
        }

        private static List<string> GetStringList(JsonElement? args, string name)
        {
            if (args == null) return null;
            if (!args.Value.TryGetProperty(name, out JsonElement prop)) return null;
            if (prop.ValueKind != JsonValueKind.Array) return null;
            return prop.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString())
                .Where(s => !String.IsNullOrEmpty(s))
                .ToList();
        }

        private static T GetObject<T>(JsonElement? args, string name) where T : class
        {
            if (args == null) return null;
            if (!args.Value.TryGetProperty(name, out JsonElement prop)) return null;
            if (prop.ValueKind != JsonValueKind.Object) return null;
            return _Serializer.DeserializeJson<T>(prop.GetRawText());
        }

        #endregion
    }
}
