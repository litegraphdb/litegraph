import json
from lib import Req, Folder, DOCS
from folders_a import T, TG, enum_body, NEXT_PAGE, NEXT_PAGE_PRE, ENVELOPE

SR = "`SearchResult` with a `Graphs`, `Nodes`, or `Edges` array."

SEARCH_BODY_DOC = """Body is a `SearchRequest`: `Name`, `Labels` (all must match), `Tags` (all must match), `Expr` (a filter over `Data`), `DataQuery` (full text over `Data`), `Ordering`, `Skip`, `MaxResults`, `IncludeData`, and `IncludeSubordinates`. All filters are combined with AND."""

search = Folder("Search", f"""
Find graphs, nodes, and edges by name, labels, tags, structured filters on `Data`, **full-text search over `Data`**, or vector similarity.

## Full-text search over `Data` (v10.3)

Set `DataQuery` on a graph, node, or edge **search**, **read-first**, or **v2.0 enumeration** request. It matches the words in every JSON string value inside `Data` (nested objects and arrays included; keys, numbers, and booleans are not indexed), is combined with every other filter, and returns identical results on SQLite (FTS5) and PostgreSQL (tsvector + GIN).

| Query | Matches `Data` containing |
|---|---|
| `alpha beta` | both words, anywhere (implicit AND) |
| `"new york"` | the phrase, within one string value |
| `eng*` | a word starting with `eng` (at least 2 characters before `*`) |
| `alpha OR beta` | either word; `OR` must be uppercase |
| `a b OR c d` | `a` AND (`b` OR `c`) AND `d` |

Matching is case-insensitive, with no stemming, stop words, or diacritic folding. Any character that is not a letter or digit separates words, so `foo-bar` is the phrase `"foo bar"`. Limits: 1024 characters, 32 terms, 16 words per phrase. An invalid query returns `400` with a message naming the problem.

## Relevance ranking (TF-IDF)

Set `"Ordering": "Relevance"` with a `DataQuery` to sort matches by TF-IDF score, highest first; each result then carries `TextScore`. Scores are computed the same way on both providers, and ties break by GUID. `Relevance` without a `DataQuery` returns `400`.

## Structured filters

- `Labels`: every listed label must be present.
- `Tags`: every key/value pair must match.
- `Expr`: an expression over `Data`, for example `{{"Left": "role", "Operator": "Equals", "Right": "mathematician"}}`. Operators: `Equals`, `NotEquals`, `GreaterThan`, `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo`, `Contains`, `ContainsNot`, `StartsWith`, `EndsWith`, `In`, `NotIn`, `IsNull`, `IsNotNull`, and `And`/`Or` to combine expressions.

The examples run against the sample graph (see **Getting Started**).

Docs: [SEARCH.md]({DOCS}SEARCH.md), [REST_API.md]({DOCS}REST_API.md#graph-apis)
""", [
    Folder("Full-Text Search (DataQuery)", "Match the words in `Data`. Results keep the requested `Ordering`.", [
        Req("Search nodes: phrase and prefix", "POST", TG + "/nodes/search",
            body={"DataQuery": "\"new york\" engineer*", "Ordering": "CreatedDescending", "IncludeData": True},
            doc="Phrase `\"new york\"` AND a word starting with `engineer`. Matches Grace Hopper. " + SEARCH_BODY_DOC, returns=SR),
        Req("Search nodes: either word (OR)", "POST", TG + "/nodes/search",
            body={"DataQuery": "codebreaker OR compilers", "Ordering": "NameAscending", "IncludeData": True},
            doc="`OR` (uppercase) matches either word: Alan Turing and Grace Hopper.", returns=SR),
        Req("Search nodes: text and labels together", "POST", TG + "/nodes/search",
            body={"Labels": ["Person"], "DataQuery": "london mathematician", "Expr": {"Left": "born", "Operator": "GreaterThan", "Right": 1900}, "IncludeData": True},
            doc="`DataQuery` is ANDed with `Labels`, `Tags`, and `Expr`: people whose `Data` mentions both *london* and *mathematician* and who were born after 1900 (Alan Turing).", returns=SR),
        Req("Search edges by text", "POST", TG + "/edges/search", body={"DataQuery": "\"bell labs\"", "IncludeData": True},
            doc="Edge `Data` is indexed too. Matches the Shannon -> Turing edge.", returns=SR),
        Req("Search graphs by text", "POST", T + "/graphs/search", body={"DataQuery": "pioneers", "IncludeData": True},
            doc="Graph `Data` is indexed. Matches the sample graph.", returns=SR),
        Req("Enumerate nodes by text (paged)", "POST", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/nodes",
            body=enum_body({"DataQuery": "mathematician", "MaxResults": 2, "IncludeData": True}), tests_extra=NEXT_PAGE,
            doc="`DataQuery` also works on the v2.0 enumeration routes for graphs, nodes, and edges, with `TotalRecords` and continuation tokens counting only matches. Saves the next page's token to `{{continuationToken}}`.",
            returns=ENVELOPE),
        Req("Enumerate nodes by text (next page)", "POST", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/nodes",
            body=json.dumps(enum_body({"DataQuery": "mathematician", "MaxResults": 2, "IncludeData": True, "ContinuationToken": "__TOKEN__"}), indent=4).replace('"__TOKEN__"', "{{continuationTokenJson}}"),
            prerequest=NEXT_PAGE_PRE, tests_extra=NEXT_PAGE,
            doc="Sends the token saved by the previous request (`{{continuationToken}}`) to read the next page. The pre-request script sends `null` when no token is saved, which reads the first page.", returns=ENVELOPE),
        Req("Enumerate edges by text", "POST", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/edges",
            body=enum_body({"DataQuery": "influenced OR computing", "IncludeData": True}), doc="Full-text enumeration over edges.", returns=ENVELOPE),
        Req("Enumerate graphs by text", "POST", "/v2.0/tenants/:tenantGuid/graphs",
            body=enum_body({"DataQuery": "knowledge graph", "IncludeData": True}), doc="Full-text enumeration over graphs.", returns=ENVELOPE),
        Req("Error: unterminated quote in DataQuery (400)", "POST", TG + "/nodes/search", body={"DataQuery": "\"unterminated phrase"}, expect=[400],
            doc="An unterminated quote, a one-character prefix (`a*`), a dangling `OR`, or a query with no letters or digits returns `400` with a message naming the problem.",
            returns="`ApiErrorResponse`."),
    ]),
    Folder("Relevance Ranking (TF-IDF)", "Sort full-text matches by score with `\"Ordering\": \"Relevance\"`. Each result carries `TextScore`.", [
        Req("Rank nodes by relevance", "POST", TG + "/nodes/search",
            body={"DataQuery": "noise cancelling headphones", "Ordering": "Relevance", "IncludeData": True},
            doc="""
Score = sum over query terms of `sqrt(tf) * idf^2`, divided by `sqrt(word count)`, where `idf = 1 + ln((N + 1) / (df + 1))` over the graph's nodes. Shorter objects with the same matches score higher; rare words weigh more.

The five-star review mentions *noise cancelling* twice and outranks the product description.""", returns=SR + " Each object has `TextScore`."),
        Req("Rank nodes with OR", "POST", TG + "/nodes/search",
            body={"DataQuery": "battery OR noise", "Ordering": "Relevance", "IncludeData": True},
            doc="With `OR`, objects that match more of the alternatives rank higher. All three audio nodes match.", returns=SR),
        Req("Rank edges by relevance", "POST", TG + "/edges/search", body={"DataQuery": "computing OR paper", "Ordering": "Relevance", "IncludeData": True},
            doc="Relevance works the same for edges; statistics are per graph.", returns=SR),
        Req("Rank graphs by relevance", "POST", T + "/graphs/search", body={"DataQuery": "graph OR knowledge", "Ordering": "Relevance", "IncludeData": True},
            doc="For graphs, statistics are per tenant.", returns=SR),
        Req("Rank and page through results", "POST", "/v2.0/tenants/:tenantGuid/graphs/:graphGuid/nodes",
            body=enum_body({"DataQuery": "mathematician OR engineer", "Ordering": "Relevance", "MaxResults": 2, "IncludeData": True}), tests_extra=NEXT_PAGE,
            doc="Enumeration with `Relevance`: pages and continuation tokens follow the ranked order.", returns=ENVELOPE),
        Req("Error: Relevance without DataQuery (400)", "POST", TG + "/nodes/search", body={"Ordering": "Relevance"}, expect=[400],
            doc="`Relevance` needs a `DataQuery` to score against.", returns="`ApiErrorResponse`."),
    ]),
    Folder("Structured Filters", "Name, labels, tags, and `Expr` filters over `Data`.", [
        Req("Search nodes by labels and tags", "POST", TG + "/nodes/search",
            body={"Labels": ["Person"], "Tags": {"field": "math"}, "Ordering": "NameAscending"},
            doc="Nodes labeled `Person` with tag `field=math`. " + SEARCH_BODY_DOC, returns=SR),
        Req("Search nodes by Expr", "POST", TG + "/nodes/search",
            body={"Expr": {"Left": {"Left": "role", "Operator": "Equals", "Right": "mathematician"}, "Operator": "And",
                           "Right": {"Left": "born", "Operator": "LessThan", "Right": 1900}}, "IncludeData": True},
            doc="`Expr` trees combine with `And`/`Or`: mathematicians born before 1900 (Ada Lovelace). `Left` names a `Data` property.", returns=SR),
        Req("Search nodes by name", "POST", TG + "/nodes/search", body={"Name": "Ada Lovelace"}, doc="Exact name match.", returns=SR),
        Req("Search edges by label", "POST", TG + "/edges/search", body={"Labels": ["INFLUENCED"], "Ordering": "CostAscending"},
            doc="Edges labeled `INFLUENCED`, cheapest first.", returns=SR),
        Req("Search graphs by label", "POST", T + "/graphs/search", body={"Labels": ["sample"], "Tags": {"source": "postman"}},
            doc="Graphs labeled `sample` with tag `source=postman`.", returns=SR),
    ]),
    Folder("Read First", "Return only the first match, or `404` when nothing matches. Same body as search.", [
        Req("Read first matching graph", "POST", T + "/graphs/first", body={"Labels": ["sample"], "Ordering": "CreatedAscending"}, expect=[200, 404],
            doc="The oldest graph labeled `sample`.", returns="`Graph`."),
        Req("Read first matching node", "POST", TG + "/nodes/first", body={"DataQuery": "codebreaker", "IncludeData": True}, expect=[200, 404],
            doc="The first node whose `Data` mentions *codebreaker*.", returns="`Node`."),
        Req("Read first matching edge", "POST", TG + "/edges/first", body={"Labels": ["INFLUENCED"], "Ordering": "CostDescending"}, expect=[200, 404],
            doc="The most expensive `INFLUENCED` edge.", returns="`Edge`."),
    ]),
    Folder("Vector Search", """
Nearest-neighbor search over vectors. `Domain` is `Graph`, `Node`, or `Edge`; `SearchType` is `CosineSimilarity`, `CosineDistance`, `EuclidianSimilarity`, `EuclidianDistance`, or `DotProduct`. `TopK` limits results; `MinimumScore`, `MaximumDistance`, and `MinimumInnerProduct` drop weak matches. `Labels`, `Tags`, and `Expr` filter the candidate objects.

On SQLite, a graph with an HNSW index answers unfiltered searches from the index; with filters (or without an index) it scans. On PostgreSQL every search runs in SQL with pgvector. Scores are identical either way.""", [
        Req("Search vectors in a graph", "POST", TG + "/vectors/search",
            body={"Domain": "Node", "SearchType": "CosineSimilarity", "Embeddings": [0.9, 0.15, 0.2], "TopK": 5, "MinimumScore": 0.1, "Labels": [], "Tags": {}, "Expr": None},
            doc="The five nodes whose vectors are most similar to `Embeddings`. Each sample node has a 3-dimensional example vector; this query vector sits closest to the mathematicians. In practice the query vector comes from the same embedding model as the stored vectors, and its length must match their `Dimensionality`.",
            returns=ENVELOPE + " of `VectorSearchResult` (`Score`, `Distance`, `InnerProduct`, and the matching `Graph`, `Node`, or `Edge`)."),
        Req("Search vectors in a tenant", "POST", T + "/vectors",
            body={"GraphGUID": "{{graphGuid}}", "Domain": "Node", "SearchType": "CosineSimilarity", "Embeddings": [0.12, 0.88, 0.45], "TopK": 3, "Labels": ["Review"]},
            doc="Same search through the tenant route, here limited to nodes labeled `Review`. `GraphGUID` selects the graph for `Node` and `Edge` domains; use `Domain: Graph` to search graph-level vectors across the tenant.",
            returns=ENVELOPE),
    ]),
])

# ---------------------------------------------------------------------------------------------------------------------


def q(name, query, params=None, doc="", expect=None, extra=None, sets=None, clears=None):
    body = {"Query": query, "Parameters": params or {}, "MaxResults": 100, "TimeoutSeconds": 30}
    if extra:
        body.update(extra)
    return Req(name, "POST", TG + "/query", body=body, doc=doc, expect=expect, sets=sets, clears=clears,
               returns="`GraphQueryResult` (`Rows`, `RowCount`, `Mutated`, `Plan`, and optional `ExecutionProfile`).")


query = Folder("Graph Query", f"""
LiteGraph's native graph query language, a Cypher-like subset, runs against one graph: `POST .../graphs/{{{{graphGuid}}}}/query`.

```
{{
    "Query": "MATCH (n:Person) WHERE n.data.city = $city RETURN n LIMIT 10",
    "Parameters": {{ "city": "London" }},
    "MaxResults": 100,
    "TimeoutSeconds": 30,
    "MaxScanRows": 1000000,
    "IncludeProfile": false
}}
```

Use `$parameters` for values instead of string concatenation. `MaxResults` bounds the rows returned; `MaxScanRows` bounds aggregates and `ORDER BY`, which read the whole match set (a query that would exceed it returns `400` rather than a wrong answer). Reads need read permission; `CREATE`, `SET`, and `DELETE` need write permission.

Docs: [DSL.md]({DOCS}DSL.md)
""", [
    q("Match nodes by label", "MATCH (n:Person) RETURN n ORDER BY n.name ASC LIMIT 10", doc="Every `Person`, sorted by name."),
    q("Filter nodes with parameters", "MATCH (n:Person) WHERE n.data.city = $city AND n.data.born < $before RETURN n",
      {"city": "London", "before": 1900}, doc="Parameters keep their JSON types: here a string and a number."),
    q("Filter with string predicates", "MATCH (n) WHERE n.name STARTS WITH 'A' OR n.data.bio CONTAINS 'compiler' RETURN n",
      doc="`CONTAINS`, `STARTS WITH`, `ENDS WITH`, `IN [...]`, and comparison operators."),
    q("Match edges and endpoints", "MATCH (a:Person)-[e:INFLUENCED]->(b:Person) RETURN a, e, b",
      doc="Directed edge pattern with labels on both nodes and the edge."),
    q("Match a variable-length path", "MATCH (a:Person)-[p:INFLUENCED*1..3]->(b:Person) WHERE a.guid = $start RETURN a, p, b",
      {"start": "{{nodeGuid}}"}, doc="Everyone reachable from Ada Lovelace in one to three `INFLUENCED` hops."),
    q("Find the shortest path", "MATCH SHORTEST (a:Person)-[p:INFLUENCED*1..5]->(b:Person) WHERE a.guid = $from AND b.guid = $to RETURN p",
      {"from": "{{nodeGuid}}", "to": "{{nodeGuid2}}"}, doc="The shortest `INFLUENCED` path from Ada Lovelace to Grace Hopper."),
    q("Aggregate matched nodes", "MATCH (n:Person) RETURN COUNT(*) AS people, MIN(n.data.born) AS earliest, MAX(n.data.born) AS latest",
      doc="`COUNT`, `SUM`, `AVG`, `MIN`, and `MAX` over the whole match set, bounded by `MaxScanRows`."),
    q("Chain MATCH with WITH", "MATCH (a:Person)-[:INFLUENCED]->(b:Person) WITH a, COUNT(b) AS influenced WHERE influenced > 1 RETURN a, influenced",
      doc="`WITH` groups, filters (HAVING semantics), and passes variables to the next clause: people who influenced more than one person."),
    q("Combine full-text search and tags", "MATCH (n:Review) WHERE n.tags.rating = '5' RETURN n",
      doc="Tag predicates use `n.tags.<key>`. (Full-text `DataQuery` is not part of the query language; use the **Search** routes.)"),
    q("Call a graph algorithm", "CALL litegraph.algo.pagerank() RETURN guid, name, score LIMIT 5",
      doc="Algorithms are callable from the language: `pagerank`, `degree`, `closeness`, `eigenvector`, `betweenness`, `wcc`, `scc`, `labelpropagation`, `louvain`, `clustering`, `kcore`."),
    q("Create a node", "CREATE (n:Person { name: $name, data: $data }) RETURN n",
      {"name": "Margaret Hamilton", "data": {"role": "software engineer", "bio": "Led Apollo flight software development and coined the term software engineering."}},
      doc="Mutations need write permission. The result has `Mutated: true`.",
      sets={"queryNodeGuid": "json.Rows && json.Rows[0] && json.Rows[0].n && json.Rows[0].n.GUID"}),
    q("Update a node", "MATCH (n:Person) WHERE n.guid = $node SET n.name = $name, n.data = $data RETURN n",
      {"node": "{{queryNodeGuid}}", "name": "Margaret Hamilton", "data": {"role": "software engineer", "bio": "Apollo flight software lead at the MIT Instrumentation Laboratory."}},
      doc="`SET` changes `name` and `data`. Updates select the node by GUID (`WHERE n.guid = $node`); this uses the node saved by **Create a node**."),
    q("Delete a node", "MATCH (n:Person) WHERE n.guid = $node DELETE n RETURN n", {"node": "{{queryNodeGuid}}"},
      doc="Deletes the node selected by GUID, and its edges. `DELETE` must be followed by `RETURN`.", clears=["queryNodeGuid"]),
    q("Profile a query", "MATCH (a:Person)-[e]->(b) RETURN a, b LIMIT 20", extra={"IncludeProfile": True, "MaxScanRows": 1000000},
      doc="`IncludeProfile: true` adds `ExecutionProfile` with parse, plan, and execution timings."),
    q("Error: invalid query syntax (400)", "MATCH (n:Person RETURN n", expect=[400], doc="Parse errors return `400` with the position of the problem."),
])

# ---------------------------------------------------------------------------------------------------------------------

TX_DOC = "**Response:** `TransactionResult` with `State`, `RolledBack`, `FailedOperationIndex`, per-operation results, timings, `Provider`, `IsolationLevel`, and retry hints (`Retryable`, `ConcurrencyConflict`, `ProviderErrorCode`)."


def tx(name, ops, doc, expect=None, iso="Default", max_ops=100):
    return Req(name, "POST", TG + "/transaction", body={"MaxOperations": max_ops, "TimeoutSeconds": 30, "IsolationLevel": iso, "Operations": ops},
               doc=doc + "\n\n" + TX_DOC, expect=expect or [200], returns="`TransactionResult`.")


TXA = "{{$randomUUID}}"
transactions = Folder("Transactions", f"""
Apply many changes to one graph atomically: all of them commit, or none do.

Each operation has an `OperationType` (`Create`, `Update`, `Delete`, `Attach`, `Detach`, `Upsert`), an `ObjectType` (`Node`, `Edge`, `Label`, `Tag`, `Vector`), and a `Payload` (create, update, attach, upsert) or `GUID` (delete, detach). Attach and detach add or remove labels, tags, and vectors on a node or edge; the payload sets exactly one of `NodeGUID` or `EdgeGUID`. Tenant and graph come from the URL.

`IsolationLevel` is `Default`, `ReadCommitted`, `RepeatableRead`, or `Serializable`. Use client-chosen GUIDs so a retry after a timeout or conflict is idempotent.

- `200` - committed.
- `400` - the request is malformed; nothing was written (`ValidationFailure: true`).
- `409` - an operation failed after work began; everything was rolled back. Inspect `FailedOperationIndex` and `Error`.

The requests below generate fresh GUIDs with Postman's `{{{{$randomUUID}}}}` and save them in the pre-request script, so they can be sent repeatedly.

Docs: [TRANSACTIONS.md]({DOCS}TRANSACTIONS.md)
""", [
    Req("Create nodes and an edge", "POST", TG + "/transaction",
        prerequest=["pm.variables.set('txNodeA', pm.variables.replaceIn('{{$randomUUID}}'));",
                    "pm.variables.set('txNodeB', pm.variables.replaceIn('{{$randomUUID}}'));"],
        body={"MaxOperations": 10, "TimeoutSeconds": 30, "IsolationLevel": "Default", "Operations": [
            {"OperationType": "Create", "ObjectType": "Node", "Payload": {"GUID": "{{txNodeA}}", "Name": "John von Neumann", "Labels": ["Person"], "Data": {"role": "mathematician"}}},
            {"OperationType": "Create", "ObjectType": "Node", "Payload": {"GUID": "{{txNodeB}}", "Name": "EDVAC", "Labels": ["Machine"], "Data": {"year": 1949}}},
            {"OperationType": "Create", "ObjectType": "Edge", "Payload": {"Name": "von Neumann -> EDVAC", "From": "{{txNodeA}}", "To": "{{txNodeB}}", "Cost": 1, "Labels": ["DESIGNED"]}},
            {"OperationType": "Attach", "ObjectType": "Tag", "Payload": {"NodeGUID": "{{txNodeA}}", "Key": "source", "Value": "transaction"}}]},
        doc="Two nodes, an edge between them, and a tag, in one atomic unit.\n\n" + TX_DOC, returns="`TransactionResult`."),
    Req("Upsert a node (serializable)", "POST", TG + "/transaction",
        body={"MaxOperations": 2, "TimeoutSeconds": 30, "IsolationLevel": "Serializable", "Operations": [
            {"OperationType": "Upsert", "ObjectType": "Node", "GUID": "{{nodeGuid}}",
             "Payload": {"Name": "Ada Lovelace", "Labels": ["Person"], "Data": {"role": "mathematician", "city": "London", "born": 1815, "bio": "Upserted inside a serializable transaction."}}}]},
        doc="`Upsert` updates the object if `GUID` exists in the graph and creates it otherwise.\n\n" + TX_DOC, returns="`TransactionResult`."),
    Req("Attach and detach a vector", "POST", TG + "/transaction",
        prerequest=["pm.variables.set('txVector', pm.variables.replaceIn('{{$randomUUID}}'));"],
        body={"MaxOperations": 5, "TimeoutSeconds": 30, "IsolationLevel": "Default", "Operations": [
            {"OperationType": "Attach", "ObjectType": "Vector", "Payload": {"GUID": "{{txVector}}", "NodeGUID": "{{nodeGuid}}", "Model": "example-model", "Dimensionality": 3, "Content": "transaction vector", "Vectors": [0.4, 0.5, 0.6]}},
            {"OperationType": "Attach", "ObjectType": "Label", "Payload": {"NodeGUID": "{{nodeGuid}}", "Label": "Annotated"}},
            {"OperationType": "Detach", "ObjectType": "Vector", "GUID": "{{txVector}}"}]},
        doc="Attach creates a subordinate object on a node or edge; detach removes it by GUID. Both happen atomically with the label.\n\n" + TX_DOC, returns="`TransactionResult`."),
    Req("Error: rollback when an operation fails (409)", "POST", TG + "/transaction", expect=[409],
        prerequest=["pm.variables.set('txNodeA', pm.variables.replaceIn('{{$randomUUID}}'));"],
        body={"MaxOperations": 5, "TimeoutSeconds": 30, "IsolationLevel": "Default", "Operations": [
            {"OperationType": "Create", "ObjectType": "Node", "Payload": {"GUID": "{{txNodeA}}", "Name": "Rolled back"}},
            {"OperationType": "Update", "ObjectType": "Node", "GUID": "00000000-0000-0000-0000-00000000dead", "Payload": {"Name": "Does not exist"}}]},
        doc="The second operation updates a node that does not exist (`00000000-0000-0000-0000-00000000dead` is chosen not to exist), so the first is rolled back and nothing is written. The response says which operation failed and why.\n\n" + TX_DOC,
        returns="`TransactionResult` with `RolledBack: true`."),
    Req("Error: malformed operation (400)", "POST", TG + "/transaction", expect=[400],
        body={"MaxOperations": 5, "TimeoutSeconds": 30, "IsolationLevel": "Default", "Operations": [
            {"OperationType": "Delete", "ObjectType": "Node"}]},
        doc="A delete without `GUID` fails validation before any work starts.\n\n" + TX_DOC, returns="`TransactionResult` with `ValidationFailure: true`."),
])

# ---------------------------------------------------------------------------------------------------------------------


def algo(name, typ, doc, extra=None):
    body = {"AlgorithmType": typ, "MaxResults": 10, "WriteBack": False, "UseCache": False}
    if extra:
        body.update(extra)
    return Req(name, "POST", TG + "/algorithms", body=body, doc=doc, returns="`GraphAlgorithmResult` (`Nodes` with `Score` or `Community`, plus `NodeCount`, `EdgeCount`, `Iterations`, `Converged`, `ComputeMs`).")


algorithms = Folder("Algorithms", f"""
Whole-graph analytics computed in memory: centrality, components, and communities.

`POST .../algorithms` takes a `GraphAlgorithmRequest`:

| Field | Default | Notes |
|---|---|---|
| `AlgorithmType` | `DegreeCentrality` | `DegreeCentrality`, `PageRank`, `ClosenessCentrality`, `EigenvectorCentrality`, `BetweennessCentrality`, `WeaklyConnectedComponents`, `StronglyConnectedComponents`, `LabelPropagation`, `Louvain`, `ClusteringCoefficient`, `KCore` |
| `DampingFactor` | 0.85 | PageRank |
| `MaxIterations` | 100 | PageRank, label propagation, eigenvector |
| `Tolerance` | 0.000001 | PageRank, eigenvector |
| `MaxResults` | all | Limit the returned nodes |
| `WriteBack` / `WriteBackProperty` | false / per algorithm | Store each node's result in its `Data` |
| `UseCache` | false | Reuse a result while the graph's node and edge counts are unchanged |

Computing needs read permission; write-back and import need write permission. Graphs above `LiteGraph.MaxAlgorithmNodes` / `MaxAlgorithmEdges` are rejected; export a projection and compute externally instead. Edges are unweighted.

Docs: [ALGORITHMS.md]({DOCS}ALGORITHMS.md)
""", [
    algo("Run PageRank", "PageRank", "Directed PageRank; scores sum to 1.", {"DampingFactor": 0.85, "MaxIterations": 100, "Tolerance": 0.000001}),
    algo("Run degree centrality", "DegreeCentrality", "Total degree, with `EdgesIn` and `EdgesOut` for each node."),
    algo("Run betweenness centrality", "BetweennessCentrality", "Normalized Brandes betweenness: which nodes sit on the most shortest paths."),
    algo("Run closeness centrality", "ClosenessCentrality", "Wasserman-Faust closeness."),
    algo("Run eigenvector centrality", "EigenvectorCentrality", "Influence from being connected to influential nodes."),
    algo("Run weakly connected components", "WeaklyConnectedComponents", "`Community` is the component id, ignoring edge direction. The reviews form a component apart from the people."),
    algo("Run strongly connected components", "StronglyConnectedComponents", "Components following edge direction."),
    algo("Run Louvain communities", "Louvain", "Modularity-based community detection; `CommunityCount` in the result."),
    algo("Run label propagation", "LabelPropagation", "Fast community detection by label spreading."),
    algo("Run clustering coefficient", "ClusteringCoefficient", "Local clustering coefficient per node."),
    algo("Run k-core", "KCore", "Core number per node."),
    algo("Run PageRank and write back", "PageRank", "Stores each node's score in `Data.pagerank`, so the DSL can query it: `MATCH (n) WHERE n.data.pagerank > 0.1 RETURN n`. Needs write permission.",
         {"WriteBack": True, "WriteBackProperty": "pagerank", "MaxResults": None}),
    algo("Run with result cache", "BetweennessCentrality", "Serves a cached result (`FromCache: true`) while the graph's node and edge counts are unchanged.", {"UseCache": True}),
    Req("Export graph projection (node-link JSON)", "GET", TG + "/export/projection",
        query=[("format", "NodeLinkJson", "`NodeLinkJson` (default; loads with `networkx.node_link_graph`), `EdgeList` (CSV `source,target,weight`), or `Graphml`."),
               ("attributes", "Meta", "`None` (structure only), `Meta` (adds name, labels, tags), or `Full` (adds `Data`).")],
        doc="Streams the graph in a portable format for external tools such as NetworkX, rustworkx, igraph, or Gephi. Works on graphs larger than the in-memory ceiling.",
        returns="Projection document in the requested format."),
    Req("Export graph projection (edge list)", "GET", TG + "/export/projection",
        query=[("format", "EdgeList", "CSV `source,target,weight`."), ("attributes", "None", "Structure only.")],
        doc="The simplest input for rustworkx.", returns="`text/csv`."),
    Req("Export graph projection (GraphML)", "GET", TG + "/export/projection",
        query=[("format", "Graphml", "GraphML XML."), ("attributes", "Full", "Include `Data`.")],
        doc="For igraph, Gephi, or NetworkX.", returns="GraphML XML."),
    Req("Import algorithm results", "POST", TG + "/algorithms/import",
        body={"Values": {"{{nodeGuid}}": {"betweenness": 0.42, "community": 3}, "{{nodeGuid2}}": {"betweenness": 0.17, "community": 1}}},
        doc="Writes externally computed values into each node's `Data`, keyed by node GUID. Needs write permission.", returns="Import result with the count of updated nodes."),
    Req("Generate node embeddings", "POST", TG + "/algorithms/embeddings", body={"MaxNodes": 100, "SkipNodesWithVectors": True}, expect=[200, 400, 502],
        doc="""
Embeds each node's name and `Data` with the tenant's default embedding endpoint and stores the result as a node vector, ready for vector search.

Requires write permission and an active embedding endpoint set as `DefaultEmbeddingEndpointGUID` in the tenant's chat settings (see **Chat > Settings** and **Chat > Endpoints > Create embedding endpoint**); otherwise `400`. Calls the embedding service once per node.""",
        returns="`GenerateEmbeddingsResult` with counts of embedded and skipped nodes."),
])

# ---------------------------------------------------------------------------------------------------------------------

vi_config = {"VectorIndexType": "HnswRam", "VectorIndexFile": None, "VectorIndexThreshold": None, "VectorDimensionality": 3,
             "VectorIndexM": 16, "VectorIndexEf": 50, "VectorIndexEfConstruction": 200}
VI_DOC = "Body is a `VectorIndexConfiguration`: `VectorIndexType` (`HnswRam`, `HnswSqlite`, or `None`), `VectorDimensionality` (required; must match the graph's vectors), `VectorIndexM` (graph connectivity, default 16), `VectorIndexEf` (search breadth, default 50), `VectorIndexEfConstruction` (build quality, default 200), `VectorIndexThreshold` (minimum vectors before the index is used), and `VectorIndexFile` (required for `HnswSqlite`, for example `graph-hnsw.db`)."


def vi(prefix, label):
    p = prefix + "/tenants/:tenantGuid/graphs/:graphGuid/vectorindex"
    return [
        Req(f"Enable vector index{label}", "PUT", p + "/enable", body=vi_config,
            doc="Builds an HNSW index for the graph's vectors. On PostgreSQL, vectors are always indexed by pgvector and these settings are recorded only. " + VI_DOC,
            returns="Confirmation."),
        Req(f"Read vector index configuration{label}", "GET", p + "/config", doc="The graph's index settings.", returns="`VectorIndexConfiguration`."),
        Req(f"Read vector index statistics{label}", "GET", p + "/stats", doc="Vector count, dimensionality, and index parameters.", returns="`VectorIndexStatistics`."),
        Req(f"Rebuild vector index{label}", "POST", p + "/rebuild", doc="Rebuilds the index from the stored vectors. Run it after restoring a backup.", returns="Confirmation."),
        Req(f"Disable vector index{label}", "DELETE", p, query=[("deleteFile", "true", "Also delete the index file (HnswSqlite). Default `false`.", False)], expect=[200, 204],
            doc="Removes the index; searches fall back to a linear scan."),
    ]


vector_index = Folder("Vector Index", f"""
Manage a graph's HNSW vector index. With an index, nearest-neighbor search stays fast past tens of thousands of vectors; without one it scans every vector.

On **SQLite** each graph has its own HnswLite index (`HnswRam` in memory, or `HnswSqlite` persisted to a file), built and maintained by the server. On **PostgreSQL** pgvector maintains a shared HNSW index per dimensionality and these routes record the configuration only.

Each route is also available under `/v2.0/...` with identical behavior.

Docs: [REST_API.md]({DOCS}REST_API.md#graph-vector-index-apis), [STORAGE.md]({DOCS}STORAGE.md)
""", vi("/v1.0", "") + [Folder("Legacy v2.0 routes", "The same five operations under `/v2.0`, kept for clients written against v2.0. Behavior is identical; new code should use the `/v1.0` routes above. They are listed so the collection covers every route the server registers.", vi("/v2.0", " (v2.0)"))])

# ---------------------------------------------------------------------------------------------------------------------

import_export = Folder("Import & Export", f"""
Move whole graphs, or slices of them, in and out as JSONL; render a graph as GEXF for Gephi.

**JSONL** is one JSON value per line: `{{"Type":"Graph"|"Node"|"Edge","Object":{{...}}}}`, where `Object` has the same shape the API returns. Lines starting with `#` are comments. Exports stream (`application/x-ndjson`), so the server never buffers a whole graph.

Import query parameters:

| Parameter | Values | Default | Meaning |
|---|---|---|---|
| `guidstrategy` | `preserve`, `regenerate`, `skip`, `overwrite` | `regenerate` | `preserve` keeps GUIDs and fails on collisions (`409`); `regenerate` assigns new ones and returns a `GuidMap`; `skip` keeps existing records; `overwrite` updates them. |
| `onerror` | `abort`, `skip` | `abort` | Stop at a bad line (`400`), or count it and continue. |
| `batchsize` | integer | `1000` | Nodes written per batch. |

Projection exports for external analytics tools are in **Algorithms**.

Docs: [REST_API.md]({DOCS}REST_API.md#jsonl-format)
""", [
    Req("Export graph as JSONL", "GET", TG + "/export/jsonl", query=[("incldata", None, "Include `Data`."), ("inclsub", None, "Include labels, tags, and vectors.")],
        doc="Streams the whole graph. With both flags this is a complete, provider-independent backup of the graph.", returns="`application/x-ndjson`."),
    Req("Export subgraph as JSONL", "POST", TG + "/export/jsonl",
        body={"StartNodeGUIDs": ["{{nodeGuid}}"], "MaxDepth": 2, "Direction": "Outbound", "MaxNodes": 0, "MaxEdges": 0,
              "EdgeLabels": [], "EdgeTags": {}, "EdgeFilter": None, "MaxEdgeCost": None, "NodeLabels": [], "NodeTags": {}, "NodeFilter": None,
              "IncludeData": True, "IncludeSubordinates": False},
        doc="""
Streams the part of the graph reachable from `StartNodeGUIDs`. `Direction` is `Outbound`, `Inbound`, or `Both`; `MaxDepth` counts edge hops (0 returns the start nodes and the edges among them). `EdgeLabels`, `EdgeTags`, `EdgeFilter`, and `MaxEdgeCost` limit which edges are followed; `NodeLabels`, `NodeTags`, and `NodeFilter` limit which nodes are included (start nodes are always included). `MaxNodes` and `MaxEdges` of 0 mean unlimited.""",
        returns="`application/x-ndjson`."),
    Req("Export graph as GEXF", "GET", TG + "/export/gexf", query=[("incldata", None, "Include `Data` as node and edge attributes."), ("inclsub", None, "Include labels and tags.", False)],
        doc="Renders the graph as GEXF XML for Gephi and other visualization tools.", returns="`application/xml`."),
    Req("Import JSONL into a graph (merge)", "POST", TG + "/import/jsonl", body=None, expect=[200],
        query=[("guidstrategy", "regenerate", "How incoming GUIDs are reconciled."), ("onerror", "abort", "`abort` or `skip`."), ("batchsize", "1000", "Nodes per batch.")],
        doc="Merges JSONL into an existing graph. The body here adds two nodes and an edge to the current graph; paste an export to copy a graph.", returns="`GraphImportResult`."),
    Req("Import JSONL as a new graph", "POST", T + "/graphs/import/jsonl", body=None, expect=[200],
        query=[("guidstrategy", "regenerate", "How incoming GUIDs are reconciled."), ("onerror", "abort", "`abort` or `skip`."), ("batchsize", "1000", "Nodes per batch.")],
        doc="Creates a new graph from JSONL (the file's `Graph` line, or defaults). Does not change `{{graphGuid}}`; the new graph's GUID is `GraphGUID` in the response.",
        returns="`GraphImportResult` with `GraphGUID` and `GuidMap`."),
])

MERGE_JSONL = "\n".join([
    "# Two nodes and an edge to merge into an existing graph",
    '{"Type":"Node","Object":{"GUID":"b0000000-0000-0000-0000-000000000001","Name":"Hedy Lamarr","Labels":["Person"],"Data":{"role":"inventor","bio":"Co-invented frequency hopping, a basis for later wireless communication."}}}',
    '{"Type":"Node","Object":{"GUID":"b0000000-0000-0000-0000-000000000002","Name":"Frequency hopping","Labels":["Idea"],"Data":{"year":1942}}}',
    '{"Type":"Edge","Object":{"GUID":"b0000000-0000-0000-0000-000000000003","From":"b0000000-0000-0000-0000-000000000001","To":"b0000000-0000-0000-0000-000000000002","Cost":1,"Labels":["INVENTED"]}}',
]) + "\n"
NEW_JSONL = "\n".join([
    "# litegraph-jsonl v1",
    '{"Type":"Graph","Object":{"GUID":"c0000000-0000-0000-0000-000000000000","Name":"Imported graph","Data":{"description":"Created by Import JSONL as a new graph"}}}',
    '{"Type":"Node","Object":{"GUID":"c0000000-0000-0000-0000-000000000001","Name":"Start"}}',
    '{"Type":"Node","Object":{"GUID":"c0000000-0000-0000-0000-000000000002","Name":"End"}}',
    '{"Type":"Edge","Object":{"GUID":"c0000000-0000-0000-0000-000000000003","From":"c0000000-0000-0000-0000-000000000001","To":"c0000000-0000-0000-0000-000000000002","Cost":1}}',
]) + "\n"
for r in import_export.items:
    if r.name == "Import JSONL into a graph (merge)":
        r.body, r.body_lang, r.content_type = MERGE_JSONL, "text", "application/x-ndjson"
    if r.name == "Import JSONL as a new graph":
        r.body, r.body_lang, r.content_type = NEW_JSONL, "text", "application/x-ndjson"

FOLDERS = [search, query, transactions, algorithms, vector_index, import_export]
