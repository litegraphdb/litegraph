from lib import Req, Folder, DOCS, add_sandbox_tenant_js
from sample import jsonl, SAMPLE_CAPTURE

T = "/v1.0/tenants/:tenantGuid"
TG = T + "/graphs/:graphGuid"


def enum_body(extra=None):
    b = {"Ordering": "CreatedDescending", "MaxResults": 100, "Skip": 0, "ContinuationToken": None,
         "IncludeData": False, "IncludeSubordinates": False, "Labels": [], "Tags": {}, "Expr": None, "DataQuery": None}
    if extra:
        b.update(extra)
    return b


ENUM_DOC = ("Body is an `EnumerationRequest`: `Ordering`, `MaxResults` (1-1000), `Skip`, `ContinuationToken` (from the previous "
            "page's `ContinuationToken`), `IncludeData`, `IncludeSubordinates`, `Labels`, `Tags`, `Expr`, and `DataQuery` (full-text "
            "search over `Data`; graphs, nodes, and edges only, see **Search**). Returns the "
            "enumeration envelope; when `EndOfResults` is false, send the returned `ContinuationToken` to read the next page.")

NEXT_PAGE_PRE = ["// Send null instead of an empty string when there is no saved token.",
                 "const saved = pm.variables.get('continuationToken');",
                 "pm.variables.set('continuationTokenJson', saved ? JSON.stringify(saved) : 'null');"]

NEXT_PAGE = ["if (pm.response.code === 200) {",
             "    const page = pm.response.json();",
             "    pm.collectionVariables.set('continuationToken', page.ContinuationToken || '');",
             "}"]

ENVELOPE = "Enumeration envelope (`Objects`, `TotalRecords`, `RecordsRemaining`, `EndOfResults`, `ContinuationToken`)."

# ---------------------------------------------------------------------------------------------------------------------

getting_started = Folder("Getting Started", f"""
From an empty server to full-text search, routes, and graph algorithms. Send these in order; each one's test checks the result described in its documentation.

1. **Check the server** - readiness, storage provider, and whether full-text search is available. No authentication.
2. **Create a sandbox tenant** - the first authenticated request; if it fails with `401`, fix `bearerToken`. Saves `{{{{tenantGuid}}}}`.
3. **Load the sample graph** - imports computing pioneers and product reviews from JSONL; saves `{{{{graphGuid}}}}`, `{{{{nodeGuid}}}}` (Ada Lovelace), `{{{{nodeGuid2}}}}` (Grace Hopper), and `{{{{edgeGuid}}}}`.
4. **Search nodes by text in Data** - full-text `DataQuery` with a phrase and a prefix.
5. **Rank nodes by relevance** - TF-IDF scoring with `Ordering: Relevance`.
6. **Find routes between two people** - routes from Ada Lovelace to Grace Hopper.
7. **Run PageRank** - the most influential people.
8. **Ask in the graph query language** - the same graph through `MATCH ... RETURN`.

Every other folder works the same way, so after this you can open any request and send it. Steps 2 and 3 are optional: if `{{{{tenantGuid}}}}` or `{{{{graphGuid}}}}` is empty, the collection creates them for you the first time a request needs them.

**Back to the sample graph at any time:** creating a graph, node, or tenant elsewhere in the collection makes it the current one, and the Search, Traversal, Graph Query, and Algorithms examples then run against it. Send **3. Load the sample graph** again to make a fresh copy of the sample current.
""", [
    Req("1. Check the server", "GET", "/v1.0/health/ready", auth="none", doc="""
Readiness probe. `200` when the node can serve requests, `503` when the database is unreachable or the node is draining.

`StorageProvider` is `Sqlite` or `Postgresql`, `VectorIndexProvider` is `HnswLite` or `pgvector`, and `DataTextSearch` is `true` when the node can evaluate full-text `DataQuery` searches (v10.3+).""",
        returns="`HealthResponse`."),
    Req("2. Create a sandbox tenant", "PUT", "/v1.0/tenants", body={"Name": "My sandbox"}, sets={"tenantGuid": "json.GUID"},
        sets_js=add_sandbox_tenant_js("json.GUID"),
        tests_extra=["if (pm.response.code === 401) {",
                     "    pm.test('bearerToken is accepted (got 401: set the bearerToken collection variable to your administrator token)', function () { pm.expect.fail(); });",
                     "}"],
        doc="Creates a tenant and makes it the current tenant. Every later request runs inside it, so you can experiment without touching existing data. Requires a system administrator.",
        returns="The created `Tenant`.", expect=[200, 201]),
    Req("3. Load the sample graph", "POST", T + "/graphs/import/jsonl", body=jsonl(), body_lang="text",
        content_type="application/x-ndjson",
        query=[("guidstrategy", "regenerate", "Give every imported object a new GUID so the sample can be loaded more than once.")],
        sets=SAMPLE_CAPTURE, doc="""
Imports a small graph in LiteGraph's JSONL interchange format: five computing pioneers connected by `INFLUENCED`, `MET`, and `CONTEMPORARY` edges, one product, and two product reviews. The text in each object's `Data` is what the search requests match.

The response's `GuidMap` maps each GUID in the file to the GUID it was stored under; the test script uses it to save the IDs of Ada Lovelace, Grace Hopper, and the Ada -> Turing edge.""",
        returns="`GraphImportResult` with counters and `GuidMap`."),
    Req("4. Search nodes by text in Data", "POST", TG + "/nodes/search",
        body={"DataQuery": "\"new york\" engineer*", "IncludeData": True},
        tests_extra=["pm.test('Only Grace Hopper matches', function () {",
                     "    const names = (pm.response.json().Nodes || []).map((n) => n.Name);",
                     "    pm.expect(names).to.eql(['Grace Hopper']);",
                     "});"],
        doc="""
Finds nodes whose `Data` contains the phrase **new york** and a word starting with **engineer**. Only Grace Hopper matches: her `city` is New York and her `bio` says *naval engineer*.

See the **Search** folder for the full syntax.""", returns="`SearchResult` with a `Nodes` array."),
    Req("5. Rank nodes by relevance", "POST", TG + "/nodes/search",
        body={"DataQuery": "noise cancelling headphones", "Ordering": "Relevance", "IncludeData": True},
        tests_extra=["pm.test('The review ranks above the product, each with a TextScore', function () {",
                     "    const nodes = pm.response.json().Nodes || [];",
                     "    pm.expect(nodes.length).to.eql(2);",
                     "    pm.expect(nodes[0].Name).to.include('Review');",
                     "    pm.expect(nodes[0].TextScore).to.be.above(nodes[1].TextScore);",
                     "});"],
        doc="""
`Ordering: Relevance` sorts matches by TF-IDF score and adds `TextScore` to each node. The review that says *noise cancelling* twice ranks above the product description. The budget earbuds review does not match, because every word must appear.""",
        returns="`SearchResult` with `Nodes` in score order, each with `TextScore`."),
    Req("6. Find routes between two people", "POST", TG + "/routes",
        body={"From": "{{nodeGuid}}", "To": "{{nodeGuid2}}"},
        tests_extra=["pm.test('At least one route is found', function () {",
                     "    pm.expect((pm.response.json().Routes || []).length).to.be.above(0);",
                     "});"],
        doc="Finds routes from Ada Lovelace to Grace Hopper along edge direction, ordered by total edge `Cost`. The sample graph has two: through Alan Turing, and through Claude Shannon and Alan Turing.",
        returns="`RouteResponse` with `Routes`, each listing its `Edges` and `TotalCost`."),
    Req("7. Run PageRank", "POST", TG + "/algorithms", body={"AlgorithmType": "PageRank", "MaxResults": 5},
        tests_extra=["pm.test('Katherine Johnson ranks first', function () {",
                     "    pm.expect(pm.response.json().Nodes[0].Name).to.eql('Katherine Johnson');",
                     "});"],
        doc="Computes PageRank over the whole graph and returns the top five nodes. Katherine Johnson ranks first: influence flows to her along the `INFLUENCED` edges. See **Algorithms** for the other ten algorithms and write-back.",
        returns="`GraphAlgorithmResult`."),
    Req("8. Ask in the graph query language", "POST", TG + "/query",
        body={"Query": "MATCH (a:Person)-[e:INFLUENCED]->(b:Person) WHERE a.data.city = $city RETURN a, e, b",
              "Parameters": {"city": "London"}, "MaxResults": 100},
        tests_extra=["pm.test('Three INFLUENCED edges start in London', function () {",
                     "    pm.expect(pm.response.json().RowCount).to.eql(3);",
                     "});"],
        doc="Who did people from London influence? Ada Lovelace and Alan Turing were both from London; the three rows are Ada -> Claude Shannon, Ada -> Alan Turing, and Alan Turing -> Grace Hopper. See **Graph Query** for more of the language.",
        returns="`GraphQueryResult` with `Rows`."),
])

# ---------------------------------------------------------------------------------------------------------------------

system = Folder("System", f"""
Health, server information, metrics, and the OpenAPI document. None of these require authentication.

Use `GET /v1.0/health/ready` for load balancer and container health checks, and `GET /v1.0/health/live` for liveness. Every response carries `x-litegraph-node` (the node that answered) and `x-request-id` headers.

Docs: [REST_API.md]({DOCS}REST_API.md#general-apis), [OBSERVABILITY.md]({DOCS}OBSERVABILITY.md)
""", [
    Req("Check connectivity", "HEAD", "/", auth="none", doc="Returns `200` with no body when the server is reachable."),
    Req("Read server information", "GET", "/", auth="none", doc="Returns a short HTML page identifying the server.", returns="`text/html`."),
    Req("Read liveness", "GET", "/v1.0/health/live", auth="none", doc="`200` while the process is running. The body has the same shape as readiness, without `Checks`.", returns="`HealthResponse`."),
    Req("Read readiness", "GET", "/v1.0/health/ready", auth="none", expect=[200, 503], doc="""
`200` when the node can serve requests; `503` (`Status: Unavailable`) when the database check fails or the node is draining.

In cluster mode `Checks.Clutch` and `Checks.Redis` report the coordination services; if only those are down, `Status` is `Degraded` and the status code stays `200`, because reads, writes, and searches still work. `DataTextSearch` reports full-text search support.""", returns="`HealthResponse`."),
    Req("Read Prometheus metrics", "GET", "/metrics", auth="none", expect=[200, 404], doc="""
Prometheus text exposition. Registered only when `Observability.Enable` and `Observability.EnablePrometheus` are true (both default true); the path is `Observability.MetricsPath` (default `/metrics`). It is unauthenticated, so protect it with network policy when exposed.""", returns="`text/plain` Prometheus metrics."),
    Req("Read OpenAPI document", "GET", "/openapi.json", auth="none", doc="The OpenAPI 3 description of every route, grouped by tag.", returns="OpenAPI JSON."),
    Req("Open Swagger UI", "GET", "/swagger", auth="none", doc="Interactive Swagger UI over `/openapi.json`. Open it in a browser.", returns="`text/html`."),
    Req("Read favicon", "GET", "/favicon.ico", auth="none", doc="The server's favicon.", returns="`image/x-icon`."),
])

# ---------------------------------------------------------------------------------------------------------------------

authentication = Folder("Authentication", f"""
LiteGraph accepts three kinds of credentials. Each request in this collection inherits **Bearer `{{{{bearerToken}}}}`** unless its Authorization tab says otherwise.

| Method | How to send it | Use it for |
|---|---|---|
| Bearer token | `Authorization: Bearer <token>` | The administrator token from `litegraph.json`, or a credential's `BearerToken`. |
| Email and password | `x-email`, `x-password`, `x-tenant-guid` headers | A user login; not valid for the administrator. |
| Security token | `x-token` header | A 24-hour token issued by `GET /v1.0/token` for a user login. |

Users can carry `IsSystemAdmin` (everything) or `IsTenantAdmin` (their own tenant). Other users and credentials are limited by roles and scopes; see **Authorization (RBAC)**.

The requests below use the user saved in `{{{{userEmail}}}}` / `{{{{userPassword}}}}`. If they are empty, a user is created in the current tenant first.

Docs: [REST_API.md]({DOCS}REST_API.md#authentication), [RBAC.md]({DOCS}RBAC.md)
""", [
    Req("List tenants for an email", "GET", "/v1.0/token/tenants", auth="none",
        headers=[("x-email", "{{userEmail}}", "Email address to look up.")], paged=True, doc="""
Lists the tenants that have a user with this email. Use it at login time when the user has not chosen a tenant.""", returns=ENVELOPE + " of `Tenant`."),
    Req("Generate a security token", "GET", "/v1.0/token", auth="email", sets={"securityToken": "json.Token"}, doc="""
Exchanges an email, password, and tenant for a security token that expires after 24 hours. Send it in the `x-token` header instead of the password.""",
        returns="`AuthenticationToken` with `Token`, `ExpirationUtc`, `TenantGUID`, and `UserGUID`."),
    Req("Read security token details", "GET", "/v1.0/token/details", auth="token", doc="""
Decodes the token in `x-token` and reports whether it is still valid. The token itself is not echoed.""",
        returns="`AuthenticationToken` with `IsExpired` and `Valid`."),
    Req("Example: call the API with a security token", "GET", T + "/graphs", auth="token", paged=True,
        doc="Any route accepts `x-token` in place of a bearer token. This one lists graphs.", returns=ENVELOPE),
    Req("Example: call the API with email and password", "GET", T + "/graphs", auth="email", paged=True,
        doc="Any route accepts `x-email`, `x-password`, and `x-tenant-guid`. This one lists graphs.", returns=ENVELOPE),
])

# ---------------------------------------------------------------------------------------------------------------------

tenant_body = {"Name": "Contoso", "Active": True}
tenants = Folder("Tenants", f"""
A tenant is the top of the hierarchy: **Tenant -> Graphs -> Nodes and Edges -> Labels, Tags, and Vectors**. Users, credentials, roles, and chat configuration belong to a tenant too, and no request reads across tenants.

Creating and deleting tenants requires a system administrator. A tenant administrator can read and update their own tenant.

**Create tenant** makes the new tenant current (it saves `{{{{tenantGuid}}}}` and clears the IDs under it). **Delete tenant** removes the current tenant; the next request that needs one creates a fresh sandbox.

Docs: [REST_API.md]({DOCS}REST_API.md#tenant-apis)
""", [
    Req("Create tenant", "PUT", "/v1.0/tenants", body=tenant_body, sets={"tenantGuid": "json.GUID"}, expect=[200, 201],
        sets_js=add_sandbox_tenant_js("json.GUID"),
        doc="Creates a tenant. `GUID` is generated when omitted.", returns="The created `Tenant`."),
    Req("Onboard tenant", "PUT", "/v1.0/tenants/onboarding", expect=[200, 201], sets={"onboardedTenantGuid": "json.Tenant && json.Tenant.GUID"},
        sets_js=add_sandbox_tenant_js("(json.Tenant && json.Tenant.GUID)"),
        body={"Tenant": {"Name": "Fabrikam"},
              "Users": [{"FirstName": "Fran", "LastName": "Admin", "Email": "fran@fabrikam.example", "Password": "change-me", "IsTenantAdmin": True}],
              "Credentials": [{"Name": "Fran's API key"}],
              "Graphs": [{"Name": "Fabrikam knowledge graph"}]},
        doc="""
Creates a tenant together with its first users, credentials, and graphs in one request. Requires a system administrator.

Everything is validated before anything is written; an invalid element, an existing tenant GUID, or a duplicate bearer token (`409`) creates nothing. A credential without `UserGUID` is linked to the first user. Set `IsTenantAdmin` to make a user the tenant's administrator.""",
        returns="`TenantOnboardResponse` with the created `Tenant`, `Users` (passwords redacted), `Credentials` (with bearer tokens), and `Graphs`."),
    Req("List tenants", "GET", "/v1.0/tenants", paged=True, doc="Lists tenants.", returns=ENVELOPE + " of `Tenant`."),
    Req("List tenants by GUID", "GET", "/v1.0/tenants", query=[("guids", "{{tenantGuid}},00000000-0000-0000-0000-000000000000", "Comma-separated GUIDs to read.")],
        doc="Reads several tenants in one request: here the current tenant and `00000000-0000-0000-0000-000000000000`, the default tenant a new server seeds. Unknown GUIDs are skipped, so the request also works where the default tenant was deleted.", returns=ENVELOPE),
    Req("Enumerate tenants", "GET", "/v2.0/tenants", paged=True, tests_extra=NEXT_PAGE, doc="Pages through tenants with the shared query parameters. Saves the next page's token to `{{continuationToken}}`.", returns=ENVELOPE),
    Req("Enumerate tenants (filtered)", "POST", "/v2.0/tenants", body=enum_body(), tests_extra=NEXT_PAGE, doc=ENUM_DOC + " `DataQuery` is rejected (tenants have no `Data`).", returns=ENVELOPE),
    Req("Read tenant", "GET", T, doc="Reads one tenant.", returns="`Tenant`."),
    Req("Check tenant exists", "HEAD", T, doc="`200` if the tenant exists, `404` if not. No body."),
    Req("Read statistics for all tenants", "GET", "/v1.0/tenants/stats", doc="Object counts for every tenant, keyed by tenant GUID.", returns="Map of tenant GUID to `TenantStatistics` (`Graphs`, `Nodes`, `Edges`, `Labels`, `Tags`, `Vectors`)."),
    Req("Read tenant statistics", "GET", T + "/stats", doc="Object counts for one tenant.", returns="`TenantStatistics`."),
    Req("Update tenant", "PUT", T, body={"Name": "Contoso (renamed)", "Active": True}, doc="Replaces the tenant's `Name` and `Active` flag. An inactive tenant rejects authentication.", returns="The updated `Tenant`."),
    Req("Delete onboarded tenant (cascade)", "DELETE", "/v1.0/tenants/:tenantGuid", pv={"tenantGuid": "{{onboardedTenantGuid}}"},
        query=[("force", None, "Delete everything in the tenant too. Without it, a tenant that still has graphs, users, or credentials returns `409`.")],
        clears=["onboardedTenantGuid"], expect=[200, 204], destructive="Deletes the tenant and every object in it.",
        doc="Deletes the tenant created by **Onboard tenant**, including its users, credentials, and graphs. If `{{onboardedTenantGuid}}` is empty, send **Onboard tenant** first; the request is not sent without a tenant."),
    Req("Delete tenant", "DELETE", T, clears=["tenantGuid"], expect=[200, 204], destructive=True,
        doc="Deletes the current tenant. Without `?force` the tenant must be empty (`409` otherwise). Add `force` to delete its graphs, users, and credentials too."),
])

# ---------------------------------------------------------------------------------------------------------------------

user_body = {"FirstName": "Ada", "LastName": "Lovelace", "Email": "ada-{{$timestamp}}@example.com", "Password": "postman-password",
             "Active": True, "IsTenantAdmin": False, "IsSystemAdmin": False}
users = Folder("Users", f"""
Users log in with email and password (or through a credential) and belong to one tenant.

`IsSystemAdmin` grants everything and can only be set by a system administrator. `IsTenantAdmin` grants full control of the user's own tenant. Other users get their permissions from **Authorization (RBAC)** roles. Users can read and update their own record; listing and managing others requires an administrator.

Docs: [REST_API.md]({DOCS}REST_API.md#user-apis), [RBAC.md]({DOCS}RBAC.md)
""", [
    Req("Create user", "PUT", T + "/users", body=user_body, expect=[200, 201],
        sets={"userGuid": "json.GUID", "userEmail": "json.Email"}, sets_js=["pm.collectionVariables.set('userPassword', 'postman-password');"],
        doc="Creates a user. Email must be unique within the tenant. The response redacts `Password`.", returns="The created `User`."),
    Req("List users", "GET", T + "/users", paged=True, doc="Lists the tenant's users.", returns=ENVELOPE + " of `User`."),
    Req("List users by GUID", "GET", T + "/users", query=[("guids", "{{userGuid}}", "Comma-separated user GUIDs.")], doc="Reads several users in one request.", returns=ENVELOPE),
    Req("Enumerate users", "GET", "/v2.0/tenants/:tenantGuid/users", paged=True, tests_extra=NEXT_PAGE, doc="Pages through users with the shared query parameters.", returns=ENVELOPE),
    Req("Enumerate users (filtered)", "POST", "/v2.0/tenants/:tenantGuid/users", body=enum_body(), tests_extra=NEXT_PAGE, doc=ENUM_DOC, returns=ENVELOPE),
    Req("Read user", "GET", T + "/users/:userGuid", doc="Reads one user. `Password` is redacted.", returns="`User`."),
    Req("Check user exists", "HEAD", T + "/users/:userGuid", doc="`200` if the user exists, `404` if not."),
    Req("Update user", "PUT", T + "/users/:userGuid",
        body={"FirstName": "Ada", "LastName": "King", "Email": "{{userEmail}}", "Password": "{{userPassword}}", "Active": True, "IsTenantAdmin": False},
        doc="Replaces the user's fields. A tenant administrator can set `IsTenantAdmin`; only a system administrator can set `IsSystemAdmin`.", returns="The updated `User`."),
    Req("Delete user", "DELETE", T + "/users/:userGuid", clears=["userGuid"], expect=[200, 204], destructive=True,
        doc="Deletes the user. Delete their credentials first (see **Credentials**), or the request returns `409`."),
])

# ---------------------------------------------------------------------------------------------------------------------

credentials = Folder("Credentials", f"""
A credential is an API key: a `BearerToken` linked to a user. Requests made with it act as that user. Credentials can be narrowed further with scopes (**Authorization (RBAC)**).

Managing credentials requires a system administrator or the tenant's administrator. **Create credential** saves the new token to `{{{{userBearerToken}}}}`, which the **Chat** requests use.

Docs: [REST_API.md]({DOCS}REST_API.md#credential-apis)
""", [
    Req("Create credential", "PUT", T + "/credentials", body={"UserGUID": "{{userGuid}}", "Name": "CI pipeline key", "Active": True}, expect=[200, 201],
        sets={"credentialGuid": "json.GUID", "userBearerToken": "json.BearerToken"},
        doc="Creates a credential for a user. `BearerToken` is generated when omitted; set it to use your own value (must be unique).",
        returns="The created `Credential`, including `BearerToken`."),
    Req("List credentials", "GET", T + "/credentials", paged=True, doc="Lists the tenant's credentials.", returns=ENVELOPE + " of `Credential`."),
    Req("List credentials by GUID", "GET", T + "/credentials", query=[("guids", "{{credentialGuid}}", "Comma-separated credential GUIDs.")], doc="Reads several credentials in one request.", returns=ENVELOPE),
    Req("Enumerate credentials", "GET", "/v2.0/tenants/:tenantGuid/credentials", paged=True, tests_extra=NEXT_PAGE, doc="Pages through credentials with the shared query parameters.", returns=ENVELOPE),
    Req("Enumerate credentials (filtered)", "POST", "/v2.0/tenants/:tenantGuid/credentials", body=enum_body(), tests_extra=NEXT_PAGE, doc=ENUM_DOC, returns=ENVELOPE),
    Req("Read credential", "GET", T + "/credentials/:credentialGuid", doc="Reads one credential.", returns="`Credential`."),
    Req("Read credential by bearer token", "GET", "/v1.0/credentials/bearer/:bearerToken",
        doc="Looks up a credential from its token, for example to find which user an API key belongs to. Requires a system administrator.", returns="`Credential`."),
    Req("Check credential exists", "HEAD", T + "/credentials/:credentialGuid", doc="`200` if the credential exists, `404` if not."),
    Req("Update credential", "PUT", T + "/credentials/:credentialGuid",
        body={"UserGUID": "{{userGuid}}", "Name": "CI pipeline key (rotated)", "BearerToken": "{{userBearerToken}}", "Active": True},
        doc="Replaces the credential's fields. Set `Active` to false to revoke it without deleting it.", returns="The updated `Credential`."),
    Req("Delete credential", "DELETE", T + "/credentials/:credentialGuid", clears=["credentialGuid"], expect=[200, 204], destructive=True,
        doc="Deletes one credential. Requests using its token fail immediately."),
    Req("Delete a user's credentials", "DELETE", T + "/users/:userGuid/credentials", clears=["credentialGuid"], expect=[200, 204], destructive=True,
        doc="Deletes every credential that belongs to the user."),
    Req("Delete all credentials in tenant", "DELETE", T + "/credentials", clears=["credentialGuid"], expect=[200, 204],
        destructive="Deletes every credential in the tenant. Every API key in the tenant stops working.",
        doc="Deletes every credential in the tenant."),
])

# ---------------------------------------------------------------------------------------------------------------------

role_body = {"Name": "graph-readers", "DisplayName": "Graph readers", "Description": "Read-only access to graph data",
             "ResourceScope": "Tenant", "Permissions": ["Read"], "ResourceTypes": ["Graph", "Node", "Edge", "Label", "Tag", "Vector", "Query"],
             "InheritsToGraphs": True}
ROLE_FILTERS = [("name", "graph-readers", "Role name.", False), ("builtIn", "false", "`true` for built-in roles only, `false` for custom roles only.", False),
                ("builtInRole", "Viewer", "`TenantAdmin`, `GraphAdmin`, `Editor`, `Viewer`, `ChatAdmin`, or `Custom`.", False),
                ("resourceScope", "Tenant", "`Tenant` or `Graph`.", False), ("permission", "Read", "`Read`, `Write`, `Delete`, or `Admin`.", False),
                ("resourceType", "Node", "`Admin`, `Graph`, `Node`, `Edge`, `Label`, `Tag`, `Vector`, `Query`, `Transaction`, `Chat`, or `Algorithm`.", False),
                ("includeBuiltIns", "true", "Include the built-in roles (default `true`).", False)]
ASSIGN_FILTERS = [("roleGuid", "{{roleGuid}}", "Only assignments of this role.", False), ("roleName", "graph-readers", "Only assignments of this role name.", False),
                  ("resourceScope", "Tenant", "`Tenant` or `Graph`.", False), ("graphGuid", "{{graphGuid}}", "Only assignments for this graph.", False)]

authorization = Folder("Authorization (RBAC)", f"""
Role-based access control for users and credentials that are not administrators.

- A **role** grants `Permissions` (`Read`, `Write`, `Delete`, `Admin`) on `ResourceTypes` (`Graph`, `Node`, `Edge`, `Label`, `Tag`, `Vector`, `Query`, `Transaction`, `Chat`, `Algorithm`, `Admin`) at a `ResourceScope` of `Tenant` or `Graph`. Built-in roles (`TenantAdmin`, `GraphAdmin`, `Editor`, `Viewer`, `ChatAdmin`) can be read but not changed.
- A **user role assignment** gives a user a role, tenant-wide or for one `GraphGUID`.
- A **credential scope** narrows what one credential can do, below its user's own permissions.
- **Effective permissions** show the combined result.

List routes accept the shared paging parameters (and the older `page`/`pageSize`).

**Delete role** sits at the end of the folder, outside **Roles**, so a top-to-bottom run deletes the role only after the assignments and scopes that use it.

Docs: [RBAC.md]({DOCS}RBAC.md), [REST_API.md]({DOCS}REST_API.md#authorization-apis)
""", [
    Folder("Roles", "Custom and built-in roles.", [
        Req("Create role", "PUT", T + "/roles", body=dict(role_body, Name="graph-readers-{{$timestamp}}"), expect=[200, 201], sets={"roleGuid": "json.GUID"},
            doc="Creates a custom role. `InheritsToGraphs` makes a tenant-scoped grant apply to every graph in the tenant.", returns="The created `AuthorizationRole`."),
        Req("List roles", "GET", T + "/roles", paged=True, query=ROLE_FILTERS, doc="Lists built-in and custom roles. Enable the filters you need in the Params tab.", returns=ENVELOPE + " of `AuthorizationRole`."),
        Req("Read role", "GET", T + "/roles/:roleGuid", doc="Reads one role.", returns="`AuthorizationRole`."),
        Req("Update role", "PUT", T + "/roles/:roleGuid", body=dict(role_body, Name="graph-readers-{{$timestamp}}", Permissions=["Read", "Write"], Description="Read and write graph data"),
            doc="Replaces a custom role. Built-in roles return `400`.", returns="The updated `AuthorizationRole`."),
    ]),
    Folder("User Role Assignments", "Give users roles, tenant-wide or for one graph.", [
        Req("Assign role to user", "PUT", T + "/users/:userGuid/roles", body={"RoleGUID": "{{roleGuid}}", "ResourceScope": "Graph", "GraphGUID": "{{graphGuid}}"},
            expect=[200, 201], sets={"userRoleAssignmentGuid": "json.GUID"},
            doc="Assigns a role. Use `RoleGUID` or `RoleName`. With `ResourceScope: Graph`, `GraphGUID` limits the grant to one graph; with `Tenant`, omit it.", returns="`UserRoleAssignment`."),
        Req("List user role assignments", "GET", T + "/users/:userGuid/roles", paged=True, query=ASSIGN_FILTERS, doc="Lists the user's role assignments.", returns=ENVELOPE + " of `UserRoleAssignment`."),
        Req("Read user role assignment", "GET", T + "/users/:userGuid/roles/:assignmentGuid", doc="Reads one assignment.", returns="`UserRoleAssignment`."),
        Req("Update user role assignment", "PUT", T + "/users/:userGuid/roles/:assignmentGuid", body={"RoleGUID": "{{roleGuid}}", "ResourceScope": "Tenant"},
            doc="Replaces an assignment, for example to widen it from one graph to the whole tenant.", returns="`UserRoleAssignment`."),
        Req("Read user effective permissions", "GET", T + "/users/:userGuid/permissions",
            query=[("graphGuid", "{{graphGuid}}", "Evaluate permissions for this graph. Omit for tenant-level permissions.", False)],
            doc="The user's combined grants from every assignment and admin flag.", returns="Effective permissions: assignments, roles, and grants."),
        Req("Revoke user role assignment", "DELETE", T + "/users/:userGuid/roles/:assignmentGuid", clears=["userRoleAssignmentGuid"], expect=[200, 204],
            doc="Removes the assignment. The user loses the role's grants on their next request."),
    ]),
    Folder("Credential Scopes", "Narrow what a single credential (API key) can do.", [
        Req("Assign credential scope", "PUT", T + "/credentials/:credentialGuid/scopes", pv={},
            body={"RoleGUID": "{{roleGuid}}", "ResourceScope": "Graph", "GraphGUID": "{{graphGuid}}", "Permissions": ["Read"], "ResourceTypes": ["Graph", "Node", "Edge"]},
            expect=[200, 201], sets={"credentialScopeGuid": "json.GUID"},
            doc="Limits a credential to a role, or to explicit `Permissions` and `ResourceTypes`, optionally for one graph.", returns="`CredentialScopeAssignment`."),
        Req("List credential scopes", "GET", T + "/credentials/:credentialGuid/scopes", paged=True,
            query=ASSIGN_FILTERS + [("permission", "Read", "Only scopes granting this permission.", False), ("resourceType", "Node", "Only scopes covering this resource type.", False)],
            doc="Lists the credential's scope assignments.", returns=ENVELOPE + " of `CredentialScopeAssignment`."),
        Req("Read credential scope", "GET", T + "/credentials/:credentialGuid/scopes/:assignmentGuid", pv={"assignmentGuid": "{{credentialScopeGuid}}"}, doc="Reads one scope assignment.", returns="`CredentialScopeAssignment`."),
        Req("Update credential scope", "PUT", T + "/credentials/:credentialGuid/scopes/:assignmentGuid", pv={"assignmentGuid": "{{credentialScopeGuid}}"},
            body={"RoleGUID": "{{roleGuid}}", "ResourceScope": "Tenant", "Permissions": ["Read"], "ResourceTypes": ["Graph", "Node", "Edge", "Query"]},
            doc="Replaces a scope assignment.", returns="`CredentialScopeAssignment`."),
        Req("Read credential effective permissions", "GET", T + "/credentials/:credentialGuid/permissions",
            query=[("graphGuid", "{{graphGuid}}", "Evaluate permissions for this graph.", False)],
            doc="What the credential can actually do: its user's grants, narrowed by the credential's scopes.", returns="Effective permissions."),
        Req("Revoke credential scope", "DELETE", T + "/credentials/:credentialGuid/scopes/:assignmentGuid", pv={"assignmentGuid": "{{credentialScopeGuid}}"},
            clears=["credentialScopeGuid"], expect=[200, 204], doc="Removes the scope assignment."),
    ]),
    Req("Delete role", "DELETE", T + "/roles/:roleGuid", clears=["roleGuid"], expect=[200, 204], destructive=True,
        doc="Deletes a custom role. Built-in roles return `400`. Revoke its assignments first."),
])

FOLDERS = [getting_started, system, authentication, tenants, users, credentials, authorization]
