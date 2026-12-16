# Home Graph Viewer Plan (v10.4.0)

Status: complete (v10.4.0, 2026-12-16). See "Outcome" at the end for what changed from the plan.

## 1. Goal

The dashboard home view (`dashboard/src/page/user-dashboard/home/HomePage.tsx` -> `components/base/graph/GraphViewer.tsx`)
loads the first `MAX_NODES_TO_FETCH` (500) nodes of the selected graph and draws them. On a larger graph that is an
arbitrary sample, and the existing "search subgraph" replaces the canvas with one fixed depth-2 subgraph that cannot grow
or shrink.

v10.4.0 makes the home view a working canvas with three ways to start:

- **Full graph**: every node and edge (today's behavior). Only available when the graph has at most
  `MAX_VISUALIZABLE_NODES` nodes; disabled (with the reason in a tooltip) above it.
- **Explore from a node**: start from one node picked by search or from the most-connected suggestions, then expand and
  collapse node by node.
- **Subgraph by search**: start from the nodes matching a search (name, labels, tags, full-text data query),
  optionally with their direct neighbors.

After the start, every mode shares the same operations: expand, collapse, remove from view, clear, fit.

The model is adapted from Pneuma's graph explorer (`~/Code/Pneuma/admin-dashboard/src/components/graph/graphExpansion.js`):
the canvas records why each node is on it (a seed, or returned by an expansion), so collapsing an expansion removes only the
nodes nothing else keeps. LiteGraph keeps its sigma (WebGL) renderer; Pneuma's SVG canvas is not ported.

This is a MINOR release: v10.3.3 -> v10.4.0 for every versioned part of the platform. No breaking changes; no schema
change; no settings change.

## 2. Server and library: edges among a set of nodes

Why: when the canvas holds nodes A..N and an expansion adds node X, the edges between X and the nodes already on the
canvas are not in the expansion result (the subgraph traversal only returns edges it walked). A search-started canvas has
the same problem: the search returns nodes, not the edges between them. One call that returns every edge whose two ends
are both in a given node set fixes both.

- [x] Library repository interface `GraphRepositories/Interfaces/IEdgeMethods.cs`:
      `IAsyncEnumerable<Edge> ReadEdgesAmongNodes(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, int maxResults, CancellationToken token = default)`.
- [x] SQLite (`Sqlite/Queries/EdgeQueries.cs`, `Sqlite/Implementations/EdgeMethods.cs`) and PostgreSQL
      (`Postgresql/Queries/EdgeQueries.cs`, `Postgresql/Implementations/EdgeMethods.cs`): one query,
      `WHERE tenantguid = .. AND graphguid = .. AND fromguid IN (..) AND toguid IN (..) ORDER BY createdutc, guid LIMIT maxResults`,
      loaded through `DataTableLoader` (never `DataTable.Load`). GUIDs are typed, so the IN list is built from `Guid.ToString()`.
- [x] Client (`Client/Interfaces/IEdgeMethods.cs`, `Client/Implementations/EdgeMethods.cs`): same signature with
      `maxResults` defaulting to `EdgeAmongNodesDefaultMaxResults` (10,000). Guard clauses: null or empty list ->
      `ArgumentException`; more than 1,000 distinct GUIDs -> `ArgumentOutOfRangeException`; `maxResults` outside 1..100,000 ->
      `ArgumentOutOfRangeException`. Duplicates are removed before the query. Tenant and graph are validated like other edge reads.
- [x] Model `Models/EdgesAmongNodesRequest.cs` (`NodeGUIDs` list, `MaxResults` int with backing field and range validation,
      default 10,000), registered in `Serialization/LiteGraphJsonContext.cs` and the AOT parity list.
- [x] REST: `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/among`, body `EdgesAmongNodesRequest`, response
      `List<Edge>`. Route in `RestServiceHandler.cs` (OpenAPI tag "Edges", "Get edges among nodes"), handler in
      `API/Agnostic/ServiceHandler.cs`, RBAC as an edge read (same permission as `edges/between`), request type in
      `LiteGraphServerJsonContext` and `_AotServerParityTypes`. Bad requests return 400 with the validation message.
- [x] MCP: tool `edge_among` in `LiteGraph.McpServer/Registrations/EdgeRegistrations.cs` (tenantGuid, graphGuid,
      nodeGuids array, optional maxResults); recapture `Mcp.Protocol.ToolsListBaseline` (intended change).
- [x] C# SDK (`sdk/csharp/src/LiteGraph.Sdk`): `Edge.ReadAmongNodes(tenantGuid, graphGuid, nodeGuids, maxResults, token)`.
- [x] JS SDK (`sdk/js`): `Edge.readAmongNodes(graphGuid, nodeGuids, maxResults, cancelToken)`, typings in `types/`,
      jest test.
- [x] Python SDK (`sdk/python`): `Edge.read_among_nodes(graph_guid, node_guids, max_results=10000)`, pytest test.
- [x] Docs: `docs/REST_API.md` (edges table + request/response example), `docs/MCP_API.md`, Postman collection
      (regenerate with the existing generator).

Tests (Touchstone, SQLite always, PostgreSQL when the variable is set):

- [x] `EdgesAmongNodes.Basic`: a 6-node graph with edges inside and outside the set; only edges with both ends in the set
      are returned, in both directions, including self-loops.
- [x] `EdgesAmongNodes.Validation`: empty set, 1,001 GUIDs, maxResults 0 and 100,001 are rejected; duplicates are collapsed.
- [x] `EdgesAmongNodes.MaxResults`: the limit is honored.
- [x] `EdgesAmongNodes.TenantIsolation`: GUIDs from another tenant or graph never match.
- [x] REST case through the server (status codes, body shape) and an MCP case through the MCP server.
- [x] AOT baselines: recapture `Aot.Serialization` and `Aot.Server` only for the new type; `Test.Aot` publishes clean.

## 3. Dashboard: one canvas, three starts

### 3.1 Constants and data

- [x] Rename the meaning of the cap: `MAX_VISUALIZABLE_NODES = 500` in `constants/constant.ts` (keep
      `MAX_NODES_TO_FETCH` as an alias so other pages are unchanged). The full-graph gate, the canvas cap, and the
      "too many nodes" message all use it.
- [x] Node count for the gate: `GET graphs/{graphGuid}/stats` (already in the SDK as graph statistics); the gate is
      `Nodes > MAX_VISUALIZABLE_NODES`. While the count is loading the mode switch is shown but disabled.
- [x] `lib/sdk/graphExplorer.ts`: raw-fetch helpers in the style of `importExport.ts` for `edges/among`, `nodes/mostconnected`,
      and the multi-start subgraph (`export/jsonl` with `MaxDepth: 1`, parsed line by line) used for "include neighbors".
      Single-node expansion keeps using the existing `getSubGraphs` mutation with `maxDepth: 1`.

### 3.2 Expansion model

- [x] `lib/graph/expansion.ts`: TypeScript port of Pneuma's `graphExpansion.js` (`emptyExpansion`, `addSeeds`,
      `recordExpansion`, `isExpanded`, `isKept`, `planCollapse`, `collapseCount`, `forgetNodes`, `rebuildPlan`), pure and
      immutable, with a jest suite ported from Pneuma's `graph.test.js` expansion cases.
- [x] `hooks/useGraphCanvas.ts`: the working set for Explore and Search: nodes and edges keyed by GUID, the expansion
      record, positions, a `merge(nodes, edges, anchorId)` that enforces the cap and keeps edges only when both ends are
      on the canvas, then calls `edges/among` for the new nodes plus the canvas, `expand(id)`, `collapse(id)`,
      `remove(ids)`, `clear()`, `refresh()` (uses `rebuildPlan`), and a `notice` string for cap and empty-result messages.
- [x] Positions: new nodes are placed on a ring around the node they came from (seeds on a ring around the canvas
      center); existing nodes never move on expand. Deterministic, so the canvas does not jump.

### 3.3 UI

- [x] `components/base/graph/GraphModeSwitch.tsx`: an antd `Segmented` control in the home page title row, left of
      Refresh: "Full graph" / "Explore" / "Search". "Full graph" is disabled above the cap with the tooltip
      "This graph has {count} nodes; full view supports up to {max}. Use Explore or Search."
- [x] Default mode per graph: Full graph when the node count is within the cap, otherwise Explore. The chosen mode is
      remembered per graph for the session (`sessionStorage`), and switching graphs resets to that graph's default.
- [x] Explore start state (empty canvas): centered panel with a node search box (debounced name search, existing
      `searchNodes`), and "Start from a well-connected node" listing up to 8 most-connected nodes with their degree.
      Picking one seeds it and expands it once.
- [x] Search start state: a compact form: name contains, labels (tags input), tag key=value pairs, data text query
      (`DataQuery`), "Include direct neighbors" checkbox, max results (default 100, max = cap), Run. Results seed the
      canvas; the result count and any truncation are shown in the notice. Invalid DataQuery shows the server message
      inline.
- [x] Canvas interactions in Explore and Search: double-click a node toggles expand/collapse (sigma `doubleClickNode`,
      default double-click zoom suppressed in these modes); the node tooltip gains "Expand", "Collapse (removes N)",
      and "Remove from view"; expanded nodes are drawn larger with a "−" suffix on the label, seeds with a "•" prefix.
- [x] Canvas overlay: bottom-left "{nodes} nodes · {edges} edges"; top-right "Clear canvas" (confirm when more than 20
      nodes) and "Search more" (opens the start panel as a modal to add seeds without clearing).
- [x] Cap behavior: an expansion or search that would pass the cap adds up to the cap and shows
      "Showing {max} nodes, the most the canvas displays. Collapse or remove nodes to make room."
- [x] The Controls dropdown keeps 3D, labels, legend, and drag-by-label in every mode; horizontal and depth-aware layouts
      and "collapse related nodes" apply only to Full graph (hidden in the other modes). "Search subgraph"/"Clear subgraph"
      are removed (superseded by the modes). "Export subgraph" exports the current canvas in Explore/Search
      (`StartNodeGUIDs` = canvas nodes, `MaxDepth: 0`).
- [x] Add Node / Add Edge in Explore/Search add the created node as a seed (and the edge when both ends are on canvas).
- [x] All strings through next-intl (`messages/*.json`, `graphViewer.explore.*`); `npm run i18n:check` passes.

### 3.4 Dashboard tests

- [x] jest: `expansion.test.ts`; `useGraphCanvas.test.ts` (cap, merge keeps only edges with both ends, collapse keeps
      shared neighbors, remove forgets expansions); `GraphModeSwitch.test.tsx` (Full disabled above cap with tooltip,
      default mode selection); explore start state renders suggestions and seeds on pick; search form builds the right
      request; existing `GraphViewer` tests updated for the removed menu items.
- [x] `npm run lint`, `npm run format:check`, `npm run build`, `npm test` all pass.

## 4. UI/UX review of this plan (done before implementation)

Findings applied above:

- Three equal tabs hide the fact that "Full graph" is impossible on large graphs; the disabled state carries the count and
  the way forward, and the default never lands on a disabled mode.
- An empty Explore canvas is a dead end for someone who does not know node names; the most-connected suggestions give a
  first click without typing.
- Double-click is not discoverable; every double-click action is also a labeled tooltip button, and the collapse button
  says how many nodes it removes so nothing disappears unexpectedly.
- Nodes must not jump on expand (people lose their place); placement is anchored and existing positions are kept.
- Hitting the cap must explain itself and say how to recover, not silently drop nodes.
- Layout switches that only make sense for the whole graph are hidden elsewhere instead of shown and ignored.
- Clearing a large canvas is destructive to the user's work; it asks first.

## 5. UI/UX and usability pass after implementation (required)

Run the dashboard against a small graph (< 500 nodes) and a large one (> 500, e.g. `LiteGraph.SampleDatabase` or
`LoadGenerator` output) and check, fixing what fails:

- [x] First load picks the right mode for each graph; the disabled Full graph tooltip is readable and accurate.
- [x] From an empty Explore canvas, reach a useful subgraph in three clicks or fewer without typing.
- [x] Expand, collapse, remove, and clear behave as labeled; collapse never removes a seed, an expanded node, or a node
      another expansion returned; no node moves on expand.
- [x] Edges between an expanded node's neighbors and nodes already on the canvas appear.
- [x] Search with each field, with and without neighbors; empty results and invalid queries explain themselves.
- [x] Cap notice appears and the canvas stays responsive at 500 nodes (2D and 3D).
- [x] Keyboard focus order and visible focus in the start panels and search form; buttons have accessible names;
      contrast of expanded/seed markers in light and dark themes.
- [x] Narrow window (1280 px and 1024 px): title-row controls wrap without overlap.
- [x] English and every other shipped locale render without overflow.
- [x] Record findings and fixes in the PR description.

## 6. Versioning (10.3.3 -> 10.4.0)

- [x] Every `<Version>` in `src/*/*.csproj` and `sdk/csharp` csproj files.
- [x] `dashboard/package.json` (10.0.0 -> 10.4.0), `sdk/js/package.json` (10.1.0 -> 10.4.0, and lockfile),
      `sdk/python/setup.cfg` (10.1.0 -> 10.4.0).
- [x] `publish-nuget.sh` / `publish-nuget.bat` `PACKAGE_VERSION`.
- [x] Docker compose image tags (`docker/*/compose*.yaml`, `factory/compose.yaml`), `docker/README.md`,
      `DOCKERHUB_README.md`, `README.md` (New In v10.x), `sdk/*/README.md`, `sdk/*/CHANGELOG.md`.
- [x] `CHANGELOG.md` v10.4.0 entry (Dashboard, API, SDKs, MCP, Tests); `docs/UPGRADE.md` "from v10.3.3 to v10.4.0 (in place)".
- [x] `docs/TEST_COVERAGE.md`, `docs/CLUSTERING.md` version references; `Test.Shared/Baselines/server-live-baseline.json`
      if it pins the version.
- [x] `CLAUDE.md`: a short "Home graph viewer (v10.4)" note under the architecture section.

## 7. Verification

- [x] `dotnet build src/LiteGraph.sln` with no warnings.
- [x] Touchstone: `dotnet run --project src/Test.Automated/Test.Automated.csproj --framework net10.0` (SQLite), and with
      `LITEGRAPH_TEST_POSTGRESQL_CONNECTION_STRING` against `pgvector/pgvector:0.8.6-pg17-trixie`.
- [x] Native AOT: `Test.Aot` publish and run; server and MCP AOT publish with no IL warnings, then the suites against the
      native executables.
- [x] JS SDK `npm test`; Python SDK `pytest`; dashboard checks from 3.4.
- [x] Docker smoke: `docker/single-node-sqlite` up with the new images, `smoke` script, open the dashboard.

## 8. Release

- [x] Branch `feature/v10.4.0`, commits per area, PR to `main`, merge after checks pass.
- [x] NuGet: `NUGET_API_KEY=... ./publish-nuget.sh` (key from the environment, never written to a file) publishes
      LiteGraph, LiteGraph.Sdk, LiteGraphConsole 10.4.0; confirm on nuget.org.
- [x] Docker Hub: `./build-all.sh v10.4.0` (server `jchristn77/litegraph`, dashboard `jchristn77/litegraph-ui`, MCP
      `jchristn77/litegraph-mcp`, also moves `:latest`); confirm tags with `docker buildx imagetools inspect`.
- [ ] npm (`litegraphdb`) and PyPI (`litegraph-sdk`): publish if credentials are available on this machine; otherwise
      leave the built packages and report the exact commands to run.
- [x] Move this file to `archive/HOME_GRAPH_VIEWER_PLAN.md`.

## Out of scope (follow-ups)

- Shortest path between two selected nodes on the canvas (routes API).
- Canvas state in the URL for shareable views.
- Vector-similarity search as a start (needs an embedding input in the dashboard).

## Outcome

- Review rounds added: an Overview mode (first option) holding the KPI and quick-action cards (2 rows of 4 each), so the
  graph modes get the full content area; graph view fills the viewport (ResizeObserver) when banners appear or close;
  roomier left navigation.
- Rendering moved to sigma 3 (`@react-sigma/core` 5, `graphology` 0.26, `@sigma/node-border`) for antialiased edges and
  node rings; node and edge styling follows Pneuma's canvas (palette, degree sizing, halos, hover neighborhood).
- Layouts: "Layout: By label / By depth" (plus Horizontal and Collapse related) in Full graph, and Free / By label / By depth
  in Explore and Search. Structured layouts are packed to the canvas aspect ratio (`dashboard/src/lib/graph/packLayout.ts`).
- Export subgraph exports the canvas with `MaxDepth: 1` and `MaxNodes` = canvas size (depth 0 exports no edges).
- Fix included: validation caches (graph, node, edge) check the tenant (`CacheTenant` suite).
- npm and PyPI were not published from this machine (no credentials); the SDKs are versioned 10.4.0 in the repository.
- Known limits: switching from a collapsed By depth layout back to Free expands clusters to member positions; Full graph
  near 500 nodes still packs nodes densely; a "Re-arrange" one-shot for Free mode was not added.
