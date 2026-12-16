# Change Log

## Current Version

v10.4.0

- Added `readEdgesAmongNodes(graphGuid, nodeGuids, maxResults, cancellationToken)` (`POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/among`, LiteGraph Server 10.4 or later) with its TypeScript declaration: every edge whose two ends are both in `nodeGuids` (1 to 1000 distinct GUIDs); `maxResults` from 1 to 100000, server default 10000

## Previous Versions

v10.1.0

- Added `DataQuery` to `SearchRequest` and the `searchGraphs`, `searchNodes`, and `searchEdges` request shapes (JSDoc and TypeScript): a full-text query over the `Data` property (LiteGraph Server 10.3 or later); null or absent means no text filter
- Health bodies from `healthLive` and `healthReady` document `DataTextSearch` (true when the server supports `DataQuery`; absent on older servers)
- Added `Relevance` to `EnumerationOrderEnum`: with a non-empty `DataQuery`, search results are ranked by TF-IDF score (highest first, ties by GUID ascending); the server returns 400 for `Relevance` without a `DataQuery`
- Added `TextScore` (nullable number, default null) to the `Graph`, `Node`, and `Edge` models and their TypeScript declarations; set only on results of a `Relevance`-ordered request
- Added the missing `MostConnected` and `LeastConnected` values to `EnumerationOrderEnum` (supported by the server since earlier releases)
- Added read-first methods `readFirstGraph(searchReq)`, `readFirstNode(graphGuid, searchReq)`, and `readFirstEdge(graphGuid, searchReq)` (`POST /v1.0/.../first`); they accept `DataQuery` and `Relevance` ordering and resolve with `null` when nothing matches (404), like the C# SDK
- Added v2.0 enumeration methods `enumerateGraphs(enumerationReq)`, `enumerateNodes(graphGuid, enumerationReq)`, and `enumerateEdges(graphGuid, enumerationReq)` (`POST /v2.0/...`); the request takes `Ordering` (including `Relevance`), `MaxResults`, `Skip`, `ContinuationToken`, `IncludeData`, `IncludeSubordinates`, `Labels`, `Tags`, `Expr`, and `DataQuery`, and the result is an `EnumerationResult`

v10.0.0

- Added cluster administration: `readClusterNodes`, `readClusterNode`, `restartCluster`, `restartClusterNode`, and `deleteClusterNode`; `restartServer` returns the restart result
- Added `healthLive` and `healthReady`; readiness resolves with the body for 503 as well as 200
- Added a retry policy: `maxRetries` (default 2), `retryBaseDelayMs` (default 200, exponential with jitter, capped at 5000 ms), and `retryPost` (default false); connection failures and 502/503/504 are retried for GET, HEAD, PUT, and DELETE, and streams are never retried after the first byte
- Added `lastNodeId`, from the `x-litegraph-node` response header, and `nodeId` on `ApiErrorResponse`
- Added the `Unavailable` error code (503)
- Added `readClusterLocks` and `readClusterJobs`; health bodies document `StorageProvider`, `VectorIndexProvider`, and the `Redis` check
- Added request history: `listRequestHistory` (filters including `nodeId`, plus `maxKeys` and `skip`), `readRequestHistory`, `readRequestHistoryDetail`, `readRequestHistorySummary`, `deleteRequestHistory`, and `deleteRequestHistoryMany`, and `SdkBase.deleteForJson`

v7.0.0

- Added v7 graph transaction diagnostics, lifecycle state, and isolation-level response fields
- Added isolation-level request support for transaction helpers
- Updated package metadata for the LiteGraph v7.0.0 release

v6.0.2

- Added minimal/full bulk create return modes for labels, tags, vectors, nodes, and edges
- Added `returnMode` options for bulk create helpers while preserving cancellation-token compatibility
- Updated documentation for bulk create response modes

v6.0.0

- Added v6 REST coverage for native graph queries, graph transactions, authorization, and request history
- Added v6 request/response models for query, transaction, and authorization workflows
- Updated package metadata for the LiteGraph v6.0.0 release

v1.0.0

- Initial release

v1.0.1

- Updated the package name to `litegraphdb`
- Updated the README.md
- Updated the CONTRIBUTING.md
- Updated the CHANGELOG.md
- Updated the LICENSE.md
- Updated the package.json
