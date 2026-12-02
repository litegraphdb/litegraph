"""Builder helpers for the LiteGraph Postman collection."""
import json
import re
import uuid

DOCS = "https://github.com/jchristn/LiteGraph/blob/main/docs/"

# ---------------------------------------------------------------------------------------------------------------------
# Variables: name -> (initial value, description). Order is the order shown in Postman's Variables tab.
# ---------------------------------------------------------------------------------------------------------------------

VARIABLES = [
    ("baseUrl", "http://localhost:8701", "Server base URL, no trailing slash. The default matches `dotnet run` and the Docker images."),
    ("bearerToken", "litegraphadmin", "Bearer token sent on every request that does not override auth. The default is the administrator token from `litegraph.json` (`LiteGraph.AdminBearerToken`); change it in production. A credential's `BearerToken` also works, limited to that user's tenant and roles."),
    ("allowDestructive", "false", "Safety switch. While `false`, requests marked **Destructive** are skipped (with a message in the Postman console) unless their tenant was created by this collection, and the restart requests are skipped. Set to `true` to run them against other tenants or to restart the server."),
    ("sandboxTenants", "", "Comma-separated GUIDs of the tenants this collection created. Destructive requests may run in these tenants without `allowDestructive`. Maintained by the scripts; do not edit."),
    ("autoCreateFixtures", "true", "When `true`, a request that references an empty ID variable (for example `{{graphGuid}}`) first creates that object and saves its ID. Set to `false` to send requests exactly as written."),
    ("tenantGuid", "", "Tenant every request works in. Empty: a sandbox tenant is created on first use, so nothing touches existing data. Set it to an existing tenant (the seeded one is `00000000-0000-0000-0000-000000000000`) to work with your own data, and clear the IDs below it."),
    ("graphGuid", "", "Current graph. Empty: the sample graph (computing pioneers and product reviews) is imported on first use."),
    ("nodeGuid", "", "Current node. The sample graph sets it to Ada Lovelace."),
    ("nodeGuid2", "", "A second node, used as the target of edges and routes. The sample graph sets it to Grace Hopper."),
    ("edgeGuid", "", "Current edge. The sample graph sets it to Ada Lovelace -> Alan Turing."),
    ("labelGuid", "", "Current label."),
    ("tagGuid", "", "Current tag."),
    ("vectorGuid", "", "Current vector."),
    ("userGuid", "", "Current user."),
    ("userEmail", "", "Email of the current user, used by the email/password and security-token requests."),
    ("userPassword", "", "Password of the current user."),
    ("credentialGuid", "", "Current credential."),
    ("userBearerToken", "", "Bearer token of the current credential. Chat requests use it, because threads and feedback belong to a user and the administrator token has no user identity."),
    ("securityToken", "", "Temporary token from `GET /v1.0/token`, sent in the `x-token` header. Expires after 24 hours."),
    ("onboardedTenantGuid", "", "Tenant created by **Tenants > Onboard a tenant**."),
    ("roleGuid", "", "Current authorization role."),
    ("userRoleAssignmentGuid", "", "Current user role assignment."),
    ("credentialScopeGuid", "", "Current credential scope assignment."),
    ("chatEndpointGuid", "", "Current chat completion endpoint."),
    ("embeddingEndpointGuid", "", "Current embedding endpoint."),
    ("chatThreadGuid", "", "Current chat thread."),
    ("chatTurnGuid", "", "Most recent chat turn (set by a successful completion)."),
    ("chatFeedbackGuid", "", "Current chat feedback record."),
    ("ollamaUrl", "http://localhost:11434", "Ollama server used by the chat endpoint examples. From a LiteGraph container use `http://host.docker.internal:11434`."),
    ("chatModel", "llama3.2:3b", "Completion model on the Ollama server (`ollama pull llama3.2:3b`). With `EnableTools` (the default), the model must support tool calling; `gemma3` models do not."),
    ("embeddingModel", "nomic-embed-text", "Embedding model on the Ollama server (`ollama pull nomic-embed-text`)."),
    ("backupFilename", "", "Backup file name. Set by Create backup."),
    ("requestGuid", "", "A request history entry. Empty: the most recent entry is used."),
    ("nodeId", "", "Cluster node identifier. Empty: the answering server's `NodeId` is used."),
    ("settingsJson", "", "Server settings captured by Read settings and sent back by Update settings."),
    ("queryNodeGuid", "", "Node created by the graph query language example."),
    ("continuationToken", "", "`ContinuationToken` from the last enumeration page read by any request. A token only works on the same list and filters that produced it."),
]

# Variables that are cleared when a parent variable is set to a new object or deleted.
DEPENDENTS = {
    "tenantGuid": ["graphGuid", "nodeGuid", "nodeGuid2", "edgeGuid", "labelGuid", "tagGuid", "vectorGuid", "userGuid",
                   "userEmail", "userPassword", "credentialGuid", "userBearerToken", "securityToken", "roleGuid",
                   "userRoleAssignmentGuid", "credentialScopeGuid", "chatEndpointGuid", "embeddingEndpointGuid",
                   "chatThreadGuid", "chatTurnGuid", "chatFeedbackGuid", "continuationToken"],
    "graphGuid": ["nodeGuid", "nodeGuid2", "edgeGuid", "labelGuid", "tagGuid", "vectorGuid", "chatThreadGuid",
                  "chatTurnGuid", "chatFeedbackGuid", "queryNodeGuid", "continuationToken"],
    "nodeGuid": ["edgeGuid", "labelGuid", "tagGuid", "vectorGuid"],
    "nodeGuid2": ["edgeGuid"],
    "userGuid": ["userEmail", "userPassword", "credentialGuid", "userBearerToken", "securityToken",
                 "userRoleAssignmentGuid", "credentialScopeGuid", "chatThreadGuid", "chatTurnGuid", "chatFeedbackGuid"],
    "credentialGuid": ["userBearerToken", "credentialScopeGuid", "chatThreadGuid", "chatTurnGuid", "chatFeedbackGuid"],
    "roleGuid": ["userRoleAssignmentGuid", "credentialScopeGuid"],
    "chatThreadGuid": ["chatTurnGuid", "chatFeedbackGuid"],
    "chatTurnGuid": ["chatFeedbackGuid"],
}

PATH_VARS = {
    "tenantGuid": ("{{tenantGuid}}", "Tenant GUID."),
    "graphGuid": ("{{graphGuid}}", "Graph GUID."),
    "nodeGuid": ("{{nodeGuid}}", "Node GUID."),
    "edgeGuid": ("{{edgeGuid}}", "Edge GUID."),
    "labelGuid": ("{{labelGuid}}", "Label GUID."),
    "tagGuid": ("{{tagGuid}}", "Tag GUID."),
    "vectorGuid": ("{{vectorGuid}}", "Vector GUID."),
    "userGuid": ("{{userGuid}}", "User GUID."),
    "credentialGuid": ("{{credentialGuid}}", "Credential GUID."),
    "bearerToken": ("{{userBearerToken}}", "The credential's bearer token (not its GUID)."),
    "roleGuid": ("{{roleGuid}}", "Authorization role GUID."),
    "assignmentGuid": ("{{userRoleAssignmentGuid}}", "Assignment GUID."),
    "chatEndpointGuid": ("{{chatEndpointGuid}}", "Chat endpoint GUID."),
    "chatThreadGuid": ("{{chatThreadGuid}}", "Chat thread GUID."),
    "chatTurnGuid": ("{{chatTurnGuid}}", "Chat turn GUID (`TurnGUID` from a completion)."),
    "chatFeedbackGuid": ("{{chatFeedbackGuid}}", "Chat feedback GUID."),
    "backupFilename": ("{{backupFilename}}", "Backup file name, for example `my-backup.db`."),
    "requestGuid": ("{{requestGuid}}", "Request history entry GUID."),
    "nodeId": ("{{nodeId}}", "Cluster node identifier (`NodeId`), for example `litegraph-1`."),
}

PAGING = [
    ("max-keys", "100", "Records per page, 1-1000 (default 1000). `maxKeys` is accepted too."),
    ("skip", "0", "Records to skip before the page starts (offset paging)."),
    ("order", "CreatedDescending", "Sort order: `CreatedAscending`, `CreatedDescending` (default), `NameAscending`, `NameDescending`, `GuidAscending`, `GuidDescending`. Edges also sort by `CostAscending`/`CostDescending`, and nodes by `MostConnected`/`LeastConnected`."),
    ("token", "{{continuationToken}}", "`ContinuationToken` from the previous page of this same list (marker paging). `{{continuationToken}}` holds the token from whichever list was read last, so only tick this right after reading a page of this list. Use either `skip` or `token`."),
]

AUTH_TEXT = {
    "admin": "Collection bearer token (`{{bearerToken}}`).",
    "none": "None. This route is answered before authentication.",
    "user": "User credential (`Bearer {{userBearerToken}}`). The administrator token has no user identity, so it cannot own threads, turns, or feedback.",
    "token": "Security token in the `x-token` header (`{{securityToken}}`).",
    "email": "Email, password, and tenant headers (`x-email`, `x-password`, `x-tenant-guid`).",
}


# Side effects of the fixtures a request may trigger, noted in its description.
FIXTURE_NOTES = {
    "backupFilename": "a backup file on the server (`POST /v1.0/backups`)",
    "chatTurnGuid": "a chat turn, by sending a short completion to the LLM in `{{chatModel}}`",
    "chatFeedbackGuid": "a chat turn (a short LLM completion) and a feedback record",
    "chatThreadGuid": "a chat thread owned by the fixture user",
    "chatEndpointGuid": "a chat endpoint pointing at `{{ollamaUrl}}`",
    "embeddingEndpointGuid": "an embedding endpoint pointing at `{{ollamaUrl}}`",
    "settingsJson": "nothing; it reads the current settings (`GET /v1.0/settings`) so the request sends them back unchanged",
}

GUARD_TENANT = [
    "// Safety check: run only in a tenant this collection created, unless allowDestructive is true.",
    "const tenantRef = pm.request.url.variables.get('tenantGuid') || pm.request.url.query.get('tenantGuid') || '';",
    "const tenant = pm.variables.replaceIn(String(tenantRef)).trim();",
    "const createdTenants = String(pm.collectionVariables.get('sandboxTenants') || '').split(',');",
    "const allowAll = String(pm.variables.get('allowDestructive')).toLowerCase() === 'true';",
    "if (!tenant) {",
    "    console.error('[safety] Not sent: \\'' + pm.info.requestName + '\\' has no tenant GUID. Create the object it refers to first.');",
    "    pm.execution.skipRequest();",
    "} else if (!allowAll && createdTenants.indexOf(tenant) < 0) {",
    "    console.error('[safety] Not sent: \\'' + pm.info.requestName + '\\' is destructive and tenant ' + tenant + ' was not created by this collection. Set the collection variable allowDestructive to true to run it.');",
    "    pm.execution.skipRequest();",
    "}",
]

GUARD_SERVER = [
    "// Safety check: server-wide operations run only when allowDestructive is true.",
    "if (String(pm.variables.get('allowDestructive')).toLowerCase() !== 'true') {",
    "    console.error('[safety] Not sent: \\'' + pm.info.requestName + '\\' affects the whole server. Set the collection variable allowDestructive to true to run it.');",
    "    pm.execution.skipRequest();",
    "}",
]


def add_sandbox_tenant_js(expr):
    """JS lines that record a tenant created by the collection."""
    return ["const sandbox = String(pm.collectionVariables.get('sandboxTenants') || '').split(',').filter(Boolean);",
            "if (%s && sandbox.indexOf(%s) < 0) { sandbox.push(%s); pm.collectionVariables.set('sandboxTenants', sandbox.join(',')); }" % (expr, expr, expr)]


def guid_for(name):
    """Deterministic GUID so regenerating the collection does not churn item ids."""
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "litegraph-postman/" + name))


def js(lines):
    return [l for l in lines]


def clear_lines(names):
    out = []
    for n in names:
        out.append("pm.collectionVariables.set('%s', '');" % n)
    return out


def expand_clear(parents):
    seen = []
    for p in parents:
        for d in DEPENDENTS.get(p, []):
            if d not in seen and d not in parents:
                seen.append(d)
    return seen


class Req:
    def __init__(self, name, method, path, doc="", body=None, body_lang="json", query=None, paged=False,
                 auth="admin", headers=None, pv=None, sets=None, sets_js=None, clears=None, expect=None,
                 destructive=False, returns=None, prerequest=None, tests_extra=None, content_type=None, guard=None):
        self.name = name
        self.method = method
        self.path = path
        self.doc = doc.strip()
        self.body = body
        self.body_lang = body_lang
        self.query = list(query or [])
        if paged:
            self.query += [(k, v, d, False) for (k, v, d) in PAGING]
        self.auth = auth
        self.headers = list(headers or [])
        self.pv = pv or {}
        self.sets = sets or {}          # var -> js expression over `json`
        self.sets_js = sets_js or []    # extra raw js lines run on success with `json` in scope
        self.clears = clears or []      # vars to clear on success (plus their dependents)
        self.expect = expect or [200]
        # Destructive marks bulk, tenant-wide, and server-wide operations. Deleting one object by GUID is ordinary.
        last = path.rstrip("/").split("/")[-1]
        if destructive and method == "DELETE" and last.startswith(":") and "cascade" not in name.lower() \
                and path != "/v1.0/tenants/:tenantGuid":
            destructive = False
        self.destructive = destructive
        if guard is None and destructive:
            guard = "tenant" if (":tenantGuid" in path or any(q[0] == "tenantGuid" for q in self.query)) else "server"
        self.guard = guard if guard in ("tenant", "server") else None
        self.returns = returns
        self.prerequest = prerequest or []
        self.tests_extra = tests_extra or []
        self.content_type = content_type

    # -----------------------------------------------------------------------------------------------------------------

    def route_key(self):
        """(METHOD, normalized path) for coverage checks."""
        p = re.sub(r":[A-Za-z]+", "{}", self.path)
        return (self.method, p)

    def build(self):
        segs = [s for s in self.path.strip("/").split("/")] if self.path != "/" else []
        raw = "{{baseUrl}}" + ("/" + "/".join(segs) if segs else "/")
        qitems = []
        for q in self.query:
            key, val, desc, enabled = (list(q) + [True])[:4]
            item = {"key": key, "value": val, "description": desc}
            if not enabled:
                item["disabled"] = True
            qitems.append(item)
        enabled_q = [q for q in qitems if not q.get("disabled")]
        if enabled_q:
            raw += "?" + "&".join(q["key"] if q["value"] is None else "%s=%s" % (q["key"], q["value"]) for q in enabled_q)
        url = {"raw": raw, "host": ["{{baseUrl}}"], "path": segs if segs else [""]}
        if qitems:
            url["query"] = qitems
        pvars = []
        for s in segs:
            if s.startswith(":"):
                k = s[1:]
                val, desc = PATH_VARS[k]
                if k in self.pv:
                    val = self.pv[k]
                pvars.append({"key": k, "value": val, "description": desc})
        if pvars:
            url["variable"] = pvars

        headers = []
        if self.body is not None:
            headers.append({"key": "Content-Type", "value": self.content_type or ("application/json" if self.body_lang == "json" else "text/plain")})
        if self.auth == "token":
            headers.append({"key": "x-token", "value": "{{securityToken}}", "description": "Security token from `GET /v1.0/token`."})
        if self.auth == "email":
            headers += [
                {"key": "x-email", "value": "{{userEmail}}", "description": "User email."},
                {"key": "x-password", "value": "{{userPassword}}", "description": "User password."},
                {"key": "x-tenant-guid", "value": "{{tenantGuid}}", "description": "Tenant the user belongs to."},
            ]
        for h in self.headers:
            key, val, desc = h
            headers.append({"key": key, "value": val, "description": desc})

        request = {"method": self.method, "header": headers, "url": url, "description": self.description()}
        if self.auth in ("none", "token", "email"):
            request["auth"] = {"type": "noauth"}
        elif self.auth == "user":
            request["auth"] = {"type": "bearer", "bearer": [{"key": "token", "value": "{{userBearerToken}}", "type": "string"}]}
        if self.body is not None:
            raw_body = self.body if isinstance(self.body, str) else json.dumps(self.body, indent=4)
            request["body"] = {"mode": "raw", "raw": raw_body}
            if self.body_lang == "json":
                request["body"]["options"] = {"raw": {"language": "json"}}
            else:
                request["body"]["options"] = {"raw": {"language": "text"}}

        events = []
        pre = list(self.prerequest)
        if self.guard == "tenant":
            pre = GUARD_TENANT + pre
        elif self.guard == "server":
            pre = GUARD_SERVER + pre
        if pre:
            events.append({"listen": "prerequest", "script": {"type": "text/javascript", "exec": pre}})
        events.append({"listen": "test", "script": {"type": "text/javascript", "exec": self.test_script()}})
        return {"id": guid_for(self.method + " " + self.path + " " + self.name), "name": self.name,
                "event": events, "request": request, "response": []}

    def test_script(self):
        codes = self.expect
        lines = ["pm.test('Status is %s', function () {" % " or ".join(str(c) for c in codes),
                 "    pm.expect(pm.response.code).to.be.oneOf([%s]);" % ", ".join(str(c) for c in codes),
                 "});"]
        if self.sets or self.sets_js or self.clears:
            lines.append("if (pm.response.code >= 200 && pm.response.code < 300) {")
            lines.append("    let json = {};")
            lines.append("    try { json = pm.response.json(); } catch (e) { }")
            parents = [v for v in self.sets.keys()] + self.clears
            for c in expand_clear(parents):
                lines.append("    pm.collectionVariables.set('%s', '');" % c)
            for c in self.clears:
                lines.append("    pm.collectionVariables.set('%s', '');" % c)
            for var, expr in self.sets.items():
                lines.append("    if (%s) pm.collectionVariables.set('%s', %s);" % (expr, var, expr))
            for l in self.sets_js:
                lines.append("    " + l)
            lines.append("}")
        lines += self.tests_extra
        return lines

    def description(self):
        parts = []
        if self.destructive:
            text = self.destructive if isinstance(self.destructive, str) else "This deletes data and cannot be undone."
            if self.guard == "tenant":
                text += " Sent only in a tenant this collection created, unless `allowDestructive` is `true`; otherwise it is skipped and the Postman console says why."
            elif self.guard == "server":
                text += " Skipped unless `allowDestructive` is `true`; the Postman console says why."
            parts.append("> **Destructive.** " + text)
        if self.doc:
            parts.append(self.doc)
        meta = ["**Auth:** " + AUTH_TEXT[self.auth]]
        if self.returns:
            meta.append("**Returns:** " + self.returns)
        if self.sets:
            meta.append("**Saves:** " + ", ".join("`{{%s}}`" % v for v in self.sets.keys()))
        sent = json.dumps([self.path, self.body, self.headers, self.pv])
        notes = [FIXTURE_NOTES[k] for k in FIXTURE_NOTES if "{{%s}}" % k in sent or (":" + k) in self.path]
        if notes:
            meta.append("**Auto-creates when empty:** " + "; ".join(notes) + ". Set `autoCreateFixtures` to `false` to prevent this.")
        if self.clears:
            meta.append("**Clears:** " + ", ".join("`{{%s}}`" % v for v in self.clears) + " (and the IDs that depend on them).")
        parts.append("\n\n".join(meta))
        return "\n\n".join(parts)


class Folder:
    def __init__(self, name, doc, items):
        self.name = name
        self.doc = doc.strip()
        self.items = items

    def build(self):
        return {"id": guid_for("folder " + self.name), "name": self.name, "description": self.doc,
                "item": [i.build() for i in self.items]}

    def requests(self):
        for i in self.items:
            if isinstance(i, Folder):
                yield from i.requests()
            else:
                yield i
