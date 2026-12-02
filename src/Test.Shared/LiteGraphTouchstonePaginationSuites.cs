namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.GraphRepositories;
    using LiteGraph.GraphRepositories.Postgresql;
    using LiteGraph.GraphRepositories.Sqlite;
    using Microsoft.Data.Sqlite;
    using Npgsql;
    using Touchstone.Core;

    /// <summary>
    /// Paged reads (v10.3.3, issue #40): ReadAllInTenant, ReadAllInGraph, and the unfiltered ReadMany paths continue each
    /// page after the last row of the previous one (keyset) instead of using OFFSET, and (tenantguid[, graphguid],
    /// createdutc, guid) indexes let the database read pages in creation order without sorting.
    /// Before 10.3.3 every page sorted all of the graph's rows and skipped the earlier ones, so a full read took time
    /// proportional to the square of the row count, and rows deleted during a read shifted later rows out of it.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region Pagination-Cases

        private const int _PaginationSmallBatch = 13;
        private const int _PaginationLargeBatch = 100000;
        private const int _PaginationGraphNodes = 230;
        private const int _PaginationGraphEdges = 120;
        private const int _PaginationOtherGraphNodes = 15;
        private const int _PaginationDeleteNodes = 60;
        private const int _PaginationDeleteBatch = 10;
        private const int _PaginationScalingSmallNodes = 4000;
        private const int _PaginationScalingLargeNodes = 16000;

        private static TestSuiteDescriptor CreatePaginationSuite()
        {
            bool skipPg = ShouldSkipProviderSuite(PostgresqlTestConnectionStringEnvironmentVariable);
            string pgReason = ProviderSuiteSkipReason("PostgreSQL paged reads", PostgresqlTestConnectionStringEnvironmentVariable);

            return new TestSuiteDescriptor(
                suiteId: "Pagination",
                displayName: "Paged reads (keyset continuation and enumeration order indexes)",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "PagesMatchSingleRead.Sqlite",
                        displayName: "SQLite paged reads return the same rows in the same order as a single-page read, with and without skip",
                        executeAsync: ct => RunPaginationSqlite("pages", RunPaginationPagesMatchSingleRead, ct)),
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "PagesMatchSingleRead.Postgresql",
                        displayName: "PostgreSQL paged reads return the same rows in the same order as a single-page read, with and without skip",
                        executeAsync: ct => RunPaginationPostgresql("litegraph_pagination_pages_", RunPaginationPagesMatchSingleRead, ct),
                        skip: skipPg,
                        skipReason: pgReason),
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "DeleteDuringRead.Sqlite",
                        displayName: "SQLite ReadAllInGraph returns every remaining node when earlier nodes are deleted during the read",
                        executeAsync: ct => RunPaginationSqlite("delete", RunPaginationDeleteDuringRead, ct)),
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "DeleteDuringRead.Postgresql",
                        displayName: "PostgreSQL ReadAllInGraph returns every remaining node when earlier nodes are deleted during the read",
                        executeAsync: ct => RunPaginationPostgresql("litegraph_pagination_delete_", RunPaginationDeleteDuringRead, ct),
                        skip: skipPg,
                        skipReason: pgReason),
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "IndexPlans.Sqlite",
                        displayName: "SQLite page queries in creation order use an index and no temporary sort, and continue without OFFSET",
                        executeAsync: ct => RunPaginationSqlite("plans", RunPaginationIndexPlans, ct)),
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "IndexPlans.Postgresql",
                        displayName: "PostgreSQL page queries in creation order use an index and no sort, continue without OFFSET, and migration 5 is recorded",
                        executeAsync: ct => RunPaginationPostgresql("litegraph_pagination_plans_", RunPaginationIndexPlans, ct),
                        skip: skipPg,
                        skipReason: pgReason),
                    new TestCaseDescriptor(
                        suiteId: "Pagination",
                        caseId: "FullReadScaling.Sqlite",
                        displayName: "SQLite ReadAllInGraph of 16,000 nodes takes about four times as long as 4,000 nodes, not sixteen",
                        executeAsync: ct => RunPaginationSqlite("scaling", RunPaginationFullReadScaling, ct))
                });
        }

        private static async Task RunPaginationSqlite(string suffix, Func<PaginationContext, CancellationToken, Task> run, CancellationToken cancellationToken)
        {
            string filename = "test-pagination-" + suffix + ".db";
            DeleteFileIfExists(filename);

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings { Filename = filename }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = false }, null, false))
                {
                    client.InitializeRepository();
                    await run(new PaginationContext("SQLite", repo, client, filename, null, null), cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                DeleteFileIfExists(filename);
            }
        }

        private static async Task RunPaginationPostgresql(string schemaPrefix, Func<PaginationContext, CancellationToken, Task> run, CancellationToken cancellationToken)
        {
            string? connectionString = Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable);
            if (String.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("PostgreSQL paged read tests require " + PostgresqlTestConnectionStringEnvironmentVariable + ".");

            string schema = schemaPrefix + Guid.NewGuid().ToString("N");

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings
                {
                    Type = DatabaseTypeEnum.Postgresql,
                    ConnectionString = connectionString,
                    Schema = schema
                }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = false }, null, false))
                {
                    repo.InitializeRepository();
                    await run(new PaginationContext("PostgreSQL", repo, client, null, connectionString, schema), cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                await DropPostgresqlSchemaAsync(connectionString, schema, cancellationToken).ConfigureAwait(false);
            }
        }

        private static async Task RunPaginationPagesMatchSingleRead(PaginationContext context, CancellationToken cancellationToken)
        {
            PaginationFixture fixture = await CreatePaginationFixture(context, cancellationToken).ConfigureAwait(false);
            LiteGraphClient client = context.Client;
            Guid t = fixture.TenantGUID;
            Guid g = fixture.GraphGUID;

            int graphNodes = _PaginationGraphNodes;
            int tenantNodes = _PaginationGraphNodes + _PaginationOtherGraphNodes;

            List<PaginationRead> reads = new List<PaginationRead>
            {
                new PaginationRead("Graph.ReadAllInTenant", 2, (o, s, ct) => PaginationCollect(client.Graph.ReadAllInTenant(t, o, s, token: ct), x => x.GUID, ct)),
                new PaginationRead("Node.ReadAllInTenant", tenantNodes, (o, s, ct) => PaginationCollect(client.Node.ReadAllInTenant(t, o, s, token: ct), x => x.GUID, ct)),
                new PaginationRead("Node.ReadAllInGraph", graphNodes, (o, s, ct) => PaginationCollect(client.Node.ReadAllInGraph(t, g, o, s, token: ct), x => x.GUID, ct)),
                new PaginationRead("Edge.ReadAllInTenant", _PaginationGraphEdges, (o, s, ct) => PaginationCollect(client.Edge.ReadAllInTenant(t, o, s, token: ct), x => x.GUID, ct)),
                new PaginationRead("Edge.ReadAllInGraph", _PaginationGraphEdges, (o, s, ct) => PaginationCollect(client.Edge.ReadAllInGraph(t, g, o, s, token: ct), x => x.GUID, ct)),
                new PaginationRead("Label.ReadAllInTenant", tenantNodes, (o, s, ct) => PaginationCollect(client.Label.ReadAllInTenant(t, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Label.ReadAllInGraph", graphNodes, (o, s, ct) => PaginationCollect(client.Label.ReadAllInGraph(t, g, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Label.ReadMany(tenant)", tenantNodes, (o, s, ct) => PaginationCollect(client.Label.ReadMany(t, null, null, null, null, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Label.ReadMany(graph)", graphNodes, (o, s, ct) => PaginationCollect(client.Label.ReadMany(t, g, null, null, null, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Tag.ReadAllInTenant", tenantNodes, (o, s, ct) => PaginationCollect(client.Tag.ReadAllInTenant(t, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Tag.ReadAllInGraph", graphNodes, (o, s, ct) => PaginationCollect(client.Tag.ReadAllInGraph(t, g, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Tag.ReadMany(graph)", graphNodes, (o, s, ct) => PaginationCollect(client.Tag.ReadMany(t, g, null, null, null, null, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Vector.ReadAllInTenant", tenantNodes, (o, s, ct) => PaginationCollect(client.Vector.ReadAllInTenant(t, o, s, ct), x => x.GUID, ct)),
                new PaginationRead("Vector.ReadAllInGraph", graphNodes, (o, s, ct) => PaginationCollect(client.Vector.ReadAllInGraph(t, g, o, s, ct), x => x.GUID, ct))
            };

            EnumerationOrderEnum[] orders = new EnumerationOrderEnum[]
            {
                EnumerationOrderEnum.CreatedAscending,
                EnumerationOrderEnum.CreatedDescending,
                EnumerationOrderEnum.GuidAscending,
                EnumerationOrderEnum.GuidDescending
            };

            foreach (PaginationRead read in reads)
            {
                foreach (EnumerationOrderEnum order in orders)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string label = context.ProviderName + " " + read.Name + " " + order;

                    SetPaginationBatchSize(context.Repo, _PaginationLargeBatch);
                    List<Guid> reference = await read.Run(order, 0, cancellationToken).ConfigureAwait(false);
                    AssertEqual(read.ExpectedCount, reference.Count, label + " single-page read returns every row");
                    AssertEqual(reference.Count, reference.Distinct().Count(), label + " single-page read has no duplicates");

                    SetPaginationBatchSize(context.Repo, _PaginationSmallBatch);
                    List<Guid> paged = await read.Run(order, 0, cancellationToken).ConfigureAwait(false);
                    AssertPaginationSequence(reference, paged, label + " in pages of " + _PaginationSmallBatch);

                    int skip = Math.Min(29, reference.Count);
                    List<Guid> skipped = await read.Run(order, skip, cancellationToken).ConfigureAwait(false);
                    AssertPaginationSequence(reference.Skip(skip).ToList(), skipped, label + " in pages of " + _PaginationSmallBatch + " with skip " + skip);
                }
            }

            // Orders without keyset continuation keep using OFFSET and must be unchanged.
            SetPaginationBatchSize(context.Repo, _PaginationLargeBatch);
            List<Guid> byName = await PaginationCollect(client.Node.ReadAllInGraph(t, g, EnumerationOrderEnum.NameAscending, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
            SetPaginationBatchSize(context.Repo, _PaginationSmallBatch);
            List<Guid> byNamePaged = await PaginationCollect(client.Node.ReadAllInGraph(t, g, EnumerationOrderEnum.NameAscending, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
            AssertPaginationSequence(byName, byNamePaged, context.ProviderName + " Node.ReadAllInGraph NameAscending (OFFSET paging)");
        }

        private static async Task RunPaginationDeleteDuringRead(PaginationContext context, CancellationToken cancellationToken)
        {
            LiteGraphClient client = context.Client;
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = context.ProviderName + " Pagination Delete Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = context.ProviderName + " Pagination Delete Graph" }, cancellationToken).ConfigureAwait(false);

            DateTime start = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
            List<Node> nodes = new List<Node>();
            for (int i = 0; i < _PaginationDeleteNodes; i++)
            {
                nodes.Add(new Node { TenantGUID = tenant.GUID, GraphGUID = graph.GUID, Name = "delete-" + i, CreatedUtc = start.AddSeconds(i), LastUpdateUtc = start });
            }

            List<Node> created = await client.Node.CreateMany(tenant.GUID, graph.GUID, nodes, cancellationToken).ConfigureAwait(false);
            HashSet<Guid> all = created.Select(n => n.GUID).ToHashSet();

            SetPaginationBatchSize(context.Repo, _PaginationDeleteBatch);
            List<Guid> observed = new List<Guid>();
            List<Guid> firstPage = new List<Guid>();
            await foreach (Node node in client.Node.ReadAllInGraph(tenant.GUID, graph.GUID, EnumerationOrderEnum.CreatedAscending, token: cancellationToken).ConfigureAwait(false))
            {
                observed.Add(node.GUID);
                if (observed.Count <= _PaginationDeleteBatch) firstPage.Add(node.GUID);

                // The first page has been read; remove it before the next page is requested. With OFFSET the next page
                // started ten rows into the remaining nodes and silently skipped them.
                if (observed.Count == _PaginationDeleteBatch)
                    await client.Node.DeleteMany(tenant.GUID, graph.GUID, firstPage, cancellationToken).ConfigureAwait(false);
            }

            AssertEachExactlyOnce(all, observed, context.ProviderName + " Node.ReadAllInGraph with the first page deleted during the read");
        }

        private static async Task RunPaginationIndexPlans(PaginationContext context, CancellationToken cancellationToken)
        {
            PaginationFixture fixture = await CreatePaginationFixture(context, cancellationToken).ConfigureAwait(false);
            LiteGraphClient client = context.Client;
            Guid t = fixture.TenantGUID;
            Guid g = fixture.GraphGUID;

            List<string> queries = new List<string>();
            LoggingSettings logging = context.Repo.Logging;
            Action<SeverityEnum, string> previousLogger = logging.Logger;
            bool previousEnable = logging.Enable;
            bool previousLogQueries = logging.LogQueries;
            int previousSeverity = logging.MinimumSeverity;

            SetPaginationBatchSize(context.Repo, _PaginationSmallBatch);
            try
            {
                logging.Enable = true;
                logging.MinimumSeverity = 0;
                logging.LogQueries = true;
                logging.Logger = (sev, msg) =>
                {
                    int at = msg.IndexOf("query: ", StringComparison.Ordinal);
                    if (at < 0) return;
                    string query = msg.Substring(at + 7);
                    if (query.StartsWith("SELECT * FROM", StringComparison.OrdinalIgnoreCase) && query.Contains("LIMIT", StringComparison.Ordinal))
                    {
                        lock (queries) queries.Add(query);
                    }
                };

                foreach (EnumerationOrderEnum order in new EnumerationOrderEnum[] { EnumerationOrderEnum.CreatedAscending, EnumerationOrderEnum.CreatedDescending })
                {
                    await PaginationCollect(client.Graph.ReadAllInTenant(t, order, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Node.ReadAllInTenant(t, order, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Node.ReadAllInGraph(t, g, order, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Edge.ReadAllInTenant(t, order, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Edge.ReadAllInGraph(t, g, order, token: cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Label.ReadAllInTenant(t, order, 0, cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Label.ReadAllInGraph(t, g, order, 0, cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Tag.ReadAllInTenant(t, order, 0, cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Tag.ReadAllInGraph(t, g, order, 0, cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Vector.ReadAllInTenant(t, order, 0, cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                    await PaginationCollect(client.Vector.ReadAllInGraph(t, g, order, 0, cancellationToken), x => x.GUID, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                logging.Logger = previousLogger;
                logging.Enable = previousEnable;
                logging.LogQueries = previousLogQueries;
                logging.MinimumSeverity = previousSeverity;
            }

            string[] tables = new string[] { "graphs", "nodes", "edges", "labels", "tags", "vectors" };
            foreach (string table in tables)
            {
                List<string> tableQueries = queries.Where(q => PaginationQueryTable(q) == table).ToList();
                AssertTrue(tableQueries.Count > 0, context.ProviderName + " captured page queries for " + table);

                List<string> continuations = tableQueries.Where(q => q.Contains("createdutc >= ", StringComparison.Ordinal) || q.Contains("createdutc <= ", StringComparison.Ordinal)).ToList();
                if (table != "graphs")
                    AssertTrue(continuations.Count > 0, context.ProviderName + " " + table + " pages after the first continue from the previous page's last row");

                foreach (string q in continuations)
                    AssertTrue(!q.Contains(" OFFSET ", StringComparison.Ordinal), context.ProviderName + " " + table + " continuation page uses no OFFSET: " + q);
            }

            foreach (string query in queries.Distinct())
            {
                cancellationToken.ThrowIfCancellationRequested();
                string plan = context.ConnectionString == null
                    ? PaginationSqlitePlan(context.Filename!, query)
                    : await PaginationPostgresqlPlanAsync(context.ConnectionString, query, cancellationToken).ConfigureAwait(false);

                if (context.ConnectionString == null)
                {
                    AssertTrue(!plan.Contains("TEMP B-TREE", StringComparison.Ordinal), "SQLite page query sorts no rows. Plan: " + plan + " Query: " + query);
                    AssertTrue(plan.Contains("createdutc_guid", StringComparison.Ordinal), "SQLite page query uses a createdutc, guid index. Plan: " + plan + " Query: " + query);
                }
                else
                {
                    AssertTrue(!plan.Contains("Sort", StringComparison.Ordinal), "PostgreSQL page query sorts no rows. Plan: " + plan + " Query: " + query);
                    AssertTrue(plan.Contains("createdutc_guid", StringComparison.Ordinal), "PostgreSQL page query uses a createdutc, guid index. Plan: " + plan + " Query: " + query);
                }
            }

            if (context.ConnectionString != null)
            {
                string? migration = await PaginationPgScalarAsync(context.ConnectionString, "SELECT COUNT(*) FROM \"" + context.Schema + "\".schemamigrations WHERE version = 5;", cancellationToken).ConfigureAwait(false);
                AssertEqual("1", migration, "Migration 5 is recorded once");
                string? indexes = await PaginationPgScalarAsync(context.ConnectionString, "SELECT COUNT(*) FROM pg_indexes WHERE schemaname = '" + context.Schema + "' AND indexname LIKE '%\\_createdutc\\_guid';", cancellationToken).ConfigureAwait(false);
                AssertEqual("11", indexes, "Migration 5 created eleven enumeration order indexes");

                // A second start finds migration 5 recorded and leaves the indexes alone.
                context.Repo.InitializeRepository();
                migration = await PaginationPgScalarAsync(context.ConnectionString, "SELECT COUNT(*) FROM \"" + context.Schema + "\".schemamigrations WHERE version = 5;", cancellationToken).ConfigureAwait(false);
                AssertEqual("1", migration, "Migration 5 is still recorded once after a second start");
            }
        }

        private static async Task RunPaginationFullReadScaling(PaginationContext context, CancellationToken cancellationToken)
        {
            LiteGraphClient client = context.Client;
            string payload = new string('x', 1000);
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "Pagination Scaling Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph small = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Pagination Scaling Small" }, cancellationToken).ConfigureAwait(false);
            Graph large = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Pagination Scaling Large" }, cancellationToken).ConfigureAwait(false);

            await CreatePaginationPayloadNodes(client, tenant.GUID, small.GUID, _PaginationScalingSmallNodes, payload, cancellationToken).ConfigureAwait(false);
            await CreatePaginationPayloadNodes(client, tenant.GUID, large.GUID, _PaginationScalingLargeNodes, payload, cancellationToken).ConfigureAwait(false);

            SetPaginationBatchSize(context.Repo, 100);

            // Warm up, then take the best of three reads of each graph to keep timer noise out of the ratio.
            await TimePaginationFullRead(client, tenant.GUID, small.GUID, _PaginationScalingSmallNodes, cancellationToken).ConfigureAwait(false);
            double smallMs = Double.MaxValue;
            double largeMs = Double.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                smallMs = Math.Min(smallMs, await TimePaginationFullRead(client, tenant.GUID, small.GUID, _PaginationScalingSmallNodes, cancellationToken).ConfigureAwait(false));
                largeMs = Math.Min(largeMs, await TimePaginationFullRead(client, tenant.GUID, large.GUID, _PaginationScalingLargeNodes, cancellationToken).ConfigureAwait(false));
            }

            // Four times the rows: a linear read takes about four times as long; before 10.3.3 it took sixteen times or more
            // (every page sorted the whole graph). The bound leaves room for noise and a deeper index.
            double ratio = largeMs / Math.Max(smallMs, 1);
            if (ratio > 8)
            {
                throw new InvalidOperationException(
                    "SQLite ReadAllInGraph took " + largeMs.ToString("F0") + " ms for " + _PaginationScalingLargeNodes + " nodes and "
                    + smallMs.ToString("F0") + " ms for " + _PaginationScalingSmallNodes + " nodes (ratio " + ratio.ToString("F1")
                    + "); a linear read is about 4, the limit is 8.");
            }
        }

        private static async Task<double> TimePaginationFullRead(LiteGraphClient client, Guid tenantGuid, Guid graphGuid, int expected, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            int count = 0;
            await foreach (Node node in client.Node.ReadAllInGraph(tenantGuid, graphGuid, EnumerationOrderEnum.CreatedAscending, includeData: true, token: cancellationToken).ConfigureAwait(false))
                count++;
            stopwatch.Stop();
            AssertEqual(expected, count, "Full read returns every node");
            return stopwatch.Elapsed.TotalMilliseconds;
        }

        private static async Task CreatePaginationPayloadNodes(LiteGraphClient client, Guid tenantGuid, Guid graphGuid, int count, string payload, CancellationToken cancellationToken)
        {
            for (int start = 0; start < count; start += 1000)
            {
                int n = Math.Min(1000, count - start);
                List<Node> batch = Enumerable.Range(start, n)
                    .Select(i => new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "node-" + i, Data = payload })
                    .ToList();
                await client.Node.CreateMany(tenantGuid, graphGuid, batch, cancellationToken).ConfigureAwait(false);
            }
        }

        private static async Task<PaginationFixture> CreatePaginationFixture(PaginationContext context, CancellationToken cancellationToken)
        {
            LiteGraphClient client = context.Client;
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = context.ProviderName + " Pagination Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = context.ProviderName + " Pagination Graph" }, cancellationToken).ConfigureAwait(false);
            Graph other = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = context.ProviderName + " Pagination Other Graph" }, cancellationToken).ConfigureAwait(false);

            // Rows cycle through 7 creation times one microsecond apart, so tied groups (about 33 rows) straddle the
            // 13-row pages; continuation must break ties by GUID exactly as the ORDER BY does.
            DateTime tied = new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);
            List<Node> nodes = new List<Node>();
            for (int i = 0; i < _PaginationGraphNodes; i++)
                nodes.Add(CreatePaginationNode(tenant.GUID, graph.GUID, i, tied.AddTicks((i % 7) * 10)));

            List<Node> created = await client.Node.CreateMany(tenant.GUID, graph.GUID, nodes, cancellationToken).ConfigureAwait(false);

            List<Node> otherNodes = new List<Node>();
            for (int i = 0; i < _PaginationOtherGraphNodes; i++)
                otherNodes.Add(CreatePaginationNode(tenant.GUID, other.GUID, i, tied.AddTicks((i % 7) * 10)));

            await client.Node.CreateMany(tenant.GUID, other.GUID, otherNodes, cancellationToken).ConfigureAwait(false);

            List<Edge> edges = new List<Edge>();
            for (int i = 0; i < _PaginationGraphEdges; i++)
            {
                edges.Add(new Edge
                {
                    TenantGUID = tenant.GUID,
                    GraphGUID = graph.GUID,
                    Name = "edge-" + i,
                    From = created[i].GUID,
                    To = created[i + 1].GUID,
                    CreatedUtc = tied.AddTicks((i % 7) * 10),
                    LastUpdateUtc = tied
                });
            }

            await client.Edge.CreateMany(tenant.GUID, graph.GUID, edges, cancellationToken).ConfigureAwait(false);

            return new PaginationFixture { TenantGUID = tenant.GUID, GraphGUID = graph.GUID };
        }

        private static Node CreatePaginationNode(Guid tenantGuid, Guid graphGuid, int i, DateTime createdUtc)
        {
            NameValueCollection tags = new NameValueCollection();
            tags.Add("k", "v" + (i % 5));

            return new Node
            {
                TenantGUID = tenantGuid,
                GraphGUID = graphGuid,
                Name = "page-" + (i % 3),
                Labels = new List<string> { "Paged" },
                Tags = tags,
                Vectors = new List<VectorMetadata>
                {
                    new VectorMetadata
                    {
                        TenantGUID = tenantGuid,
                        GraphGUID = graphGuid,
                        Model = "test",
                        Dimensionality = 4,
                        Content = "v" + i,
                        Vectors = new List<float> { i, 1, 2, 3 }
                    }
                },
                CreatedUtc = createdUtc,
                LastUpdateUtc = createdUtc
            };
        }

        private static void SetPaginationBatchSize(GraphRepositoryBase repo, int size)
        {
            if (repo is SqliteGraphRepository sqlite) sqlite.SelectBatchSize = size;
            else if (repo is PostgresqlGraphRepository postgresql) postgresql.SelectBatchSize = size;
            else throw new InvalidOperationException("Unexpected repository type " + repo.GetType().Name + ".");
        }

        private static async Task<List<Guid>> PaginationCollect<T>(IAsyncEnumerable<T> source, Func<T, Guid> id, CancellationToken cancellationToken)
        {
            List<Guid> ret = new List<Guid>();
            await foreach (T item in source.WithCancellation(cancellationToken).ConfigureAwait(false))
                ret.Add(id(item));
            return ret;
        }

        private static void AssertPaginationSequence(List<Guid> expected, List<Guid> actual, string description)
        {
            if (expected.Count != actual.Count)
                throw new InvalidOperationException(description + ": expected " + expected.Count + " rows, got " + actual.Count + ".");

            for (int i = 0; i < expected.Count; i++)
            {
                if (expected[i] != actual[i])
                    throw new InvalidOperationException(description + ": row " + i + " is " + actual[i] + ", expected " + expected[i] + ".");
            }
        }

        private static string PaginationQueryTable(string query)
        {
            foreach (string table in new string[] { "graphs", "nodes", "edges", "labels", "tags", "vectors" })
            {
                if (query.Contains("FROM '" + table + "'", StringComparison.Ordinal)
                    || query.Contains("\"." + "\"" + table + "\"", StringComparison.Ordinal)
                    || query.Contains("." + table + " ", StringComparison.Ordinal))
                    return table;
            }

            return String.Empty;
        }

        private static string PaginationSqlitePlan(string filename, string query)
        {
            using (SqliteConnection connection = new SqliteConnection("Data Source=" + filename + ";Pooling=false"))
            {
                connection.Open();
                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText = "EXPLAIN QUERY PLAN " + query.TrimEnd().TrimEnd(';');
                    using (SqliteDataReader reader = command.ExecuteReader())
                    {
                        List<string> steps = new List<string>();
                        while (reader.Read()) steps.Add(reader.GetString(3));
                        return String.Join(" | ", steps);
                    }
                }
            }
        }

        private static async Task<string> PaginationPostgresqlPlanAsync(string connectionString, string query, CancellationToken cancellationToken)
        {
            await using (NpgsqlConnection connection = new NpgsqlConnection(connectionString))
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                // The test tables are tiny, where a sort is cheaper than an index scan; with sorting disabled the planner
                // still sorts when no index provides the order, so a Sort node means the index is missing or unusable.
                await using (NpgsqlCommand setting = new NpgsqlCommand("SET enable_sort = off;", connection))
                    await setting.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                await using (NpgsqlCommand command = new NpgsqlCommand("EXPLAIN " + query.TrimEnd().TrimEnd(';'), connection))
                await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                {
                    List<string> lines = new List<string>();
                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) lines.Add(reader.GetString(0).Trim());
                    return String.Join(" | ", lines);
                }
            }
        }

        private static async Task<string?> PaginationPgScalarAsync(string connectionString, string sql, CancellationToken cancellationToken)
        {
            await using (NpgsqlConnection connection = new NpgsqlConnection(connectionString))
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                await using (NpgsqlCommand command = new NpgsqlCommand(sql, connection))
                {
                    object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                    return result == null || result == DBNull.Value ? null : Convert.ToString(result, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
        }

        #endregion
    }
}
