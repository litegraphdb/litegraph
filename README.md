<img src="https://github.com/jchristn/LiteGraph/blob/main/assets/favicon.png" width="256" height="256">

# LiteGraph

[![NuGet Version](https://img.shields.io/nuget/v/LiteGraph.svg?style=flat)](https://www.nuget.org/packages/LiteGraph/) [![NuGet](https://img.shields.io/nuget/dt/LiteGraph.svg)](https://www.nuget.org/packages/LiteGraph) [![Documentation](https://img.shields.io/badge/docs-litegraph.readme.io-blue)](https://litegraph.readme.io/)

Current release: `v10.4.0`.

LiteGraph is a property graph database for applications that need graph relationships, tags, labels, JSON data, and vector search in one persistence layer. It can be embedded in a .NET process with `LiteGraphClient`, run as a standalone REST server, used through official SDKs, managed through the dashboard, or controlled by AI agents through the Model Context Protocol (MCP).

The `v7.0.0` transaction-scaling work is now merged into `main`. Historical planning material lives under [`archive/`](archive/); the files in the repository root describe the current mainline release.

## What Is Included

- Core .NET graph library targeting `net8.0` and `net10.0`, compatible with Native AOT and trimming
- Every executable (REST server, MCP server, `lg` console, load generator) runs on the .NET runtime or as a Native AOT executable, with identical behavior
- SQLite provider for embedded, local, and test use, with in-process HNSW vector indexing through `HnswLite`
- PostgreSQL provider with pgvector for production, including multi-node clusters behind a load balancer
- Native LiteGraph graph query language for reads, traversals, vector search, and graph mutations
- Graph algorithms (centrality, PageRank, connected components, community detection) with write-back and a rustworkx/NetworkX export-compute-import path
- Graph-scoped transactions for nodes, edges, labels, tags, and vectors
- Vector search: pgvector HNSW in the database on PostgreSQL, `HnswLite` `2.1.0` in process on SQLite
- REST server with bearer-token authentication, request history, RBAC, and OpenAPI/Postman assets
- LLM chat over graph data with five provider types, SSE streaming, an in-process graph tool loop, and vector retrieval
- MCP server with HTTP, TCP, and WebSocket transports
- Next.js/React dashboard
- Official C#, Python, and JavaScript SDKs
- Docker Compose deployments for a single node on SQLite, a single node on PostgreSQL, and a multi-node cluster, each with MCP, the dashboard, Prometheus, Loki, and Grafana OSS

## Screenshots

<details>
<summary>Click to expand</summary>

Chat with your graph — natural-language questions answered through graph tool calls, streamed as markdown, with per-turn statistics, a model selector, and a streaming toggle:

![Chat with your graph](assets/ss7.png)

The home page: tenant KPIs, quick actions, and an interactive graph workspace with node inspection:

![Graph workspace](assets/ss1.png)

Node and vector editing — labels, tags, vectors, and JSON data in one editor:

![Node editing](assets/ss2.png)

Request telemetry — traffic over time with success/failure trends, duration percentiles, filters, and links into Prometheus and OpenTelemetry:

![Request telemetry](assets/ss3.png)

Provisioned Grafana dashboards — seven per-domain boards ship with the Compose stack; here, API Requests with rates, latency percentiles, errors, and authentication outcomes:

![Grafana API Requests dashboard](assets/ss8.png)

API Explorer — every REST operation, invocable with parameters and response previews:

![API Explorer](assets/ss4.png)

Authorization — built-in and custom roles (including the delegable Chat Admin), scopes, permissions, and resources:

![Authorization](assets/ss5.png)

3D graph inspection:

![3D graph view](assets/ss6.png)

</details>

## New In v10.x

The v10 releases let LiteGraph run as a stateless cluster, ship as Native AOT, and search the text inside `Data`. Every v10 release after 10.0 upgrades in place. See [`CHANGELOG.md`](CHANGELOG.md) for every change and [UPGRADE.md](docs/UPGRADE.md) for upgrade steps.

- **Explore large graphs from the dashboard (v10.4)**: the home graph view starts in one of three ways: the full graph (when it has at most 500 nodes), exploring outward from a node you pick or from the most-connected suggestions, or the subgraph matching a search; then expand, collapse, and remove nodes on one canvas. A new read, edges among a set of nodes (`POST .../edges/among`, in the library, SDKs, and as the `edge_among` MCP tool), fills in the edges between everything on the canvas.
- **Faster paged reads (v10.3.3)**: reading a whole graph page by page (`ReadAllInGraph`, `ReadAllInTenant`, and the routes and tools built on them) continues each page after the last row of the previous one, using new `(tenantguid, graphguid, createdutc, guid)` indexes, instead of sorting the graph for every page; a full read now takes time proportional to its size ([#40](https://github.com/litegraphdb/litegraph/issues/40)).
- **Full-text search over `Data` (v10.3)**: send `DataQuery` with any graph, node, or edge search, read-first, or enumeration request (`"DataQuery": "\"new york\" engineer*"`) to match words in the JSON string values of `Data`, combined with the name, label, tag, and expression filters. `"Ordering": "Relevance"` ranks matches by TF-IDF and returns each object's `TextScore`. SQLite (FTS5) and PostgreSQL (GIN over `tsvector`) return the same matches and scores. Available in REST, the library, MCP and chat tools, all three SDKs, and the dashboard. See [Full-text search over Data](docs/SEARCH.md).
- **Native AOT (v10.2)**: the library and C# SDK work in Native AOT and trimmed applications, and the REST server, MCP server, and console tools publish as native executables and container images (about 65 MB instead of about 400 MB for the server image) that need no .NET runtime. Default builds are unchanged. See [Native AOT](docs/AOT.md).
- **MCP tool names (v10.1)**: MCP and chat tools use underscores instead of slashes (`graph_get` instead of `graph/get`), as the MCP specification requires. **MCP clients must update tool names.**
- **Clustering (v10.0)**: several identical, stateless nodes share one PostgreSQL database behind a load balancer, with vector search in pgvector, coordination through [Clutch](https://github.com/jchristn/clutch) locks, node registration in Redis, rolling restarts, health endpoints, and a Cluster page in the dashboard. **PostgreSQL deployments now require pgvector**, and stored vectors are converted on first start with no way back to 9.x; back up first. See [Clustering](docs/CLUSTERING.md).
- **Docker deployments (v10.0)**: single node on SQLite, single node on PostgreSQL with pgvector, and a three-node cluster with Nginx, Clutch, Redis, smoke tests, and a failover test, under [`docker/`](docker/).

## Repository Layout

| Directory | Description |
| --- | --- |
| [`src/`](src/) | Core LiteGraph library, REST server, MCP server, console, samples, and tests |
| [`dashboard/`](dashboard/) | Web dashboard UI built with Next.js and React |
| [`sdk/csharp/`](sdk/csharp/) | C# REST SDK published as `LiteGraph.Sdk` |
| [`sdk/python/`](sdk/python/) | Python REST SDK published as `litegraph-sdk` |
| [`sdk/js/`](sdk/js/) | JavaScript/Node.js REST SDK published as `litegraphdb` |
| [`docker/`](docker/) | Docker deployments: `single-node-sqlite`, `single-node-postgresql`, and `multi-node`, each with smoke tests and factory reset, plus shared observability config |
| [`docs/`](docs/) | Current operational and API documentation |
| [`archive/`](archive/) | Historical implementation plans and performance notes |

## Documentation

- [Storage configuration](docs/STORAGE.md)
- [Native AOT](docs/AOT.md)
- [Clustering and multi-node deployment](docs/CLUSTERING.md)
- [Docker deployments](docker/README.md)
- [Native graph query language](docs/DSL.md)
- [Full-text search over Data](docs/SEARCH.md)
- [Graph algorithms and external-compute projection](docs/ALGORITHMS.md)
- [Graph transactions](docs/TRANSACTIONS.md)
- [RBAC and scoped credentials](docs/RBAC.md)
- [Chat](docs/CHAT.md)
- [Observability](docs/OBSERVABILITY.md)
- [REST API](docs/REST_API.md)
- [MCP API](docs/MCP_API.md)
- [Upgrade guide](docs/UPGRADE.md)
- [Using Claude with LiteGraph](docs/CLAUDE_MCP.md)
- [Performance and scalability testing](PERF_SCALE_TESTING.md)

Published documentation is also available at [litegraph.readme.io](https://litegraph.readme.io/).

## Quick Start From The Command Line

Run a single node on SQLite with nothing but the .NET SDK (8.0 or 10.0):

```bash
dotnet run --project src/LiteGraph.Server/LiteGraph.Server.csproj --framework net10.0
```

On first start the server writes `litegraph.json`, creates `litegraph.db` in the current directory, and creates the default tenant, user, and credential listed below. It listens on `http://127.0.0.1:8701`; check it with:

```bash
curl http://127.0.0.1:8701/v1.0/health/ready
```

To run it as a native executable instead (no .NET runtime needed on the machine that runs it; see [Native AOT](docs/AOT.md) for the build prerequisites):

```bash
dotnet publish src/LiteGraph.Server/LiteGraph.Server.csproj -c Release -f net10.0 -r linux-x64 -p:PublishAot=true -o out/server
out/server/LiteGraph.Server
```

Both behave the same way. Any setting can be overridden with environment variables, for example `LITEGRAPH_PORT`, or `LITEGRAPH_DB_TYPE=Postgresql` with `LITEGRAPH_DB_HOST`, `LITEGRAPH_DB_PORT`, `LITEGRAPH_DB_NAME`, `LITEGRAPH_DB_USERNAME`, and `LITEGRAPH_DB_PASSWORD` to use a PostgreSQL server that has the pgvector extension. See [Settings](docs/SETTINGS.md).

## Quick Start With Docker Compose

Three deployments live under [`docker/`](docker/); pick one, `cd` into it, and start it. They publish the same host ports, so run one at a time. [`docker/README.md`](docker/README.md) covers each in detail.

| Directory | What it runs |
| --- | --- |
| [`docker/single-node-sqlite/`](docker/single-node-sqlite/) | One LiteGraph node on SQLite with in-process HnswLite vector search |
| [`docker/single-node-postgresql/`](docker/single-node-postgresql/) | One LiteGraph node on PostgreSQL 17 with pgvector |
| [`docker/multi-node/`](docker/multi-node/) | Three LiteGraph nodes behind Nginx on one PostgreSQL database, with two Clutch lock nodes and Redis for the node registry; Switchboard is an optional profile |

```bash
cd docker/single-node-postgresql
docker compose up -d
```

Then validate it (Windows `smoke.bat`, elsewhere `pwsh ./smoke.ps1`):

```bat
smoke.bat
```

For the cluster, also run `failover.bat` in `docker/multi-node`: it keeps traffic flowing while it stops and restarts a LiteGraph node, each Clutch node, and Redis, then runs a rolling restart of every node.

Default endpoints, identical in every deployment:

| Service | Endpoint |
| --- | --- |
| LiteGraph REST (the load balancer in the cluster) | `http://127.0.0.1:8701` |
| LiteGraph MCP HTTP | `http://127.0.0.1:8702` |
| LiteGraph MCP TCP | `127.0.0.1:8703` |
| LiteGraph MCP WebSocket | `ws://127.0.0.1:8704/mcp` |
| LiteGraph UI | `http://127.0.0.1:3001` |
| Prometheus | `http://127.0.0.1:9090` |
| Grafana OSS | `http://127.0.0.1:3000` |
| PostgreSQL | `127.0.0.1:15432` (single node), `127.0.0.1:15433` (cluster) |

Default seeded LiteGraph records:

| Item | Value |
| --- | --- |
| Tenant GUID | `00000000-0000-0000-0000-000000000000` |
| Graph GUID | `00000000-0000-0000-0000-000000000000` |
| User email | `default@user.com` |
| User password | `password` |
| Credential bearer token | `default` |
| Server administrator bearer token | `litegraphadmin` |

Every host port and credential is configurable through the `.env.example` file in each deployment directory. The cluster ships with demonstration credentials so it starts without setup; change them before any real use, as `docker/multi-node/.env.example` describes.

### Load Generator

`src/LoadGenerator` seeds a LiteGraph database with realistic synthetic activity — themed graphs with nodes, edges, and vectors, backdated API request history following a diurnal curve with bursts, and chat threads with turn telemetry and feedback — so the dashboard and Grafana render a fully hydrated system. It writes through the core library directly (not REST), so timestamps are spread organically across the chosen window rather than clustered at the current time.

```bash
# Seed a SQLite database with the defaults (3 graphs, 50 nodes each, 2000 requests, 7 days)
dotnet run --project src/LoadGenerator --framework net8.0 -- --sqlite litegraph.db

# Seed the single-node PostgreSQL stack (see docker/single-node-postgresql)
dotnet run --project src/LoadGenerator --framework net8.0 -- \
  --postgres "Host=127.0.0.1;Port=15432;Database=litegraph;Username=litegraph;Password=litegraph"

# Larger dataset with a fixed RNG seed, replacing prior synthetic data
dotnet run --project src/LoadGenerator --framework net8.0 -- \
  --postgres "Host=127.0.0.1;Port=15432;Database=litegraph;Username=litegraph;Password=litegraph" \
  --graphs 5 --nodes 200 --density 0.02 --days 14 --requests 10000 --wipe --seed 42

# Remove previously generated synthetic data and exit
dotnet run --project src/LoadGenerator --framework net8.0 -- --sqlite litegraph.db --wipe-only
```

Everything the tool creates is marked (label `synthetic`, tag `generator=loadgen`, users under the `loadgen.synthetic` email domain, request-history correlation ID `loadgen-synthetic`), so `--wipe`/`--wipe-only` remove only generated data and leave real data untouched. Run with `--help` for the full argument list.

### Before production or remote access

If you're moving to production, change default credentials. Do this **before exposing LiteGraph to an untrusted network**, including during an evaluation. The shipped ports and listener addresses are unchanged; the localhost URLs above do not imply the services are accessible only locally.

- Replace `LiteGraph.AdminBearerToken` (`litegraphadmin`) in `litegraph.json`, or set `LITEGRAPH_ADMIN_BEARER_TOKEN`, with a unique cryptographically random secret (for example, `openssl rand -hex 32`). An environment override takes precedence. Restart the server after changing this setting, and use the same token on every cluster node.
- Change the seeded `default@user.com` administrator's password (`password`) using the dashboard user editor or the user update API, or disable/delete that account after creating your own administrator.
- Disable or delete the seeded bearer credential (`default`) using the dashboard credential editor or the credential update/delete API. If clients need a replacement, create a new credential with a unique bearer token and update those clients. Changing the user password does not revoke bearer credentials.
- Update clients, MCP configuration, scripts, and secret storage that use these credentials. Existing database records survive a server upgrade; changing the administrator token alone does not change the seeded user or credential.

At startup, LiteGraph warns through the console and configured logging/syslog when known default credentials remain usable. System administrators also see a dashboard warning, even when signing in with custom credentials. Dismissing it lasts until the next login. These notices do not block startup, alter authentication, or restrict network access.

## Docker Images

The Compose deployments use these images, selected by `LITEGRAPH_IMAGE_TAG` (default `v10.4.0`):

- `jchristn77/litegraph:v10.4.0`
- `jchristn77/litegraph-mcp:v10.4.0`
- `jchristn77/litegraph-ui:v10.4.0`

These run the server and MCP server on the .NET runtime. Smaller Native AOT images can be built from `Dockerfile.native` and started with each deployment's `compose.native.yaml`; see [docker/README.md](docker/README.md#native-aot-images). Building a release tag (a plain `vMAJOR.MINOR.PATCH`) also moves `:latest`; any other tag leaves `:latest` alone. To run a build of your own, build and tag it with `build-all.bat <tag>` and start a deployment with `LITEGRAPH_IMAGE_TAG=<tag>`. PostgreSQL deployments use `pgvector/pgvector:0.8.6-pg17-trixie`; the cluster adds `jchristn77/clutch-server:v0.2.0`, `redis:7.4.9-alpine`, `nginx:1.27-alpine`, and optionally `jchristn77/switchboard:v5.2.2`.

## Factory Reset

Each deployment has its own factory reset, which touches only that deployment:

```bash
cd docker/single-node-postgresql/factory
./reset.sh
```

On Windows run `reset.bat` instead. The script asks you to type `RESET`, then stops the deployment, deletes its Docker volumes and runtime directories, and restores its configuration files from `factory/`. `update.bat` in each deployment is the non-destructive counterpart: it pulls current images and recreates the containers, keeping all data.

## Embedded C# Quick Start

Install the core package:

```bash
dotnet add package LiteGraph
```

Use SQLite directly in-process:

```csharp
using System.Collections.Generic;
using LiteGraph;
using LiteGraph.GraphRepositories.Sqlite;

using LiteGraphClient client = new LiteGraphClient(new SqliteGraphRepository("litegraph.db"));
client.InitializeRepository();

TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata
{
    Name = "Example tenant"
});

Graph graph = await client.Graph.Create(new Graph
{
    TenantGUID = tenant.GUID,
    Name = "Example graph"
});

Node ada = await client.Node.Create(new Node
{
    TenantGUID = tenant.GUID,
    GraphGUID = graph.GUID,
    Name = "Ada",
    Labels = new List<string> { "Person" }
});

Node grace = await client.Node.Create(new Node
{
    TenantGUID = tenant.GUID,
    GraphGUID = graph.GUID,
    Name = "Grace",
    Labels = new List<string> { "Person" }
});

await client.Edge.Create(new Edge
{
    TenantGUID = tenant.GUID,
    GraphGUID = graph.GUID,
    From = ada.GUID,
    To = grace.GUID,
    Name = "Worked with"
});

GraphQueryResult query = await client.Query.Execute(
    tenant.GUID,
    graph.GUID,
    new GraphQueryRequest
    {
        Query = "MATCH (n:Person) RETURN n ORDER BY n.name ASC LIMIT 10"
    });

Console.WriteLine("Rows: " + query.RowCount);
```

Use the provider-neutral factory when selecting storage from configuration:

```csharp
using LiteGraph;
using LiteGraph.GraphRepositories;

DatabaseSettings settings = new DatabaseSettings
{
    Type = DatabaseTypeEnum.Postgresql,
    ConnectionString = "Host=127.0.0.1;Port=15432;Database=litegraph;Username=litegraph;Password=litegraph"
};

using GraphRepositoryBase repository = GraphRepositoryFactory.Create(settings);
using LiteGraphClient client = new LiteGraphClient(repository);

client.InitializeRepository();
```

Execute a graph-scoped transaction:

```csharp
TransactionRequest request = client.Transaction
    .CreateRequestBuilder()
    .WithIsolationLevel(TransactionIsolationLevelEnum.Default)
    .CreateNode(new Node { Name = "Transaction node" })
    .Build();

TransactionResult result = await client.Transaction.Execute(
    tenant.GUID,
    graph.GUID,
    request);

Console.WriteLine(result.State + " " + result.TransactionId);
```

For in-memory SQLite, pass `true` to `SqliteGraphRepository` and call `Flush()` when you want to persist the in-memory database to disk:

```csharp
using LiteGraphClient client = new LiteGraphClient(new SqliteGraphRepository("litegraph.db", true));
client.InitializeRepository();

// Work with the graph...

client.Flush();
```

## MCP And AI Agents

LiteGraph includes an MCP server so Claude, Claude Code, Cursor, and other MCP-compatible clients can create, query, and manage graphs through AI-agent tool calls. The MCP server is part of the Docker Compose deployment and starts automatically.

Default MCP listeners:

| Transport | Endpoint |
| --- | --- |
| HTTP (MCP clients, e.g. Claude Code) | `http://127.0.0.1:8702/mcp` |
| HTTP (plain JSON-RPC) | `http://127.0.0.1:8702/rpc` |
| TCP | `127.0.0.1:8703` |
| WebSocket | `ws://127.0.0.1:8704/mcp` |

MCP configuration can be overridden with:

| Variable | Purpose |
| --- | --- |
| `LITEGRAPH_ENDPOINT` | LiteGraph REST endpoint |
| `LITEGRAPH_API_KEY` | LiteGraph bearer token |
| `MCP_HTTP_HOSTNAME` | HTTP hostname |
| `MCP_HTTP_PORT` | HTTP port |
| `MCP_TCP_ADDRESS` | TCP bind address |
| `MCP_TCP_PORT` | TCP port |
| `MCP_WS_HOSTNAME` | WebSocket hostname |
| `MCP_WS_PORT` | WebSocket port |

Point Claude Code and other MCP clients at the `/mcp` URL, for example:

```json
{
  "mcpServers": {
    "litegraph": { "type": "http", "url": "http://127.0.0.1:8702/mcp" }
  }
}
```

`LiteGraph.McpServer install` writes this entry to `~/.claude.json` for you. Claude Code 2.1.x negotiates the stateless `2026-07-28` MCP revision, which only `/mcp` serves. If Claude Code connects but lists no LiteGraph tools, the entry most likely still points at `/rpc`, which older installs wrote. Change it to `/mcp` or re-run `install`.

See [Using Claude with LiteGraph](docs/CLAUDE_MCP.md) for client setup.

## Version History

See [`CHANGELOG.md`](CHANGELOG.md) for release history.

## Bugs, Feedback, Or Enhancement Requests

Please start an issue or discussion in the repository. For detailed documentation and guides, visit [litegraph.readme.io](https://litegraph.readme.io/).
