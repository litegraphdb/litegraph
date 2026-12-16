namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.GraphRepositories;
    using Touchstone.Core;

    /// <summary>
    /// Edges among a set of nodes (v10.4): every edge whose from and to nodes are both in a given node set, through the
    /// library (SQLite, and PostgreSQL when the variable is set), the REST route, and the MCP tool.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region EdgesAmongNodes-Suite

        private static TestSuiteDescriptor CreateEdgesAmongNodesSuite()
        {
            bool skipPg = ShouldSkipProviderSuite(PostgresqlTestConnectionStringEnvironmentVariable);
            string pgReason = ProviderSuiteSkipReason("PostgreSQL edges among nodes", PostgresqlTestConnectionStringEnvironmentVariable);

            return new TestSuiteDescriptor(
                suiteId: "EdgesAmongNodes",
                displayName: "Edges among a set of nodes",
                cases: new List<TestCaseDescriptor>
                {
                    EdgesAmongSqlite("Basic.Sqlite", "SQLite returns only edges with both ends in the set, both directions and self-loops", RunEdgesAmongNodesBasic),
                    EdgesAmongPostgresql("Basic.Postgresql", "PostgreSQL returns only edges with both ends in the set, both directions and self-loops", RunEdgesAmongNodesBasic, skipPg, pgReason),
                    EdgesAmongSqlite("Validation.Sqlite", "SQLite rejects an empty set, 1,001 GUIDs, and out-of-range maxResults; collapses duplicates", RunEdgesAmongNodesValidation),
                    EdgesAmongPostgresql("Validation.Postgresql", "PostgreSQL rejects an empty set, 1,001 GUIDs, and out-of-range maxResults; collapses duplicates", RunEdgesAmongNodesValidation, skipPg, pgReason),
                    EdgesAmongSqlite("MaxResults.Sqlite", "SQLite honors maxResults and returns the first edges in order", RunEdgesAmongNodesMaxResults),
                    EdgesAmongPostgresql("MaxResults.Postgresql", "PostgreSQL honors maxResults and returns the first edges in order", RunEdgesAmongNodesMaxResults, skipPg, pgReason),
                    EdgesAmongSqlite("TenantIsolation.Sqlite", "SQLite never matches node GUIDs from another tenant or graph", RunEdgesAmongNodesTenantIsolation),
                    EdgesAmongPostgresql("TenantIsolation.Postgresql", "PostgreSQL never matches node GUIDs from another tenant or graph", RunEdgesAmongNodesTenantIsolation, skipPg, pgReason),
                    new TestCaseDescriptor(
                        suiteId: "EdgesAmongNodes",
                        caseId: "Rest",
                        displayName: "POST .../edges/among returns the edge array, 400 for invalid requests, 401 without credentials",
                        executeAsync: TestEdgesAmongNodesRest),
                    new TestCaseDescriptor(
                        suiteId: "EdgesAmongNodes",
                        caseId: "Mcp",
                        displayName: "MCP tool edge_among returns the edges among the given nodes",
                        executeAsync: TestEdgesAmongNodesMcp)
                });
        }

        private static TestCaseDescriptor EdgesAmongSqlite(string caseId, string displayName, Func<LiteGraphClient, CancellationToken, Task> runAsync)
        {
            return new TestCaseDescriptor(
                suiteId: "EdgesAmongNodes",
                caseId: caseId,
                displayName: displayName,
                executeAsync: ct => RunEdgesAmongNodesSqlite(caseId, runAsync, ct));
        }

        private static TestCaseDescriptor EdgesAmongPostgresql(string caseId, string displayName, Func<LiteGraphClient, CancellationToken, Task> runAsync, bool skip, string skipReason)
        {
            return new TestCaseDescriptor(
                suiteId: "EdgesAmongNodes",
                caseId: caseId,
                displayName: displayName,
                executeAsync: ct => RunPostgresqlIsolatedSchemaTest(PostgresqlTestConnectionStringEnvironmentVariable, "litegraph_edges_among_", runAsync, ct),
                skip: skip,
                skipReason: skipReason);
        }

        #endregion

        #region EdgesAmongNodes-Cases

        private static async Task RunEdgesAmongNodesSqlite(string caseId, Func<LiteGraphClient, CancellationToken, Task> runAsync, CancellationToken cancellationToken)
        {
            string filename = "test-edges-among-" + caseId.Replace('.', '-').ToLowerInvariant() + ".db";
            DeleteFileIfExists(filename);

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings { Filename = filename }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = false }, null, false))
                {
                    client.InitializeRepository();
                    await runAsync(client, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                DeleteFileIfExists(filename);
            }
        }

        private static async Task RunEdgesAmongNodesBasic(LiteGraphClient client, CancellationToken cancellationToken)
        {
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "Edges Among Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Edges Among Graph" }, cancellationToken).ConfigureAwait(false);
            List<Node> nodes = await CreateEdgesAmongNodes(client, tenant.GUID, graph.GUID, 6, cancellationToken).ConfigureAwait(false);
            Node a = nodes[0], b = nodes[1], c = nodes[2], d = nodes[3], e = nodes[4], f = nodes[5];

            Edge ab = await CreateEdgesAmongEdge(client, a, b, "a-b", cancellationToken).ConfigureAwait(false);
            Edge ba = await CreateEdgesAmongEdge(client, b, a, "b-a", cancellationToken).ConfigureAwait(false);
            Edge ac = await CreateEdgesAmongEdge(client, a, c, "a-c", cancellationToken).ConfigureAwait(false);
            Edge cc = await CreateEdgesAmongEdge(client, c, c, "c-c", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, a, d, "a-d", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, d, a, "d-a", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, d, e, "d-e", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, e, f, "e-f", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, f, f, "f-f", cancellationToken).ConfigureAwait(false);

            List<Edge> result = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, new List<Guid> { a.GUID, b.GUID, c.GUID }, EdgesAmongNodesRequest.DefaultMaxResults, cancellationToken).ConfigureAwait(false);
            HashSet<Guid> expected = new HashSet<Guid> { ab.GUID, ba.GUID, ac.GUID, cc.GUID };
            AssertEqual(expected.Count, result.Count, "Edge count among {a, b, c}");
            AssertTrue(expected.SetEquals(result.Select(r => r.GUID)), "Edges among {a, b, c} are a-b, b-a, a-c, and the self-loop c-c");
            AssertEdgesAmongOrdered(result, "Edges among {a, b, c}");
            AssertTrue(result.All(r => r.TenantGUID == tenant.GUID && r.GraphGUID == graph.GUID), "Every edge is in the requested tenant and graph");
            AssertTrue(result.All(r => r.Data == null), "Edges are returned without data");

            List<Edge> single = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, new List<Guid> { c.GUID }, 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(1, single.Count, "A single node returns only its self-loop");
            AssertEqual(cc.GUID, single[0].GUID, "The self-loop on c");

            List<Edge> none = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, new List<Guid> { b.GUID, e.GUID }, 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(0, none.Count, "Nodes with no edges between them return no edges");

            List<Edge> all = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, nodes.Select(n => n.GUID).ToList(), 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(9, all.Count, "Every node in the set returns every edge");
            AssertEdgesAmongOrdered(all, "Edges among every node");
        }

        private static async Task RunEdgesAmongNodesValidation(LiteGraphClient client, CancellationToken cancellationToken)
        {
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "Edges Among Validation Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Edges Among Validation Graph" }, cancellationToken).ConfigureAwait(false);
            List<Node> nodes = await CreateEdgesAmongNodes(client, tenant.GUID, graph.GUID, 2, cancellationToken).ConfigureAwait(false);
            Edge ab = await CreateEdgesAmongEdge(client, nodes[0], nodes[1], "a-b", cancellationToken).ConfigureAwait(false);
            Edge ba = await CreateEdgesAmongEdge(client, nodes[1], nodes[0], "b-a", cancellationToken).ConfigureAwait(false);

            await AssertEdgesAmongThrows<ArgumentException>(
                () => ReadEdgesAmong(client, tenant.GUID, graph.GUID, null!, 10, cancellationToken), false, "A null node list is rejected").ConfigureAwait(false);
            await AssertEdgesAmongThrows<ArgumentException>(
                () => ReadEdgesAmong(client, tenant.GUID, graph.GUID, new List<Guid>(), 10, cancellationToken), false, "An empty node list is rejected").ConfigureAwait(false);

            List<Guid> tooMany = Enumerable.Range(0, EdgesAmongNodesRequest.MaximumNodeGuids + 1).Select(i => Guid.NewGuid()).ToList();
            await AssertEdgesAmongThrows<ArgumentOutOfRangeException>(
                () => ReadEdgesAmong(client, tenant.GUID, graph.GUID, tooMany, 10, cancellationToken), true, "1,001 distinct node GUIDs are rejected").ConfigureAwait(false);

            List<Guid> atLimit = tooMany.Take(EdgesAmongNodesRequest.MaximumNodeGuids - 2).Concat(nodes.Select(n => n.GUID)).ToList();
            List<Edge> atLimitResult = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, atLimit, 10, cancellationToken).ConfigureAwait(false);
            AssertEqual(2, atLimitResult.Count, "1,000 distinct node GUIDs are accepted");

            List<Guid> duplicatedPastLimit = Enumerable.Repeat(nodes[0].GUID, EdgesAmongNodesRequest.MaximumNodeGuids + 10).Concat(Enumerable.Repeat(nodes[1].GUID, 5)).ToList();
            List<Edge> duplicateResult = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, duplicatedPastLimit, 10, cancellationToken).ConfigureAwait(false);
            AssertEqual(2, duplicateResult.Count, "Duplicates are collapsed before the limit and the query (each edge returned once)");
            AssertTrue(new HashSet<Guid> { ab.GUID, ba.GUID }.SetEquals(duplicateResult.Select(r => r.GUID)), "Duplicate GUIDs return a-b and b-a");

            await AssertEdgesAmongThrows<ArgumentOutOfRangeException>(
                () => ReadEdgesAmong(client, tenant.GUID, graph.GUID, new List<Guid> { nodes[0].GUID }, 0, cancellationToken), true, "maxResults 0 is rejected").ConfigureAwait(false);
            await AssertEdgesAmongThrows<ArgumentOutOfRangeException>(
                () => ReadEdgesAmong(client, tenant.GUID, graph.GUID, new List<Guid> { nodes[0].GUID }, EdgesAmongNodesRequest.MaximumMaxResults + 1, cancellationToken), true, "maxResults 100,001 is rejected").ConfigureAwait(false);

            List<Edge> atMax = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, nodes.Select(n => n.GUID).ToList(), EdgesAmongNodesRequest.MaximumMaxResults, cancellationToken).ConfigureAwait(false);
            AssertEqual(2, atMax.Count, "maxResults 100,000 is accepted");

            await AssertEdgesAmongThrows<ArgumentException>(
                () => ReadEdgesAmong(client, tenant.GUID, Guid.NewGuid(), new List<Guid> { nodes[0].GUID }, 10, cancellationToken), false, "An unknown graph is rejected").ConfigureAwait(false);

            EdgesAmongNodesRequest request = new EdgesAmongNodesRequest();
            AssertEqual(EdgesAmongNodesRequest.DefaultMaxResults, request.MaxResults, "Request MaxResults defaults to 10,000");
            AssertEqual(0, request.NodeGUIDs.Count, "Request NodeGUIDs defaults to an empty list");
            request.NodeGUIDs = null!;
            AssertNotNull(request.NodeGUIDs, "Setting NodeGUIDs to null stores an empty list");
            bool rejectedLow = false;
            bool rejectedHigh = false;
            try { request.MaxResults = 0; } catch (ArgumentOutOfRangeException) { rejectedLow = true; }
            try { request.MaxResults = EdgesAmongNodesRequest.MaximumMaxResults + 1; } catch (ArgumentOutOfRangeException) { rejectedHigh = true; }
            AssertTrue(rejectedLow, "Request MaxResults 0 is rejected");
            AssertTrue(rejectedHigh, "Request MaxResults 100,001 is rejected");
        }

        private static async Task RunEdgesAmongNodesMaxResults(LiteGraphClient client, CancellationToken cancellationToken)
        {
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "Edges Among Limit Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Edges Among Limit Graph" }, cancellationToken).ConfigureAwait(false);
            List<Node> nodes = await CreateEdgesAmongNodes(client, tenant.GUID, graph.GUID, 3, cancellationToken).ConfigureAwait(false);

            List<Edge> edges = new List<Edge>();
            for (int i = 0; i < 12; i++)
            {
                Node from = nodes[i % 3];
                Node to = nodes[(i + 1) % 3];
                edges.Add(new Edge { TenantGUID = tenant.GUID, GraphGUID = graph.GUID, From = from.GUID, To = to.GUID, Name = "edge-" + i });
            }

            await client.Edge.CreateMany(tenant.GUID, graph.GUID, edges, cancellationToken).ConfigureAwait(false);
            List<Guid> nodeGuids = nodes.Select(n => n.GUID).ToList();

            List<Edge> all = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, nodeGuids, EdgesAmongNodesRequest.DefaultMaxResults, cancellationToken).ConfigureAwait(false);
            AssertEqual(12, all.Count, "Every edge is returned under the default limit");
            AssertEdgesAmongOrdered(all, "Edges under the default limit");

            foreach (int limit in new int[] { 1, 5, 11, 12, 13 })
            {
                List<Edge> limited = await ReadEdgesAmong(client, tenant.GUID, graph.GUID, nodeGuids, limit, cancellationToken).ConfigureAwait(false);
                AssertEqual(Math.Min(limit, 12), limited.Count, "maxResults " + limit + " limits the edge count");
                AssertTrue(limited.Select(r => r.GUID).SequenceEqual(all.Take(limit).Select(r => r.GUID)), "maxResults " + limit + " returns the first edges in order");
            }
        }

        private static async Task RunEdgesAmongNodesTenantIsolation(LiteGraphClient client, CancellationToken cancellationToken)
        {
            TenantMetadata tenant1 = await client.Tenant.Create(new TenantMetadata { Name = "Edges Among Tenant 1" }, cancellationToken).ConfigureAwait(false);
            TenantMetadata tenant2 = await client.Tenant.Create(new TenantMetadata { Name = "Edges Among Tenant 2" }, cancellationToken).ConfigureAwait(false);
            Graph graph1 = await client.Graph.Create(new Graph { TenantGUID = tenant1.GUID, Name = "Graph 1" }, cancellationToken).ConfigureAwait(false);
            Graph graph1b = await client.Graph.Create(new Graph { TenantGUID = tenant1.GUID, Name = "Graph 1b" }, cancellationToken).ConfigureAwait(false);
            Graph graph2 = await client.Graph.Create(new Graph { TenantGUID = tenant2.GUID, Name = "Graph 2" }, cancellationToken).ConfigureAwait(false);

            List<Node> nodes1 = await CreateEdgesAmongNodes(client, tenant1.GUID, graph1.GUID, 2, cancellationToken).ConfigureAwait(false);
            List<Node> nodes1b = await CreateEdgesAmongNodes(client, tenant1.GUID, graph1b.GUID, 2, cancellationToken).ConfigureAwait(false);
            List<Node> nodes2 = await CreateEdgesAmongNodes(client, tenant2.GUID, graph2.GUID, 2, cancellationToken).ConfigureAwait(false);

            Edge e1 = await CreateEdgesAmongEdge(client, nodes1[0], nodes1[1], "graph1", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, nodes1b[0], nodes1b[1], "graph1b", cancellationToken).ConfigureAwait(false);
            await CreateEdgesAmongEdge(client, nodes2[0], nodes2[1], "graph2", cancellationToken).ConfigureAwait(false);

            List<Guid> otherGraph = nodes1b.Select(n => n.GUID).ToList();
            List<Edge> otherGraphResult = await ReadEdgesAmong(client, tenant1.GUID, graph1.GUID, otherGraph, 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(0, otherGraphResult.Count, "Node GUIDs from another graph in the same tenant never match");

            List<Guid> otherTenant = nodes2.Select(n => n.GUID).ToList();
            List<Edge> otherTenantResult = await ReadEdgesAmong(client, tenant1.GUID, graph1.GUID, otherTenant, 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(0, otherTenantResult.Count, "Node GUIDs from another tenant never match");

            List<Guid> mixed = nodes1.Concat(nodes1b).Concat(nodes2).Select(n => n.GUID).ToList();
            List<Edge> mixedResult = await ReadEdgesAmong(client, tenant1.GUID, graph1.GUID, mixed, 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(1, mixedResult.Count, "A mixed set returns only the edge in the requested tenant and graph");
            AssertEqual(e1.GUID, mixedResult[0].GUID, "The edge in graph 1");

            List<Edge> wrongTenant = await ReadEdgesAmong(client, tenant2.GUID, graph2.GUID, nodes1.Select(n => n.GUID).ToList(), 100, cancellationToken).ConfigureAwait(false);
            AssertEqual(0, wrongTenant.Count, "Tenant 2 cannot read tenant 1 edges by node GUID");

            // Graph validation must check the tenant even when the graph is cached from an earlier read in another tenant.
            bool crossTenantRejected = false;
            try
            {
                await ReadEdgesAmong(client, tenant2.GUID, graph1.GUID, nodes1.Select(n => n.GUID).ToList(), 100, cancellationToken).ConfigureAwait(false);
            }
            catch (ArgumentException)
            {
                crossTenantRejected = true;
            }

            AssertTrue(crossTenantRejected, "A graph GUID from another tenant is rejected even when the graph is cached");
        }

        private static async Task TestEdgesAmongNodesRest(CancellationToken cancellationToken)
        {
            await EnsureMcpEnvironmentAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                string endpoint = RequireEndpoint();
                EdgesAmongRestFixture fixture = await CreateEdgesAmongRestFixture(endpoint, "Edges Among REST Graph", cancellationToken).ConfigureAwait(false);
                string url = endpoint + "/v1.0/tenants/" + _DefaultTenantGuid + "/graphs/" + fixture.GraphGuid + "/edges/among";

                string body = "{\"NodeGUIDs\":[\"" + fixture.NodeGuids[0] + "\",\"" + fixture.NodeGuids[1] + "\",\"" + fixture.NodeGuids[2] + "\",\"" + fixture.NodeGuids[0] + "\"],\"MaxResults\":100}";
                HttpOutcome ok = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, body, cancellationToken).ConfigureAwait(false);
                AssertEqual(200, ok.Status, "Edges among returns 200 (body " + ok.Body + ")");

                using (JsonDocument document = JsonDocument.Parse(ok.Body))
                {
                    AssertEqual(JsonValueKind.Array, document.RootElement.ValueKind, "The response body is a JSON array of edges");
                    AssertEqual(3, document.RootElement.GetArrayLength(), "Three edges have both ends in {a, b, c}");
                    HashSet<string> nodeSet = new HashSet<string>(fixture.NodeGuids.Take(3), StringComparer.OrdinalIgnoreCase);
                    foreach (JsonElement edge in document.RootElement.EnumerateArray())
                    {
                        AssertTrue(edge.TryGetProperty("GUID", out _), "Each edge has a GUID");
                        AssertTrue(nodeSet.Contains(edge.GetProperty("From").GetString() ?? ""), "Each edge starts in the set");
                        AssertTrue(nodeSet.Contains(edge.GetProperty("To").GetString() ?? ""), "Each edge ends in the set");
                    }
                }

                HttpOutcome limited = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[\"" + fixture.NodeGuids[0] + "\",\"" + fixture.NodeGuids[1] + "\",\"" + fixture.NodeGuids[2] + "\"],\"MaxResults\":2}", cancellationToken).ConfigureAwait(false);
                AssertEqual(200, limited.Status, "Edges among with MaxResults 2 returns 200");
                using (JsonDocument document = JsonDocument.Parse(limited.Body))
                {
                    AssertEqual(2, document.RootElement.GetArrayLength(), "MaxResults limits the response");
                }

                HttpOutcome defaulted = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[\"" + fixture.NodeGuids[3] + "\"]}", cancellationToken).ConfigureAwait(false);
                AssertEqual(200, defaulted.Status, "MaxResults is optional");
                AssertEqual("[]", defaulted.Body.Trim(), "A node with no edges inside the set returns an empty array");

                HttpOutcome empty = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[]}", cancellationToken).ConfigureAwait(false);
                AssertEqual(400, empty.Status, "An empty node list returns 400 (body " + empty.Body + ")");
                AssertTrue(empty.Body.Contains("node GUID", StringComparison.OrdinalIgnoreCase), "The 400 body carries the validation message");

                HttpOutcome noBody = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, null, cancellationToken).ConfigureAwait(false);
                AssertEqual(400, noBody.Status, "A missing body returns 400");

                HttpOutcome zero = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[\"" + fixture.NodeGuids[0] + "\"],\"MaxResults\":0}", cancellationToken).ConfigureAwait(false);
                AssertEqual(400, zero.Status, "MaxResults 0 returns 400");

                HttpOutcome tooHigh = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[\"" + fixture.NodeGuids[0] + "\"],\"MaxResults\":100001}", cancellationToken).ConfigureAwait(false);
                AssertEqual(400, tooHigh.Status, "MaxResults 100,001 returns 400");

                string tooMany = String.Join(",", Enumerable.Range(0, EdgesAmongNodesRequest.MaximumNodeGuids + 1).Select(i => "\"" + Guid.NewGuid() + "\""));
                HttpOutcome tooManyOutcome = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[" + tooMany + "]}", cancellationToken).ConfigureAwait(false);
                AssertEqual(400, tooManyOutcome.Status, "1,001 node GUIDs return 400");

                HttpOutcome malformed = await AuthRestAsync(HttpMethod.Post, url, _AdminBearerToken, "{\"NodeGUIDs\":[\"not-a-guid\"]}", cancellationToken).ConfigureAwait(false);
                AssertEqual(400, malformed.Status, "A malformed GUID returns 400");

                HttpOutcome unauthenticated = await AuthRestAsync(HttpMethod.Post, url, null, body, cancellationToken).ConfigureAwait(false);
                AssertEqual(401, unauthenticated.Status, "No credentials returns 401");
            }
            finally
            {
                await CleanupMcpServer().ConfigureAwait(false);
            }
        }

        private static async Task TestEdgesAmongNodesMcp(CancellationToken cancellationToken)
        {
            await EnsureMcpEnvironmentAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                string endpoint = RequireEndpoint();
                EdgesAmongRestFixture fixture = await CreateEdgesAmongRestFixture(endpoint, "Edges Among MCP Graph", cancellationToken).ConfigureAwait(false);

                Dictionary<string, object> arguments = new Dictionary<string, object>
                {
                    { "tenantGuid", _DefaultTenantGuid },
                    { "graphGuid", fixture.GraphGuid },
                    { "nodeGuids", new List<string> { fixture.NodeGuids[0], fixture.NodeGuids[1], fixture.NodeGuids[2] } }
                };

                string result = await CallMcpToolAsync<string>("edge_among", arguments, 0, cancellationToken).ConfigureAwait(false);
                List<Edge>? edges = _McpSerializer.DeserializeJson<List<Edge>>(result);
                AssertNotNull(edges, "edge_among returns an edge array");
                AssertEqual(3, edges!.Count, "edge_among returns the three edges among {a, b, c}");

                arguments["maxResults"] = 1;
                string limitedResult = await CallMcpToolAsync<string>("edge_among", arguments, 0, cancellationToken).ConfigureAwait(false);
                List<Edge>? limited = _McpSerializer.DeserializeJson<List<Edge>>(limitedResult);
                AssertEqual(1, limited!.Count, "edge_among honors maxResults");
                AssertEqual(edges[0].GUID, limited[0].GUID, "edge_among with maxResults 1 returns the first edge in order");

                Dictionary<string, object> empty = new Dictionary<string, object>
                {
                    { "tenantGuid", _DefaultTenantGuid },
                    { "graphGuid", fixture.GraphGuid },
                    { "nodeGuids", new List<string>() }
                };

                bool rejected = false;
                try
                {
                    await CallMcpToolAsync<string>("edge_among", empty, 0, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    rejected = true;
                }

                AssertTrue(rejected, "edge_among rejects an empty node list");
            }
            finally
            {
                await CleanupMcpServer().ConfigureAwait(false);
            }
        }

        #endregion

        #region EdgesAmongNodes-Helpers

        private static async Task<List<Node>> CreateEdgesAmongNodes(LiteGraphClient client, Guid tenantGuid, Guid graphGuid, int count, CancellationToken cancellationToken)
        {
            List<Node> created = new List<Node>();
            for (int i = 0; i < count; i++)
            {
                Node node = await client.Node.Create(new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "node-" + (char)('a' + i) }, cancellationToken).ConfigureAwait(false);
                created.Add(node);
            }

            return created;
        }

        private static async Task<Edge> CreateEdgesAmongEdge(LiteGraphClient client, Node from, Node to, string name, CancellationToken cancellationToken)
        {
            return await client.Edge.Create(new Edge
            {
                TenantGUID = from.TenantGUID,
                GraphGUID = from.GraphGUID,
                From = from.GUID,
                To = to.GUID,
                Name = name,
                Data = "edge data " + name
            }, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<List<Edge>> ReadEdgesAmong(LiteGraphClient client, Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, int maxResults, CancellationToken cancellationToken)
        {
            List<Edge> result = new List<Edge>();
            await foreach (Edge edge in client.Edge.ReadEdgesAmongNodes(tenantGuid, graphGuid, nodeGuids, maxResults, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                result.Add(edge);
            }

            return result;
        }

        private static void AssertEdgesAmongOrdered(List<Edge> edges, string description)
        {
            for (int i = 1; i < edges.Count; i++)
            {
                Edge previous = edges[i - 1];
                Edge current = edges[i];
                int byCreated = previous.CreatedUtc.CompareTo(current.CreatedUtc);
                bool ordered = byCreated < 0
                    || (byCreated == 0 && String.CompareOrdinal(previous.GUID.ToString(), current.GUID.ToString()) < 0);
                AssertTrue(ordered, description + " are ordered by creation time then GUID (position " + i + ")");
            }
        }

        private static async Task AssertEdgesAmongThrows<TException>(Func<Task> action, bool exactType, string message) where TException : Exception
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (TException ex)
            {
                if (exactType && ex.GetType() != typeof(TException))
                    throw new InvalidOperationException(message + ": expected " + typeof(TException).Name + " but caught " + ex.GetType().Name + ".");
                if (!exactType && ex is ArgumentOutOfRangeException)
                    throw new InvalidOperationException(message + ": expected ArgumentException but caught ArgumentOutOfRangeException.");
                return;
            }

            throw new InvalidOperationException(message + ": no " + typeof(TException).Name + " was thrown.");
        }

        private static async Task<EdgesAmongRestFixture> CreateEdgesAmongRestFixture(string endpoint, string graphName, CancellationToken cancellationToken)
        {
            string tenantUrl = endpoint + "/v1.0/tenants/" + _DefaultTenantGuid;
            HttpOutcome graph = await AuthRestAsync(HttpMethod.Put, tenantUrl + "/graphs", _AdminBearerToken, "{\"Name\":\"" + graphName + "\"}", cancellationToken).ConfigureAwait(false);
            AssertTrue(IsSuccess(graph.Status), "Created graph (status " + graph.Status + " body " + graph.Body + ")");

            EdgesAmongRestFixture fixture = new EdgesAmongRestFixture();
            fixture.GraphGuid = ExtractGuid(graph.Body);
            string graphUrl = tenantUrl + "/graphs/" + fixture.GraphGuid;

            for (int i = 0; i < 4; i++)
            {
                HttpOutcome node = await AuthRestAsync(HttpMethod.Put, graphUrl + "/nodes", _AdminBearerToken, "{\"Name\":\"node-" + i + "\"}", cancellationToken).ConfigureAwait(false);
                AssertTrue(IsSuccess(node.Status), "Created node " + i + " (status " + node.Status + ")");
                fixture.NodeGuids.Add(ExtractGuid(node.Body));
            }

            int[,] pairs = new int[,] { { 0, 1 }, { 1, 2 }, { 2, 2 }, { 0, 3 }, { 3, 1 } };
            for (int i = 0; i < pairs.GetLength(0); i++)
            {
                string edgeBody = "{\"Name\":\"edge-" + i + "\",\"From\":\"" + fixture.NodeGuids[pairs[i, 0]] + "\",\"To\":\"" + fixture.NodeGuids[pairs[i, 1]] + "\"}";
                HttpOutcome edge = await AuthRestAsync(HttpMethod.Put, graphUrl + "/edges", _AdminBearerToken, edgeBody, cancellationToken).ConfigureAwait(false);
                AssertTrue(IsSuccess(edge.Status), "Created edge " + i + " (status " + edge.Status + " body " + edge.Body + ")");
            }

            return fixture;
        }

        private sealed class EdgesAmongRestFixture
        {
            public string GraphGuid { get; set; } = String.Empty;
            public List<string> NodeGuids { get; set; } = new List<string>();
        }

        #endregion
    }
}
