"""Sample graph (JSONL) and the collection-level fixture script."""
import json

G = "a0000000-0000-0000-0000-000000000000"


def n(i):
    return "a0000000-0000-0000-0000-0000000000%02d" % i


def e(i):
    return "a0000000-0000-0000-0000-0000000001%02d" % i


ADA, GRACE, TURING, JOHNSON, SHANNON, HEADPHONES, REVIEW1, REVIEW2 = [n(i) for i in range(1, 9)]

GRAPH = {"GUID": G, "Name": "Computing Pioneers (sample)", "Labels": ["sample"], "Tags": {"source": "postman"},
         "Data": {"description": "Sample knowledge graph of computing pioneers, how their work connects, and a small product review corpus for full-text search."}}

NODES = [
    {"GUID": ADA, "Name": "Ada Lovelace", "Labels": ["Person"], "Tags": {"field": "math"},
     "Data": {"role": "mathematician", "city": "London", "born": 1815, "bio": "Wrote the first published algorithm, intended for Charles Babbage's Analytical Engine."}},
    {"GUID": GRACE, "Name": "Grace Hopper", "Labels": ["Person"], "Tags": {"field": "computing"},
     "Data": {"role": "computer scientist", "city": "New York", "born": 1906, "bio": "Naval engineer who pioneered compilers and helped create the COBOL programming language."}},
    {"GUID": TURING, "Name": "Alan Turing", "Labels": ["Person"], "Tags": {"field": "math"},
     "Data": {"role": "mathematician", "city": "London", "born": 1912, "bio": "Codebreaker and a founder of theoretical computer science and artificial intelligence."}},
    {"GUID": JOHNSON, "Name": "Katherine Johnson", "Labels": ["Person"], "Tags": {"field": "math"},
     "Data": {"role": "mathematician", "city": "White Sulphur Springs", "born": 1918, "bio": "NASA mathematician whose orbital trajectory calculations supported crewed spaceflight."}},
    {"GUID": SHANNON, "Name": "Claude Shannon", "Labels": ["Person"], "Tags": {"field": "engineering"},
     "Data": {"role": "electrical engineer", "city": "Petoskey", "born": 1916, "bio": "Founded information theory and showed how Boolean logic can design digital circuits."}},
    {"GUID": HEADPHONES, "Name": "Aurora ANC 700 Wireless Headphones", "Labels": ["Product"], "Tags": {"category": "audio"},
     "Data": {"category": "audio", "description": "Wireless noise cancelling headphones with a 30 hour battery and adaptive sound."}},
    {"GUID": REVIEW1, "Name": "Review: Aurora ANC 700", "Labels": ["Review"], "Tags": {"rating": "5"},
     "Data": {"rating": 5, "text": "The best noise cancelling headphones I have owned. Noise cancelling is superb on flights and the battery lasts all week."}},
    {"GUID": REVIEW2, "Name": "Review: Budget Earbuds", "Labels": ["Review"], "Tags": {"rating": "3"},
     "Data": {"rating": 3, "text": "Decent earbuds for the price, but there is no noise cancelling and the battery is short."}},
]

EDGES = [
    {"GUID": e(1), "Name": "Ada Lovelace -> Alan Turing", "From": ADA, "To": TURING, "Cost": 1, "Labels": ["INFLUENCED"],
     "Data": {"note": "Turing's 1950 paper answers 'Lady Lovelace's objection' to thinking machines."}},
    {"GUID": e(2), "Name": "Alan Turing -> Grace Hopper", "From": TURING, "To": GRACE, "Cost": 2, "Labels": ["INFLUENCED"],
     "Data": {"note": "Stored-program computing preceded the first compilers."}},
    {"GUID": e(3), "Name": "Claude Shannon -> Alan Turing", "From": SHANNON, "To": TURING, "Cost": 1, "Labels": ["MET"],
     "Data": {"note": "Met at Bell Labs in 1943 and discussed machine intelligence."}},
    {"GUID": e(4), "Name": "Grace Hopper -> Katherine Johnson", "From": GRACE, "To": JOHNSON, "Cost": 3, "Labels": ["CONTEMPORARY"],
     "Data": {"note": "Contemporaries in early American computing."}},
    {"GUID": e(5), "Name": "Ada Lovelace -> Claude Shannon", "From": ADA, "To": SHANNON, "Cost": 4, "Labels": ["INFLUENCED"],
     "Data": {"note": "Symbolic computation anticipated in the Analytical Engine notes."}},
    {"GUID": e(6), "Name": "Review -> Aurora ANC 700", "From": REVIEW1, "To": HEADPHONES, "Cost": 1, "Labels": ["REVIEWS"],
     "Data": {"note": "Verified purchase review."}},
]


VECTORS = {ADA: [0.92, 0.12, 0.20], GRACE: [0.61, 0.52, 0.18], TURING: [0.88, 0.21, 0.24], JOHNSON: [0.74, 0.33, 0.30],
           SHANNON: [0.81, 0.35, 0.09], HEADPHONES: [0.10, 0.91, 0.42], REVIEW1: [0.14, 0.86, 0.47], REVIEW2: [0.22, 0.71, 0.63]}
for _node in NODES:
    _node["Vectors"] = [{"Model": "example-model", "Dimensionality": 3, "Content": _node["Name"], "Vectors": VECTORS[_node["GUID"]]}]


def jsonl():
    lines = ["# litegraph-jsonl v1", "# kind: graph-backup", "# Sample graph shipped with the LiteGraph Postman collection"]
    lines.append(json.dumps({"Type": "Graph", "Object": GRAPH}))
    for x in NODES:
        lines.append(json.dumps({"Type": "Node", "Object": x}))
    for x in EDGES:
        lines.append(json.dumps({"Type": "Edge", "Object": x}))
    return "\n".join(lines) + "\n"


SAMPLE_CAPTURE = {
    "graphGuid": "json.GraphGUID",
    "nodeGuid": "json.GuidMap && json.GuidMap['%s']" % ADA,
    "nodeGuid2": "json.GuidMap && json.GuidMap['%s']" % GRACE,
    "edgeGuid": "json.GuidMap && json.GuidMap['%s']" % e(1),
}


def fixture_script(dependents):
    sample = jsonl()
    src = r"""
// ---------------------------------------------------------------------------------------------------------------
// On-demand fixtures.
//
// Before each request, find the {{variables}} it uses. Any ID variable below that is empty is created first
// (with its own prerequisites) and saved, so every request in the collection can be sent on its own and the
// collection can be run top to bottom. Set the collection variable autoCreateFixtures to false to turn this off.
// Created objects are logged to the Postman console. If a prerequisite cannot be created, the request is not
// sent and the console says why (a request with an empty ID in its URL would only fail with a confusing error).
// ---------------------------------------------------------------------------------------------------------------
const SAMPLE_JSONL = __SAMPLE__;
const DEPENDENTS = __DEPENDENTS__;

const v = (k) => pm.variables.get(k);
const has = (k) => { const x = v(k); return x !== undefined && x !== null && String(x).trim() !== ''; };
const set = (k, val) => pm.collectionVariables.set(k, val);
const clearBelow = (k) => (DEPENDENTS[k] || []).forEach((d) => set(d, ''));
const t = () => v('tenantGuid');
const g = () => v('graphGuid');
const stamp = () => Date.now().toString(36);
const failures = [];

function hint(code, path) {
    if (!code) return 'Is the server running at baseUrl (' + v('baseUrl') + ')?';
    if (code === 401) return 'Check the bearerToken collection variable.';
    if (path.indexOf('/chat/') >= 0) return 'Chat fixtures need an LLM: check ollamaUrl and chatModel, or send the Chat > Endpoints requests first.';
    return '';
}

function call(method, path, body, cb, opts) {
    opts = opts || {};
    const header = [{ key: 'Content-Type', value: opts.contentType || 'application/json' }];
    if (opts.headers) opts.headers.forEach((h) => header.push(h));
    else header.push({ key: 'Authorization', value: 'Bearer ' + (opts.token || v('bearerToken')) });
    const req = { url: v('baseUrl') + path, method: method, header: header };
    if (body !== undefined) req.body = { mode: 'raw', raw: typeof body === 'string' ? body : JSON.stringify(body) };
    pm.sendRequest(req, (err, res) => {
        if (err || res.code >= 300) {
            const detail = err ? String(err) : res.code + ' ' + res.text().substring(0, 300);
            failures.push(method + ' ' + path + ' failed: ' + detail + ' ' + hint(err ? 0 : res.code, path));
            return cb(null);
        }
        let json = {};
        try { json = res.json(); } catch (e) { }
        cb(json);
    });
}

function created(name, value) {
    if (value) { set(name, value); console.log('[fixture] ' + name + ' = ' + value); }
}

const FIXTURES = {
    tenantGuid: { deps: [], make: (done) => call('PUT', '/v1.0/tenants', { Name: 'Postman sandbox ' + stamp() }, (j) => {
        if (j && j.GUID) {
            clearBelow('tenantGuid');
            created('tenantGuid', j.GUID);
            const sandbox = String(v('sandboxTenants') || '').split(',').filter(Boolean);
            sandbox.push(j.GUID);
            set('sandboxTenants', sandbox.join(','));
        }
        done(); }) },
    graphGuid: { deps: ['tenantGuid'], make: (done) => call('POST', '/v1.0/tenants/' + t() + '/graphs/import/jsonl?guidstrategy=regenerate', SAMPLE_JSONL, (j) => {
        if (j && j.GraphGUID) {
            clearBelow('graphGuid');
            created('graphGuid', j.GraphGUID);
            created('nodeGuid', j.GuidMap['__ADA__']);
            created('nodeGuid2', j.GuidMap['__GRACE__']);
            created('edgeGuid', j.GuidMap['__EDGE__']);
        }
        done(); }, { contentType: 'application/x-ndjson' }) },
    nodeGuid: { deps: ['graphGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/graphs/' + g() + '/nodes',
        { Name: 'Fixture node ' + stamp(), Labels: ['Person'], Data: { bio: 'Created by the Postman collection.' } }, (j) => { created('nodeGuid', j && j.GUID); done(); }) },
    nodeGuid2: { deps: ['graphGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/graphs/' + g() + '/nodes',
        { Name: 'Fixture node ' + stamp(), Labels: ['Person'], Data: { bio: 'Created by the Postman collection.' } }, (j) => { created('nodeGuid2', j && j.GUID); done(); }) },
    edgeGuid: { deps: ['nodeGuid', 'nodeGuid2'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/graphs/' + g() + '/edges',
        { Name: 'Fixture edge', From: v('nodeGuid'), To: v('nodeGuid2'), Cost: 1, Labels: ['INFLUENCED'] }, (j) => { created('edgeGuid', j && j.GUID); done(); }) },
    labelGuid: { deps: ['nodeGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/labels',
        { GraphGUID: g(), NodeGUID: v('nodeGuid'), Label: 'Scientist' }, (j) => { created('labelGuid', j && j.GUID); done(); }) },
    tagGuid: { deps: ['nodeGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/tags',
        { GraphGUID: g(), NodeGUID: v('nodeGuid'), Key: 'era', Value: 'victorian' }, (j) => { created('tagGuid', j && j.GUID); done(); }) },
    vectorGuid: { deps: ['nodeGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/vectors',
        { GraphGUID: g(), NodeGUID: v('nodeGuid'), Model: 'example-model', Dimensionality: 3, Content: 'fixture vector', Vectors: [0.1, 0.2, 0.3] },
        (j) => { created('vectorGuid', j && j.GUID); done(); }) },
    userGuid: { deps: ['tenantGuid'], make: (done) => {
        const email = 'postman-' + stamp() + '@example.com';
        call('PUT', '/v1.0/tenants/' + t() + '/users', { FirstName: 'Postman', LastName: 'User', Email: email, Password: 'postman-password', Active: true }, (j) => {
            if (j && j.GUID) { clearBelow('userGuid'); created('userGuid', j.GUID); set('userEmail', email); set('userPassword', 'postman-password'); }
            done(); }); } },
    credentialGuid: { deps: ['userGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/credentials',
        { UserGUID: v('userGuid'), Name: 'Postman credential', Active: true }, (j) => {
            if (j && j.GUID) { clearBelow('credentialGuid'); created('credentialGuid', j.GUID); set('userBearerToken', j.BearerToken); }
            done(); }) },
    securityToken: { deps: ['userGuid'], make: (done) => call('GET', '/v1.0/token', undefined, (j) => { created('securityToken', j && j.Token); done(); },
        { headers: [{ key: 'x-email', value: v('userEmail') }, { key: 'x-password', value: v('userPassword') }, { key: 'x-tenant-guid', value: t() }] }) },
    roleGuid: { deps: ['tenantGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/roles',
        { Name: 'graph-readers-' + stamp(), DisplayName: 'Graph readers', Description: 'Read-only access to graph data', ResourceScope: 'Tenant',
          Permissions: ['Read'], ResourceTypes: ['Graph', 'Node', 'Edge', 'Label', 'Tag', 'Vector', 'Query'], InheritsToGraphs: true },
        (j) => { if (j && j.GUID) { clearBelow('roleGuid'); created('roleGuid', j.GUID); } done(); }) },
    userRoleAssignmentGuid: { deps: ['userGuid', 'roleGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/users/' + v('userGuid') + '/roles',
        { RoleGUID: v('roleGuid'), ResourceScope: 'Tenant' }, (j) => { created('userRoleAssignmentGuid', j && j.GUID); done(); }) },
    credentialScopeGuid: { deps: ['credentialGuid', 'roleGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/credentials/' + v('credentialGuid') + '/scopes',
        { RoleGUID: v('roleGuid'), ResourceScope: 'Tenant', Permissions: ['Read'], ResourceTypes: ['Graph', 'Node', 'Edge'] },
        (j) => { created('credentialScopeGuid', j && j.GUID); done(); }) },
    chatEndpointGuid: { deps: ['tenantGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/chat/endpoints',
        { Name: 'Local Ollama', EndpointType: 'Completion', Provider: 'Ollama', Endpoint: v('ollamaUrl'), Model: v('chatModel'), Active: true },
        (j) => { created('chatEndpointGuid', j && j.GUID); done(); }) },
    embeddingEndpointGuid: { deps: ['tenantGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/chat/endpoints',
        { Name: 'Local Ollama embeddings', EndpointType: 'Embedding', Provider: 'Ollama', Endpoint: v('ollamaUrl'), Model: v('embeddingModel'), Active: true },
        (j) => { created('embeddingEndpointGuid', j && j.GUID); done(); }) },
    chatThreadGuid: { deps: ['credentialGuid', 'graphGuid'], make: (done) => call('PUT', '/v1.0/tenants/' + t() + '/chat/threads',
        { GraphGUID: g(), Title: 'Postman thread' }, (j) => {
            if (j && j.GUID) { clearBelow('chatThreadGuid'); created('chatThreadGuid', j.GUID); } done(); }, { token: v('userBearerToken') }) },
    chatTurnGuid: { deps: ['chatEndpointGuid', 'credentialGuid', 'graphGuid'], make: (done) => call('POST', '/v1.0/tenants/' + t() + '/chat/completions',
        { GraphGUID: g(), Message: 'In one sentence, what is this graph about?', CompletionEndpointGUID: v('chatEndpointGuid'), EnableTools: false, EnableRag: false, MaxOutputTokens: 128 },
        (j) => { if (j && j.TurnGUID) { clearBelow('chatThreadGuid'); created('chatThreadGuid', j.ThreadGUID); created('chatTurnGuid', j.TurnGUID); } done(); }, { token: v('userBearerToken') }) },
    chatFeedbackGuid: { deps: ['chatTurnGuid'], make: (done) => call('POST', '/v1.0/tenants/' + t() + '/chat/turns/' + v('chatTurnGuid') + '/feedback',
        { Rating: 'ThumbsUp', FeedbackText: 'Created by the Postman collection.' }, (j) => { created('chatFeedbackGuid', j && j.GUID); done(); }, { token: v('userBearerToken') }) },
    backupFilename: { deps: [], make: (done) => {
        const name = 'postman-' + stamp() + '.db';
        call('POST', '/v1.0/backups', { Filename: name }, (j) => { if (j) created('backupFilename', name); done(); }); } },
    requestGuid: { deps: [], make: (done) => call('GET', '/v1.0/requesthistory?max-keys=1', undefined, (j) => {
        created('requestGuid', j && j.Objects && j.Objects.length ? j.Objects[0].GUID : null); done(); }) },
    nodeId: { deps: [], make: (done) => call('GET', '/v1.0/health/live', undefined, (j) => { created('nodeId', j && j.NodeId); done(); }) },
    settingsJson: { deps: [], make: (done) => call('GET', '/v1.0/settings', undefined, (j) => {
        if (j && Object.keys(j).length) created('settingsJson', JSON.stringify(j, null, 4)); done(); }) }
};
const ALIASES = { userEmail: 'userGuid', userPassword: 'userGuid', userBearerToken: 'credentialGuid' };

function ensure(names, done) {
    if (!names.length || failures.length) return done();
    const name = names[0];
    const rest = names.slice(1);
    const key = ALIASES[name] || name;
    const fixture = FIXTURES[key];
    if (!fixture || has(name)) return ensure(rest, done);
    ensure(fixture.deps.slice(), () => {
        if (has(name)) return ensure(rest, done);
        fixture.make(() => ensure(rest, done));
    });
}

// Scan only what is sent (URL, path variables, headers, body, auth), not the description.
const sent = pm.request.toJSON();
const text = JSON.stringify([sent.url, sent.header, sent.body, sent.auth]);
const wanted = [];
const pattern = /\{\{([A-Za-z0-9_]+)\}\}/g;
let match;
while ((match = pattern.exec(text)) !== null) if (wanted.indexOf(match[1]) < 0) wanted.push(match[1]);
if (String(pm.variables.get('autoCreateFixtures')).toLowerCase() !== 'false') {
    ensure(wanted, () => {
        if (!failures.length) return;
        failures.forEach((f) => console.error('[fixture] ' + f));
        console.error('[fixture] Not sent: "' + pm.info.requestName + '" needs an object that could not be created (see above).');
        pm.execution.skipRequest();
    });
}
"""
    return (src.replace("__SAMPLE__", json.dumps(sample))
               .replace("__DEPENDENTS__", json.dumps(dependents))
               .replace("__ADA__", ADA).replace("__GRACE__", GRACE).replace("__EDGE__", e(1))
            ).strip("\n").split("\n")
