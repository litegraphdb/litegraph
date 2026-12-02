from lib import Req, Folder, DOCS
from folders_a import T, TG, ENVELOPE

C = T + "/chat"

endpoint_body = {"Name": "Local Ollama", "EndpointType": "Completion", "Provider": "Ollama", "Endpoint": "{{ollamaUrl}}", "ApiKey": None,
                 "Model": "{{chatModel}}", "MaxOutputTokens": 4096, "Temperature": 0.7, "TimeoutMs": 120000, "MaxConcurrentRequests": 2, "Active": True,
                 "HealthCheckEnabled": True, "HealthCheckUrl": None, "HealthCheckMethod": "GET", "HealthCheckIntervalMs": 30000, "HealthCheckTimeoutMs": 10000,
                 "HealthCheckExpectedStatusCode": 200, "HealthyThreshold": 2, "UnhealthyThreshold": 2, "HealthCheckUseAuth": False}

completion_body = {"ThreadGUID": None, "GraphGUID": "{{graphGuid}}", "Message": "Who influenced Alan Turing, and how?", "Stream": False,
                   "CompletionEndpointGUID": "{{chatEndpointGuid}}", "EmbeddingEndpointGUID": None, "Temperature": 0.2, "MaxOutputTokens": 4096,
                   "EnableTools": True, "EnableRag": False, "RagTopK": 8, "SystemPrompt": None}

COMPLETION_ERRORS = """
| Status | Cause |
|---|---|
| `400` | No `Message`, the caller is not a user, or no active completion endpoint resolves |
| `403` | Chat is off for the tenant (`EnableChat: false`), or the thread belongs to another user |
| `404` | `ThreadGUID` does not exist |
| `429` | The server is at `Chat.MaxConcurrentChats` |
| `502` | The model provider failed after retries |
| `503` | Chat is disabled server-wide (`Chat.Enable: false`) |"""

chat = Folder("Chat", f"""
Chat with a graph through an LLM. The model can call tools that read (and, if enabled, change) the graph, and can retrieve similar nodes by vector search (RAG).

**Setup:** create a completion endpoint (these examples use Ollama at `{{{{ollamaUrl}}}}` with `{{{{chatModel}}}}`; OpenAI, Gemini, Anthropic, and VoyageAI are supported too), optionally make it the tenant default in **Settings**, then send completions.

**Local models:** the first request after a model loads can take longer than the server's `RequestTimeoutSeconds` (default 60), which ends the request with an error. Send **Endpoints > Preload endpoint model** first, use a smaller model, or raise `RequestTimeoutSeconds`. With `EnableTools` the model must support tool calling.

**Example responses** were captured with `qwen3-vl:8b`, a model that reports its reasoning, which is why some show `Reasoning` fields and `thinking` stream events. Answers vary by model and run.

**Order:** **Delete thread** and **Delete endpoint** sit at the end of the folder, outside their subfolders, so a top-to-bottom run deletes each object only after every request that uses it.

**Auth:** completions, thread creation, and feedback require a **user** principal (a user login or a user-linked credential), because threads belong to a user. Those requests use `Bearer {{{{userBearerToken}}}}`; a user and credential are created automatically if it is empty. Endpoint management, health, all-users thread listing, feedback administration, and settings updates require an administrator.

Docs: [CHAT.md]({DOCS}CHAT.md), [REST_API.md]({DOCS}REST_API.md#chat-apis)
""", [
    Folder("Endpoints", """
LLM endpoints for completions and embeddings. `Provider` is `OpenAI` (and any OpenAI-compatible server), `Ollama`, `Gemini`, `Anthropic` (completion only), or `VoyageAI` (embedding only).

`ApiKey` is never returned: responses show `********` plus its last four characters. Sending that placeholder back on update keeps the stored key; a new value replaces it; `null` clears it.""", [
        Req("Create completion endpoint", "PUT", C + "/endpoints", body=endpoint_body, expect=[200, 201], sets={"chatEndpointGuid": "json.GUID"},
            doc="Registers a completion endpoint. `Name`, `Endpoint` (absolute http/https URL), and `Model` are required. Health checks run in the background when `HealthCheckEnabled` is true.",
            returns="`ChatEndpoint` with `ApiKey` redacted."),
        Req("Create embedding endpoint", "PUT", C + "/endpoints", expect=[200, 201], sets={"embeddingEndpointGuid": "json.GUID"},
            body=dict(endpoint_body, Name="Local Ollama embeddings", EndpointType="Embedding", Model="{{embeddingModel}}"),
            doc="Registers an embedding endpoint, used for RAG retrieval and **Algorithms > Generate node embeddings**. Pull the model first: `ollama pull nomic-embed-text`.",
            returns="`ChatEndpoint`."),
        Req("List endpoints", "GET", C + "/endpoints", paged=True, doc="Lists the tenant's endpoints.", returns=ENVELOPE + " of `ChatEndpoint`."),
        Req("List endpoints by type", "GET", C + "/endpoints", query=[("endpointType", "Embedding", "`Completion` or `Embedding`.")], paged=True,
            doc="Lists endpoints of one type.", returns=ENVELOPE),
        Req("Read endpoint", "GET", C + "/endpoints/:chatEndpointGuid", doc="Reads one endpoint.", returns="`ChatEndpoint`."),
        Req("Check endpoint exists", "HEAD", C + "/endpoints/:chatEndpointGuid", doc="`200` if the endpoint exists, `404` if not."),
        Req("Update endpoint", "PUT", C + "/endpoints/:chatEndpointGuid", body=dict(endpoint_body, Temperature=0.2, MaxConcurrentRequests=4),
            doc="Replaces the endpoint's settings.", returns="`ChatEndpoint`."),
        Req("Test endpoint connectivity", "POST", C + "/endpoints/:chatEndpointGuid/test",
            doc="Contacts the provider and checks that `Model` exists there.", returns="`ChatEndpointTestResult` (`Reachable`, `Models`, `ModelExists`, `Error`, `RuntimeMs`)."),
        Req("Preload endpoint model", "POST", C + "/endpoints/:chatEndpointGuid/preload",
            doc="Asks the inference server to load the model now, so the first completion does not wait for it. Open to any tenant member. Only Ollama needs it; for cloud providers `Supported` is false and nothing is sent.",
            returns="`ChatEndpointPreloadResult` (`Supported`, `Started`, `AlreadyInProgress`)."),
        Req("Read health of all endpoints", "GET", C + "/endpoints/health", paged=True, doc="Background health-check state for every endpoint.", returns=ENVELOPE + " of `ChatEndpointHealth`."),
        Req("Read endpoint health", "GET", C + "/endpoints/:chatEndpointGuid/health",
            doc="`Healthy` (null until checks reach a verdict), `LastCheckedUtc`, `LastError`, `UptimePercentage`, and a 24-hour `CheckHistory`.", returns="`ChatEndpointHealth`."),
    ]),
    Folder("Completions", "Send a message and get the model's answer, as JSON or as a server-sent event stream.", [
        Req("List selectable models", "GET", C + "/models", paged=True,
            doc="Active endpoints as a model picker, for any tenant member: `GUID`, `Name`, `Model`, `Provider`, `EndpointType`, `IsDefault`. Pass a `GUID` as `CompletionEndpointGUID`.",
            returns=ENVELOPE + " of `ChatModelSummary`."),
        Req("Send a message", "POST", C + "/completions", auth="user", body=completion_body, expect=[200, 400, 502],
            sets={"chatThreadGuid": "json.ThreadGUID", "chatTurnGuid": "json.TurnGUID"},
            doc=f"""
`ThreadGUID: null` starts a new thread (bound to `GraphGUID`); the response's `ThreadGUID` continues it. Null fields fall back to the endpoint and tenant chat settings. `EnableTools` lets the model call graph tools; `EnableRag` retrieves similar nodes first (needs an embedding endpoint).
{COMPLETION_ERRORS}""",
            returns="`ChatCompletionResult` (`Message`, `ThreadGUID`, `TurnGUID`, token counts, timings, tool and retrieval counts)."),
        Req("Continue the thread", "POST", C + "/completions", auth="user", expect=[200, 400, 502], sets={"chatTurnGuid": "json.TurnGUID"},
            body=dict(completion_body, ThreadGUID="{{chatThreadGuid}}", GraphGUID=None, Message="And who did Turing influence in turn?"),
            doc="Sends a follow-up in the same thread; earlier turns are replayed as history.", returns="`ChatCompletionResult`."),
        Req("Send a message (streaming)", "POST", C + "/completions", auth="user", expect=[200, 400, 502],
            body=dict(completion_body, Stream=True, Message="List the people in this graph in one sentence."),
            doc="""
With `Stream: true` the response is `text/event-stream`. Each frame is `data: <json>` with an `event` field, and the stream ends with `data: [DONE]`:

| `event` | Payload |
|---|---|
| `started` | `threadGuid`, `turnGuid` |
| `delta` | `content` (answer text) |
| `thinking` | `content` (model reasoning, when emitted) |
| `retrieval` | `chunks` (RAG results) |
| `tool_call` / `tool_result` | Tool name, arguments, success, runtime |
| `usage` | Final `ChatCompletionResult` |
| `error` | `message`, `statusCode` |

Idle streams receive `retry: 3000` keepalives every `Chat.SseKeepAliveSeconds`.""", returns="`text/event-stream`."),
    ]),
    Folder("Graph-Scoped OpenAI and Ollama Compatibility", """
Point any OpenAI- or Ollama-compatible client at a graph: set its base URL to `{{baseUrl}}/v1.0/tenants/{{tenantGuid}}/graphs/{{graphGuid}}` (plus `/chat/completions` or `/chat/ollama`). Request and response bodies follow those protocols exactly, including their error format. `model` selects a tenant endpoint by `Name`, `Model`, or `GUID`; omit it for the tenant default.

These routes are stateless: send the whole `messages` transcript each time. Each exchange is recorded in a per-user, per-graph thread so it appears in the thread APIs.""", [
        Req("OpenAI-format completion", "POST", TG + "/chat/completions", auth="user", expect=[200, 400, 404, 502],
            body={"model": "{{chatModel}}", "messages": [{"role": "system", "content": "Answer briefly."}, {"role": "user", "content": "Which people in this graph have the role mathematician?"}],
                  "temperature": 0.2, "max_tokens": 4096, "stream": False},
            doc="An OpenAI `chat.completions` request. `max_completion_tokens` is accepted as a synonym of `max_tokens`; unknown fields are ignored.",
            returns="OpenAI `chat.completion` object."),
        Req("OpenAI-format completion (streaming)", "POST", TG + "/chat/completions", auth="user", expect=[200, 400, 404, 502],
            body={"model": "{{chatModel}}", "messages": [{"role": "user", "content": "Name one person in this graph."}], "stream": True, "stream_options": {"include_usage": True}},
            doc="`chat.completion.chunk` frames, then `data: [DONE]`. `stream_options.include_usage` adds a usage chunk.", returns="`text/event-stream`."),
        Req("Ollama-format chat", "POST", TG + "/chat/ollama", auth="user", expect=[200, 400, 404, 502],
            body={"model": "{{chatModel}}", "messages": [{"role": "user", "content": "Which edges connect Ada Lovelace to others?"}], "stream": False,
                  "options": {"temperature": 0.2, "num_predict": 4096}},
            doc="An Ollama `/api/chat` request. `stream` defaults to true as in Ollama (newline-delimited JSON); `options.temperature` and `options.num_predict` are honored.",
            returns="Ollama chat response."),
        Req("OpenAI-format model list", "GET", TG + "/chat/models", auth="user",
            doc="Active completion endpoints in the OpenAI models format; `id` is the endpoint `Name`.", returns="`{ object: list, data: [...] }`."),
    ]),
    Folder("Threads", "Conversation history. Users see their own threads; administrators can list everyone's with `?all`.", [
        Req("Create thread", "PUT", C + "/threads", auth="user", body={"GraphGUID": "{{graphGuid}}", "Title": "Influence research"}, expect=[200, 201],
            sets={"chatThreadGuid": "json.GUID"}, doc="Creates an empty thread owned by the caller. A missing `Title` is generated from the first exchange.", returns="`ChatThread`."),
        Req("List my threads", "GET", C + "/threads", auth="user", paged=True, doc="The caller's threads.", returns=ENVELOPE + " of `ChatThread`."),
        Req("List all users' threads", "GET", C + "/threads", query=[("all", None, "Every user's threads. Requires an administrator.")], paged=True,
            doc="Every thread in the tenant.", returns=ENVELOPE),
        Req("Read thread", "GET", C + "/threads/:chatThreadGuid", auth="user", doc="Reads one thread (owner or administrator).", returns="`ChatThread`."),
        Req("Read thread turns", "GET", C + "/threads/:chatThreadGuid/turns", auth="user", paged=True,
            doc="The thread's turns in order, with full telemetry: tokens, timings, tool transcript (`ToolTranscriptJson`), and errors.", returns=ENVELOPE + " of `ChatTurn`."),
        Req("Rename thread", "PUT", C + "/threads/:chatThreadGuid", auth="user", body={"Title": "Influence research (renamed)"},
            doc="Only `Title` is used; a blank title returns `400`.", returns="`ChatThread`."),
    ]),
    Folder("Feedback", "Thumbs up or down on an answer. Submitting needs a user; reading and deleting need an administrator.", [
        Req("Submit feedback", "POST", C + "/turns/:chatTurnGuid/feedback", auth="user", body={"Rating": "ThumbsUp", "FeedbackText": "Accurate and well sourced."},
            expect=[200, 201], sets={"chatFeedbackGuid": "json.GUID"},
            doc="Rates a turn. `Rating` is `ThumbsUp` or `ThumbsDown`. Uses the turn saved by **Send a message**; if there is none, a short completion is sent first to create one.", returns="`ChatFeedback`."),
        Req("List feedback", "GET", C + "/feedback", paged=True, doc="All feedback in the tenant.", returns=ENVELOPE + " of `ChatFeedback`."),
        Req("Read feedback", "GET", C + "/feedback/:chatFeedbackGuid", doc="Reads one feedback record.", returns="`ChatFeedback`."),
        Req("Delete feedback", "DELETE", C + "/feedback/:chatFeedbackGuid", clears=["chatFeedbackGuid"], expect=[200, 204], doc="Deletes one feedback record."),
    ]),
    Folder("Settings", "Per-tenant chat defaults.", [
        Req("Read chat settings", "GET", C + "/settings", doc="The tenant's chat settings, or the defaults if none were saved. Open to any tenant member.", returns="`ChatSettings`."),
        Req("Update chat settings", "PUT", C + "/settings",
            body={"DefaultCompletionEndpointGUID": "{{chatEndpointGuid}}", "DefaultEmbeddingEndpointGUID": "{{embeddingEndpointGuid}}", "SystemPrompt": None,
                  "EnableChat": True, "EnableTools": True, "EnableMutationTools": False, "MaxToolIterations": 10, "EnableRag": False, "RagTopK": 8,
                  "RagScoreThreshold": 0, "MaxContextTokens": 16384, "HistoryRetentionDays": 90},
            doc="""
Replaces the tenant's chat settings (administrator). The default endpoints must exist and have the right `EndpointType` (`400` otherwise). `EnableMutationTools` lets the model create and change graph objects. `HistoryRetentionDays` controls automatic thread cleanup.

`DefaultEmbeddingEndpointGUID` is required for **Algorithms > Generate node embeddings** and for RAG (`EnableRag`).""", returns="`ChatSettings`."),
    ]),
    Req("Delete thread", "DELETE", C + "/threads/:chatThreadGuid", auth="user", clears=["chatThreadGuid"], expect=[200, 204], destructive=True,
        doc="Deletes the thread with its turns and their feedback."),
    Req("Delete endpoint", "DELETE", C + "/endpoints/:chatEndpointGuid", clears=["chatEndpointGuid"], expect=[200, 204], destructive=True,
        doc="Deletes the endpoint. Completions that relied on it as a default fail until another is set."),
])

# ---------------------------------------------------------------------------------------------------------------------

RH_FILTERS = [
    ("tenantGuid", "{{tenantGuid}}", "Only this tenant (system administrators; other callers are always limited to their own tenant).", False),
    ("method", "POST", "HTTP method.", False),
    ("statusCode", "400", "Exact status code.", False),
    ("success", "false", "`true` for 2xx/3xx, `false` for errors.", False),
    ("path", "/v1.0/tenants", "Path prefix.", False),
    ("sourceIp", "127.0.0.1", "Client IP.", False),
    ("nodeId", "{{nodeId}}", "Cluster node that handled the request.", False),
    ("requestId", "", "`x-request-id` value.", False),
    ("correlationId", "", "`x-correlation-id` value.", False),
    ("traceId", "", "W3C trace id.", False),
    ("hasTransactionDiagnostics", "true", "Only (or exclude) graph transaction requests.", False),
    ("transactionId", "", "Full or partial transaction id.", False),
    ("fromUtc", "2026-01-01T00:00:00Z", "Earliest timestamp (UTC).", False),
    ("toUtc", "2030-01-01T00:00:00Z", "Latest timestamp (UTC).", False),
]

request_history = Folder("Request History", f"""
Recent requests with their timing, status, and (for the detail route) captured headers and bodies, subject to redaction and size limits. Use it for debugging; use Prometheus or OpenTelemetry for monitoring.

Recording is controlled by `RequestHistory` in `litegraph.json` (`Enable`, `RetentionDays`, `MaxRequestBodyBytes`, `MaxResponseBodyBytes`). Health routes are not recorded. System administrators see every tenant; other callers see their own tenant.

Docs: [REST_API.md]({DOCS}REST_API.md#request-history-apis), [OBSERVABILITY.md]({DOCS}OBSERVABILITY.md)
""", [
    Req("List request history", "GET", "/v1.0/requesthistory", paged=True, query=RH_FILTERS + [("page", "0", "Legacy page number; `skip` takes precedence.", False), ("pageSize", "100", "Legacy page size; `max-keys` takes precedence.", False)],
        doc="Recent requests, newest first. Enable filters in the Params tab.", returns=ENVELOPE + " of `RequestHistoryEntry`."),
    Req("Read request history summary", "GET", "/v1.0/requesthistory/summary",
        query=[("interval", "hour", "Bucket size: `minute`, `hour`, or `day`."), ("startUtc", "", "Start (default: 24 hours ago).", False), ("endUtc", "", "End (default: now).", False),
               ("tenantGuid", "{{tenantGuid}}", "Only this tenant (system administrators).", False)],
        doc="Request counts and error rates bucketed over time, for charts.", returns="`RequestHistorySummary`."),
    Req("Read request history entry", "GET", "/v1.0/requesthistory/:requestGuid", doc="One entry: method, path, status, timing, client, node, and transaction diagnostics.", returns="`RequestHistoryEntry`."),
    Req("Read request history detail", "GET", "/v1.0/requesthistory/:requestGuid/detail", doc="The entry with captured request and response headers and bodies.", returns="`RequestHistoryDetail`."),
    Req("Delete request history entry", "DELETE", "/v1.0/requesthistory/:requestGuid", clears=["requestGuid"], expect=[200, 204], doc="Deletes one entry."),
    Req("Delete request history (bulk)", "DELETE", "/v1.0/requesthistory/bulk",
        query=[("success", "false", "Delete failed requests only."), (RH_FILTERS[0][0], RH_FILTERS[0][1], RH_FILTERS[0][2], True)] + RH_FILTERS[1:3] + RH_FILTERS[4:],
        destructive="With no filters, deletes every entry you can see, across all tenants for a system administrator.",
        doc="Deletes every entry matching the same filters as **List request history**. As written, it deletes the current tenant's failed requests.", returns="`{ \"Deleted\": <count> }`."),
])

# ---------------------------------------------------------------------------------------------------------------------

administration = Folder("Administration", f"""
Backups, flush, server settings, and the default-credential check. All require a system administrator.

Server restarts are in **Server Restarts**.

Docs: [REST_API.md]({DOCS}REST_API.md#admin-apis), [SETTINGS.md]({DOCS}SETTINGS.md), [STORAGE.md]({DOCS}STORAGE.md#backup-restore-and-disaster-recovery-runbook)
""", [
    Folder("Backups", """
SQLite database backups (`VACUUM INTO`), stored in the server's backup directory. A backup contains the stored vectors but not HNSW index files; rebuild vector indexes after restoring (**Vector Index > Rebuild**). On PostgreSQL use the database's own backup tools, or export graphs as JSONL.""", [
        Req("Create backup", "POST", "/v1.0/backups", body={"Filename": "{{backupFilename}}"},
            prerequest=["pm.collectionVariables.set('backupFilename', 'postman-' + Date.now() + '.db');"],
            doc="Writes a consistent copy of the database. The pre-request script picks a unique `{{backupFilename}}`.", returns="Empty `200`."),
        Req("List backups", "GET", "/v1.0/backups", paged=True, doc="Backup files with size, hashes, and timestamps (no contents).", returns=ENVELOPE + " of `BackupFile`."),
        Req("Read backup", "GET", "/v1.0/backups/:backupFilename", doc="One backup with its contents in `Data` (base64). Large.", returns="`BackupFile`."),
        Req("Check backup exists", "HEAD", "/v1.0/backups/:backupFilename", doc="`200` if the file exists, `404` if not."),
        Req("Delete backup", "DELETE", "/v1.0/backups/:backupFilename", clears=["backupFilename"], expect=[200, 204], destructive=True, doc="Deletes the backup file."),
    ]),
    Req("Flush database to disk", "POST", "/v1.0/flush", doc="Writes an in-memory SQLite database to disk (`LiteGraph.InMemory: true`). Has no effect otherwise.", returns="Empty `200`."),
    Req("Read default credential status", "GET", "/v1.0/security/default-credentials",
        doc="Reports whether well-known default credentials are still active: the administrator token, the seeded user's password, and the seeded bearer token. Returns flags only, never secrets. Use it in deployment checks.",
        returns="`{ AdministratorToken, SeededUserPassword, SeededBearerToken, HasDefaultCredentials }`."),
    Req("Read settings", "GET", "/v1.0/settings", sets={"settingsJson": "JSON.stringify(json, null, 4)"},
        doc="The settings file (`litegraph.json`). Values supplied by environment variables are not shown. Saves the response to `{{settingsJson}}` for **Update settings**.", returns="`Settings`."),
    Req("Update settings", "PUT", "/v1.0/settings", body="{{settingsJson}}", guard="off",
        destructive="Overwrites the server's `litegraph.json`. As written it sends back the settings it just read, which changes nothing.",
        doc="""
Writes settings to `litegraph.json`, applies the fields that can change live, and reports the rest. Edit `{{settingsJson}}` (filled by **Read settings**) or replace the body with your own.

Fields set by environment variables keep their file values and are listed in `EnvironmentOverrides`. In cluster mode every node applies live fields within seconds; `409` means another save holds the settings lock. Request a restart to apply `RestartRequired` fields.""",
        returns="`SettingsUpdateResult` (`AppliedLive`, `RestartRequired`, `EnvironmentOverrides`, `SettingsVersion`)."),
])

# ---------------------------------------------------------------------------------------------------------------------

cluster = Folder("Cluster", f"""
Inspect a cluster of LiteGraph nodes sharing one PostgreSQL database. All routes require a system administrator.

On a single node the read routes answer for that node alone; on a cluster, the node registry lives in Redis and coordination locks in Clutch. Restarts are in **Server Restarts**.

Docs: [CLUSTERING.md]({DOCS}CLUSTERING.md), [REST_API.md]({DOCS}REST_API.md#cluster-v100)
""", [
    Req("List cluster nodes", "GET", "/v1.0/cluster/nodes",
        doc="Every registered node with its `State` (`Healthy`, `Degraded`, `Unavailable`, `Draining`, `Restarting`, `Stopped`, `Offline`), health checks, heartbeat age, and settings version.",
        returns="`ClusterStatus`."),
    Req("Read cluster node", "GET", "/v1.0/cluster/nodes/:nodeId", expect=[200, 404], doc="One node's registry entry. `{{nodeId}}` defaults to the answering server.", returns="`ClusterNode`."),
    Req("List cluster locks", "GET", "/v1.0/cluster/locks", doc="Distributed locks currently held in Clutch, with holder, fencing token, and lease. Usually empty; always empty on a single node.", returns="`ClusterLockList`."),
    Req("List cluster job runs", "GET", "/v1.0/cluster/jobs", doc="The latest run of each singleton job (`chat-retention`, `request-history-purge`). Empty on a single node.", returns="`ClusterJobList`."),
    Req("Remove node from registry", "DELETE", "/v1.0/cluster/nodes/:nodeId", expect=[200, 204, 400, 409],
        destructive="Removes a node from the cluster registry.", guard="server",
        doc="Removes a decommissioned node's entry. Only `Offline` or `Stopped` nodes can be removed (`409` otherwise). Returns `400` on a single node, which has no registry."),
    Req("Restart server (settings route)", "POST", "/v1.0/settings/restart", expect=[200, 202], destructive="Restarts the server (every node, one at a time, in a cluster).",
        doc="Same as **Request rolling restart**. On a single node, flushes and exits so the supervisor restarts it with new settings.", returns="`ClusterRestartResult`."),
    Req("Restart one node", "POST", "/v1.0/cluster/nodes/:nodeId/restart", expect=[200, 202, 404, 409], destructive="Restarts the node.",
        doc="Restarts one node after any other restart in progress. `404` for an unknown node, `409` for an `Offline` or `Stopped` node, `503` if Redis is unreachable.", returns="`ClusterRestartResult`."),
    Req("Request rolling restart", "POST", "/v1.0/cluster/restart", expect=[200, 202, 503], destructive="Restarts every node.",
        doc="Every node restarts in turn, each after the previous one reports healthy. Returns immediately; watch **List cluster nodes** for progress. `503` if Redis is unreachable.",
        returns="`ClusterRestartResult` (`Restarting`, `Rolling`, `RestartVersion`)."),
])

# The restart requests get their own folder, last, so they are easy to leave out of a run.
RESTART_NAMES = ["Restart server (settings route)", "Restart one node", "Request rolling restart"]
restarts = Folder("Server Restarts", f"""
> **These requests restart servers.** On a single node the process flushes and exits, and its supervisor (Docker `restart: unless-stopped`, systemd, Kubernetes) starts it again; under `dotnet run` or any other unsupervised start, the server stays down. In a cluster, nodes restart one at a time.

They are skipped unless the collection variable `allowDestructive` is `true`, so a Collection Runner pass leaves the server running. All require a system administrator.

Docs: [CLUSTERING.md]({DOCS}CLUSTERING.md#settings-and-rolling-restarts)
""", [r for r in cluster.items if r.name in RESTART_NAMES])
cluster.items = [r for r in cluster.items if r.name not in RESTART_NAMES]

FOLDERS = [chat, request_history, administration, cluster, restarts]
