<img src="../../assets/favicon.png" height="48">

# JavaScript SDK for LiteGraph

[![npm](https://img.shields.io/npm/v/litegraphdb.svg)](https://www.npmjs.com/package/litegraphdb)

This SDK is part of the [LiteGraph monorepo](../../README.md). For other language SDKs, see the [SDK overview](../README.md).

LiteGraph is a lightweight graph database with both relational and vector support, built using SQLite, with support for exporting to GEXF. LiteGraph is intended to be a multi-modal database primarily for providing persistence and retrieval for knowledge and artificial intelligence applications.

Current release: v10.4.0.

## Features

- Multi-tenant support with tenant GUID management
- Graph management
- Node and edge operations
- Route finding between nodes
- Search capabilities for graphs, nodes, and edges
- GEXF format export support
- Built-in retry mechanism and error handling
- Comprehensive logging system
- Access key authentication support
- Native graph query, graph transaction, authorization, and request history models for LiteGraph v7

## Requirements

- Node.js v18.20.4
- npm

### Dependencies

-  `jest` - for testing
-  `msw` - for mocking the api
-  `superagent` - for making the api calls
-  `url` - for url parsing
-  `util` - for utility functions
-  `uuid` - for generating unique ids

## Installation

Use the command below to install the package.

```bash
npm i litegraphdb
```

## Quick Start

```js
import { LiteGraphSdk } from 'litegraphdb';

const sdk = new LiteGraphSdk(
    'https://api.litegraphdb.com',
    'your-tenant-guid',
    'your-access-key'
);
const graphGuid = 'example-graph-guid';

// Create a new graph
sdk.createGraph('graph-guid', 'MyGraph').then((graph) => {
  console.log('Created graph:', graph);
});


const newMultipleNodes = [
    {
        "Name": "Active Directory",
        "Labels": [
            "test"
        ],
        "Tags": {
            "Type": "ActiveDirectory"
        },
        "Data": {
            "Name": "Active Directory"
        }
    },
    {
        "Name": "Website",
        "Labels": [
            "test"
        ],
        "Tags": {
            "Type": "Website"
        },
        "Data": {
            "Name": "Website"
        }
    }
]
// Create multiple nodes with minimal response hydration
sdk.createNodes(graphGuid, newMultipleNodes, { returnMode: 'minimal' }).then((nodes) => {
  console.log('Created Multiple Nodes:', nodes);
});

const searchNodes = async () => {
  // Graph object to update

  const searchRequest = {
    GraphGUID: '00900db5-c9b7-4631-b250-c9e635a9036e',
    Ordering: 'CreatedDescending',
    Expr: {
      Left: 'Hello',
      Operator: 'Equals',
      Right: 'World',
    },
  };

sdk.searchNodes(searchRequest).then((response) => {
  console.log('Search response:', response);
})
```

## Retries and Load Balancers (v10.0)

Connection failures and 502, 503, and 504 responses are retried with exponential backoff and jitter. GET, HEAD, PUT, and DELETE are retried; POST only when `retryPost` is true, because a retried POST can apply twice if the first attempt reached the server. Streaming responses are never retried once any of the body has been read.

| Property | Default | Range | Meaning |
|----------|---------|-------|---------|
| `maxRetries` | `2` | 0 to 10 | Retries after the first attempt |
| `retryBaseDelayMs` | `200` | 0 to 5000 | First retry delay; doubles per retry, capped at 5000 ms, less up to half as jitter |
| `retryPost` | `false` | | Also retry POST requests |
| `lastNodeId` | `null` | read only | Node that answered the most recent request (`x-litegraph-node` header) |

### Behind a load balancer

A LiteGraph cluster runs several identical nodes behind a load balancer, so any request may be answered by any node. A node that is restarting returns 502 or 503 through the load balancer, and the retries absorb it. API errors carry `nodeId`, naming the node whose logs to read.

```javascript
const api = new LiteGraphSdk('http://127.0.0.1:8701/', 'default', 'litegraphadmin');
api.maxRetries = 3;

const cluster = await api.readClusterNodes();
cluster.Nodes.forEach((n) => console.log(n.NodeId, n.State, n.RestartPending ? '(restart pending)' : ''));
console.log('answered by', api.lastNodeId);

try {
  await api.readClusterNode('no-such-node');
} catch (err) {
  console.log(err.error, 'from node', err.nodeId);
}

const ready = await api.healthReady(); // body for both 200 and 503
console.log(ready.Status, ready.Checks);
```

## Graph Transactions

Graph transactions execute create, update, delete, attach, detach, and upsert operations atomically inside one tenant and graph. The transaction API preserves diagnostic result bodies returned by LiteGraph with HTTP `400` validation failures or HTTP `409` rollback/conflict failures.

```js
const adaGuid = crypto.randomUUID();
const graceGuid = crypto.randomUUID();

const result = await sdk
  .transaction(graphGuid)
  .withMaxOperations(10)
  .withTimeoutSeconds(30)
  .withIsolationLevel('Default')
  .createNode({ GUID: adaGuid, Name: 'Ada' })
  .createNode({ GUID: graceGuid, Name: 'Grace' })
  .createEdge({ From: adaGuid, To: graceGuid, Name: 'Worked With' })
  .execute();

console.log(result.Success, result.State, result.TransactionId, result.DurationMs);
```

`TransactionResult` includes lifecycle state, validation-failure state, provider, isolation, commit/rollback timing, retryability, concurrency-conflict, provider error code, and whether LiteGraph used an isolated transaction repository or the legacy serialized fallback.

## Paginated Enumeration Results

Every list-returning GET method (and the v1 vector-search POST) resolves with an `EnumerationResult` envelope rather than a raw array:

```javascript
{
  Success: true,
  Timestamp: { /* start and end timestamps */ },
  MaxResults: 1000,          // page size used by the server (1-1000)
  ContinuationToken: null,   // GUID for the next page, or null when exhausted
  EndOfResults: true,
  TotalRecords: 42,          // total matching records
  RecordsRemaining: 0,       // records left after this page
  Objects: [ /* model instances, e.g. Graph, Node, Edge, ... */ ]
}
```

Access the records via `result.Objects` and the total count via `result.TotalRecords`. All of these methods accept an optional pagination options object before the cancellation token:

```javascript
const page = await api.readGraphs({ maxKeys: 100, skip: 0, order: 'CreatedDescending' });
console.log(page.TotalRecords, page.Objects.length);
if (!page.EndOfResults) {
  const next = await api.readGraphs({ maxKeys: 100, token: page.ContinuationToken });
  console.log(next.Objects.length);
}
```

`maxKeys` maps to the `max-keys` query parameter (1-1000, default 1000), `skip` to `skip` (default 0), `order` to `order`, and `token` to the continuation `token`.

## API Endpoints Reference

### Tenant Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readTenants` | Retrieves a list of all tenants. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` (Objects are `TenantMetaData`) | `GET /v1.0/tenants` |
| `readTenant` | Retrieves a specific tenant by GUID. | `tenantGuid` (string) - The GUID of the tenant <br> `cancellationToken` (optional) - `AbortController` | `Promise<TenantMetaData>` - The tenant | `GET /v1.0/tenants/{tenantGuid}` |
| `createTenant` | Creates a new tenant. | `tenant` (TenantMetaData) - The tenant object <br> `tenant.name` (string) - Name of the tenant <br> `tenant.Active` (boolean) - Active status <br> `cancellationToken` (optional) - `AbortController` | `Promise<TenantMetaData>` - Created tenant | `PUT /v1.0/tenants` |
| `updateTenant` | Updates an existing tenant. | `tenant` (TenantMetaData) - The tenant object <br> `tenant.name` (string) - Name of the tenant <br> `tenant.Active` (boolean) - Active status <br> `guid` (string) - The GUID of the tenant <br> `cancellationToken` (optional) - `AbortController` | `Promise<TenantMetaData>` - Updated tenant | `PUT /v1.0/tenants/{guid}` |
| `deleteTenant` | Deletes a tenant by GUID. | `tenantGuid` (string) - The GUID of the tenant <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `DELETE /v1.0/tenants/{tenantGuid}` |
| `tenantExists` | Checks if a tenant exists by GUID. | `tenantGuid` (string) - The GUID of the tenant <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}` |
| `tenantDeleteForce` | Deletes a tenant forcibly. | `tenantGuid` (string) - The GUID of the tenant <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `DELETE /v1.0/tenants/{tenantGuid}?force` |

### User Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readAllUsers` | Retrieves all users. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/users` |
| `readUser` | Retrieves a specific user by GUID. | `userGuid` (string) - User GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<UserMetadata>` | `GET /v1.0/tenants/{tenantGuid}/users/{userGuid}` |
| `createUser` | Creates a new user. | `user` (Object) - User object with FirstName, LastName, Active, Email, Password, and (v8.0) optional IsSystemAdmin, IsTenantAdmin <br> `cancellationToken` (optional) - `AbortController` | `Promise<UserMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/users` |
| `existsUser` | Checks if a user exists by GUID. | `guid` (string) - User GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/users/{guid}` |
| `updateUser` | Updates an existing user. | `user` (Object) - User object with FirstName, LastName, Active, Email, Password, and (v8.0) optional IsSystemAdmin, IsTenantAdmin <br> `guid` (string) - User GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<UserMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/users/{guid}` |
| `deleteUser` | Deletes a user by GUID. | `guid` (string) - User GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `DELETE /v1.0/tenants/{tenantGuid}/users/{guid}` |

As of v8.0, a `UserMetadata` object carries `IsSystemAdmin` and `IsTenantAdmin` boolean flags (both default `false`). Administrators are ordinary users with these flags set — there is no separate administrator identity.

### Settings Operations (v8.0)

Requires system-administrator authentication.

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readSettings` | Reads the settings file shared by every node. | `cancellationToken` (optional) - `AbortController` | `Promise<Object>` | `GET /v1.0/settings` |
| `updateSettings` | Persists server settings; hot-reloads live fields. | `settings` (Object) - Settings object <br> `cancellationToken` (optional) - `AbortController` | `Promise<SettingsUpdateResult>` | `PUT /v1.0/settings` |
| `restartServer` | Applies saved settings by restarting: a rolling restart of every node in cluster mode, otherwise this server. | `cancellationToken` (optional) - `AbortController` | `Promise<Object>` restart result | `POST /v1.0/settings/restart` |

### Cluster Operations (v10.0)

Requires system-administrator authentication, except the health checks. On a single node the answering server is the only node.

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readClusterNodes` | Lists every node with its state, health checks, settings version, and pending restart. | `cancellationToken` (optional) | `Promise<Object>` cluster status | `GET /v1.0/cluster/nodes` |
| `readClusterNode` | Reads one node. Rejects with NotFound if it is not in the registry. | `nodeId` (string) <br> `cancellationToken` (optional) | `Promise<Object>` node | `GET /v1.0/cluster/nodes/{nodeId}` |
| `restartCluster` | Requests a rolling restart: every node restarts, one at a time. | `cancellationToken` (optional) | `Promise<Object>` restart result | `POST /v1.0/cluster/restart` |
| `restartClusterNode` | Requests a restart of one node. Rejects with the server's error (NotFound, Conflict for an offline node, Unavailable). | `nodeId` (string) <br> `cancellationToken` (optional) | `Promise<Object>` restart result | `POST /v1.0/cluster/nodes/{nodeId}/restart` |
| `deleteClusterNode` | Removes an Offline or Stopped node from the registry. | `nodeId` (string) <br> `cancellationToken` (optional) | `Promise<void>` | `DELETE /v1.0/cluster/nodes/{nodeId}` |
| `readClusterLocks` | Lists the distributed locks the cluster holds in Clutch, with the node holding each. Empty on a single node. | `cancellationToken` (optional) | `Promise<Object>` lock list | `GET /v1.0/cluster/locks` |
| `readClusterJobs` | Lists the most recent run of each cluster singleton job. Empty on a single node. | `cancellationToken` (optional) | `Promise<Object>` job list | `GET /v1.0/cluster/jobs` |
| `healthLive` | Liveness. No authentication. | `cancellationToken` (optional) | `Promise<Object>` health | `GET /v1.0/health/live` |
| `healthReady` | Readiness. Resolves with the body for both 200 and 503. No authentication. | `cancellationToken` (optional) | `Promise<Object>` health | `GET /v1.0/health/ready` |

### Request History Operations (v10.0)

System administrators see every tenant and may pass `tenantGuid`; tenant administrators see only their own tenant. Filters: `tenantGuid`, `requestId`, `correlationId`, `traceId`, `method`, `path` (substring), `sourceIp`, `nodeId` (the node that handled the request), `transactionId`, `statusCode`, `success`, `hasTransactionDiagnostics`, `fromUtc`, `toUtc` (Date or ISO 8601 string), plus `maxKeys` (1-1000, default 100) and `skip` for paging.

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `listRequestHistory` | Searches request history, newest first, one page at a time. | `filters` (optional) <br> `cancellationToken` (optional) | `Promise<Object>` enumeration result | `GET /v1.0/requesthistory` |
| `readRequestHistory` | Reads one entry. Rejects with NotFound if it does not exist. | `requestGuid` <br> `cancellationToken` (optional) | `Promise<Object>` entry | `GET /v1.0/requesthistory/{requestGuid}` |
| `readRequestHistoryDetail` | Reads one entry with its captured headers and bodies. | `requestGuid` <br> `cancellationToken` (optional) | `Promise<Object>` detail | `GET /v1.0/requesthistory/{requestGuid}/detail` |
| `readRequestHistorySummary` | Counts requests over a range, bucketed by interval. | `{ interval, startUtc, endUtc, tenantGuid }` (optional) <br> `cancellationToken` (optional) | `Promise<Object>` summary | `GET /v1.0/requesthistory/summary` |
| `deleteRequestHistory` | Deletes one entry. | `requestGuid` <br> `cancellationToken` (optional) | `Promise<void>` | `DELETE /v1.0/requesthistory/{requestGuid}` |
| `deleteRequestHistoryMany` | Deletes every entry matching the filters (paging ignored). | `filters` <br> `cancellationToken` (optional) | `Promise<Object>` `{ Deleted }` | `DELETE /v1.0/requesthistory/bulk` |

```javascript
const page = await api.listRequestHistory({ nodeId: 'litegraph-2', success: false, fromUtc: new Date(Date.now() - 3600000) });
page.Objects.forEach((e) => console.log(e.CreatedUtc, e.Method, e.Path, e.StatusCode, e.NodeId));

const summary = await api.readRequestHistorySummary({ interval: 'hour' });
const { Deleted } = await api.deleteRequestHistoryMany({ path: '/v1.0/health' });
```

### Chat Operations (v8.1)

LLM chat against your graphs: endpoint management (completion and embedding endpoints), endpoint health, a non-admin model catalog, threads (including rename), completions (streaming and non-streaming), feedback, and tenant chat settings. Endpoint CRUD, health, feedback administration, and settings updates require administrator privileges; the model catalog, completions, thread creation, and feedback submission require a user principal. `ApiKey` values are always returned redacted; sending a redacted value back on update preserves the stored key. Set `ContextWindowTokens` on an endpoint to let the server cap the conversation-history budget to the model's context window (0 means unspecified).

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `createChatEndpoint` | Creates an LLM endpoint (Embedding or Completion; OpenAI, Ollama, Gemini, Anthropic, or VoyageAI). | `tenantGuid` (string) <br> `endpoint` (Object) - Name, EndpointType, Provider, Endpoint, ApiKey, Model, ContextWindowTokens <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatEndpoint>` | `PUT /v1.0/tenants/{tenantGuid}/chat/endpoints` |
| `readChatEndpoints` | Lists chat endpoints, optionally filtered by type. | `tenantGuid` (string) <br> `endpointType` (optional) - `Embedding` or `Completion` <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/chat/endpoints[?endpointType=]` |
| `readChatEndpoint` | Reads a chat endpoint by GUID. | `tenantGuid` (string) <br> `endpointGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatEndpoint>` | `GET /v1.0/tenants/{tenantGuid}/chat/endpoints/{endpointGuid}` |
| `chatEndpointExists` | Checks if a chat endpoint exists. | `tenantGuid` (string) <br> `endpointGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/chat/endpoints/{endpointGuid}` |
| `updateChatEndpoint` | Updates a chat endpoint (full object with GUID). | `tenantGuid` (string) <br> `endpoint` (Object) - Endpoint object containing GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatEndpoint>` | `PUT /v1.0/tenants/{tenantGuid}/chat/endpoints/{endpointGuid}` |
| `deleteChatEndpoint` | Deletes a chat endpoint. | `tenantGuid` (string) <br> `endpointGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/chat/endpoints/{endpointGuid}` |
| `testChatEndpoint` | Tests connectivity of a chat endpoint. | `tenantGuid` (string) <br> `endpointGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatEndpointTestResult>` | `POST /v1.0/tenants/{tenantGuid}/chat/endpoints/{endpointGuid}/test` |
| `readChatEndpointHealth` | Reads health status for one endpoint. | `tenantGuid` (string) <br> `endpointGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatEndpointHealth>` | `GET /v1.0/tenants/{tenantGuid}/chat/endpoints/{endpointGuid}/health` |
| `readAllChatEndpointHealth` | Reads health status for all endpoints. | `tenantGuid` (string) <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/chat/endpoints/health` |
| `readChatModels` | Reads the model catalog: active endpoints projected as summaries ({ GUID, Name, Model, Provider, EndpointType, IsDefault }); no admin required. | `tenantGuid` (string) <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/chat/models` |
| `createChatThread` | Creates a chat thread owned by the caller. | `tenantGuid` (string) <br> `thread` (optional Object) - GraphGUID, Title <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatThread>` | `PUT /v1.0/tenants/{tenantGuid}/chat/threads` |
| `readChatThreads` | Lists own threads, or every user's with `allUsers` (admin only). | `tenantGuid` (string) <br> `allUsers` (optional boolean) <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/chat/threads[?all]` |
| `readChatThread` | Reads a chat thread by GUID. | `tenantGuid` (string) <br> `threadGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatThread>` | `GET /v1.0/tenants/{tenantGuid}/chat/threads/{threadGuid}` |
| `updateChatThread` | Renames a chat thread; only `Title` is honored and it must be non-empty. | `tenantGuid` (string) <br> `threadGuid` (string) <br> `thread` (Object) - Title <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatThread>` | `PUT /v1.0/tenants/{tenantGuid}/chat/threads/{threadGuid}` |
| `deleteChatThread` | Deletes a thread with its turns and feedback. | `tenantGuid` (string) <br> `threadGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/chat/threads/{threadGuid}` |
| `readChatThreadTurns` | Reads a thread's turns ascending by sequence. | `tenantGuid` (string) <br> `threadGuid` (string) <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/chat/threads/{threadGuid}/turns` |
| `chatCompletion` | Executes a non-streaming completion (`Stream` forced to `false`). | `tenantGuid` (string) <br> `request` (Object) - Message, plus optional ThreadGUID, GraphGUID, endpoint GUIDs, Temperature, MaxOutputTokens, EnableTools, EnableRag, RagTopK, SystemPrompt <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatCompletionResult>` | `POST /v1.0/tenants/{tenantGuid}/chat/completions` |
| `chatCompletionStreaming` | Executes a streaming completion; async generator yielding parsed SSE events (`started`, `delta`, `thinking`, `retrieval`, `tool_call`, `tool_result`, `usage`, `error`). Requires Node 18+ or a browser (uses `fetch`). | `tenantGuid` (string) <br> `request` (Object) - Same as `chatCompletion` <br> `cancellationToken` (optional) - `AbortController` | `AsyncGenerator<Object>` | `POST /v1.0/tenants/{tenantGuid}/chat/completions` |
| `submitChatFeedback` | Submits feedback for a chat turn. | `tenantGuid` (string) <br> `turnGuid` (string) <br> `feedback` (Object) - Rating (`ThumbsUp`/`ThumbsDown`), FeedbackText <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatFeedback>` | `POST /v1.0/tenants/{tenantGuid}/chat/turns/{turnGuid}/feedback` |
| `readAllChatFeedback` | Lists all feedback records (admin). | `tenantGuid` (string) <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/chat/feedback` |
| `readChatFeedback` | Reads a feedback record by GUID (admin). | `tenantGuid` (string) <br> `feedbackGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatFeedback>` | `GET /v1.0/tenants/{tenantGuid}/chat/feedback/{feedbackGuid}` |
| `deleteChatFeedback` | Deletes a feedback record (admin). | `tenantGuid` (string) <br> `feedbackGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/chat/feedback/{feedbackGuid}` |
| `readChatSettings` | Reads tenant chat settings (defaults when no record exists). | `tenantGuid` (string) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatSettings>` | `GET /v1.0/tenants/{tenantGuid}/chat/settings` |
| `updateChatSettings` | Upserts tenant chat settings (admin). | `tenantGuid` (string) <br> `settings` (Object) <br> `cancellationToken` (optional) - `AbortController` | `Promise<ChatSettings>` | `PUT /v1.0/tenants/{tenantGuid}/chat/settings` |



### Authorization Operations


| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `generateToken` | Generates an authentication token. | `email` (string) - User's email <br> `password` (string) - User's password <br> `tenantId` (string) - Tenant ID <br> `cancellationToken` (optional) - `AbortController` | `Promise<Token>` | `GET /v1.0/token` |
| `getTokenDetails` | Fetches details about an authentication token. | `token` (string) - Authentication token <br> `cancellationToken` (optional) - `AbortController` | `Promise<Object>` | `GET /v1.0/token/details` |
| `getTenantsForEmail` | Retrieves tenants associated with an email address. | `email` (string) - The email address to lookup tenants for. <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/token/tenants` |


### Credential Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readAllCredentials` | Retrieves all credentials. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/credentials` |
| `readCredential` | Retrieves a specific credential by GUID. | `guid` (string) - Credential GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<CredentialMetadata>` | `GET /v1.0/tenants/{tenantGuid}/credentials/{guid}` |
| `createCredential` | Creates a new credential. | `credential` (Object) - Credential object with Name, BearerToken, Active <br> `cancellationToken` (optional) - `AbortController` | `Promise<CredentialMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/credentials` |
| `updateCredential` | Updates an existing credential. | `credential` (Object) - Credential object with Name, BearerToken, Active <br> `guid` (string) - Credential GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<CredentialMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/credentials/{guid}` |
| `deleteCredential` | Deletes a credential by GUID. | `guid` (string) - Credential GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `DELETE /v1.0/tenants/{tenantGuid}/credentials/{guid}` |
| `existsCredential` | Checks if a credential exists by GUID. | `guid` (string) - Credential GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/credentials/{guid}` |



### Label Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readAllLabels` | Retrieves all labels. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/labels` |
| `readLabel` | Retrieves a specific label by GUID. | `guid` (string) - Label GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<LabelMetadata>` | `GET /v1.0/tenants/{tenantGuid}/labels/{guid}` |
| `existsLabel` | Checks if a label exists by GUID. | `guid` (string) - Label GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/labels/{guid}` |
| `createLabel` | Creates a new label. | `label` (Object) - Label object <br> `cancellationToken` (optional) - `AbortController` | `Promise<LabelMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/labels` |
| `createLabels` | Creates multiple labels. | `labels` (Array<Object>) - List of label objects <br> `options.returnMode` (optional) - `full` or `minimal` <br> `cancellationToken` (optional) - `AbortController` | `Promise<Array<Object>>` | `PUT /v1.0/tenants/{tenantGuid}/labels/bulk?return=minimal` |
| `updateLabel` | Updates an existing label. | `label` (Object) - Label object <br> `guid` (string) - Label GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<LabelMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/labels/{guid}` |
| `deleteLabel` | Deletes a label by GUID. | `guid` (string) - Label GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/labels/{guid}` |



### Tag Operations


| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readAllTags` | Retrieves all tags. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/tags` |
| `readTag` | Retrieves a specific tag by GUID. | `guid` (string) - Tag GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<TagMetaData>` | `GET /v1.0/tenants/{tenantGuid}/tags/{guid}` |
| `existsTag` | Checks if a tag exists by GUID. | `guid` (string) - Tag GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/tags/{guid}` |
| `createTag` | Creates a new tag. | `tag` (Object) - Tag object <br> `cancellationToken` (optional) - `AbortController` | `Promise<TagMetaData>` | `PUT /v1.0/tenants/{tenantGuid}/tags` |
| `createTags` | Creates multiple tags. | `tags` (Array<Object>) - List of tag objects <br> `options.returnMode` (optional) - `full` or `minimal` <br> `cancellationToken` (optional) - `AbortController` | `Promise<Array<Object>>` | `PUT /v1.0/tenants/{tenantGuid}/tags/bulk?return=minimal` |
| `updateTag` | Updates an existing tag. | `tag` (Object) - Tag object <br> `guid` (string) - Tag GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<TagMetaData>` | `PUT /v1.0/tenants/{tenantGuid}/tags/{guid}` |
| `deleteTag` | Deletes a tag by GUID. | `guid` (string) - Tag GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/tags/{guid}` |


### Vector Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `readAllVectors` | Retrieves all vectors. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/vectors` |
| `readVector` | Retrieves a specific vector by GUID. | `guid` (string) - Vector GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<VectorMetadata>` | `GET /v1.0/tenants/{tenantGuid}/vectors/{guid}` |
| `existsVector` | Checks if a vector exists by GUID. | `guid` (string) - Vector GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/vectors/{guid}` |
| `createVector` | Creates a new vector. | `vector` (Object) - Vector object <br> `cancellationToken` (optional) - `AbortController` | `Promise<VectorMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/vectors` |
| `createVectors` | Creates multiple vectors. | `vectors` (Array<Object>) - List of vector objects <br> `options.returnMode` (optional) - `full` or `minimal` <br> `cancellationToken` (optional) - `AbortController` | `Promise<Array<Object>>` | `PUT /v1.0/tenants/{tenantGuid}/vectors/bulk?return=minimal` |
| `updateVector` | Updates an existing vector. | `vector` (Object) - Vector object <br> `guid` (string) - Vector GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<VectorMetadata>` | `PUT /v1.0/tenants/{tenantGuid}/vectors/{guid}` |
| `deleteVector` | Deletes a vector by GUID. | `guid` (string) - Vector GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/vectors/{guid}` |
| `searchVectors` | Searches vectors based on criteria. | `searchReq` (Object) - Search request with GraphGUID, Domain, SearchType, Labels <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope whose `Objects` are `VectorSearchResult` items | `POST /v1.0/tenants/{tenantGuid}/vectors` |


### Graph Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `graphExists` | Checks if a graph exists by GUID. | `guid` (string) - Graph GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/graphs/{guid}` |
| `createGraph` | Creates a new graph. | `guid` (string) - Graph GUID <br> `name` (string) - Name of the graph <br> `data` (Object) - Graph metadata (optional) <br> `cancellationToken` (optional) - `AbortController` | `Promise<Graph>` | `PUT /v1.0/tenants/{tenantGuid}/graphs` |
| `readGraphs` | Retrieves all graphs. | `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs` |
| `searchGraphs` | Searches for graphs based on criteria. | `searchReq` (Object) - Search request with filters <br> `cancellationToken` (optional) - `AbortController` | `Promise<SearchResult>` | `POST /v1.0/tenants/{tenantGuid}/graphs/search` |
| `readFirstGraph` | Reads the first graph matching a search request (Name, Labels, Tags, Expr, DataQuery, Ordering including `Relevance`, IncludeData, IncludeSubordinates). | `searchReq` (Object) - Search request <br> `cancellationToken` (optional) - `AbortController` | `Promise<Graph\|null>` - null when nothing matches (404) | `POST /v1.0/tenants/{tenantGuid}/graphs/first` |
| `enumerateGraphs` | Enumerates graphs with a v2.0 enumeration request (Ordering including `Relevance`, MaxResults, Skip, ContinuationToken, IncludeData, IncludeSubordinates, Labels, Tags, Expr, DataQuery). | `enumerationReq` (Object, optional) - Enumeration request <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `RecordsRemaining`, `EndOfResults`, `ContinuationToken` | `POST /v2.0/tenants/{tenantGuid}/graphs` |
| `readGraph` | Retrieves a specific graph by GUID. | `guid` (string) - Graph GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<Graph>` | `GET /v1.0/tenants/{tenantGuid}/graphs/{guid}` |
| `updateGraph` | Updates an existing graph. | `graph` (Object) - Graph object with GUID, name, metadata <br> `cancellationToken` (optional) - `AbortController` | `Promise<Graph>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{graph.GUID}` |
| `deleteGraph` | Deletes a graph by GUID. | `guid` (string) - Graph GUID <br> `force` (boolean) - Force recursive deletion of edges and nodes (optional) <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{guid}?force=true` |
| `exportGraphToGexf` | Exports a graph to GEXF format. | `guid` (string) - Graph GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<string>` | `GET /v1.0/tenants/{tenantGuid}/graphs/{guid}/export/gexf` |
| `exportGraphToJsonl` | Exports an entire graph to JSONL format. | `graphGuid` (string) - Graph GUID <br> `options.includeData` (boolean) - Include object data (optional) <br> `options.includeSubordinates` (boolean) - Include labels, tags, vectors (optional) <br> `cancellationToken` (optional) - `AbortController` | `Promise<string>` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/export/jsonl?incldata&inclsub` |
| `exportSubgraphToJsonl` | Exports a subgraph to JSONL using a subgraph extraction request. | `graphGuid` (string) - Graph GUID <br> `subgraphExtractionRequest` (Object) - Extraction request <br> `cancellationToken` (optional) - `AbortController` | `Promise<string>` | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/export/jsonl` |
| `importGraphFromJsonl` | Imports JSONL data into an existing graph. | `graphGuid` (string) - Graph GUID <br> `jsonlString` (string) - Raw JSONL data <br> `options.guidStrategy` (string) - `preserve`, `regenerate`, `skip`, or `overwrite` (optional) <br> `options.onError` (string) - `abort` or `skip` (optional) <br> `options.batchSize` (number) - Batch size (optional) <br> `cancellationToken` (optional) - `AbortController` | `Promise<Object>` | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/import/jsonl` |
| `importGraphAsNewFromJsonl` | Imports JSONL data as a new graph. | `jsonlString` (string) - Raw JSONL data <br> `options.guidStrategy` (string) - `preserve`, `regenerate`, `skip`, or `overwrite` (optional) <br> `options.onError` (string) - `abort` or `skip` (optional) <br> `options.batchSize` (number) - Batch size (optional) <br> `cancellationToken` (optional) - `AbortController` | `Promise<Object>` | `POST /v1.0/tenants/{tenantGuid}/graphs/import/jsonl` |




### Node Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `nodeExists` | Checks if a node exists by GUID. | `graphGuid` (string) - Graph GUID <br> `guid` (string) - Node GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{guid}` |
| `createNodes` | Creates multiple nodes. | `graphGuid` (string) - Graph GUID <br> `nodes` (Array<Object>) - List of node objects <br> `options.returnMode` (optional) - `full` or `minimal` <br> `cancellationToken` (optional) - `AbortController` | `Promise<Array<Object>>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/bulk?return=minimal` |
| `createNode` | Creates a single node. | `node` (Object) - Node object with GUID, GraphGUID, name, data, CreatedUtc <br> `cancellationToken` (optional) - `AbortController` | `Promise<Node>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{node.GraphGUID}/nodes` |
| `readNodes` | Retrieves all nodes in a graph. | `graphGuid` (string) - Graph GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes` |
| `searchNodes` | Searches for nodes based on criteria. | `searchReq` (Object) - Search request object with GraphGUID, Ordering, Expr <br> `cancellationToken` (optional) - `AbortController` | `Promise<SearchResult>` | `POST /v1.0/tenants/{tenantGuid}/graphs/{searchReq.GraphGUID}/nodes/search` |
| `readFirstNode` | Reads the first node matching a search request (Name, Labels, Tags, Expr, DataQuery, Ordering including `Relevance`, IncludeData, IncludeSubordinates). | `graphGuid` (string) - Graph GUID <br> `searchReq` (Object) - Search request <br> `cancellationToken` (optional) - `AbortController` | `Promise<Node\|null>` - null when nothing matches (404) | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/first` |
| `enumerateNodes` | Enumerates nodes with a v2.0 enumeration request (Ordering including `Relevance`, MaxResults, Skip, ContinuationToken, IncludeData, IncludeSubordinates, Labels, Tags, Expr, DataQuery). | `graphGuid` (string) - Graph GUID <br> `enumerationReq` (Object, optional) - Enumeration request <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `RecordsRemaining`, `EndOfResults`, `ContinuationToken` | `POST /v2.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes` |
| `readNode` | Retrieves a specific node by GUID. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<Node>` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}` |
| `updateNode` | Updates an existing node. | `node` (Object) - Node object with GUID, GraphGUID, name, data, CreatedUtc <br> `cancellationToken` (optional) - `AbortController` | `Promise<Node>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{node.GraphGUID}/nodes/{node.GUID}` |
| `deleteNode` | Deletes a node by GUID. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}` |
| `deleteNodes` | Deletes all nodes in a graph. | `graphGuid` (string) - Graph GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/all` |
| `deleteMultipleNodes` | Deletes multiple nodes by GUIDs. | `graphGuid` (string) - Graph GUID <br> `nodeGuids` (Array<string>) - List of node GUIDs <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/multiple` |


### Edges Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `edgeExists` | Checks if an edge exists by GUID. | `graphGuid` (string) - Graph GUID <br> `guid` (string) - Edge GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<boolean>` | `HEAD /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/{guid}` |
| `createEdges` | Creates multiple edges. | `graphGuid` (string) - The GUID of the graph <br> `edges` (Array<Object>) - List of edge objects <br> `options.returnMode` (optional) - `full` or `minimal` <br> `cancellationToken` (optional) - `AbortController` | `Promise<Array<Object>>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/bulk?return=minimal` |
| `createEdge` | Creates an edge. | `edge` (Object) - Edge object with GUID, GraphGUID, Name, From, To, Cost, CreatedUtc, Data <br> `cancellationToken` (optional) - `AbortController` | `Promise<Edge>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{edge.GraphGUID}/edges` |
| `readEdges` | Retrieves all edges in a graph. | `graphGuid` (string) - Graph GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges` |
| `searchEdges` | Searches for edges based on criteria. | `searchReq` (Object) - Search request object containing GraphGUID, Ordering, Expr <br> `cancellationToken` (optional) - `AbortController` | `Promise<SearchResult>` | `POST /v1.0/tenants/{tenantGuid}/graphs/{searchReq.GraphGUID}/edges/search` |
| `readFirstEdge` | Reads the first edge matching a search request (Name, Labels, Tags, Expr, DataQuery, Ordering including `Relevance`, IncludeData, IncludeSubordinates). | `graphGuid` (string) - Graph GUID <br> `searchReq` (Object) - Search request <br> `cancellationToken` (optional) - `AbortController` | `Promise<Edge\|null>` - null when nothing matches (404) | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/first` |
| `enumerateEdges` | Enumerates edges with a v2.0 enumeration request (Ordering including `Relevance`, MaxResults, Skip, ContinuationToken, IncludeData, IncludeSubordinates, Labels, Tags, Expr, DataQuery). | `graphGuid` (string) - Graph GUID <br> `enumerationReq` (Object, optional) - Enumeration request <br> `cancellationToken` (optional) - `AbortController` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `RecordsRemaining`, `EndOfResults`, `ContinuationToken` | `POST /v2.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges` |
| `readEdge` | Retrieves an edge by GUID. | `graphGuid` (string) - Graph GUID <br> `edgeGuid` (string) - Edge GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<Edge>` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/{edgeGuid}` |
| `updateEdge` | Updates an edge. | `edge` (Object) - Edge object with GUID, GraphGUID, Name, From, To, Cost, CreatedUtc, Data <br> `cancellationToken` (optional) - `AbortController` | `Promise<Edge>` | `PUT /v1.0/tenants/{tenantGuid}/graphs/{edge.GraphGUID}/edges/{edge.GUID}` |
| `deleteEdge` | Deletes an edge by GUID. | `graphGuid` (string) - Graph GUID <br> `edgeGuid` (string) - Edge GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/{edgeGuid}` |
| `deleteEdges` | Deletes all edges in a graph. | `graphGuid` (string) - Graph GUID <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/all` |
| `deleteMultipleEdges` | Deletes multiple edges by GUIDs. | `graphGuid` (string) - Graph GUID <br> `edgeGuids` (Array<string>) - List of edge GUIDs <br> `cancellationToken` (optional) - `AbortController` | `Promise<void>` | `DELETE /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/multiple` |


### Route Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `getEdgesFromNode` | Retrieves edges from a given node. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/edges/from` |
| `getEdgesToNode` | Retrieves edges to a given node. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/edges/to` |
| `getEdgesBetween` | Retrieves edges from one node to another. | `graphGuid` (string) - Graph GUID <br> `fromNodeGuid` (string) - From node GUID <br> `toNodeGuid` (string) - To node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/between?from={fromNodeGuid}&to={toNodeGuid}` |
| `readEdgesAmongNodes` | Reads every edge in a graph whose From and To nodes are both in the supplied set. | `graphGuid` (string) - Graph GUID <br> `nodeGuids` (Array<string>) - 1 to 1000 distinct node GUIDs <br> `maxResults` (optional) - 1 to 100000, server default 10000 <br> `cancellationToken` (optional) - `AbortController` | `Promise<Edge[]>` - plain array of edges | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/edges/among` |
| `getAllNodeEdges` | Retrieves all edges to or from a node. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/edges` |
| `getChildrenFromNode` | Retrieves child nodes from a node. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/children` |
| `getParentsFromNode` | Retrieves parent nodes from a node. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/parents` |
| `getNodeNeighbors` | Retrieves neighboring nodes from a node. | `graphGuid` (string) - Graph GUID <br> `nodeGuid` (string) - Node GUID <br> `options` (optional) - pagination `{ maxKeys, skip, order, token }` <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<EnumerationResult>` - envelope with `Objects`, `TotalRecords`, `ContinuationToken` | `GET /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/{nodeGuid}/neighbors` |
| `getRoutes` | Retrieves routes between two nodes. | `graphGuid` (string) - Graph GUID <br> `fromNodeGuid` (string) - From node GUID <br> `toNodeGuid` (string) - To node GUID <br> `cancellationToken` (optional) - `AbortSignal` | `Promise<RouteResult>` | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/routes` |




### Batch Operations

| Method | Description | Parameters | Returns | Endpoint |
|--------|-------------|------------|---------|----------|
| `batchExistence` | Executes a batch existence request for nodes and edges. | `graphGuid` (string) - The GUID of the graph <br> `existenceRequest` (Object) - The existence request containing:<br> &nbsp;&nbsp;• `Nodes` (Array<string>) - List of node GUIDs <br> &nbsp;&nbsp;• `Edges` (Array<string>) - List of edge GUIDs <br> &nbsp;&nbsp;• `EdgesBetween` (Array<EdgeBetween>) - List of edge connections <br> `cancellationToken` (optional) - `AbortController` | `Promise<Object>` - The existence result | `POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/existence` |



## Core Components

### Base Models

- `TenantMetaData`: Represents a tenant in the system
- `Graph`: Represents a graph container
- `Node`: Represents a node in a graph
- `Edge`: Represents a connection between nodes
- `RouteRequest`: Used for finding routes between nodes
- `RouteResult`: Contains route finding results
- `ExistenceRequest`: Used for checking the existence


## API Resource Operations

### Graphs

```javascript
const { LiteGraphSdk } = require('litegraphdb');

const api = new LiteGraphSdk(
    'https://api.litegraphdb.com',
    'your-tenant-guid',
    'your-access-key'
);

// Create a graph
api.createGraph('graph-guid', 'New Graph')
    .then(graph => console.log(graph))
    .catch(err => console.error(err));

// Retrieve a graph
api.readGraph('graph-guid')
    .then(graph => console.log(graph))
    .catch(err => console.error(err));

// Retrieve all graphs for tenant
api.readGraphs({ maxKeys: 100, skip: 0 })
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Update a graph
const graphUpdate = { Name: 'Updated Graph' };
api.updateGraph('graph-guid', graphUpdate)
    .then(graph => console.log(graph))
    .catch(err => console.error(err));

// Delete a graph
api.deleteGraph('graph-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Export to GEXF
api.exportGraphToGexf('graph-guid')
    .then(gexfData => console.log(gexfData))
    .catch(err => console.error(err));

// Export an entire graph to JSONL
api.exportGraphToJsonl('graph-guid', { includeData: true, includeSubordinates: true })
    .then(jsonl => console.log(jsonl))
    .catch(err => console.error(err));

// Export a subgraph to JSONL
api.exportSubgraphToJsonl('graph-guid', {
    StartNodeGUIDs: ['node-guid'],
    MaxDepth: 2,
    Direction: 'Both',
    IncludeData: true,
})
    .then(jsonl => console.log(jsonl))
    .catch(err => console.error(err));

// Import JSONL into an existing graph
api.importGraphFromJsonl('graph-guid', jsonlString, { guidStrategy: 'preserve', onError: 'skip', batchSize: 100 })
    .then(result => console.log(result))
    .catch(err => console.error(err));

// Import JSONL as a new graph
api.importGraphAsNewFromJsonl(jsonlString, { guidStrategy: 'regenerate' })
    .then(result => console.log(result))
    .catch(err => console.error(err));

// Check if Graph Exists
api.graphExists('graph-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Search graphs in tenant
const searchRequest = {
    Ordering: 'CreatedDescending',
    Expr: {
        Left: 'Name',
        Operator: 'Equals',
        Right: 'My Graph'
    }
};
api.searchGraphs(searchRequest)
    .then(graphResults => console.log(graphResults))
    .catch(err => console.error(err));
```

### Nodes

```javascript
// Create Multiple Nodes
const newMultipleNodes = [
    {
        Name: 'Active Directory',
        Data: { Name: 'Active Directory' }
    },
    {
        Name: 'Website',
        Data: { Name: 'Website' }
    }
];
api.createNodes('graph-guid', newMultipleNodes)
    .then(nodes => console.log(nodes))
    .catch(err => console.error(err));

// Create a single node
const nodeData = {
    Name: 'New Node',
    Data: { type: 'service' }
};
api.createNode('graph-guid', nodeData)
    .then(node => console.log(node))
    .catch(err => console.error(err));

// Retrieve a node
api.readNode('graph-guid', 'node-guid')
    .then(node => console.log(node))
    .catch(err => console.error(err));

// Retrieve all nodes in a graph
api.readNodes('graph-guid', { maxKeys: 100 })
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Update a node
const nodeUpdate = { Name: 'Updated Node' };
api.updateNode('graph-guid', 'node-guid', nodeUpdate)
    .then(node => console.log(node))
    .catch(err => console.error(err));

// Delete a node
api.deleteNode('graph-guid', 'node-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Delete multiple nodes
api.deleteMultipleNodes('graph-guid', ['node-guid-1', 'node-guid-2'])
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Check if Node Exists
api.nodeExists('graph-guid', 'node-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Delete all nodes within a graph
api.deleteNodes('graph-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

const searchReq = {
  "Ordering": "CreatedDescending",
  "Labels": [
    "test"
  ],
  "Tags": { },
  "Expr": { }
};
// Search a node
api.searchNodes('graph-guid', searchReq)
    .then(nodes => console.log(nodes))
    .catch(err => console.error(err));
```

#### Full-text search over Data (Server 10.3+)

`searchGraphs`, `searchNodes`, and `searchEdges` accept an optional `DataQuery` that matches text in the JSON string values of the `Data` property (keys, numbers, and booleans are not searched). Words are ANDed (`alpha beta`), double quotes match a phrase (`"new york"`), a trailing `*` matches a prefix of at least 2 characters (`eng*`), and uppercase `OR` between two terms matches either and binds tighter than the implicit AND. Matching is case-insensitive; diacritics are not folded (`café` does not match `cafe`), and any character that is not a letter or digit separates words (`foo-bar` is the phrase "foo bar"). Queries are limited to 1024 characters and 32 terms; an invalid query is rejected with HTTP 400. `DataQuery` combines with `Labels`, `Tags`, and `Expr`. `healthLive()` / `healthReady()` report `DataTextSearch: true` on servers that support it.

```javascript
const textSearchReq = {
  Ordering: 'CreatedDescending',
  DataQuery: '"new york" eng* alpha OR beta',
};
api.searchNodes('graph-guid', textSearchReq)
    .then(result => console.log(result.nodes))
    .catch(err => console.error(err));
```

To rank matches by relevance, set `Ordering: 'Relevance'` (also `EnumerationOrderEnum.Relevance`) together with a non-empty `DataQuery`. Results come back highest score first (ties by GUID ascending) and each object carries a `TextScore`. The score is Lucene ClassicSimilarity TF-IDF: `(1 / sqrt(L)) * sum over query terms of sqrt(tf) * idf^2`, with `idf = 1 + ln((N + 1) / (df + 1))`, where `N` and `df` are counted within the graph (nodes and edges) or the tenant (graphs). `Relevance` without a `DataQuery`, or with more matches than the server ranks (10,000 by default), returns HTTP 400. `TextScore` is null on results of any other ordering.

```javascript
api.searchNodes('graph-guid', { Ordering: 'Relevance', DataQuery: 'eng* "new york"' })
    .then(result => result.nodes.forEach(node => console.log(node.GUID, node.TextScore)))
    .catch(err => console.error(err));
```

`DataQuery` and `Relevance` ordering also work with read-first and v2.0 enumeration (Server 10.3+). `readFirstGraph`, `readFirstNode`, and `readFirstEdge` post the same request shape as search to `.../first` and resolve with the first match, or `null` when nothing matches (the server answers 404; other errors still reject). `enumerateGraphs`, `enumerateNodes`, and `enumerateEdges` post an enumeration request to the v2.0 routes and resolve with an `EnumerationResult`; with `Relevance` the continuation tokens follow the ranked order.

```javascript
const best = await api.readFirstNode('graph-guid', { Ordering: 'Relevance', DataQuery: 'eng* "new york"' });
if (best) console.log(best.GUID, best.TextScore);

let page = await api.enumerateNodes('graph-guid', { Ordering: 'Relevance', DataQuery: 'eng*', MaxResults: 100, IncludeData: true });
page.Objects.forEach(node => console.log(node.GUID, node.TextScore));
while (!page.EndOfResults) {
  page = await api.enumerateNodes('graph-guid', {
    Ordering: 'Relevance',
    DataQuery: 'eng*',
    MaxResults: 100,
    IncludeData: true,
    ContinuationToken: page.ContinuationToken,
  });
  page.Objects.forEach(node => console.log(node.GUID, node.TextScore));
}
```

### Edges

```javascript
// Create Multiple Edges
const newMultipleEdges = [
    {
        Name: 'Connection 1',
        From: 'node-guid-1',
        To: 'node-guid-2',
        Cost: 1
    },
    {
        Name: 'Connection 2',
        From: 'node-guid-2',
        To: 'node-guid-3',
        Cost: 1
    }
];
api.createEdges('graph-guid', newMultipleEdges)
    .then(edges => console.log(edges))
    .catch(err => console.error(err));

// Create a single edge
const edgeData = {
    Name: 'Direct Connection',
    From: 'node-guid-1',
    To: 'node-guid-2',
    Cost: 1
};
api.createEdge(edgeData)
    .then(edge => console.log(edge))
    .catch(err => console.error(err));

// Retrieve an edge
api.readEdge('graph-guid', 'edge-guid')
    .then(edge => console.log(edge))
    .catch(err => console.error(err));

// Update an edge
const edgeUpdate = { Name: 'Updated Connection', Cost: 2 };
api.updateEdge('graph-guid', 'edge-guid', edgeUpdate)
    .then(edge => console.log(edge))
    .catch(err => console.error(err));

// Delete an edge
api.deleteEdge('graph-guid', 'edge-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Delete multiple edges
api.deleteMultipleEdges('graph-guid', ['edge-guid-1', 'edge-guid-2'])
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Check if Edge Exists
api.edgeExists('graph-guid', 'edge-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

const searchRequest = {
    GraphGUID: '01010101-0101-0101-0101-010101010101',
    Ordering: 'CreatedDescending',
    Expr: {
      Left: 'Hello',
      Operator: 'Equals',
      Right: 'World',
    },
  };
// Search edges
api.searchEdges('graph-guid', searchRequest)
    .then(edges => console.log(edges))
    .catch(err => console.error(err));

// Read all edges in a graph
api.readEdges('graph-guid')
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Delete all edges
api.deleteEdges('graph-guid')
    .then(console.log('All edges deleted'))
    .catch(err => console.error(err));
```


### Vector Operations

```javascript

// Retrieve all vectors
api.readAllVectors()
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Retrieve a specific vector
api.readVector('vector-guid')
    .then(vector => console.log(vector))
    .catch(err => console.error(err));

// Check if a vector exists
api.existsVector('vector-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Create a new vector
const newVector = {
    GraphGUID: 'graph-guid',
    Domain: 'Test Domain',
    SearchType: 'Exact',
    Labels: ['label1', 'label2']
};
api.createVector(newVector)
    .then(vector => console.log(vector))
    .catch(err => console.error(err));

// Update a vector
const vectorUpdate = {
    Domain: 'Updated Domain',
    SearchType: 'Updated Exact',
    Labels: ['updated-label1', 'updated-label2']
};
api.updateVector( vectorUpdate,'vector-guid')
    .then(updatedVector => console.log(updatedVector))
    .catch(err => console.error(err));

// Delete a vector
api.deleteVector('vector-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Search vectors
const searchRequest = {
    GraphGUID: '00000000-0000-0000-0000-000000000000',
    Domain: 'Search Domain',
    SearchType: 'Contains',
    Labels: ['search-label1', 'search-label2']
};
api.searchVectors(searchRequest)
    .then(result => console.log(result.Objects)) // Objects are VectorSearchResult items
    .catch(err => console.error(err));
```

### Route and Traversal

```javascript
// Find Routes
const routeRequest = {
    Graph: 'graph-guid',
    From: 'node-guid',
    To: 'node-guid',
    NodeFilter: {
        Ordering: 'CreatedDescending',
        Expr: { Left: 'Hello', Operator: 'GreaterThan', Right: 'World' }
    }
};
api.getRoutes('graph-guid', routeRequest)
    .then(routes => console.log(routes))
    .catch(err => console.error(err));

// Get Edges From
api.getEdgesFromNode('graph-guid', 'node-guid')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));

// Get Edges To
api.getEdgesToNode('graph-guid', 'node-guid')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));

// Get Edges Between
api.getEdgesBetween('graph-guid', 'node-guid-1', 'node-guid-2')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));

// Get Edges Among a set of nodes (both endpoints in the set)
api.readEdgesAmongNodes('graph-guid', ['node-guid-1', 'node-guid-2', 'node-guid-3'], 5000)
    .then(edges => console.log(edges))
    .catch(err => console.error(err));

// Get All Node Edges
api.getAllNodeEdges('graph-guid', 'node-guid')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));

// Get Children Node
api.getChildrenFromNode('graph-guid', 'node-guid')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));

// Get Parent  Node
api.getParentsFromNode('graph-guid', 'node-guid')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));

// Get Node Neighbors
api.getNodeNeighbors('graph-guid', 'node-guid')
    .then(result => console.log(result.Objects))
    .catch(err => console.error(err));
```

### Tenant Operations

```javascript
// Retrieve all tenants
api.readTenants()
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Retrieve a specific tenant
api.readTenant('tenant-guid')
    .then(tenant => console.log(tenant))
    .catch(err => console.error(err));

// Create a new tenant
const newTenant = {
    Name: 'Another Tenant',
    Active: true
};
api.createTenant(newTenant)
    .then(tenant => console.log(tenant))
    .catch(err => console.error(err));

// Check if a tenant exists
api.tenantExists('tenant-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Update a tenant
const tenantUpdate = {
    Name: 'Updated Tenant',
    Active: true
};
api.updateTenant('tenant-guid', tenantUpdate)
    .then(updatedTenant => console.log(updatedTenant))
    .catch(err => console.error(err));

// Delete a tenant
api.deleteTenant('tenant-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

// Force delete a tenant
api.tenantDeleteForce('tenant-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

```

### User Operations

```javascript
// Retrieve all users
api.readAllUsers()
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Retrieve a specific user
api.readUser('user-guid')
    .then(user => console.log(user))
    .catch(err => console.error(err));

// Create a new user
const newUser = {
    FirstName: 'Another',
    LastName: 'User',
    Email: 'another@user.com',
    Password: 'password',
    Active: true
};
api.createUser(newUser)
    .then(user => console.log(user))
    .catch(err => console.error(err));

// Check if a user exists
api.existsUser('user-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Update a user
const userUpdate = {
    FirstName: 'Again Updated',
    LastName: 'User',
    Email: 'anotherbbb@user.com',
    Password: 'password',
    Active: true
};
api.updateUser('user-guid', userUpdate)
    .then(user => console.log(user))
    .catch(err => console.error(err));

// Delete a user
api.deleteUser('user-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

```

### Credential Operations

```javascript
// Retrieve all credentials
api.readAllCredentials()
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Retrieve a specific credential
api.readCredential('credential-guid')
    .then(credential => console.log(credential))
    .catch(err => console.error(err));

// Create a new credential
const newCredential = {
    UserGUID: 'user-guid',
    Name: 'New Credential',
    BearerToken: 'foobar',
    Active: true
};
api.createCredential(newCredential)
    .then(credential => console.log(credential))
    .catch(err => console.error(err));

// Check if a credential exists
api.existsCredential('credential-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Update a credential
const credentialUpdate = {
    UserGUID: 'user-guid',
    Name: 'Updated Credential',
    BearerToken: 'default',
    Active: true
};
api.updateCredential(credentialUpdate, 'credential-guid')
    .then(updatedCredential => console.log(updatedCredential))
    .catch(err => console.error(err));

// Delete a credential
api.deleteCredential('credential-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

```

### Tag Operations

```javascript

// Retrieve all tags
api.readAllTags()
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Retrieve a specific tag
api.readTag('tag-guid')
    .then(tag => console.log(tag))
    .catch(err => console.error(err));

// Check if a tag exists
api.existsTag('tag-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Create a new tag
const newTag = {
    GraphGUID: 'graph-guid',
    NodeGUID: 'node-guid',
    EdgeGUID: 'edge-guid',
    Key: 'test-key',
    Value: 'test-value'
};
api.createTag(newTag)
    .then(tag => console.log(tag))
    .catch(err => console.error(err));

// Update a tag
const tagUpdate = {
    Key: 'updated-key',
    Value: 'updated-value'
};
api.updateTag(tagUpdate, 'tag-guid')
    .then(updatedTag => console.log(updatedTag))
    .catch(err => console.error(err));

// Delete a tag
api.deleteTag('tag-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

```

### Label Operations

```javascript

// Retrieve all labels
api.readAllLabels()
    .then(result => console.log(result.Objects, result.TotalRecords))
    .catch(err => console.error(err));

// Retrieve a specific label
api.readLabel('label-guid')
    .then(label => console.log(label))
    .catch(err => console.error(err));

// Check if a label exists
api.existsLabel('label-guid')
    .then(exists => console.log(exists))
    .catch(err => console.error(err));

// Create a new label
const newLabel = {
    GraphGUID: 'graph-guid',
    NodeGUID: 'node-guid',
    Label: 'test-label',
    CreatedUtc: '2025-01-16T07:23:26.752372Z',
    LastUpdateUtc: '2025-01-16T07:23:26.752417Z'
};
api.createLabel(newLabel)
    .then(label => console.log(label))
    .catch(err => console.error(err));

// Update a label
const labelUpdate = {
    Key: 'updated-label',
    Value: 'updated-value',
    CreatedUtc: '2024-12-27T18:12:38.653402Z',
    LastUpdateUtc: '2024-12-27T18:12:38.653402Z'
};
api.updateLabel(labelUpdate, 'label-guid')
    .then(updatedLabel => console.log(updatedLabel))
    .catch(err => console.error(err));

// Delete a label
api.deleteLabel('label-guid')
    .then(response => console.log(response))
    .catch(err => console.error(err));

```

### Authentication

```javascript
// Generate an authentication token
const email = 'user@example.com';
const password = 'securepassword';
const tenantId = 'tenant-guid';
api.generateToken(email, password, tenantId)
    .then(token => console.log(token))
    .catch(err => console.error(err));

// Fetch details about an authentication token
const authToken = 'token';
api.getTokenDetails(authToken)
    .then(tokenDetails => console.log(tokenDetails))
    .catch(err => console.error(err));
```
### Batch Operation

```javascript
// Execute a batch existence request
const existenceRequest = {
    "Nodes": [
        "node-guid-1",
        "node-guid-2",
        "node-guid-3"
    ],
    "Edges": [
        "edge-guid-1",
        "edge-guid-2",
        "edge-guid-3"
    ],
    "EdgesBetween": [
        { "From": "node-guid-1", "To": "node-guid-2" },
        { "From": "node-guid-3", "To": "node-guid-4" },
        { "From": "node-guid-5", "To": "node-guid-6" }
    ]
}
api.batchExistence('graph-guid',existenceRequest )
    .then(existenceResults => console.log(existenceResults))
    .catch(err => console.error(err));
```

### Chat (v8.1)

```javascript
import { LiteGraphSdk, ChatEndpointTypeEnum, ChatProviderTypeEnum, ChatFeedbackRatingEnum } from 'litegraphdb';

const api = new LiteGraphSdk('http://localhost:8701/', 'tenant-guid', 'access-key');
const tenantGuid = 'tenant-guid';

// Create a completion endpoint (admin)
const endpoint = await api.createChatEndpoint(tenantGuid, {
    Name: 'OpenAI completions',
    EndpointType: ChatEndpointTypeEnum.Completion,
    Provider: ChatProviderTypeEnum.OpenAI,
    Endpoint: 'https://api.openai.com/v1/',
    ApiKey: 'sk-...',
    Model: 'gpt-4o-mini',
    ContextWindowTokens: 128000,
});

// Embedding endpoints (for RAG) use EndpointType Embedding
await api.createChatEndpoint(tenantGuid, {
    Name: 'VoyageAI embeddings',
    EndpointType: ChatEndpointTypeEnum.Embedding,
    Provider: ChatProviderTypeEnum.VoyageAI,
    Endpoint: 'https://api.voyageai.com/',
    ApiKey: 'pa-...',
    Model: 'voyage-3.5',
});

// Test connectivity and make it the tenant default (admin)
const test = await api.testChatEndpoint(tenantGuid, endpoint.GUID);
console.log(test.Reachable, test.Models);
await api.updateChatSettings(tenantGuid, { DefaultCompletionEndpointGUID: endpoint.GUID, EnableChat: true });

// Endpoint health (admin): all endpoints (enumeration envelope), or one by GUID
const healthAll = await api.readAllChatEndpointHealth(tenantGuid);
healthAll.Objects.forEach((h) => console.log(h.EndpointGUID, h.Healthy));
const health = await api.readChatEndpointHealth(tenantGuid, endpoint.GUID);
console.log(health.Healthy, health.UptimePercentage);

// Model catalog (any user): pick a model for completions (enumeration envelope)
const models = await api.readChatModels(tenantGuid);
models.Objects.forEach((m) => console.log(m.Name, m.Model, m.Provider, m.EndpointType, m.IsDefault));

// Non-streaming completion (requires a user principal; creates a thread when ThreadGUID is omitted)
const result = await api.chatCompletion(tenantGuid, {
    GraphGUID: 'graph-guid',
    Message: 'How many nodes are in this graph?',
});
console.log(result.Message, result.ThreadGUID, result.PromptTokens);

// Streaming completion: async generator yielding parsed SSE events
for await (const event of api.chatCompletionStreaming(tenantGuid, {
    ThreadGUID: result.ThreadGUID,
    Message: 'List their names.',
})) {
    switch (event.event) {
        case 'delta':
            process.stdout.write(event.content);
            break;
        case 'tool_call':
            console.log(`\n[tool] ${event.name}`);
            break;
        case 'usage':
            console.log('\n', event.usage.TotalDurationMs, 'ms');
            break;
        case 'error':
            console.error(event.message);
            break;
    }
}

// Thread history and feedback (turns come back in an enumeration envelope)
const turns = await api.readChatThreadTurns(tenantGuid, result.ThreadGUID);
await api.submitChatFeedback(tenantGuid, turns.Objects[0].GUID, {
    Rating: ChatFeedbackRatingEnum.ThumbsUp,
    FeedbackText: 'Accurate answer',
});

// Rename a thread (only Title is honored)
await api.updateChatThread(tenantGuid, result.ThreadGUID, { Title: 'Node inventory Q&A' });
```


## Development

### Linking the project locally (for development and testing)

To use the library locally without publishing to a remote npm registry, first install the dependencies with the command:

```shell
npm install
```

Next, [link](https://docs.npmjs.com/cli/link) it globally in local system's npm with the following command:

```shell
npm link
```

To use the link you just defined in your project, switch to the directory you want to use your litegraphdb from, and run:

```shell
npm link litegraphdb
```

Finally, you need to build the sdk, use command:

```shell
npm run build
```

You can then import the SDK with either import or require based on the ES Module (esm) or CommonJS (cjs) project, as shown below:

```javascript
import { LiteGraphSdk } from 'litegraphdb';
//or
var { LiteGraphSdk } = require('litegraphdb');
```


### Setting up Pre-commit Hooks

The pre-commit hooks will run automatically on `git commit`. They help maintain:

- Code formatting (using ruff)
- Import sorting
- Code quality checks
- And other project-specific checks

### Running Tests

The project uses `jest` for running tests in isolated environments. Make sure you have jest installed, which should automatically be there if you have installed dependencies via `npm i` command:

```bash
# Run only the tests
npm run test

# Run tests with coverage report
npm run test:coverage

```

### Documentation

Docs can be generated by running the following command:

```shell
npm run build:docs
```

and view the docs in the [docs/docs.md](docs/docs.md) file.



## Contributing

We welcome contributions! Please see our [Contributing Guidelines](CONTRIBUTING.md) for details

## Feedback and Issues

Have feedback or found an issue? Please file an issue in our GitHub repository.

## Version History

Please refer to [CHANGELOG.md](CHANGELOG.md) for a detailed version history.
