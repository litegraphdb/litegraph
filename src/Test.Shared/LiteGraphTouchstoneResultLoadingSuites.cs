namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.GraphRepositories;
    using Touchstone.Core;

    /// <summary>
    /// Loading query results (v10.3.2, issue #39): a read by GUID must not slow down as the table grows.
    /// Before 10.3.2 every result went through DataTable.Load, which called GetSchemaTable; Microsoft.Data.Sqlite answers
    /// that with one full scan of the source table per result column.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region ResultLoading-Cases

        private const int _ResultLoadingSmallNodeCount = 100;
        private const int _ResultLoadingLargeNodeCount = 30000;
        private const int _ResultLoadingBatchSize = 1000;
        private const int _ResultLoadingReads = 25;

        private static TestSuiteDescriptor CreateResultLoadingSuite()
        {
            bool skipPg = ShouldSkipProviderSuite(PostgresqlTestConnectionStringEnvironmentVariable);
            string pgReason = ProviderSuiteSkipReason("PostgreSQL result loading", PostgresqlTestConnectionStringEnvironmentVariable);

            return new TestSuiteDescriptor(
                suiteId: "ResultLoading",
                displayName: "Query result loading",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "ResultLoading",
                        caseId: "ReadByGuidTableSize.Sqlite",
                        displayName: "SQLite read by GUID takes about as long on a 30,000-node table as on a 100-node table",
                        executeAsync: TestResultLoadingReadByGuidTableSizeSqlite),
                    new TestCaseDescriptor(
                        suiteId: "ResultLoading",
                        caseId: "ReadByGuidTableSize.Postgresql",
                        displayName: "PostgreSQL read by GUID takes about as long on a 30,000-node table as on a 100-node table",
                        executeAsync: ct => RunPostgresqlIsolatedSchemaTest(PostgresqlTestConnectionStringEnvironmentVariable, "litegraph_result_loading_", (client, innerCt) => RunResultLoadingReadByGuidTableSize(client, "PostgreSQL", innerCt), ct),
                        skip: skipPg,
                        skipReason: pgReason)
                });
        }

        private static async Task TestResultLoadingReadByGuidTableSizeSqlite(CancellationToken cancellationToken)
        {
            string filename = "test-result-loading-table-size.db";
            DeleteFileIfExists(filename);

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings { Filename = filename }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = false }, null, false))
                {
                    client.InitializeRepository();
                    await RunResultLoadingReadByGuidTableSize(client, "SQLite", cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                DeleteFileIfExists(filename);
            }
        }

        private static async Task RunResultLoadingReadByGuidTableSize(LiteGraphClient client, string providerName, CancellationToken cancellationToken)
        {
            string payload = new string('x', 1000);
            TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = providerName + " Result Loading Tenant" }, cancellationToken).ConfigureAwait(false);
            Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = providerName + " Result Loading Graph" }, cancellationToken).ConfigureAwait(false);

            List<Guid> probes = await CreateResultLoadingNodes(client, tenant.GUID, graph.GUID, 0, _ResultLoadingSmallNodeCount, payload, cancellationToken).ConfigureAwait(false);
            double smallMedianMs = await MedianResultLoadingReadMs(client, tenant.GUID, graph.GUID, probes, payload, cancellationToken).ConfigureAwait(false);

            for (int start = _ResultLoadingSmallNodeCount; start < _ResultLoadingLargeNodeCount; start += _ResultLoadingBatchSize)
            {
                int count = Math.Min(_ResultLoadingBatchSize, _ResultLoadingLargeNodeCount - start);
                await CreateResultLoadingNodes(client, tenant.GUID, graph.GUID, start, count, payload, cancellationToken).ConfigureAwait(false);
            }

            double largeMedianMs = await MedianResultLoadingReadMs(client, tenant.GUID, graph.GUID, probes, payload, cancellationToken).ConfigureAwait(false);

            // Before 10.3.2, SQLite scanned the whole nodes table once per result column on every read, so the large-table
            // median was more than a hundred times the small-table median. The bound leaves room for timer noise and a
            // deeper index, and fails on any read whose cost grows with the number of rows.
            double limitMs = (smallMedianMs * 5) + 10;
            if (largeMedianMs > limitMs)
            {
                throw new InvalidOperationException(
                    providerName + " read by GUID median was " + largeMedianMs.ToString("F2") + " ms with " + _ResultLoadingLargeNodeCount
                    + " nodes versus " + smallMedianMs.ToString("F2") + " ms with " + _ResultLoadingSmallNodeCount
                    + " nodes; the limit is " + limitMs.ToString("F2") + " ms.");
            }
        }

        private static async Task<List<Guid>> CreateResultLoadingNodes(
            LiteGraphClient client,
            Guid tenantGuid,
            Guid graphGuid,
            int start,
            int count,
            string payload,
            CancellationToken cancellationToken)
        {
            List<Node> batch = Enumerable.Range(start, count)
                .Select(i => new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "node-" + i, Data = payload })
                .ToList();
            List<Node> created = await client.Node.CreateMany(tenantGuid, graphGuid, batch, cancellationToken).ConfigureAwait(false);
            return created.Select(n => n.GUID).ToList();
        }

        private static async Task<double> MedianResultLoadingReadMs(
            LiteGraphClient client,
            Guid tenantGuid,
            Guid graphGuid,
            List<Guid> probes,
            string payload,
            CancellationToken cancellationToken)
        {
            List<double> timings = new List<double>();
            for (int i = 0; i < _ResultLoadingReads; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Guid guid = probes[(i * 7) % probes.Count];
                Stopwatch stopwatch = Stopwatch.StartNew();
                Node node = await client.Node.ReadByGuid(tenantGuid, graphGuid, guid, true, false, cancellationToken).ConfigureAwait(false);
                stopwatch.Stop();

                if (node == null || node.GUID != guid) throw new InvalidOperationException("Read by GUID did not return node " + guid + ".");
                if (node.Data == null || node.Data.ToString() != payload) throw new InvalidOperationException("Read by GUID returned the wrong data for node " + guid + ".");
                timings.Add(stopwatch.Elapsed.TotalMilliseconds);
            }

            timings.Sort();
            return timings[timings.Count / 2];
        }

        #endregion
    }
}
