namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.GraphRepositories;
    using Touchstone.Core;

    /// <summary>
    /// Validation caches check the tenant (v10.4): with caching on, a graph, node, or edge cached from one tenant must not pass
    /// validation for a request in another tenant.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region CacheTenant-Suite

        private static TestSuiteDescriptor CreateCacheTenantSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "CacheTenant",
                displayName: "Validation caches check the tenant",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "CacheTenant",
                        caseId: "GraphNodeEdge.Sqlite",
                        displayName: "A cached graph, node, or edge from another tenant fails validation",
                        executeAsync: RunCacheTenantSqlite)
                });
        }

        #endregion

        #region CacheTenant-Cases

        private static async Task RunCacheTenantSqlite(CancellationToken cancellationToken)
        {
            string filename = "test-cache-tenant.db";
            DeleteFileIfExists(filename);

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings { Filename = filename }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = true }, null, false))
                {
                    client.InitializeRepository();

                    TenantMetadata tenant1 = await client.Tenant.Create(new TenantMetadata { Name = "Cache Tenant 1" }, cancellationToken).ConfigureAwait(false);
                    TenantMetadata tenant2 = await client.Tenant.Create(new TenantMetadata { Name = "Cache Tenant 2" }, cancellationToken).ConfigureAwait(false);
                    Graph graph1 = await client.Graph.Create(new Graph { TenantGUID = tenant1.GUID, Name = "Cache Graph 1" }, cancellationToken).ConfigureAwait(false);
                    Graph graph2 = await client.Graph.Create(new Graph { TenantGUID = tenant2.GUID, Name = "Cache Graph 2" }, cancellationToken).ConfigureAwait(false);
                    Node a = await client.Node.Create(new Node { TenantGUID = tenant1.GUID, GraphGUID = graph1.GUID, Name = "a" }, cancellationToken).ConfigureAwait(false);
                    Node b = await client.Node.Create(new Node { TenantGUID = tenant1.GUID, GraphGUID = graph1.GUID, Name = "b" }, cancellationToken).ConfigureAwait(false);
                    Edge ab = await client.Edge.Create(new Edge { TenantGUID = tenant1.GUID, GraphGUID = graph1.GUID, From = a.GUID, To = b.GUID, Name = "a-b" }, cancellationToken).ConfigureAwait(false);

                    // Warm the caches with valid requests in tenant 1.
                    await client.Label.Create(new LabelMetadata { TenantGUID = tenant1.GUID, GraphGUID = graph1.GUID, NodeGUID = a.GUID, Label = "warm" }, cancellationToken).ConfigureAwait(false);
                    await client.Label.Create(new LabelMetadata { TenantGUID = tenant1.GUID, GraphGUID = graph1.GUID, EdgeGUID = ab.GUID, Label = "warm" }, cancellationToken).ConfigureAwait(false);

                    await AssertCacheTenantRejected(
                        () => client.Label.Create(new LabelMetadata { TenantGUID = tenant2.GUID, GraphGUID = graph1.GUID, Label = "cross" }, cancellationToken),
                        "A graph cached from tenant 1 fails validation in tenant 2").ConfigureAwait(false);

                    await AssertCacheTenantRejected(
                        () => client.Label.Create(new LabelMetadata { TenantGUID = tenant2.GUID, GraphGUID = graph2.GUID, NodeGUID = a.GUID, Label = "cross" }, cancellationToken),
                        "A node cached from tenant 1 fails validation in tenant 2").ConfigureAwait(false);

                    await AssertCacheTenantRejected(
                        () => client.Label.Create(new LabelMetadata { TenantGUID = tenant2.GUID, GraphGUID = graph2.GUID, EdgeGUID = ab.GUID, Label = "cross" }, cancellationToken),
                        "An edge cached from tenant 1 fails validation in tenant 2").ConfigureAwait(false);

                    // The caches still answer for the owning tenant.
                    LabelMetadata again = await client.Label.Create(new LabelMetadata { TenantGUID = tenant1.GUID, GraphGUID = graph1.GUID, NodeGUID = a.GUID, Label = "again" }, cancellationToken).ConfigureAwait(false);
                    AssertTrue(again != null, "Validation in the owning tenant still succeeds");
                }
            }
            finally
            {
                DeleteFileIfExists(filename);
            }
        }

        private static async Task AssertCacheTenantRejected(Func<Task<LabelMetadata>> action, string message)
        {
            bool rejected = false;
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (ArgumentException)
            {
                rejected = true;
            }

            AssertTrue(rejected, message);
        }

        #endregion
    }
}
