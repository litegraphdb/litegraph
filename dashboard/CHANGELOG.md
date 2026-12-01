# Change Log

## Current Version

v10.3.0

- Added search by text in Data (DataQuery): a "Text in data" field in the graph, node, and edge search dialog runs a full-text search over the Data property and appears as an applied-filter chip (requires LiteGraph Server 10.3)
- Text searches are ranked by relevance (`Ordering: Relevance`, TF-IDF); the graphs, nodes, and edges tables show a Relevance column with the returned `TextScore`, and the chip notes "(by relevance)" (requires LiteGraph Server 10.3)
- A failed graph search (for example an invalid DataQuery) shows the server's error message, and Retry clears the search filter to reload the list

## Previous Versions

v9.0.0

- Added a Graph Algorithms page (Data section): run degree/closeness/eigenvector centrality, PageRank, weakly/strongly connected components, and label propagation over the selected graph
- Added a per-node results table with run summary, and an optional write-back toggle (with property name) to persist results into node data
- Added graph projection export (node-link JSON, edge list, GraphML; None/Meta/Full attribute levels) as a download, for external computation in rustworkx/NetworkX
- Added import of externally computed per-node results back onto nodes
- Algorithm API calls are implemented directly in the dashboard (no dependency on a published SDK package)

v7.0.0

- Added v7 transaction diagnostics rendering in API Explorer and request history
- Added transaction filtering and isolation/provider metadata display
- Updated package metadata for the LiteGraph v7.0.0 dashboard release

v6.0.0

- Added administrator authorization management
- Added request history monitoring, filters, JSON views, and improved pagination controls
- Added API Explorer updates for v6 query and transaction workflows
- Updated navigation, theme behavior, and header actions for v6 dashboard use

## Previous Versions

Notes from previous versions will be shown here.

v0.1.0

- Initial release

v0.1.1

- Added backup create, list, delete and download functionality
- added instance URL field in the login pages

v0.1.2

- sdk version update
- fixed label update issue

v0.1.3

- added search functionality to the table columns
- added flush db to disk functionality

v0.1.4

- added table filters

v0.1.5

- integrated enumerate graph api
- rtk query for cache management

v1.0.0

- version tag to 1.0.0
- Read many api is integrated
- integrated litegraphdb sdk 1.0.8

v1.0.1

- integrated litegraphdb sdk 1.0.9
- added 3d graph viewer
- improved graph viewer popups and its position
- added searchable node and edge selector

v1.0.2

- added dark mode
- minor tweek and asjustments

v1.0.3

- added refresh btn
- graph viewer imporvements


v1.0.4
- Graph vector index integration
