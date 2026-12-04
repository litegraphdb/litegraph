namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.GraphRepositories;
    using Microsoft.Data.Sqlite;
    using Touchstone.Core;

    /// <summary>
    /// SQLite write contention (v10.3.3): a write that meets another writer must wait for it and then succeed.
    /// Before the fix the repository wrapped writes in a deferred BEGIN. The first statement of the write opened a read
    /// snapshot and then found the write lock taken; Microsoft.Data.Sqlite retried only that statement, inside the same
    /// transaction, so once the other writer committed the snapshot was stale and every retry failed with
    /// SQLITE_BUSY_SNAPSHOT until the 30-second command timeout.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region WriteContention-Cases

        private const int _WriteContentionHoldMs = 500;
        private const int _WriteContentionLimitMs = 10000;
        private const int _WriteContentionWriters = 8;
        private const int _WriteContentionNodesPerWriter = 40;

        private static TestSuiteDescriptor CreateWriteContentionSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "WriteContention",
                displayName: "SQLite write contention",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "WriteContention",
                        caseId: "CommitDuringWait.Sqlite",
                        displayName: "SQLite node create waiting on another writer succeeds after that writer commits",
                        executeAsync: TestWriteContentionCommitDuringWaitSqlite),
                    new TestCaseDescriptor(
                        suiteId: "WriteContention",
                        caseId: "ConcurrentWriters.Sqlite",
                        displayName: "SQLite concurrent node creates from several writers all succeed promptly",
                        executeAsync: TestWriteContentionConcurrentWritersSqlite)
                });
        }

        private static async Task TestWriteContentionCommitDuringWaitSqlite(CancellationToken cancellationToken)
        {
            string filename = "test-write-contention-commit.db";
            DeleteFileIfExists(filename);

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings { Filename = filename }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = false }, null, false))
                {
                    client.InitializeRepository();
                    TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "Write Contention Tenant" }, cancellationToken).ConfigureAwait(false);
                    Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Write Contention Graph" }, cancellationToken).ConfigureAwait(false);

                    Guid contendedGuid = Guid.NewGuid();

                    using (SqliteConnection holder = new SqliteConnection("Data Source=" + filename + ";Pooling=false"))
                    {
                        holder.Open();
                        ExecuteWriteContentionSql(holder, "CREATE TABLE IF NOT EXISTS writecontentionprobe (id INTEGER PRIMARY KEY, value TEXT);");
                        ExecuteWriteContentionSql(holder, "BEGIN IMMEDIATE;");

                        Node node = new Node { GUID = contendedGuid, TenantGUID = tenant.GUID, GraphGUID = graph.GUID, Name = "contended-node" };
                        Stopwatch stopwatch = Stopwatch.StartNew();
                        Task<Node> create = Task.Run(() => client.Node.Create(node, cancellationToken), cancellationToken);

                        // Let the create reach the held write lock, then commit a write so that any snapshot the create
                        // opened while waiting is now out of date.
                        await Task.Delay(_WriteContentionHoldMs, cancellationToken).ConfigureAwait(false);
                        ExecuteWriteContentionSql(holder, "INSERT INTO writecontentionprobe (value) VALUES ('committed while the create waited');");
                        ExecuteWriteContentionSql(holder, "COMMIT;");

                        Node created;
                        try
                        {
                            created = await create.ConfigureAwait(false);
                        }
                        catch (Exception e)
                        {
                            throw new InvalidOperationException(
                                "Node create failed after " + stopwatch.ElapsedMilliseconds + " ms while another writer held and then released the write lock: " + e.Message, e);
                        }

                        stopwatch.Stop();
                        if (stopwatch.ElapsedMilliseconds > _WriteContentionLimitMs)
                        {
                            throw new InvalidOperationException(
                                "Node create took " + stopwatch.ElapsedMilliseconds + " ms after another writer released the write lock; the limit is " + _WriteContentionLimitMs + " ms.");
                        }

                        if (created == null || created.GUID != node.GUID) throw new InvalidOperationException("Node create did not return the created node.");
                    }

                    Node read = await client.Node.ReadByGuid(tenant.GUID, graph.GUID, contendedGuid, false, false, cancellationToken).ConfigureAwait(false);
                    if (read == null || read.Name != "contended-node") throw new InvalidOperationException("The contended node was not persisted.");
                }
            }
            finally
            {
                DeleteFileIfExists(filename);
            }
        }

        private static async Task TestWriteContentionConcurrentWritersSqlite(CancellationToken cancellationToken)
        {
            string filename = "test-write-contention-concurrent.db";
            DeleteFileIfExists(filename);

            try
            {
                using (GraphRepositoryBase repo = GraphRepositoryFactory.Create(new DatabaseSettings { Filename = filename }))
                using (LiteGraphClient client = new LiteGraphClient(repo, null, new CachingSettings { Enable = false }, null, false))
                {
                    client.InitializeRepository();
                    TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "Concurrent Writers Tenant" }, cancellationToken).ConfigureAwait(false);
                    Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "Concurrent Writers Graph" }, cancellationToken).ConfigureAwait(false);

                    Stopwatch stopwatch = Stopwatch.StartNew();
                    List<Task> writers = new List<Task>();
                    for (int w = 0; w < _WriteContentionWriters; w++)
                    {
                        int writer = w;
                        writers.Add(Task.Run(async () =>
                        {
                            for (int i = 0; i < _WriteContentionNodesPerWriter; i++)
                            {
                                Node node = new Node { TenantGUID = tenant.GUID, GraphGUID = graph.GUID, Name = "writer-" + writer + "-node-" + i };
                                await client.Node.Create(node, cancellationToken).ConfigureAwait(false);
                            }
                        }, cancellationToken));
                    }

                    await Task.WhenAll(writers).ConfigureAwait(false);
                    stopwatch.Stop();

                    int expected = _WriteContentionWriters * _WriteContentionNodesPerWriter;
                    if (stopwatch.ElapsedMilliseconds > _WriteContentionLimitMs * 2)
                    {
                        throw new InvalidOperationException(
                            expected + " concurrent node creates took " + stopwatch.ElapsedMilliseconds + " ms; the limit is " + (_WriteContentionLimitMs * 2) + " ms.");
                    }

                    int count = 0;
                    await foreach (Node node in client.Node.ReadAllInGraph(tenant.GUID, graph.GUID, token: cancellationToken).ConfigureAwait(false))
                    {
                        if (node != null) count++;
                    }

                    if (count != expected) throw new InvalidOperationException("Expected " + expected + " nodes after concurrent creates, found " + count + ".");
                }
            }
            finally
            {
                DeleteFileIfExists(filename);
            }
        }

        private static void ExecuteWriteContentionSql(SqliteConnection connection, string sql)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
        }

        #endregion
    }
}
