from lib import Req, Folder, DOCS
from folders_a import T, TG, enum_body, ENUM_DOC, NEXT_PAGE, ENVELOPE

INCL = [("incldata", None, "Include each object's `Data`.", False), ("inclsub", None, "Include labels, tags, and vectors.", False)]
RETURN_MODE = [("return", "minimal", "`full` (default) returns each created object with its labels, tags, and vectors; `minimal` returns the objects only, which is faster for large batches.", False)]

# ---------------------------------------------------------------------------------------------------------------------

graph_body = {"Name": "Supply chain", "Labels": ["production"], "Tags": {"owner": "data-platform"},
              "Data": {"description": "Suppliers, plants, and the parts that flow between them."}}
graphs = Folder("Graphs", f"""
A graph holds nodes and edges, and can carry its own `Labels`, `Tags`, `Data`, and `Vectors`.

**Create graph** saves `{{{{graphGuid}}}}` (an empty graph). When `{{{{graphGuid}}}}` is empty, the next request that needs a graph imports the sample graph instead, so search and algorithm requests have data to work on.

Searching graphs (by name, labels, tags, `Expr`, or full text) is in the **Search** folder; exports and imports are in **Import & Export**; checking many node and edge GUIDs at once is in **Nodes**.

Docs: [REST_API.md]({DOCS}REST_API.md#graph-apis)
""", [
    Req("Create graph", "PUT", T + "/graphs", body=graph_body, expect=[200, 201], sets={"graphGuid": "json.GUID"},
        doc="Creates a graph. Nodes and edges are added separately (or in bulk, or by import).", returns="The created `Graph`."),
    Req("List graphs", "GET", T + "/graphs", paged=True, query=INCL, doc="Lists the tenant's graphs.", returns=ENVELOPE + " of `Graph`."),
    Req("List graphs by GUID", "GET", T + "/graphs", query=[("guids", "{{graphGuid}}", "Comma-separated graph GUIDs.")], doc="Reads several graphs in one request.", returns=ENVELOPE),
    Req("Read all graphs in tenant", "GET", T + "/graphs/all", paged=True, query=INCL, doc="Lists every graph in the tenant.", returns=ENVELOPE),
    Req("Enumerate graphs", "GET", "/v2.0/tenants/:tenantGuid/graphs", paged=True, tests_extra=NEXT_PAGE, doc="Pages through graphs with the shared query parameters.", returns=ENVELOPE),
    Req("Enumerate graphs (filtered)", "POST", "/v2.0/tenants/:tenantGuid/graphs", body=enum_body({"DataQuery": None}), tests_extra=NEXT_PAGE,
        doc=ENUM_DOC + " Also accepts `DataQuery` for full-text search; see **Search**.", returns=ENVELOPE),
    Req("Read graph", "GET", TG, query=INCL, doc="Reads one graph.", returns="`Graph`."),
    Req("Check graph exists", "HEAD", TG, doc="`200` if the graph exists, `404` if not."),
    Req("Read graph statistics", "GET", TG + "/stats", doc="Counts of nodes, edges, labels, tags, and vectors in the graph.", returns="`GraphStatistics`."),
    Req("Read statistics for all graphs", "GET", T + "/graphs/stats", doc="Counts for every graph in the tenant, keyed by graph GUID.", returns="Map of graph GUID to `GraphStatistics`."),
    Req("Update graph", "PUT", TG, body=dict(graph_body, Name="Supply chain (2027)"), doc="Replaces the graph's name, labels, tags, and data. Nodes and edges are unchanged.", returns="The updated `Graph`."),
    Req("Delete graph", "DELETE", TG, clears=["graphGuid"], expect=[200, 204], destructive=True,
        doc="Deletes an empty graph. A graph that still has nodes or edges returns `409`; use the cascade request below."),
    Req("Delete graph (cascade)", "DELETE", TG, query=[("force", None, "Delete the graph's nodes, edges, labels, tags, and vectors too.")],
        clears=["graphGuid"], expect=[200, 204], destructive="Deletes the graph and everything in it.", doc="Deletes the graph and all of its contents."),
    Req("Delete all graphs in tenant", "DELETE", T + "/graphs/all", clears=["graphGuid"], expect=[200, 204, 409],
        destructive="Deletes every empty graph in the tenant.", doc="""
Deletes the tenant's graphs one at a time. Only empty graphs can be deleted this way (there is no `force` option here): the request stops with `409` at the first graph that still has nodes or edges, and graphs deleted before it stay deleted. Empty graphs first with **Nodes > Delete all nodes in tenant**, or delete each graph with **Delete graph (cascade)**."""),
])

# ---------------------------------------------------------------------------------------------------------------------

node_body = {"Name": "Barbara Liskov", "Labels": ["Person"], "Tags": {"field": "computing"},
             "Data": {"role": "computer scientist", "city": "Los Angeles", "bio": "Developed the Liskov substitution principle and the CLU language."},
             "Vectors": [{"Model": "example-model", "Dimensionality": 3, "Content": "Barbara Liskov", "Vectors": [0.12, 0.31, 0.77]}]}
nodes = Folder("Nodes", f"""
Nodes are the objects in a graph. Each has a `Name`, `Labels` (strings), `Tags` (key/value strings), arbitrary JSON `Data`, and any number of `Vectors`.

Labels, tags, and vectors sent with a node are created with it. **Create node** saves `{{{{nodeGuid}}}}`. Searches over nodes are in **Search**; neighbors, parents, children, and subgraphs are in **Traversal & Routes**.

Docs: [REST_API.md]({DOCS}REST_API.md#node-apis)
""", [
    Req("Create node", "PUT", TG + "/nodes", body=node_body, expect=[200, 201], sets={"nodeGuid": "json.GUID"},
        doc="Creates a node with its labels, tags, and vectors. `GUID` is generated when omitted.", returns="The created `Node`."),
    Req("Create multiple nodes", "PUT", TG + "/nodes/bulk", query=RETURN_MODE, expect=[200, 201],
        body=[{"Name": "Edsger Dijkstra", "Labels": ["Person"], "Data": {"role": "computer scientist", "bio": "Shortest path algorithm and structured programming."}},
              {"Name": "Donald Knuth", "Labels": ["Person"], "Data": {"role": "computer scientist", "bio": "The Art of Computer Programming and the TeX typesetting system."}}],
        doc="Creates many nodes in one request and one write transaction. Much faster than one request per node.", returns="Array of created `Node`."),
    Req("List nodes", "GET", TG + "/nodes", paged=True, query=INCL, doc="Lists the graph's nodes.", returns=ENVELOPE + " of `Node`."),
    Req("List nodes by GUID", "GET", TG + "/nodes", query=[("guids", "{{nodeGuid}},{{nodeGuid2}}", "Comma-separated node GUIDs.")], doc="Reads several nodes in one request.", returns=ENVELOPE),
    Req("Read all nodes in graph", "GET", TG + "/nodes/all", paged=True, query=INCL, doc="Lists every node in the graph.", returns=ENVELOPE),
    Req("Read all nodes in tenant", "GET", T + "/nodes/all", paged=True, query=INCL, doc="Lists nodes across every graph in the tenant.", returns=ENVELOPE),
    Req("Enumerate nodes", "GET", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/nodes", paged=True, tests_extra=NEXT_PAGE, doc="Pages through nodes with the shared query parameters.", returns=ENVELOPE),
    Req("Enumerate nodes (filtered)", "POST", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/nodes",
        body=enum_body({"Labels": ["Person"], "IncludeData": True}), tests_extra=NEXT_PAGE,
        doc=ENUM_DOC + " Also accepts `DataQuery` for full-text search; see **Search**.", returns=ENVELOPE),
    Req("Read node", "GET", TG + "/nodes/:nodeGuid", query=INCL, doc="Reads one node.", returns="`Node`."),
    Req("Check node exists", "HEAD", TG + "/nodes/:nodeGuid", doc="`200` if the node exists, `404` if not."),
    Req("Read most connected nodes", "GET", TG + "/nodes/mostconnected", paged=True, query=INCL,
        doc="Nodes ordered by edge count, highest first. Each node includes `EdgesIn`, `EdgesOut`, and `EdgesTotal`.", returns=ENVELOPE),
    Req("Read least connected nodes", "GET", TG + "/nodes/leastconnected", paged=True, query=INCL,
        doc="Nodes ordered by edge count, lowest first. Useful for finding orphans.", returns=ENVELOPE),
    Req("Check node and edge existence in batch", "POST", TG + "/existence",
        body={"Nodes": ["{{nodeGuid}}", "00000000-0000-0000-0000-000000000001"], "Edges": ["{{edgeGuid}}"],
              "EdgesBetween": [{"From": "{{nodeGuid}}", "To": "{{nodeGuid2}}"}]},
        doc="Checks many node GUIDs, edge GUIDs, and from/to pairs in one round trip, for example before a sync. `00000000-0000-0000-0000-000000000001` is a GUID that does not exist, so the response shows it under `MissingNodes`.",
        returns="`ExistenceResult` with `ExistingNodes`, `MissingNodes`, `ExistingEdges`, `MissingEdges`, `ExistingEdgesBetween`, and `MissingEdgesBetween`."),
    Req("Update node", "PUT", TG + "/nodes/:nodeGuid",
        body={"Name": "Ada Lovelace", "Labels": ["Person", "Author"], "Tags": {"field": "math"},
              "Data": {"role": "mathematician", "city": "London", "born": 1815, "bio": "Wrote the first published algorithm and the Notes on the Analytical Engine."}},
        doc="Replaces the node's name, labels, tags, and data. Send the complete object: omitted labels and tags are removed.", returns="The updated `Node`."),
    Req("Delete node", "DELETE", TG + "/nodes/:nodeGuid", clears=["nodeGuid"], expect=[200, 204], destructive=True,
        doc="Deletes the node and every edge connected to it."),
    Req("Delete multiple nodes", "DELETE", TG + "/nodes/bulk", body=["{{nodeGuid}}", "{{nodeGuid2}}"], clears=["nodeGuid", "nodeGuid2"], expect=[200, 204], destructive=True,
        doc="Deletes the nodes whose GUIDs are in the body, and their edges."),
    Req("Delete all nodes in graph", "DELETE", TG + "/nodes/all", clears=["nodeGuid", "nodeGuid2"], expect=[200, 204],
        destructive="Deletes every node and edge in the graph.", doc="Empties the graph. The graph itself remains."),
    Req("Delete all nodes in tenant", "DELETE", T + "/nodes/all", clears=["nodeGuid", "nodeGuid2"], expect=[200, 204],
        destructive="Deletes every node and edge in every graph of the tenant.", doc="Empties every graph in the tenant."),
])

# ---------------------------------------------------------------------------------------------------------------------

edge_body = {"Name": "Ada Lovelace -> Grace Hopper", "From": "{{nodeGuid}}", "To": "{{nodeGuid2}}", "Cost": 5, "Labels": ["INFLUENCED"],
             "Tags": {"confidence": "low"}, "Data": {"note": "Both wrote programs long before the field had a name."}}
edges = Folder("Edges", f"""
Edges connect two nodes, `From` -> `To`, and carry a numeric `Cost` used by route finding, plus `Labels`, `Tags`, `Data`, and `Vectors` like nodes.

**Create edge** connects `{{{{nodeGuid}}}}` to `{{{{nodeGuid2}}}}` and saves `{{{{edgeGuid}}}}`. Edges into and out of a node are in **Traversal & Routes**; searches are in **Search**.

Docs: [REST_API.md]({DOCS}REST_API.md#edge-apis)
""", [
    Req("Create edge", "PUT", TG + "/edges", body=edge_body, expect=[200, 201], sets={"edgeGuid": "json.GUID"},
        doc="Creates an edge. Both nodes must exist in the graph.", returns="The created `Edge`."),
    Req("Create multiple edges", "PUT", TG + "/edges/bulk", query=RETURN_MODE, expect=[200, 201],
        body=[{"Name": "Grace Hopper -> Ada Lovelace", "From": "{{nodeGuid2}}", "To": "{{nodeGuid}}", "Cost": 5, "Labels": ["ADMIRED"]},
              {"Name": "Ada Lovelace -> Ada Lovelace", "From": "{{nodeGuid}}", "To": "{{nodeGuid}}", "Cost": 0, "Labels": ["SELF"]}],
        doc="Creates many edges in one request.", returns="Array of created `Edge`."),
    Req("List edges", "GET", TG + "/edges", paged=True, query=INCL, doc="Lists the graph's edges.", returns=ENVELOPE + " of `Edge`."),
    Req("List edges by GUID", "GET", TG + "/edges", query=[("guids", "{{edgeGuid}}", "Comma-separated edge GUIDs.")], doc="Reads several edges in one request.", returns=ENVELOPE),
    Req("Read all edges in graph", "GET", TG + "/edges/all", paged=True, query=INCL, doc="Lists every edge in the graph.", returns=ENVELOPE),
    Req("Read all edges in tenant", "GET", T + "/edges/all", paged=True, query=INCL, doc="Lists edges across every graph in the tenant.", returns=ENVELOPE),
    Req("Enumerate edges", "GET", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/edges", paged=True, tests_extra=NEXT_PAGE, doc="Pages through edges with the shared query parameters.", returns=ENVELOPE),
    Req("Enumerate edges (filtered)", "POST", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/edges",
        body=enum_body({"Ordering": "CostAscending"}), tests_extra=NEXT_PAGE, doc=ENUM_DOC + " Also accepts `DataQuery`; see **Search**.", returns=ENVELOPE),
    Req("Read edge", "GET", TG + "/edges/:edgeGuid", query=INCL, doc="Reads one edge.", returns="`Edge`."),
    Req("Check edge exists", "HEAD", TG + "/edges/:edgeGuid", doc="`200` if the edge exists, `404` if not."),
    Req("Read edges between two nodes", "GET", TG + "/edges/between", paged=True,
        query=[("from", "{{nodeGuid}}", "Source node GUID."), ("to", "{{nodeGuid2}}", "Target node GUID.")] + INCL,
        doc="Edges that go directly from one node to another (direction matters).", returns=ENVELOPE),
    Req("Read edges among nodes", "POST", TG + "/edges/among",
        body={"NodeGUIDs": ["{{nodeGuid}}", "{{nodeGuid2}}"], "MaxResults": 10000},
        doc="Every edge whose `From` and `To` are both in `NodeGUIDs`, in both directions and including self-loops, for example the edges among the nodes drawn on a canvas. `NodeGUIDs` takes 1 to 1,000 distinct GUIDs (duplicates are removed); `MaxResults` is optional, 1 to 100,000, default 10,000. Edges are ordered by creation time, then GUID, and returned without `Data` or subordinates. Node GUIDs from another tenant or graph never match. An empty list or an out-of-range value returns `400`.",
        returns="Array of `Edge` (not the enumeration envelope)."),
    Req("Update edge", "PUT", TG + "/edges/:edgeGuid",
        body={"Name": "Ada Lovelace -> Alan Turing", "From": "{{nodeGuid}}", "To": "{{nodeGuid2}}", "Cost": 1, "Labels": ["INFLUENCED"],
              "Data": {"note": "Updated by the Postman collection."}},
        doc="Replaces the edge's fields, including its endpoints and cost.", returns="The updated `Edge`."),
    Req("Delete edge", "DELETE", TG + "/edges/:edgeGuid", clears=["edgeGuid"], expect=[200, 204], destructive=True, doc="Deletes one edge. The nodes remain."),
    Req("Delete multiple edges", "DELETE", TG + "/edges/bulk", body=["{{edgeGuid}}"], clears=["edgeGuid"], expect=[200, 204], destructive=True,
        doc="Deletes the edges whose GUIDs are in the body."),
    Req("Delete a node's edges", "DELETE", TG + "/nodes/:nodeGuid/edges", clears=["edgeGuid"], expect=[200, 204], destructive=True,
        doc="Deletes every edge into or out of the node. The node remains."),
    Req("Delete edges of multiple nodes", "DELETE", TG + "/nodes/edges/bulk", body=["{{nodeGuid}}", "{{nodeGuid2}}"], clears=["edgeGuid"], expect=[200, 204], destructive=True,
        doc="Deletes every edge into or out of the nodes whose GUIDs are in the body."),
    Req("Delete all edges in graph", "DELETE", TG + "/edges/all", clears=["edgeGuid"], expect=[200, 204],
        destructive="Deletes every edge in the graph.", doc="Removes every edge; nodes remain."),
    Req("Delete all edges in tenant", "DELETE", T + "/edges/all", clears=["edgeGuid"], expect=[200, 204],
        destructive="Deletes every edge in every graph of the tenant.", doc="Removes every edge in the tenant."),
])

# ---------------------------------------------------------------------------------------------------------------------


def subordinate_folder(kind, plural, var, create_body, update_body, bulk_body, doc, docs_anchor):
    K = kind.capitalize()
    P = plural
    base = T + "/" + P
    items = [
        Req(f"Create {kind}", "PUT", base, body=create_body, expect=[200, 201], sets={var: "json.GUID"},
            doc=f"Attaches a {kind} to a node (`NodeGUID`), an edge (`EdgeGUID`), or the graph itself (neither).", returns=f"The created `{K}`."),
        Req(f"Create multiple {P}", "PUT", base + "/bulk", body=bulk_body, query=RETURN_MODE, expect=[200, 201], doc=f"Creates many {P} in one request.", returns=f"Array of created `{K}`."),
        Req(f"List {P}", "GET", base, paged=True, doc=f"Lists the tenant's {P}.", returns=ENVELOPE),
        Req(f"List {P} by GUID", "GET", base, query=[("guids", "{{%s}}" % var, f"Comma-separated {kind} GUIDs.")], doc=f"Reads several {P} in one request.", returns=ENVELOPE),
        Req(f"Enumerate {P}", "GET", f"/v2.0/tenants/:tenantGuid/{P}", paged=True, tests_extra=NEXT_PAGE, doc=f"Pages through {P} with the shared query parameters.", returns=ENVELOPE),
        Req(f"Enumerate {P} (filtered)", "POST", f"/v2.0/tenants/:tenantGuid/{P}", body=enum_body(), tests_extra=NEXT_PAGE, doc=ENUM_DOC + " `DataQuery` is rejected.", returns=ENVELOPE),
        Req(f"Enumerate {P} in graph (filtered)", "POST", f"/v2.0/tenants/:tenantGuid/graphs/:graphGuid/{P}", body=enum_body(), tests_extra=NEXT_PAGE,
            doc=f"Like the tenant-wide enumeration, limited to one graph. " + ENUM_DOC, returns=ENVELOPE),
        Req(f"Read all {P} in tenant", "GET", base + "/all", paged=True, doc=f"Every {kind} in the tenant.", returns=ENVELOPE),
        Req(f"Read all {P} in graph", "GET", TG + f"/{P}/all", paged=True, doc=f"Every {kind} in the graph: on the graph, its nodes, and its edges.", returns=ENVELOPE),
        Req(f"Read {P} attached to the graph", "GET", TG + f"/{P}", paged=True, doc=f"{K}s attached to the graph itself (not to its nodes or edges).", returns=ENVELOPE),
        Req(f"Read node {P}", "GET", TG + f"/nodes/:nodeGuid/{P}", paged=True, doc=f"{K}s attached to one node.", returns=ENVELOPE),
        Req(f"Read edge {P}", "GET", TG + f"/edges/:edgeGuid/{P}", paged=True, doc=f"{K}s attached to one edge.", returns=ENVELOPE),
        Req(f"Read {kind}", "GET", base + "/:" + var, doc=f"Reads one {kind}.", returns=f"`{K}`."),
        Req(f"Check {kind} exists", "HEAD", base + "/:" + var, doc=f"`200` if the {kind} exists, `404` if not."),
        Req(f"Update {kind}", "PUT", base + "/:" + var, body=update_body, doc=f"Replaces the {kind}.", returns=f"The updated `{K}`."),
        Req(f"Delete {kind}", "DELETE", base + "/:" + var, clears=[var], expect=[200, 204], destructive=True, doc=f"Deletes one {kind}."),
        Req(f"Delete multiple {P}", "DELETE", base + "/bulk", body=["{{%s}}" % var], clears=[var], expect=[200, 204], destructive=True, doc=f"Deletes the {P} whose GUIDs are in the body."),
        Req(f"Delete node {P}", "DELETE", TG + f"/nodes/:nodeGuid/{P}", clears=[var], expect=[200, 204], destructive=True, doc=f"Deletes every {kind} on one node."),
        Req(f"Delete edge {P}", "DELETE", TG + f"/edges/:edgeGuid/{P}", expect=[200, 204], destructive=True, doc=f"Deletes every {kind} on one edge."),
        Req(f"Delete {P} attached to the graph", "DELETE", TG + f"/{P}", expect=[200, 204], destructive=True, doc=f"Deletes the {P} on the graph itself; node and edge {P} remain."),
        Req(f"Delete all {P} in graph", "DELETE", TG + f"/{P}/all", clears=[var], expect=[200, 204], destructive=f"Deletes every {kind} in the graph.", doc=f"Deletes {P} on the graph, its nodes, and its edges."),
        Req(f"Delete all {P} in tenant", "DELETE", base + "/all", clears=[var], expect=[200, 204], destructive=f"Deletes every {kind} in the tenant.", doc=f"Deletes every {kind} in every graph."),
    ]
    return Folder(plural.capitalize(), doc + f"\n\nDocs: [REST_API.md]({DOCS}REST_API.md#{docs_anchor})", items)


labels = subordinate_folder(
    "label", "labels", "labelGuid",
    {"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "EdgeGUID": None, "Label": "Scientist"},
    {"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "EdgeGUID": None, "Label": "Mathematician"},
    [{"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "Label": "Victorian"},
     {"GraphGUID": "{{graphGuid}}", "EdgeGUID": "{{edgeGuid}}", "Label": "Documented"}],
    """
Labels are plain strings on a graph, node, or edge (`Labels: ["Person"]`). Searches and enumerations filter on them, and the graph query language matches them as `(n:Person)`.

Usually you set labels with the node or edge itself. These routes manage label records directly: each one has a GUID and names its graph, node, or edge.""", "label-apis")

tags = subordinate_folder(
    "tag", "tags", "tagGuid",
    {"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "EdgeGUID": None, "Key": "era", "Value": "victorian"},
    {"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "EdgeGUID": None, "Key": "era", "Value": "industrial"},
    [{"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "Key": "source", "Value": "archive"},
     {"GraphGUID": "{{graphGuid}}", "EdgeGUID": "{{edgeGuid}}", "Key": "confidence", "Value": "high"}],
    """
Tags are key/value strings on a graph, node, or edge (`Tags: {"field": "math"}`). Searches filter on them with exact key and value matches.

Usually you set tags with the node or edge itself. These routes manage tag records directly.""", "tag-apis")

vector_body = {"GraphGUID": "{{graphGuid}}", "NodeGUID": "{{nodeGuid}}", "EdgeGUID": None, "Model": "example-model", "Dimensionality": 3,
               "Content": "Ada Lovelace, mathematician", "Vectors": [0.1, 0.2, 0.3]}
vectors = subordinate_folder(
    "vector", "vectors", "vectorGuid", vector_body,
    dict(vector_body, Vectors=[0.11, 0.21, 0.31], Content="Ada Lovelace, first programmer"),
    [dict(vector_body, Content="Ada Lovelace, poet of science", Vectors=[0.2, 0.1, 0.4]),
     {"GraphGUID": "{{graphGuid}}", "EdgeGUID": "{{edgeGuid}}", "Model": "example-model", "Dimensionality": 3, "Content": "influence", "Vectors": [0.3, 0.3, 0.1]}],
    """
Vectors are embeddings attached to a graph, node, or edge: `Model`, `Dimensionality`, the source `Content`, and the `Vectors` array of floats. `Dimensionality` must match the array length.

Vector similarity search is in **Search > Vector Search**; HNSW index management is in **Vector Index**. On SQLite, vectors are indexed with HnswLite per graph; on PostgreSQL, with pgvector.""", "vector-apis")

# ---------------------------------------------------------------------------------------------------------------------

traversal = Folder("Traversal & Routes", f"""
Walk the graph from a node: its edges, neighbors, parents (nodes with edges into it), children (nodes it points to), the subgraph around it, and routes between two nodes.

Every list route returns the enumeration envelope and accepts the shared paging parameters.

Docs: [REST_API.md]({DOCS}REST_API.md#traversal-and-networking)
""", [
    Req("Read edges from a node", "GET", TG + "/nodes/:nodeGuid/edges/from", paged=True, query=INCL, doc="Outgoing edges (`From` is the node).", returns=ENVELOPE + " of `Edge`."),
    Req("Read edges to a node", "GET", TG + "/nodes/:nodeGuid/edges/to", paged=True, query=INCL, doc="Incoming edges (`To` is the node).", returns=ENVELOPE),
    Req("Read all edges of a node", "GET", TG + "/nodes/:nodeGuid/edges", paged=True, query=INCL, doc="Incoming and outgoing edges.", returns=ENVELOPE),
    Req("Read edges of a node (filtered)", "POST", TG + "/nodes/:nodeGuid/edges",
        body={"Labels": ["INFLUENCED"], "Tags": {}, "Expr": None, "Ordering": "CostAscending", "IncludeData": True},
        doc="Incoming and outgoing edges filtered by `Labels`, `Tags`, and `Expr`. `DataQuery` is not supported here (`400`).", returns=ENVELOPE),
    Req("Read neighbors", "GET", TG + "/nodes/:nodeGuid/neighbors", paged=True, query=INCL, doc="Nodes connected to this node in either direction.", returns=ENVELOPE + " of `Node`."),
    Req("Read parents", "GET", TG + "/nodes/:nodeGuid/parents", paged=True, query=INCL, doc="Nodes with an edge into this node.", returns=ENVELOPE),
    Req("Read children", "GET", TG + "/nodes/:nodeGuid/children", paged=True, query=INCL, doc="Nodes this node has an edge to.", returns=ENVELOPE),
    Req("Read subgraph around a node", "GET", TG + "/nodes/:nodeGuid/subgraph",
        query=[("maxDepth", "2", "Edge hops from the node (default 2)."), ("maxNodes", "0", "Node limit; 0 is unlimited."), ("maxEdges", "0", "Edge limit; 0 is unlimited.")] + INCL,
        doc="The nodes and edges within `maxDepth` hops of the node, in both directions.", returns="`SearchResult`-shaped object with `Nodes` and `Edges`."),
    Req("Read subgraph statistics", "GET", TG + "/nodes/:nodeGuid/subgraph/stats",
        query=[("maxDepth", "2", "Edge hops from the node."), ("maxNodes", "0", "Node limit; 0 is unlimited."), ("maxEdges", "0", "Edge limit; 0 is unlimited.")],
        doc="Counts for the same subgraph, without returning it. Use it to size a subgraph before reading it.", returns="`GraphStatistics`."),
    Req("Find routes between nodes", "POST", TG + "/routes",
        body={"From": "{{nodeGuid}}", "To": "{{nodeGuid2}}", "EdgeFilter": None, "NodeFilter": None},
        doc="""
Finds routes from `From` to `To` along edge direction, cheapest total `Cost` first. `EdgeFilter` and `NodeFilter` are `Expr` filters over `Data` that edges and nodes on the route must satisfy, for example `{"Left": "note", "Operator": "Contains", "Right": "Bell"}`.""",
        returns="`RouteResponse` with `Routes` (each with `Edges` and `TotalCost`)."),
])

FOLDERS = [graphs, nodes, edges, labels, tags, vectors, traversal]
