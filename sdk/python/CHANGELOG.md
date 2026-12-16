# Change Log

## Current Version

v10.4.0

- Added `Edge.read_among_nodes(graph_guid, node_guids, max_results=10000)` (`POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/among`, LiteGraph Server 10.4 or later): every edge whose two ends are both in `node_guids` (1 to 1000 distinct GUIDs); `max_results` from 1 to 100000

## Previous Versions

v10.1.0

- Added `data_query` (alias `DataQuery`) to `SearchRequest` and `SearchRequestGraph`: a full-text query over the `Data` property of graphs, nodes, and edges (LiteGraph Server 10.3 or later); None means no text filter. `Graph.search`, `Node.search`, and `Edge.search` pass `DataQuery` through in the request body
- `Admin.health_live` and `Admin.health_ready` document `DataTextSearch` (True when the server supports `DataQuery`; absent on older servers)
- Added `EnumerationOrder_Enum.Relevance`: with a non-empty `DataQuery`, search results are ranked by TF-IDF score (highest first, ties by GUID ascending); the server returns 400 for `Relevance` without a `DataQuery`
- Added `text_score` (alias `TextScore`, `Optional[float]`, default None) to `GraphModel`, `NodeModel`, and `EdgeModel`; set only on results of a `Relevance`-ordered request
- Added the missing `MostConnected` and `LeastConnected` values to `EnumerationOrder_Enum` (supported by the server since earlier releases)
- Added `Graph.read_first`, `Node.read_first`, and `Edge.read_first` (`POST /v1.0/.../first`): the same keyword arguments as `search`, including `DataQuery` and `Relevance` ordering; they return the first match, or None when nothing matches (404), like the C# SDK
- Added `Graph.enumerate`, `Node.enumerate`, and `Edge.enumerate` (`POST /v2.0/...`) with the new `EnumerationRequestModel` (`ordering` including `Relevance`, `max_results`, `skip`, `continuation_token`, `include_data`, `include_subordinates`, `labels`, `tags`, `expr`, `data_query`); they return an `EnumerationResultModel`

v10.0.0

- Added cluster administration on `Admin`: `read_cluster_nodes`, `read_cluster_node`, `restart_cluster`, `restart_cluster_node`, and `delete_cluster_node`; `restart_server` returns the restart result
- Added `Admin.health_live` and `Admin.health_ready`; readiness returns the body for 503 as well as 200
- Replaced the fixed retry loop with a retry policy: `max_retries` (default 2), `retry_base_delay_ms` (default 200, exponential with jitter, capped at 5000 ms), and `retry_post` (default False), also accepted by `configure`; connection failures and 502/503/504 are retried for GET, HEAD, PUT, and DELETE, and streams are never retried after the first byte. `retries` remains as total attempts (`max_retries + 1`)
- Added `last_node_id` on the client and `node_id` and `status_code` on SDK exceptions
- Added the `Unavailable` error code and `ServiceUnavailableError`
- Added `Admin.read_cluster_locks` and `Admin.read_cluster_jobs`; health bodies document `StorageProvider`, `VectorIndexProvider`, and the `Redis` check
- Added the `RequestHistory` resource: `list` (filters including `node_id`, plus `max_keys` and `skip`), `read`, `read_detail`, `summary`, `delete`, and `delete_many`

v7.0.0

- Added v7 graph transaction diagnostics, lifecycle state, and isolation-level response fields
- Added isolation-level request support for transaction resources
- Updated SDK documentation for LiteGraph v7.0.0

v6.0.2

- Added `return_mode` support for bulk create helpers
- Updated bulk create helpers to use `/bulk` create routes
- Updated documentation for bulk create response modes

v6.0.0

- Added v6 REST coverage for native graph queries, graph transactions, authorization, and request history
- Added v6 request/response models for query, transaction, and authorization workflows
- Updated SDK documentation for LiteGraph v6.0.0


Notes from previous versions will be shown here.

v1.0.0

- Initial release, compatibility with LiteGraph v3.1.0
