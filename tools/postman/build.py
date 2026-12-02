"""Builds LiteGraph.postman_collection.json and checks it covers every registered REST route.

Usage: build.py [<out.json>] [<examples.json>]
The saved example responses already in <out.json> are kept for every request whose id is unchanged (ids derive
from method, path, and name); those in <examples.json> (from examples.py) replace them. See README.md.
"""
import json
import os
import re
import sys

from lib import VARIABLES, DEPENDENTS, DOCS, Folder, Req
from sample import fixture_script
import folders_a
import folders_b
import folders_c
import folders_d

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else REPO + "/LiteGraph.postman_collection.json"
EXAMPLES = sys.argv[2] if len(sys.argv) > 2 else None

_ALL = {f.name: f for f in folders_a.FOLDERS + folders_b.FOLDERS + folders_c.FOLDERS + folders_d.FOLDERS}
ORDER = ["Getting Started", "System", "Authentication", "Tenants", "Users", "Credentials", "Authorization (RBAC)",
         "Search", "Traversal & Routes", "Graph Query", "Chat", "Algorithms", "Transactions", "Import & Export",
         "Graphs", "Nodes", "Edges", "Labels", "Tags", "Vectors", "Vector Index",
         "Request History", "Administration", "Cluster", "Server Restarts"]
assert sorted(ORDER) == sorted(_ALL.keys()), sorted(set(ORDER) ^ set(_ALL.keys()))

SAMPLE_NOTE = """

**Results assume the sample graph.** The descriptions and tests here describe results on the sample graph that **Getting Started > 3. Load the sample graph** imports. Creating a graph, node, or tenant elsewhere in the collection makes it current, and these requests then run against it; send **3. Load the sample graph** again to switch back to a fresh copy."""
for _name in ["Search", "Traversal & Routes", "Graph Query", "Algorithms"]:
    _ALL[_name].doc += SAMPLE_NOTE


def _find(folder, name):
    return next(r for r in folder.requests() if r.name == name)


def _names_test(title, expected, ordered=False):
    expr = "names" if ordered else "names.slice().sort()"
    return ["pm.test(%s, function () {" % json.dumps(title),
            "    const body = pm.response.json();",
            "    const names = (body.Nodes || body.Objects || []).map((n) => n.Name);",
            "    pm.expect(%s).to.eql(%s);" % (expr, json.dumps(expected if ordered else sorted(expected))),
            "});"]


_find(_ALL["Search"], "Search nodes: phrase and prefix").tests_extra += _names_test("Only Grace Hopper matches", ["Grace Hopper"])
_find(_ALL["Search"], "Search nodes: either word (OR)").tests_extra += _names_test("Alan Turing and Grace Hopper match", ["Alan Turing", "Grace Hopper"])
_find(_ALL["Search"], "Search nodes: text and labels together").tests_extra += _names_test("Only Alan Turing matches", ["Alan Turing"])
_find(_ALL["Search"], "Rank nodes by relevance").tests_extra += _names_test(
    "The review ranks above the product", ["Review: Aurora ANC 700", "Aurora ANC 700 Wireless Headphones"], ordered=True)
_find(_ALL["Search"], "Search nodes by Expr").tests_extra += _names_test("Only Ada Lovelace matches", ["Ada Lovelace"])

_ALL["Administration"].items.append(Req(
    "Delete other Postman sandbox tenants", "GET", "/v1.0/tenants", query=[("max-keys", "1000", "Tenants to examine.")], guard="off",
    destructive="Deletes, with everything in them, the tenants this collection created (listed in `{{sandboxTenants}}`, or named `Postman sandbox ...`), except the current `{{tenantGuid}}`.",
    doc="""
Housekeeping. Every time `{{tenantGuid}}` is empty, the collection creates a new sandbox tenant, so they pile up over repeated runs. This request lists tenants, and its test script deletes the sandbox tenants other than the current one (`DELETE /v1.0/tenants/{guid}?force`). The Postman console lists each deletion.

Tenants created outside this collection, including the default tenant, are left alone. **2. Create a sandbox tenant** and **Create tenant** count as created by the collection.""",
    returns="The tenant list as it was before the deletions.",
    tests_extra=[
        "if (pm.response.code === 200) {",
        "    const current = pm.collectionVariables.get('tenantGuid');",
        "    const known = String(pm.collectionVariables.get('sandboxTenants') || '').split(',').filter(Boolean);",
        "    const doomed = (pm.response.json().Objects || []).filter((t) => t.GUID !== current &&",
        "        (known.indexOf(t.GUID) >= 0 || String(t.Name).indexOf('Postman sandbox') === 0));",
        "    doomed.forEach((t) => pm.sendRequest({",
        "        url: pm.variables.get('baseUrl') + '/v1.0/tenants/' + t.GUID + '?force', method: 'DELETE',",
        "        header: [{ key: 'Authorization', value: 'Bearer ' + pm.variables.get('bearerToken') }]",
        "    }, (err, res) => console.log('[cleanup] deleted tenant ' + t.GUID + ' (' + t.Name + '): ' + (err ? err : res.code))));",
        "    pm.collectionVariables.set('sandboxTenants', known.filter((g) => g === current).join(','));",
        "    pm.test('Found ' + doomed.length + ' sandbox tenant(s) to delete', function () { });",
        "}",
    ]))
FOLDERS = [_ALL[n] for n in ORDER]

DESCRIPTION = f"""
The complete LiteGraph REST API (v10.3): every route the server registers, grouped by topic, with a working example for each.

## Quick start

1. Start a server: `docker compose up -d` in `docker/single-node-sqlite`, or `dotnet run --project src/LiteGraph.Server`. It listens on `http://localhost:8701`.
2. If your server is elsewhere, or you changed the administrator token, edit `baseUrl` and `bearerToken` in this collection's **Variables** tab.
3. Open **Getting Started** and send its requests in order.

Then send any other request. You do not need to fill in IDs first: see *Variables and automatic setup* below.

## Variables and automatic setup

Every path parameter is a Postman path variable (Params tab) bound to a collection variable, such as `:graphGuid` -> `{{{{graphGuid}}}}`. Optional query parameters are listed but switched off; tick them to use them.

- **Create** requests save the new object's ID (for example **Create node** sets `{{{{nodeGuid}}}}`). **Delete** requests clear it, along with IDs that depended on it.
- When a request uses an ID variable that is empty, a collection-level script creates that object first and saves its ID (and anything it depends on). So **Read edge** works on a fresh server: it creates a sandbox tenant, imports the sample graph, and reads one of its edges. Created objects are logged in the Postman console. Set `autoCreateFixtures` to `false` to turn this off.
- `tenantGuid` starts empty, so the collection works in a sandbox tenant it creates and leaves your existing data alone. To work with existing data, set `tenantGuid` (the seeded default tenant is `00000000-0000-0000-0000-000000000000`) and clear the IDs below it.
- Each request has a test that checks its expected status code (and, for the sample-graph examples, the expected result), so a Collection Runner pass reports what works.
- Keep these variables in the collection. If an environment defines a variable with the same name (for example `tenantGuid`), Postman reads the environment's value, and the scripts that save and clear IDs, which write collection variables, appear to stop working. An environment is fine for `baseUrl` and `bearerToken`.
- Each new sandbox tenant stays on the server. **Administration > Delete other Postman sandbox tenants** removes the old ones.

## Safety

Requests that delete many objects at once, or a whole tenant, or that affect the whole server, are marked **Destructive** in their description. Deleting one object by its GUID is not marked.

While `allowDestructive` is `false` (the default):

- A destructive request runs only in a tenant this collection created (`{{{{sandboxTenants}}}}`). For other tenants, such as your own data or the default tenant, it is skipped and the Postman console says why.
- The restart requests and **Remove node from registry** are skipped.

As a result, a Collection Runner pass in the sandbox tenant runs everything except the restarts. Set `allowDestructive` to `true` only when you mean it.

## Authentication

Requests inherit `Authorization: Bearer {{{{bearerToken}}}}`. The default, `litegraphadmin`, is the administrator token from `litegraph.json`; change it on any server that others can reach. Requests that act as a user (chat) use `{{{{userBearerToken}}}}`, and the **Authentication** folder shows email/password and security-token login. Routes answered before authentication (health, OpenAPI) are marked "Auth: None".

## Conventions

| | |
|---|---|
| Create | `PUT` to the collection (`PUT /v1.0/tenants/{{tenantGuid}}/graphs`) |
| Update | `PUT` to the object (`PUT .../graphs/{{graphGuid}}`); send the whole object |
| Exists | `HEAD` returns `200` or `404` with no body |
| Bulk | `PUT .../bulk` creates many; `DELETE .../bulk` takes an array of GUIDs |
| Read all | `GET .../all` (for example `.../graphs/:graphGuid/labels/all`) returns every object of a type in that scope. `GET .../graphs/:graphGuid/labels` without `/all` returns only those attached to the graph object itself |
| Lists | Every list returns an envelope: `Objects`, `TotalRecords`, `RecordsRemaining`, `EndOfResults`, `ContinuationToken`. Page with `max-keys` and `skip`, or `token` |
| Enumerate | `GET` or `POST /v2.0/...` pages with filters in the body |
| Search | `POST .../search` and `.../first` take a `SearchRequest`: name, labels, tags, `Expr`, full-text `DataQuery`, and `Ordering` (including `Relevance`) |
| Errors | `{{ "Error": "BadRequest", "Message": "...", "StatusCode": 400, "Description": "what went wrong" }}`, sometimes with `Context` |
| Headers | Every response has `x-request-id` (look it up in **Request History**) and `x-litegraph-node` |

## Folders

The folders are ordered so the collection can also run top to bottom in the Collection Runner. First come the tour and the accounts. Next come the folders that read and analyze the sample graph (Search through Import & Export). Then comes the create/update/delete reference for each object type, which deletes things as it goes. Operations are last.

| Folder | What is in it |
|---|---|
| Getting Started | Readiness, a sandbox tenant, the sample graph, search, routes, PageRank, and a query |
| System | Health, metrics, OpenAPI document, Swagger UI |
| Authentication | Email/password login, security tokens |
| Tenants, Users, Credentials | Accounts and API keys |
| Authorization (RBAC) | Roles, user role assignments, credential scopes, effective permissions |
| Search | **Full-text search over `Data`**, TF-IDF relevance ranking, structured filters, read-first, vector similarity |
| Traversal & Routes | Neighbors, parents, children, subgraphs, route finding |
| Graph Query | The native Cypher-like query language |
| Chat | LLM endpoints, completions (JSON and SSE), OpenAI- and Ollama-compatible routes, threads, feedback, settings |
| Algorithms | PageRank, centrality, components, communities, projection export, result import, node embeddings |
| Transactions | Atomic multi-operation writes with rollback |
| Import & Export | JSONL graph and subgraph export and import, GEXF |
| Graphs, Nodes, Edges | Create, read, update, delete, list, statistics, batch existence |
| Labels, Tags, Vectors | Subordinate objects on graphs, nodes, and edges |
| Vector Index | HNSW index enable, rebuild, statistics |
| Request History | Recorded requests for debugging |
| Administration | Backups, flush, settings, default-credential check, sandbox cleanup |
| Cluster | Node registry, locks, and singleton jobs |
| Server Restarts | Restart one server or the whole cluster; skipped unless `allowDestructive` is `true` |

## Learn more

[REST API reference]({DOCS}REST_API.md) - [Full-text search]({DOCS}SEARCH.md) - [Query language]({DOCS}DSL.md) - [Transactions]({DOCS}TRANSACTIONS.md) - [Algorithms]({DOCS}ALGORITHMS.md) - [RBAC]({DOCS}RBAC.md) - [Chat]({DOCS}CHAT.md) - [Clustering]({DOCS}CLUSTERING.md) - The running server also serves its OpenAPI document at `/openapi.json` and Swagger UI at `/swagger`.
""".strip()


def source_routes():
    routes = set()
    for f in ["RestServiceHandler.cs", "RestServiceHandler.Chat.cs", "RestServiceHandler.Authorization.cs"]:
        text = open(REPO + "/src/LiteGraph.Server/API/REST/" + f).read()
        for m in re.finditer(r'\.Add\(HttpMethod\.([A-Z]+),\s*("([^"]*)"|_Settings\.Observability\.MetricsPath)', text):
            path = m.group(3) if m.group(3) is not None else "/metrics"
            routes.add((m.group(1), re.sub(r"\{[A-Za-z]+\}", "{}", path)))
    routes.add(("GET", "/openapi.json"))
    routes.add(("GET", "/swagger"))
    return routes


def main():
    root = Folder("root", "", FOLDERS)
    reqs = list(root.requests())
    covered = {r.route_key() for r in reqs}
    expected = source_routes()
    missing = sorted(expected - covered)
    extra = sorted(covered - expected)
    print("routes registered: %d, covered: %d, requests: %d" % (len(expected), len(expected & covered), len(reqs)))
    if missing:
        print("MISSING:", *missing, sep="\n  ")
    if extra:
        print("NOT A REGISTERED ROUTE:", *extra, sep="\n  ")
    names = {}
    for r in reqs:
        names.setdefault(r.name, 0)
        names[r.name] += 1

    collection = {
        "info": {
            "_postman_id": "e4cb10bc-8e35-49a3-aa3e-2603b875e158",
            "name": "LiteGraph",
            "description": DESCRIPTION,
            "schema": "https://schema.getpostman.com/json/collection/v2.1.0/collection.json",
        },
        "item": [f.build() for f in FOLDERS],
        "auth": {"type": "bearer", "bearer": [{"key": "token", "value": "{{bearerToken}}", "type": "string"}]},
        "event": [
            {"listen": "prerequest", "script": {"type": "text/javascript", "exec": fixture_script(DEPENDENTS)}},
        ],
        "variable": [{"key": k, "value": v, "type": "string", "description": d} for (k, v, d) in VARIABLES],
    }

    examples = existing_examples(OUT) if os.path.exists(OUT) else {}
    if EXAMPLES:
        examples.update(json.load(open(EXAMPLES)))
    attach_examples(collection, examples)

    with open(OUT, "w") as fh:
        json.dump(collection, fh, indent="\t", ensure_ascii=False)
        fh.write("\n")
    print("wrote", OUT)
    return 1 if missing or extra else 0


def existing_examples(path):
    found = {}

    def walk(items):
        for it in items:
            if "item" in it:
                walk(it["item"])
            elif it.get("response"):
                found[it["id"]] = it["response"][0]
    walk(json.load(open(path))["item"])
    return found


def attach_examples(collection, examples):
    def walk(items):
        for it in items:
            if "item" in it:
                walk(it["item"])
            elif it["id"] in examples:
                it["response"] = [examples[it["id"]]]
    walk(collection["item"])


if __name__ == "__main__":
    sys.exit(main())
