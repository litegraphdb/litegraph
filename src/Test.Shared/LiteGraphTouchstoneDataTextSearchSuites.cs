namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Data;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using ExpressionTree;
    using LiteGraph;
    using LiteGraph.Coordination;
    using LiteGraph.GraphRepositories;
    using LiteGraph.GraphRepositories.Postgresql;
    using LiteGraph.GraphRepositories.Sqlite;
    using Microsoft.Data.Sqlite;
    using Npgsql;
    using Touchstone.Core;

    /// <summary>
    /// Coverage for full-text search over the Data property (DataQuery, v10.3): the query parser, matching rules on SQLite
    /// and PostgreSQL, paging and counts, index synchronization on every write path, tenant and graph isolation, invalid
    /// data, injection resistance, upgrade of existing databases, cross-provider parity, and the REST and MCP surfaces.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region DataText-Suite

        private const string _DataTextSuiteId = "DataTextSearch";

        private static readonly string _DataTextArtifactDirectory = Path.Combine(
            Path.GetTempPath(),
            "LiteGraph.Touchstone",
            "DataTextSearch",
            Guid.NewGuid().ToString("N"));

        private static TestSuiteDescriptor CreateDataTextSearchSuite()
        {
            string pg = PostgresqlTestConnectionStringEnvironmentVariable;
            bool skipPg = ShouldSkipProviderSuite(pg);
            string pgReason = ProviderSuiteSkipReason("PostgreSQL data text search", pg);

            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>
            {
                DataTextCase("Parser.Syntax", "DataQuery parses terms, phrases, prefixes, OR groups, and separators into a canonical query", ExecuteDataTextParserSyntaxAsync),
                DataTextCase("Parser.Errors", "DataQuery rejects malformed queries with specific messages", ExecuteDataTextParserErrorsAsync)
            };

            foreach (string provider in new[] { "Sqlite", "Postgresql" })
            {
                bool skip = provider == "Postgresql" && skipPg;
                string? reason = provider == "Postgresql" ? pgReason : null;
                cases.Add(DataTextCase("Matching." + provider, "Node data text matching rules (" + provider + ")", ct => ExecuteDataTextMatchingAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("Filters." + provider, "DataQuery combines with name, labels, tags, and expressions (" + provider + ")", ct => ExecuteDataTextFiltersAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("EdgesAndGraphs." + provider, "Edges and graphs are searchable by data text (" + provider + ")", ct => ExecuteDataTextEdgesAndGraphsAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("Paging." + provider, "Ordering, skip, read-first, connectivity orders, enumeration, and counts honor DataQuery (" + provider + ")", ct => ExecuteDataTextPagingAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("Sync." + provider, "The text index follows create, create-many, update, delete, delete-many, cascade, and transactions (" + provider + ")", ct => ExecuteDataTextSyncAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("Isolation." + provider, "Identical text in other tenants and graphs is never returned (" + provider + ")", ct => ExecuteDataTextIsolationAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("OddData." + provider, "Null, scalar, and invalid JSON data never fail writes or searches (" + provider + ")", ct => ExecuteDataTextOddDataAsync(provider, ct), skip, reason));
                cases.Add(DataTextCase("Injection." + provider, "Query operators and SQL characters are treated as text or rejected, never executed (" + provider + ")", ct => ExecuteDataTextInjectionAsync(provider, ct), skip, reason));
            }

            cases.Add(DataTextCase("Upgrade.Sqlite", "An existing SQLite database is back-filled once at startup and stays in sync for older writers", ExecuteDataTextUpgradeSqliteAsync));
            cases.Add(DataTextCase("Upgrade.Postgresql", "Migration 3 runs once on an existing PostgreSQL schema and repairs an invalid index", ExecuteDataTextUpgradePostgresqlAsync, skipPg, pgReason));
            cases.Add(DataTextCase("ConcurrentInit.Postgresql", "Two nodes initializing one schema at once run migration 3 exactly once", ExecuteDataTextConcurrentInitAsync, skipPg, pgReason));
            cases.Add(DataTextCase("Parity", "SQLite and PostgreSQL return identical result sets for every word, prefix, and phrase in a corpus", ExecuteDataTextParityAsync, skipPg, pgReason));
            cases.AddRange(DataTextRankingCases(skipPg, pgReason));
            cases.AddRange(DataTextWordRulesCases(skipPg, pgReason));
            cases.Add(DataTextCase("Rest", "REST search, read-first, and enumerate routes honor DataQuery; bad syntax is 400; health reports the capability", ExecuteDataTextRestAsync));
            cases.Add(DataTextCase("Mcp", "MCP search and enumerate tools accept dataQuery", ExecuteDataTextMcpAsync));

            return new TestSuiteDescriptor(
                suiteId: _DataTextSuiteId,
                displayName: "Full-text search over Data (DataQuery)",
                cases: cases,
                afterSuiteAsync: CleanupMcpSuiteAsync);
        }

        private static TestCaseDescriptor DataTextCase(string caseId, string displayName, Func<CancellationToken, Task> executeAsync, bool skip = false, string? skipReason = null)
        {
            return new TestCaseDescriptor(
                suiteId: _DataTextSuiteId,
                caseId: caseId,
                displayName: displayName,
                executeAsync: executeAsync,
                skip: skip,
                skipReason: skipReason);
        }

        #endregion

        #region DataText-Cases

        private static Task ExecuteDataTextParserSyntaxAsync(CancellationToken token)
        {
            AssertTrue(DataQuery.Parse(null) == null, "Null text is no filter");
            AssertTrue(DataQuery.Parse("   \t ") == null, "Whitespace is no filter");

            DataQuery q = DataQuery.Parse("Alpha  beta");
            AssertEqual(2, q.Clauses.Count, "Two bare words are two AND clauses");
            AssertEqual("alpha beta", q.ToString(), "Words are lowercased in canonical form");

            q = DataQuery.Parse("\"New York\" eng*");
            AssertEqual("\"new york\" eng*", q.ToString(), "Phrase and prefix canonical form");
            AssertTrue(q.Clauses[0].Alternatives[0].IsPhrase, "Quoted text is a phrase");
            AssertTrue(q.Clauses[1].Alternatives[0].Prefix, "Trailing asterisk is a prefix");

            q = DataQuery.Parse("a1 b2 OR c3 d4");
            AssertEqual(3, q.Clauses.Count, "OR binds tighter than AND: a AND (b OR c) AND d");
            AssertEqual(2, q.Clauses[1].Alternatives.Count, "Middle clause has two alternatives");
            AssertEqual("a1 b2 OR c3 d4", q.ToString(), "OR canonical form");

            q = DataQuery.Parse("foo-bar a.b@c.com");
            AssertEqual("\"foo bar\" \"a b c com\"", q.ToString(), "Separators inside a bare token make a phrase");

            q = DataQuery.Parse("Café ÜBER");
            AssertEqual("café über", q.ToString(), "Unicode letters are kept and lowercased without folding diacritics");

            q = DataQuery.Parse("- -- ** alpha ,");
            AssertEqual("alpha", q.ToString(), "Tokens made only of separators are ignored");

            q = DataQuery.Parse("or and not near");
            AssertEqual(4, q.Clauses.Count, "Lowercase or, and, not, and near are ordinary words");

            q = DataQuery.Parse("\"lazy do\"*");
            AssertEqual("\"lazy do\"*", q.ToString(), "A phrase can end in a prefix");

            DataQuery roundTrip = DataQuery.Parse(DataQuery.Parse("x OR \"y z\" wo*").ToString());
            AssertEqual("x OR \"y z\" wo*", roundTrip.ToString(), "Canonical text parses to an equivalent query");

            List<string> words = DataQuery.SplitWords("Hello, World! v10.3 snake_case");
            AssertEqual("hello|world|v10|3|snake|case", String.Join("|", words), "SplitWords uses the same word rules");
            return Task.CompletedTask;
        }

        private static Task ExecuteDataTextParserErrorsAsync(CancellationToken token)
        {
            DataTextAssertParseError(new string('a', DataQuery.MaxLength + 1), "maximum length");
            DataTextAssertParseError("\"unterminated", "unterminated quote");
            DataTextAssertParseError("\"\" alpha", "empty phrase");
            DataTextAssertParseError("\"--\"", "empty phrase");
            DataTextAssertParseError("OR alpha", "OR that is not between two terms");
            DataTextAssertParseError("alpha OR", "OR that is not between two terms");
            DataTextAssertParseError("alpha OR OR beta", "OR that is not between two terms");
            DataTextAssertParseError("a*", "at least 2 characters");
            DataTextAssertParseError("\"lazy d\"*", "at least 2 characters");
            DataTextAssertParseError(String.Join(" ", Enumerable.Range(0, DataQuery.MaxTerms + 1).Select(i => "w" + i)), "maximum of " + DataQuery.MaxTerms + " terms");
            DataTextAssertParseError("\"" + String.Join(" ", Enumerable.Range(0, DataQuery.MaxPhraseWords + 1).Select(i => "w" + i)) + "\"", "maximum of " + DataQuery.MaxPhraseWords + " words");
            DataTextAssertParseError("--- ***", "no searchable words");

            AssertNotNull(DataQuery.Parse(String.Join(" ", Enumerable.Range(0, DataQuery.MaxTerms).Select(i => "w" + i))), "Exactly MaxTerms terms is accepted");
            AssertNotNull(DataQuery.Parse(new string('a', DataQuery.MaxLength)), "Exactly MaxLength characters is accepted");
            return Task.CompletedTask;
        }

        private static async Task ExecuteDataTextMatchingAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "matching", token).ConfigureAwait(false))
            {
                await DataTextCreateCorpusAsync(ctx, token).ConfigureAwait(false);

                foreach (KeyValuePair<string, string> expectation in DataTextCorpusExpectations())
                {
                    List<string> actual = await DataTextNodeNamesAsync(ctx, expectation.Key, token).ConfigureAwait(false);
                    AssertEqual(expectation.Value, String.Join(",", actual), provider + " query [" + expectation.Key + "]");

                    EnumerationResult<Node> enumerated = await ctx.Client.Node.Enumerate(new EnumerationRequest
                    {
                        TenantGUID = ctx.TenantGuid,
                        GraphGUID = ctx.GraphGuid,
                        DataQuery = expectation.Key,
                        MaxResults = 1000
                    }, token).ConfigureAwait(false);
                    string enumeratedNames = String.Join(",", enumerated.Objects.Select(n => n.Name).OrderBy(n => n, StringComparer.Ordinal));
                    AssertEqual(expectation.Value, enumeratedNames, provider + " enumerate [" + expectation.Key + "]");
                    AssertEqual(actual.Count, (int)enumerated.TotalRecords, provider + " enumerate TotalRecords [" + expectation.Key + "]");
                }

                List<string> all = await DataTextNodeNamesAsync(ctx, null, token).ConfigureAwait(false);
                AssertEqual(DataTextCorpus().Count, all.Count, "A null DataQuery applies no text filter");
                List<string> blank = await DataTextNodeNamesAsync(ctx, "   ", token).ConfigureAwait(false);
                AssertEqual(DataTextCorpus().Count, blank.Count, "A whitespace DataQuery applies no text filter");

                await AssertThrowsAsync<ArgumentException>(
                    async () => await DataTextNodeNamesAsync(ctx, "\"unterminated", token).ConfigureAwait(false),
                    "An invalid query throws ArgumentException from ReadMany");
                await AssertThrowsAsync<ArgumentException>(
                    async () => await ctx.Client.Node.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, DataQuery = "a*" }, token).ConfigureAwait(false),
                    "An invalid query throws ArgumentException from Enumerate");
            }
        }

        private static async Task ExecuteDataTextFiltersAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "filters", token).ConfigureAwait(false))
            {
                await DataTextCreateCorpusAsync(ctx, token).ConfigureAwait(false);

                List<string> labeled = await DataTextNodeNamesAsync(ctx, "york", token, labels: new List<string> { "person" }).ConfigureAwait(false);
                AssertEqual("n1,n2", String.Join(",", labeled), "DataQuery AND label");

                NameValueCollection tags = new NameValueCollection(StringComparer.InvariantCultureIgnoreCase) { { "role", "admin" } };
                List<string> tagged = await DataTextNodeNamesAsync(ctx, "york", token, tags: tags).ConfigureAwait(false);
                AssertEqual("n2", String.Join(",", tagged), "DataQuery AND tag");

                List<string> filtered = await DataTextNodeNamesAsync(ctx, "database", token, expr: new Expr("city", OperatorEnum.Equals, "York")).ConfigureAwait(false);
                AssertEqual("n2", String.Join(",", filtered), "DataQuery AND expression");

                List<string> named = await DataTextNodeNamesAsync(ctx, "york", token, name: "n1").ConfigureAwait(false);
                AssertEqual("n1", String.Join(",", named), "DataQuery AND name");

                EnumerationResult<Node> enumerated = await ctx.Client.Node.Enumerate(new EnumerationRequest
                {
                    TenantGUID = ctx.TenantGuid,
                    GraphGUID = ctx.GraphGuid,
                    Labels = new List<string> { "person" },
                    Tags = tags,
                    DataQuery = "york OR paris",
                    MaxResults = 100
                }, token).ConfigureAwait(false);
                AssertEqual("n2", String.Join(",", enumerated.Objects.Select(n => n.Name)), "Enumerate combines DataQuery, labels, and tags");
                AssertEqual(1L, (long)enumerated.TotalRecords, "Enumerate count with combined filters");
            }
        }

        private static async Task ExecuteDataTextEdgesAndGraphsAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "edges", token).ConfigureAwait(false))
            {
                Node a = await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "a" }, token).ConfigureAwait(false);
                Node b = await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "b" }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = a.GUID, To = b.GUID, Name = "e1", Data = DataTextJson("{\"relation\":\"reports to\",\"since\":\"2019\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = b.GUID, To = a.GUID, Name = "e2", Data = DataTextJson("{\"relation\":\"mentors\",\"notes\":[\"weekly\",\"reports\"]}") }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = a.GUID, To = a.GUID, Name = "e3" }, token).ConfigureAwait(false);

                AssertEqual("e1,e2", String.Join(",", await DataTextEdgeNamesAsync(ctx, "reports", token).ConfigureAwait(false)), "Edge word match");
                AssertEqual("e1", String.Join(",", await DataTextEdgeNamesAsync(ctx, "\"reports to\"", token).ConfigureAwait(false)), "Edge phrase match");
                AssertEqual("e2", String.Join(",", await DataTextEdgeNamesAsync(ctx, "ment*", token).ConfigureAwait(false)), "Edge prefix match");
                AssertEqual("", String.Join(",", await DataTextEdgeNamesAsync(ctx, "relation", token).ConfigureAwait(false)), "Edge keys are not indexed");

                Edge? first = await ctx.Client.Edge.ReadFirst(ctx.TenantGuid, ctx.GraphGuid, null, null, null, null, "weekly", EnumerationOrderEnum.NameAscending, false, false, token).ConfigureAwait(false);
                AssertEqual("e2", first?.Name, "Edge ReadFirst honors DataQuery");

                EnumerationResult<Edge> edges = await ctx.Client.Edge.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, DataQuery = "reports", MaxResults = 1, Ordering = EnumerationOrderEnum.NameAscending }, token).ConfigureAwait(false);
                AssertEqual(2L, (long)edges.TotalRecords, "Edge enumerate total");
                AssertEqual("e1", edges.Objects.Single().Name, "Edge enumerate first page");
                AssertEqual(1L, (long)edges.RecordsRemaining, "Edge enumerate remaining");

                Graph g2 = await ctx.Client.Graph.Create(new Graph { TenantGUID = ctx.TenantGuid, Name = "g2", Data = DataTextJson("{\"domain\":\"supply chain\",\"owner\":\"logistics team\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Graph.Create(new Graph { TenantGUID = ctx.TenantGuid, Name = "g3", Data = DataTextJson("{\"domain\":\"org chart\"}") }, token).ConfigureAwait(false);

                AssertEqual("g2", String.Join(",", await DataTextGraphNamesAsync(ctx, "logistics", token).ConfigureAwait(false)), "Graph word match");
                AssertEqual("g2,g3", String.Join(",", await DataTextGraphNamesAsync(ctx, "chain OR chart", token).ConfigureAwait(false)), "Graph OR match");
                Graph? firstGraph = await ctx.Client.Graph.ReadFirst(ctx.TenantGuid, null, null, null, null, "\"supply chain\"", EnumerationOrderEnum.CreatedDescending, false, false, token).ConfigureAwait(false);
                AssertEqual(g2.GUID, firstGraph?.GUID, "Graph ReadFirst honors DataQuery");
                EnumerationResult<Graph> graphs = await ctx.Client.Graph.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, DataQuery = "org", MaxResults = 10 }, token).ConfigureAwait(false);
                AssertEqual("g3", String.Join(",", graphs.Objects.Select(g => g.Name)), "Graph enumerate honors DataQuery");
            }
        }

        private static async Task ExecuteDataTextPagingAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "paging", token).ConfigureAwait(false))
            {
                List<Node> nodes = new List<Node>();
                for (int i = 0; i < 30; i++)
                {
                    string text = (i % 6 == 5) ? "omega only" : "alpha item " + i.ToString("D2");
                    nodes.Add(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "p" + i.ToString("D2"), Data = DataTextJson("{\"text\":\"" + text + "\"}") });
                }

                List<Node> created = await ctx.Client.Node.CreateMany(ctx.TenantGuid, ctx.GraphGuid, nodes, token).ConfigureAwait(false);
                List<string> expected = created.Where(n => !DataTextIsOmega(n.Name)).Select(n => n.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
                AssertEqual(25, expected.Count, "Paging corpus has 25 alpha nodes");

                List<string> ascending = new List<string>();
                await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null, null, null, null, "alpha", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    ascending.Add(n.Name);
                AssertEqual(String.Join(",", expected), String.Join(",", ascending), "ReadMany returns all matches in name order");

                List<string> skipped = new List<string>();
                await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null, null, null, null, "alpha", EnumerationOrderEnum.NameAscending, 20, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    skipped.Add(n.Name);
                AssertEqual(String.Join(",", expected.Skip(20)), String.Join(",", skipped), "Skip applies after the text filter");

                Node? first = await ctx.Client.Node.ReadFirst(ctx.TenantGuid, ctx.GraphGuid, null, null, null, null, "omega", EnumerationOrderEnum.NameDescending, false, false, token).ConfigureAwait(false);
                AssertEqual("p29", first?.Name, "ReadFirst returns the first match in the requested order");

                List<string> seen = new List<string>();
                Guid? continuation = null;
                int pages = 0;
                while (true)
                {
                    EnumerationResult<Node> page = await ctx.Client.Node.Enumerate(new EnumerationRequest
                    {
                        TenantGUID = ctx.TenantGuid,
                        GraphGUID = ctx.GraphGuid,
                        DataQuery = "alpha",
                        MaxResults = 10,
                        Ordering = EnumerationOrderEnum.NameAscending,
                        ContinuationToken = continuation
                    }, token).ConfigureAwait(false);
                    pages++;
                    AssertEqual(25L, (long)page.TotalRecords, "TotalRecords counts only matches on page " + pages);
                    seen.AddRange(page.Objects.Select(n => n.Name));
                    AssertEqual((long)(25 - seen.Count), (long)page.RecordsRemaining, "RecordsRemaining counts only matches on page " + pages);
                    if (page.EndOfResults) break;
                    continuation = page.ContinuationToken;
                    if (pages > 5) break;
                }

                AssertEqual(3, pages, "Three pages of ten cover 25 matches");
                AssertEqual(String.Join(",", expected), String.Join(",", seen), "Continuation pages return every match exactly once in order");

                EnumerationResult<Node> skipPage = await ctx.Client.Node.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, DataQuery = "alpha", MaxResults = 3, Skip = 22, Ordering = EnumerationOrderEnum.NameAscending }, token).ConfigureAwait(false);
                AssertEqual(String.Join(",", expected.Skip(22)), String.Join(",", skipPage.Objects.Select(n => n.Name)), "Enumerate Skip applies after the text filter");

                Dictionary<string, Node> byName = created.ToDictionary(n => n.Name, n => n);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = byName["p05"].GUID, To = byName["p00"].GUID, Name = "x1" }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = byName["p05"].GUID, To = byName["p01"].GUID, Name = "x2" }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = byName["p02"].GUID, To = byName["p01"].GUID, Name = "x3" }, token).ConfigureAwait(false);

                List<string> most = new List<string>();
                await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null, null, null, null, "alpha", EnumerationOrderEnum.MostConnected, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    most.Add(n.Name);
                AssertEqual(25, most.Count, "MostConnected returns only matches");
                AssertEqual("p01", most[0], "MostConnected orders matches by connectivity (p05 has more edges but does not match)");
                AssertTrue(!most.Contains("p05"), "MostConnected excludes non-matching nodes");

                List<string> least = new List<string>();
                await foreach (Node n in ctx.Client.Node.ReadLeastConnected(ctx.TenantGuid, ctx.GraphGuid, null, null, null, "omega", 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    least.Add(n.Name);
                AssertEqual(5, least.Count, "LeastConnected returns only matches");
                AssertEqual("p05", least[least.Count - 1], "LeastConnected puts the connected match last");
            }
        }

        private static async Task ExecuteDataTextSyncAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "sync", token).ConfigureAwait(false))
            {
                Node apple = await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "s1", Data = DataTextJson("{\"fruit\":\"apple\"}") }, token).ConfigureAwait(false);
                AssertEqual("s1", String.Join(",", await DataTextNodeNamesAsync(ctx, "apple", token).ConfigureAwait(false)), "Created node is searchable");

                apple.Data = DataTextJson("{\"fruit\":\"banana\"}");
                Node updated = await ctx.Client.Node.Update(apple, token).ConfigureAwait(false);
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "apple", token).ConfigureAwait(false)), "Old text is gone after a data update");
                AssertEqual("s1", String.Join(",", await DataTextNodeNamesAsync(ctx, "banana", token).ConfigureAwait(false)), "New text is searchable after a data update");

                updated.Name = "s1-renamed";
                updated.Data = DataTextJson("{\"fruit\":\"banana\"}");
                await ctx.Client.Node.Update(updated, token).ConfigureAwait(false);
                AssertEqual("s1-renamed", String.Join(",", await DataTextNodeNamesAsync(ctx, "banana", token).ConfigureAwait(false)), "Update without a data change keeps the text");

                List<Node> many = await ctx.Client.Node.CreateMany(ctx.TenantGuid, ctx.GraphGuid, Enumerable.Range(0, 3).Select(i => new Node
                {
                    TenantGUID = ctx.TenantGuid,
                    GraphGUID = ctx.GraphGuid,
                    Name = "c" + i,
                    Data = DataTextJson("{\"fruit\":\"cherry\"}")
                }).ToList(), token).ConfigureAwait(false);
                AssertEqual("c0,c1,c2", String.Join(",", await DataTextNodeNamesAsync(ctx, "cherry", token).ConfigureAwait(false)), "CreateMany nodes are searchable");

                await ctx.Client.Node.DeleteMany(ctx.TenantGuid, ctx.GraphGuid, many.Take(2).Select(n => n.GUID).ToList(), token).ConfigureAwait(false);
                AssertEqual(many[2].Name, String.Join(",", await DataTextNodeNamesAsync(ctx, "cherry", token).ConfigureAwait(false)), "DeleteMany removes text");

                await ctx.Client.Node.DeleteByGuid(ctx.TenantGuid, ctx.GraphGuid, apple.GUID, token).ConfigureAwait(false);
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "banana", token).ConfigureAwait(false)), "Delete removes text");

                Graph doomed = await ctx.Client.Graph.Create(new Graph { TenantGUID = ctx.TenantGuid, Name = "doomed", Data = DataTextJson("{\"t\":\"durian\"}") }, token).ConfigureAwait(false);
                Node d1 = await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = doomed.GUID, Name = "d1", Data = DataTextJson("{\"t\":\"durian\"}") }, token).ConfigureAwait(false);
                Node d2 = await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = doomed.GUID, Name = "d2", Data = DataTextJson("{\"t\":\"durian\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = doomed.GUID, From = d1.GUID, To = d2.GUID, Name = "de", Data = DataTextJson("{\"t\":\"durian\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Graph.DeleteByGuid(ctx.TenantGuid, doomed.GUID, true, token).ConfigureAwait(false);
                AssertEqual("", String.Join(",", await DataTextGraphNamesAsync(ctx, "durian", token).ConfigureAwait(false)), "Deleted graph text is gone");

                if (provider == "Sqlite")
                {
                    foreach (string table in new[] { "graphs", "nodes", "edges" })
                    {
                        long baseCount = ctx.SqliteScalar("SELECT COUNT(*) FROM " + table + ";");
                        long mapCount = ctx.SqliteScalar("SELECT COUNT(*) FROM " + table + "_ftsmap;");
                        AssertEqual(baseCount, mapCount, "SQLite " + table + " map rows match base rows after cascade deletes");
                    }
                }

                await ctx.Repo.BeginGraphTransaction(ctx.TenantGuid, ctx.GraphGuid, token).ConfigureAwait(false);
                await ctx.Repo.Node.Create(new Node { GUID = Guid.NewGuid(), TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "rolled", Data = DataTextJson("{\"t\":\"elderberry\"}") }, token).ConfigureAwait(false);
                await ctx.Repo.RollbackGraphTransaction(token).ConfigureAwait(false);
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "elderberry", token).ConfigureAwait(false)), "Rolled-back create leaves no text");

                await ctx.Repo.BeginGraphTransaction(ctx.TenantGuid, ctx.GraphGuid, token).ConfigureAwait(false);
                await ctx.Repo.Node.Create(new Node { GUID = Guid.NewGuid(), TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "committed", Data = DataTextJson("{\"t\":\"elderberry\"}") }, token).ConfigureAwait(false);
                await ctx.Repo.CommitGraphTransaction(token).ConfigureAwait(false);
                AssertEqual("committed", String.Join(",", await DataTextNodeNamesAsync(ctx, "elderberry", token).ConfigureAwait(false)), "Committed create is searchable");

                TransactionRequest request = new TransactionRequestBuilder()
                    .CreateNode(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "tx-fig", Data = DataTextJson("{\"t\":\"fig\"}") })
                    .Build();
                TransactionResult result = await ctx.Client.Transaction.Execute(ctx.TenantGuid, ctx.GraphGuid, request, token).ConfigureAwait(false);
                AssertTrue(result.Success, "Transaction API create succeeds");
                AssertEqual("tx-fig", String.Join(",", await DataTextNodeNamesAsync(ctx, "fig", token).ConfigureAwait(false)), "Transaction API create is searchable");
            }
        }

        private static async Task ExecuteDataTextIsolationAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "isolation", token).ConfigureAwait(false))
            {
                Graph otherGraph = await ctx.Client.Graph.Create(new Graph { TenantGUID = ctx.TenantGuid, Name = "other" }, token).ConfigureAwait(false);
                TenantMetadata otherTenant = await ctx.Client.Tenant.Create(new TenantMetadata { Name = "other tenant" }, token).ConfigureAwait(false);
                Graph otherTenantGraph = await ctx.Client.Graph.Create(new Graph { TenantGUID = otherTenant.GUID, Name = "other tenant graph" }, token).ConfigureAwait(false);

                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "mine", Data = DataTextJson("{\"t\":\"kiwi\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = otherGraph.GUID, Name = "other-graph", Data = DataTextJson("{\"t\":\"kiwi\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Node.Create(new Node { TenantGUID = otherTenant.GUID, GraphGUID = otherTenantGraph.GUID, Name = "other-tenant", Data = DataTextJson("{\"t\":\"kiwi\"}") }, token).ConfigureAwait(false);

                AssertEqual("mine", String.Join(",", await DataTextNodeNamesAsync(ctx, "kiwi", token).ConfigureAwait(false)), "Only the requested graph's match is returned");
                EnumerationResult<Node> enumerated = await ctx.Client.Node.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, DataQuery = "kiwi" }, token).ConfigureAwait(false);
                AssertEqual(1L, (long)enumerated.TotalRecords, "Counts are scoped to the tenant and graph");
            }
        }

        private static async Task ExecuteDataTextOddDataAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "odd", token).ConfigureAwait(false))
            {
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "null-data" }, token).ConfigureAwait(false);
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "scalar-string", Data = DataTextJson("\"just a plain string\"") }, token).ConfigureAwait(false);
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "scalar-number", Data = DataTextJson("12345") }, token).ConfigureAwait(false);
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "empty-object", Data = DataTextJson("{}") }, token).ConfigureAwait(false);
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "empty-string", Data = DataTextJson("{\"s\":\"\",\"a\":[],\"n\":null}") }, token).ConfigureAwait(false);
                Node broken = await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "broken", Data = DataTextJson("{\"t\":\"valid before\"}") }, token).ConfigureAwait(false);

                AssertEqual("scalar-string", String.Join(",", await DataTextNodeNamesAsync(ctx, "plain", token).ConfigureAwait(false)), "A scalar JSON string is indexed");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "12345", token).ConfigureAwait(false)), "A scalar JSON number is not indexed");

                // Write invalid JSON directly, the way another tool or an old version could; the write must succeed and the row must stop matching.
                ctx.ExecuteRaw("UPDATE " + ctx.Table("nodes") + " SET data = 'this is not json' WHERE guid = '" + broken.GUID + "';");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "valid", token).ConfigureAwait(false)), "Invalid JSON indexes nothing");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "json", token).ConfigureAwait(false)), "Invalid JSON text is not indexed as words");

                ctx.ExecuteRaw("UPDATE " + ctx.Table("nodes") + " SET data = '{\"t\":\"valid again\"}' WHERE guid = '" + broken.GUID + "';");
                AssertEqual("broken", String.Join(",", await DataTextNodeNamesAsync(ctx, "again", token).ConfigureAwait(false)), "Repairing the JSON makes the row searchable again");

                ctx.ExecuteRaw("UPDATE " + ctx.Table("nodes") + " SET data = NULL WHERE guid = '" + broken.GUID + "';");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "again", token).ConfigureAwait(false)), "A NULL data column indexes nothing");
            }
        }

        private static async Task ExecuteDataTextInjectionAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "injection", token).ConfigureAwait(false))
            {
                await ctx.Client.Node.Create(new Node { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Name = "target", Data = DataTextJson("{\"t\":\"drop table nodes secret value\"}") }, token).ConfigureAwait(false);

                string[] hostile =
                {
                    "'; DROP TABLE nodes; --",
                    "secret'",
                    "' OR '1'='1",
                    "a\" OR \"b",
                    "NEAR(secret value)",
                    "datatext : secret",
                    "{datatext} : secret",
                    "secret:*",
                    "!secret",
                    "secret & value | x",
                    "^secret",
                    "secret + value",
                    "\\'secret\\'",
                    "$$ secret $$",
                    "secret AND NOT value",
                    "litegraph_data_tsv(secret)"
                };

                foreach (string q in hostile)
                {
                    try
                    {
                        await DataTextNodeNamesAsync(ctx, q, token).ConfigureAwait(false);
                    }
                    catch (ArgumentException)
                    {
                        // Rejected as invalid syntax is an acceptable outcome; any other exception type fails the case.
                    }
                }

                AssertEqual("target", String.Join(",", await DataTextNodeNamesAsync(ctx, "secret", token).ConfigureAwait(false)), "The table and its index survive hostile queries");
                AssertEqual("target", String.Join(",", await DataTextNodeNamesAsync(ctx, "'; DROP TABLE nodes; --", token).ConfigureAwait(false)), "SQL text is searched as the words drop table nodes");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "secret AND NOT value", token).ConfigureAwait(false)), "AND and NOT are ordinary words, not operators");
                AssertEqual("target", String.Join(",", await DataTextNodeNamesAsync(ctx, "secret:*", token).ConfigureAwait(false)), "A tsquery prefix marker is a separator");
            }
        }

        private static async Task ExecuteDataTextUpgradeSqliteAsync(CancellationToken token)
        {
            Directory.CreateDirectory(_DataTextArtifactDirectory);
            string path = Path.Combine(_DataTextArtifactDirectory, "upgrade-" + Guid.NewGuid().ToString("N") + ".db");
            Guid tenantGuid;
            Guid graphGuid;

            try
            {
                using (LiteGraphClient client = new LiteGraphClient(new SqliteGraphRepository(path, false)))
                {
                    client.InitializeRepository();
                    TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "upgrade" }, token).ConfigureAwait(false);
                    Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "upgrade graph", Data = DataTextJson("{\"t\":\"legacy graph\"}") }, token).ConfigureAwait(false);
                    tenantGuid = tenant.GUID;
                    graphGuid = graph.GUID;
                    for (int i = 0; i < 20; i++)
                        await client.Node.Create(new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "u" + i, Data = DataTextJson("{\"t\":\"legacy node " + i + "\"}") }, token).ConfigureAwait(false);
                }

                // Turn the file into a 10.2 database: no text index tables and no triggers.
                using (SqliteConnection conn = new SqliteConnection("Data Source=" + path + ";Pooling=false"))
                {
                    conn.Open();
                    foreach (string table in new[] { "graphs", "nodes", "edges" })
                    {
                        DataTextSqlite(conn, "DROP TRIGGER IF EXISTS " + table + "_fts_insert; DROP TRIGGER IF EXISTS " + table + "_fts_update; DROP TRIGGER IF EXISTS " + table + "_fts_delete; DROP TABLE IF EXISTS " + table + "_fts; DROP TABLE IF EXISTS " + table + "_ftsmap;");
                    }

                    AssertEqual(0L, DataTextSqliteScalar(conn, "SELECT COUNT(*) FROM sqlite_master WHERE name LIKE '%_fts%';"), "Simulated 10.2 database has no text index objects");
                }

                using (LiteGraphClient client = new LiteGraphClient(new SqliteGraphRepository(path, false)))
                {
                    client.InitializeRepository();
                    List<string> names = new List<string>();
                    await foreach (Node n in client.Node.ReadMany(tenantGuid, graphGuid, null, null, null, null, "legacy", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        names.Add(n.Name);
                    AssertEqual(20, names.Count, "Every pre-existing node is back-filled and searchable");

                    List<string> graphs = new List<string>();
                    await foreach (Graph g in client.Graph.ReadMany(tenantGuid, null, null, null, null, "legacy", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        graphs.Add(g.Name);
                    AssertEqual("upgrade graph", String.Join(",", graphs), "Pre-existing graphs are back-filled");
                }

                using (LiteGraphClient client = new LiteGraphClient(new SqliteGraphRepository(path, false)))
                {
                    client.InitializeRepository();
                }

                using (SqliteConnection conn = new SqliteConnection("Data Source=" + path + ";Pooling=false"))
                {
                    conn.Open();
                    AssertEqual(20L, DataTextSqliteScalar(conn, "SELECT COUNT(*) FROM nodes_ftsmap;"), "A second start does not back-fill again or duplicate rows");
                    AssertEqual(3L, DataTextSqliteScalar(conn, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'trigger' AND name LIKE 'nodes_fts_%';"), "All three node triggers exist");

                    // A writer that knows nothing about the text index (another tool, or 10.2 after a downgrade) stays in sync through the triggers.
                    DataTextSqlite(conn, "UPDATE nodes SET data = '{\"t\":\"rewritten outside\"}' WHERE name = 'u3';");
                    DataTextSqlite(conn, "DELETE FROM nodes WHERE name = 'u4';");
                    DataTextSqlite(conn, "VACUUM;");
                }

                using (LiteGraphClient client = new LiteGraphClient(new SqliteGraphRepository(path, false)))
                {
                    client.InitializeRepository();
                    List<string> outside = new List<string>();
                    await foreach (Node n in client.Node.ReadMany(tenantGuid, graphGuid, null, null, null, null, "outside", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        outside.Add(n.Name);
                    AssertEqual("u3", String.Join(",", outside), "An external update is indexed (and survives VACUUM)");

                    int legacy = 0;
                    await foreach (Node n in client.Node.ReadMany(tenantGuid, graphGuid, null, null, null, null, "legacy", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        legacy++;
                    AssertEqual(18, legacy, "External update and delete removed the old text");
                }
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { File.Delete(path); } catch (IOException) { }
            }
        }

        private static async Task ExecuteDataTextUpgradePostgresqlAsync(CancellationToken token)
        {
            string connectionString = Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable)!;
            string schema = "lg_fts_up_" + Guid.NewGuid().ToString("N").Substring(0, 12);
            Guid tenantGuid;
            Guid graphGuid;

            try
            {
                using (LiteGraphClient client = DataTextPostgresqlClient(connectionString, schema))
                {
                    client.InitializeRepository();
                    TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "upgrade" }, token).ConfigureAwait(false);
                    Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "upgrade graph" }, token).ConfigureAwait(false);
                    tenantGuid = tenant.GUID;
                    graphGuid = graph.GUID;
                    for (int i = 0; i < 20; i++)
                        await client.Node.Create(new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "u" + i, Data = DataTextJson("{\"t\":\"legacy node " + i + "\"}") }, token).ConfigureAwait(false);
                }

                // Turn the schema into a 10.2 schema: no migration 3 row, no function, no indexes.
                await DataTextPgExecuteAsync(connectionString,
                    "DROP INDEX IF EXISTS \"" + schema + "\".idx_graphs_data_tsv; DROP INDEX IF EXISTS \"" + schema + "\".idx_nodes_data_tsv; DROP INDEX IF EXISTS \"" + schema + "\".idx_edges_data_tsv; "
                    + "DROP FUNCTION IF EXISTS \"" + schema + "\".litegraph_data_tsv(TEXT); "
                    + "DELETE FROM \"" + schema + "\".schemamigrations WHERE version = 3;", token).ConfigureAwait(false);

                using (LiteGraphClient client = DataTextPostgresqlClient(connectionString, schema))
                {
                    client.InitializeRepository();
                    int count = 0;
                    await foreach (Node n in client.Node.ReadMany(tenantGuid, graphGuid, null, null, null, null, "legacy", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        count++;
                    AssertEqual(20, count, "Every pre-existing node is searchable after migration 3");
                }

                AssertEqual(1L, await DataTextPgScalarAsync(connectionString, "SELECT COUNT(*) FROM \"" + schema + "\".schemamigrations WHERE version = 3;", token).ConfigureAwait(false), "Migration 3 is recorded once");
                AssertEqual(3L, await DataTextPgScalarAsync(connectionString,
                    "SELECT COUNT(*) FROM pg_indexes WHERE schemaname = '" + schema + "' AND indexname IN ('idx_graphs_data_tsv','idx_nodes_data_tsv','idx_edges_data_tsv');", token).ConfigureAwait(false), "Three GIN indexes exist");

                // Simulate an interrupted CREATE INDEX CONCURRENTLY (requires a role that may update pg_index; skipped otherwise).
                bool invalidated;
                try
                {
                    await DataTextPgExecuteAsync(connectionString,
                        "UPDATE pg_index SET indisvalid = false WHERE indexrelid = '\"" + schema + "\".idx_nodes_data_tsv'::regclass; "
                        + "DELETE FROM \"" + schema + "\".schemamigrations WHERE version = 3;", token).ConfigureAwait(false);
                    invalidated = true;
                }
                catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InsufficientPrivilege)
                {
                    invalidated = false;
                }

                if (invalidated)
                {
                    using (LiteGraphClient client = DataTextPostgresqlClient(connectionString, schema))
                    {
                        client.InitializeRepository();
                    }

                    AssertEqual(0L, await DataTextPgScalarAsync(connectionString,
                        "SELECT COUNT(*) FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid JOIN pg_namespace n ON n.oid = c.relnamespace "
                        + "WHERE n.nspname = '" + schema + "' AND c.relname = 'idx_nodes_data_tsv' AND NOT i.indisvalid;", token).ConfigureAwait(false), "An invalid index is dropped and rebuilt");
                    AssertEqual(1L, await DataTextPgScalarAsync(connectionString, "SELECT COUNT(*) FROM \"" + schema + "\".schemamigrations WHERE version = 3;", token).ConfigureAwait(false), "Migration 3 is recorded again exactly once");
                }

                string plan = await DataTextPgExplainAsync(connectionString,
                    "SET enable_seqscan = off; EXPLAIN SELECT guid FROM \"" + schema + "\".nodes WHERE \"" + schema + "\".litegraph_data_tsv(nodes.data) @@ to_tsquery('simple', '''legacy''');", token).ConfigureAwait(false);
                AssertTrue(plan.Contains("idx_nodes_data_tsv"), "The search expression matches the GIN index expression: " + plan);
            }
            finally
            {
                await ScaleOutDropSchemaAsync(connectionString, schema, token).ConfigureAwait(false);
            }
        }

        private static async Task ExecuteDataTextConcurrentInitAsync(CancellationToken token)
        {
            string connectionString = Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable)!;
            string schema = "lg_fts_cc_" + Guid.NewGuid().ToString("N").Substring(0, 12);

            try
            {
                using (LocalLockProvider locks = new LocalLockProvider())
                using (GraphRepositoryBase first = DataTextPostgresqlRepository(connectionString, schema))
                using (GraphRepositoryBase second = DataTextPostgresqlRepository(connectionString, schema))
                {
                    first.LockProvider = locks;
                    second.LockProvider = locks;
                    await Task.WhenAll(first.InitializeRepositoryAsync(token), second.InitializeRepositoryAsync(token)).ConfigureAwait(false);
                    AssertTrue(first.SupportsDataTextSearch && second.SupportsDataTextSearch, "Both nodes report data text search");
                }

                AssertEqual(1L, await DataTextPgScalarAsync(connectionString, "SELECT COUNT(*) FROM \"" + schema + "\".schemamigrations WHERE version = 3;", token).ConfigureAwait(false), "Migration 3 is recorded once");
                AssertEqual(0L, await DataTextPgScalarAsync(connectionString,
                    "SELECT COUNT(*) FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = '" + schema + "' AND NOT i.indisvalid;", token).ConfigureAwait(false), "No invalid indexes remain");
            }
            finally
            {
                await ScaleOutDropSchemaAsync(connectionString, schema, token).ConfigureAwait(false);
            }
        }

        private static async Task ExecuteDataTextParityAsync(CancellationToken token)
        {
            await using (DataTextContext sqlite = await DataTextContext.CreateAsync("Sqlite", "parity", token).ConfigureAwait(false))
            await using (DataTextContext postgres = await DataTextContext.CreateAsync("Postgresql", "parity", token).ConfigureAwait(false))
            {
                await DataTextCreateCorpusAsync(sqlite, token).ConfigureAwait(false);
                await DataTextCreateCorpusAsync(postgres, token).ConfigureAwait(false);

                SortedSet<string> queries = new SortedSet<string>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, string> node in DataTextCorpus())
                {
                    if (node.Value == null) continue;
                    List<string> words = new List<string>();
                    DataTextCollectStrings(JsonDocument.Parse(node.Value).RootElement, words);
                    foreach (string value in words)
                    {
                        List<string> split = DataQuery.SplitWords(value);
                        for (int i = 0; i < split.Count; i++)
                        {
                            queries.Add(split[i]);
                            if (split[i].Length >= 3) queries.Add(split[i].Substring(0, 2) + "*");
                            if (i + 1 < split.Count) queries.Add("\"" + split[i] + " " + split[i + 1] + "\"");
                            if (i + 1 < split.Count) queries.Add(split[i] + " OR " + split[i + 1] + "x");
                        }
                    }
                }

                foreach (KeyValuePair<string, string> expectation in DataTextCorpusExpectations()) queries.Add(expectation.Key);

                int compared = 0;
                foreach (string q in queries)
                {
                    List<string> a = await DataTextNodeNamesAsync(sqlite, q, token).ConfigureAwait(false);
                    List<string> b = await DataTextNodeNamesAsync(postgres, q, token).ConfigureAwait(false);
                    AssertEqual(String.Join(",", a), String.Join(",", b), "SQLite and PostgreSQL agree on [" + q + "]");
                    compared++;
                }

                AssertTrue(compared > 100, "Parity compared " + compared + " queries");
            }
        }

        private static async Task ExecuteDataTextRestAsync(CancellationToken token)
        {
            await EnsureMcpEnvironmentAsync(token).ConfigureAwait(false);
            string endpoint = RequireEndpoint();

            HttpOutcome ready = await AuthRestAsync(HttpMethod.Get, endpoint + "/v1.0/health/ready", null, null, token).ConfigureAwait(false);
            AssertTrue(ready.Body.Contains("\"DataTextSearch\":true") || ready.Body.Contains("\"DataTextSearch\": true"), "Readiness reports DataTextSearch: " + ready.Body);

            string tenantGuid = await ProvisionTenantAsync(endpoint, "fts-rest-" + Guid.NewGuid().ToString("N").Substring(0, 8), token).ConfigureAwait(false);
            HttpOutcome graph = await AuthRestAsync(HttpMethod.Put, endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs", _AdminBearerToken, "{\"Name\":\"fts graph\",\"Data\":{\"purpose\":\"warehouse inventory\"}}", token).ConfigureAwait(false);
            AssertTrue(IsSuccess(graph.Status), "Graph created (" + graph.Status + " " + graph.Body + ")");
            string graphGuid = DataTextGuid(graph.Body);
            string nodes = endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/nodes";

            string n1 = DataTextGuid((await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"r1\",\"Data\":{\"item\":\"blue widget\",\"bin\":\"A-12\"}}", token).ConfigureAwait(false)).Body);
            string n2 = DataTextGuid((await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"r2\",\"Data\":{\"item\":\"red widget\"}}", token).ConfigureAwait(false)).Body);
            await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"r3\",\"Data\":{\"item\":\"blue gadget\"}}", token).ConfigureAwait(false);
            HttpOutcome edge = await AuthRestAsync(HttpMethod.Put, endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/edges", _AdminBearerToken,
                "{\"Name\":\"re\",\"From\":\"" + n1 + "\",\"To\":\"" + n2 + "\",\"Data\":{\"why\":\"same widget family\"}}", token).ConfigureAwait(false);
            AssertTrue(IsSuccess(edge.Status), "Edge created (" + edge.Status + " " + edge.Body + ")");

            HttpOutcome search = await AuthRestAsync(HttpMethod.Post, nodes + "/search", _AdminBearerToken, "{\"DataQuery\":\"widget\",\"Ordering\":\"NameAscending\"}", token).ConfigureAwait(false);
            AssertEqual(200, search.Status, "Node search succeeds (" + search.Body + ")");
            AssertEqual("r1,r2", String.Join(",", DataTextNamesFromArray(search.Body, "Nodes")), "Node search honors DataQuery");

            HttpOutcome both = await AuthRestAsync(HttpMethod.Post, nodes + "/search", _AdminBearerToken, "{\"DataQuery\":\"blue widget\"}", token).ConfigureAwait(false);
            AssertEqual("r1", String.Join(",", DataTextNamesFromArray(both.Body, "Nodes")), "Words are ANDed over REST");

            HttpOutcome first = await AuthRestAsync(HttpMethod.Post, nodes + "/first", _AdminBearerToken, "{\"DataQuery\":\"gadget\"}", token).ConfigureAwait(false);
            AssertEqual(200, first.Status, "Node first succeeds (" + first.Body + ")");
            AssertTrue(first.Body.Contains("\"r3\""), "Node first honors DataQuery");

            HttpOutcome enumerate = await AuthRestAsync(HttpMethod.Post, endpoint + "/v2.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/nodes", _AdminBearerToken, "{\"DataQuery\":\"blue\",\"MaxResults\":1,\"Ordering\":\"NameAscending\"}", token).ConfigureAwait(false);
            AssertEqual(200, enumerate.Status, "Node enumerate succeeds (" + enumerate.Body + ")");
            using (JsonDocument doc = JsonDocument.Parse(enumerate.Body))
            {
                AssertEqual(2L, doc.RootElement.GetProperty("TotalRecords").GetInt64(), "Enumerate TotalRecords honors DataQuery");
                AssertEqual("r1", doc.RootElement.GetProperty("Objects")[0].GetProperty("Name").GetString(), "Enumerate first page");
            }

            HttpOutcome edgeSearch = await AuthRestAsync(HttpMethod.Post, endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/edges/search", _AdminBearerToken, "{\"DataQuery\":\"family\"}", token).ConfigureAwait(false);
            AssertEqual("re", String.Join(",", DataTextNamesFromArray(edgeSearch.Body, "Edges")), "Edge search honors DataQuery");

            HttpOutcome graphSearch = await AuthRestAsync(HttpMethod.Post, endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs/search", _AdminBearerToken, "{\"DataQuery\":\"inventory\"}", token).ConfigureAwait(false);
            AssertEqual("fts graph", String.Join(",", DataTextNamesFromArray(graphSearch.Body, "Graphs")), "Graph search honors DataQuery");

            HttpOutcome bad = await AuthRestAsync(HttpMethod.Post, nodes + "/search", _AdminBearerToken, "{\"DataQuery\":\"\\\"unterminated\"}", token).ConfigureAwait(false);
            AssertEqual(400, bad.Status, "Invalid DataQuery is 400 (" + bad.Body + ")");
            AssertTrue(bad.Body.Contains("unterminated quote"), "Error message names the problem");

            HttpOutcome badEnumerate = await AuthRestAsync(HttpMethod.Post, endpoint + "/v2.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/nodes", _AdminBearerToken, "{\"DataQuery\":\"x*\"}", token).ConfigureAwait(false);
            AssertEqual(400, badEnumerate.Status, "Invalid DataQuery on enumerate is 400 (" + badEnumerate.Body + ")");

            HttpOutcome nodeEdges = await AuthRestAsync(HttpMethod.Post, nodes + "/" + n1 + "/edges", _AdminBearerToken, "{\"DataQuery\":\"family\"}", token).ConfigureAwait(false);
            AssertEqual(400, nodeEdges.Status, "DataQuery on a node's edges is rejected instead of ignored (" + nodeEdges.Body + ")");

            HttpOutcome labels = await AuthRestAsync(HttpMethod.Post, endpoint + "/v2.0/tenants/" + tenantGuid + "/labels", _AdminBearerToken, "{\"DataQuery\":\"widget\"}", token).ConfigureAwait(false);
            AssertEqual(400, labels.Status, "DataQuery on a label enumeration is rejected instead of ignored (" + labels.Body + ")");

            HttpOutcome labelsWithout = await AuthRestAsync(HttpMethod.Post, endpoint + "/v2.0/tenants/" + tenantGuid + "/labels", _AdminBearerToken, "{\"MaxResults\":5}", token).ConfigureAwait(false);
            AssertEqual(200, labelsWithout.Status, "Label enumeration without DataQuery is unchanged (" + labelsWithout.Body + ")");
        }

        private static async Task ExecuteDataTextMcpAsync(CancellationToken token)
        {
            await InitializeMcpServer().ConfigureAwait(false);
            string endpoint = RequireEndpoint();
            string tenantGuid = await ProvisionTenantAsync(endpoint, "fts-mcp-" + Guid.NewGuid().ToString("N").Substring(0, 8), token).ConfigureAwait(false);
            HttpOutcome graph = await AuthRestAsync(HttpMethod.Put, endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs", _AdminBearerToken, "{\"Name\":\"fts mcp graph\"}", token).ConfigureAwait(false);
            string graphGuid = DataTextGuid(graph.Body);
            string nodes = endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/nodes";
            await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"m1\",\"Data\":{\"t\":\"quarterly revenue report\"}}", token).ConfigureAwait(false);
            await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"m2\",\"Data\":{\"t\":\"annual revenue forecast\"}}", token).ConfigureAwait(false);

            string searchRequest = "{\"TenantGUID\":\"" + tenantGuid + "\",\"GraphGUID\":\"" + graphGuid + "\",\"Ordering\":\"NameAscending\"}";
            string result = await CallMcpToolAsync<string>("node_search", new Dictionary<string, object> { { "searchRequest", searchRequest }, { "dataQuery", "quarterly" } }, 0, token).ConfigureAwait(false);
            AssertEqual("m1", String.Join(",", DataTextNamesFromArray(result, "Nodes")), "node_search applies the dataQuery argument");

            string inRequest = "{\"TenantGUID\":\"" + tenantGuid + "\",\"GraphGUID\":\"" + graphGuid + "\",\"DataQuery\":\"forecast\"}";
            result = await CallMcpToolAsync<string>("node_search", new Dictionary<string, object> { { "searchRequest", inRequest } }, 0, token).ConfigureAwait(false);
            AssertEqual("m2", String.Join(",", DataTextNamesFromArray(result, "Nodes")), "node_search forwards DataQuery inside the request JSON");

            string query = "{\"TenantGUID\":\"" + tenantGuid + "\",\"GraphGUID\":\"" + graphGuid + "\",\"Ordering\":\"NameAscending\"}";
            result = await CallMcpToolAsync<string>("node_enumerate", new Dictionary<string, object> { { "query", query }, { "dataQuery", "revenue" } }, 0, token).ConfigureAwait(false);
            using (JsonDocument doc = JsonDocument.Parse(result))
            {
                AssertEqual(2L, doc.RootElement.GetProperty("TotalRecords").GetInt64(), "node_enumerate applies the dataQuery argument");
            }

            await AssertThrowsAsync<Exception>(
                async () => await CallMcpToolAsync<string>("node_search", new Dictionary<string, object> { { "searchRequest", searchRequest }, { "dataQuery", "\"bad" } }, 0, token).ConfigureAwait(false),
                "An invalid dataQuery returns a tool error");
        }

        #endregion

        #region DataText-Helpers

        private static List<KeyValuePair<string, string>> DataTextCorpus()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("n1", "{\"name\":\"Joel Christner\",\"city\":\"New York\",\"bio\":\"Senior engineer at Acme-Corp\",\"tags\":[\"graph\",\"database\"],\"age\":42,\"active\":true}"),
                new KeyValuePair<string, string>("n2", "{\"name\":\"Ann Smith\",\"city\":\"York\",\"bio\":\"Database administrator\",\"contact\":{\"email\":\"ann.smith@example.com\",\"site\":\"https://example.org/ann\"}}"),
                new KeyValuePair<string, string>("n3", "{\"name\":\"Café Owner\",\"city\":\"Paris\",\"bio\":\"Runs a café; version v10.3 fan; pi is 3.14\"}"),
                new KeyValuePair<string, string>("n4", "{\"name\":\"cafe owner\",\"city\":\"Lyon\",\"bio\":\"Runs a cafe\"}"),
                new KeyValuePair<string, string>("n5", "{\"title\":\"Engineering Manager\",\"notes\":[\"new hires\",\"york office\"]}"),
                new KeyValuePair<string, string>("n6", "{\"name\":\"Numbers\",\"count\":12345,\"flag\":false,\"nested\":{\"deep\":{\"deeper\":{\"value\":\"needle in a haystack\"}}}}"),
                new KeyValuePair<string, string>("n7", null!),
                new KeyValuePair<string, string>("n8", "{\"text\":\"under_score snake_case identifiers and CamelCase\"}"),
                new KeyValuePair<string, string>("n9", "{\"name\":\"name\"}"),
                new KeyValuePair<string, string>("n10", "{\"description\":\"The quick brown fox jumps over the lazy dog\",\"name\":\"Fox\"}"),
                new KeyValuePair<string, string>("n11", "{\"mixed\":\"Straße ÉCOLE naïve 東京 тест\"}")
            };
        }

        private static List<KeyValuePair<string, string>> DataTextCorpusExpectations()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("york", "n1,n2,n5"),
                new KeyValuePair<string, string>("\"new york\"", "n1"),
                new KeyValuePair<string, string>("NEW YORK", "n1,n5"),
                new KeyValuePair<string, string>("eng*", "n1,n5"),
                new KeyValuePair<string, string>("engineer", "n1"),
                new KeyValuePair<string, string>("york OR paris", "n1,n2,n3,n5"),
                new KeyValuePair<string, string>("database york", "n1,n2"),
                new KeyValuePair<string, string>("database OR paris york", "n1,n2"),
                new KeyValuePair<string, string>("café", "n3"),
                new KeyValuePair<string, string>("CAFÉ", "n3"),
                new KeyValuePair<string, string>("cafe", "n4"),
                new KeyValuePair<string, string>("acme-corp", "n1"),
                new KeyValuePair<string, string>("acme", "n1"),
                new KeyValuePair<string, string>("ann.smith@example.com", "n2"),
                new KeyValuePair<string, string>("example", "n2"),
                new KeyValuePair<string, string>("https://example.org/ann", "n2"),
                new KeyValuePair<string, string>("v10.3", "n3"),
                new KeyValuePair<string, string>("3.14", "n3"),
                new KeyValuePair<string, string>("42", ""),
                new KeyValuePair<string, string>("12345", ""),
                new KeyValuePair<string, string>("true", ""),
                new KeyValuePair<string, string>("false", ""),
                new KeyValuePair<string, string>("name", "n9"),
                new KeyValuePair<string, string>("city", ""),
                new KeyValuePair<string, string>("needle", "n6"),
                new KeyValuePair<string, string>("haystack needle", "n6"),
                new KeyValuePair<string, string>("\"needle in a haystack\"", "n6"),
                new KeyValuePair<string, string>("\"haystack needle\"", ""),
                new KeyValuePair<string, string>("snake_case", "n8"),
                new KeyValuePair<string, string>("snake", "n8"),
                new KeyValuePair<string, string>("camelcase", "n8"),
                new KeyValuePair<string, string>("qu*", "n10"),
                new KeyValuePair<string, string>("\"lazy do\"*", "n10"),
                new KeyValuePair<string, string>("fox OR owner", "n10,n3,n4"),
                new KeyValuePair<string, string>("\"quick brown\" fox", "n10"),
                new KeyValuePair<string, string>("zzzz", ""),
                new KeyValuePair<string, string>("straße", "n11"),
                new KeyValuePair<string, string>("école", "n11"),
                new KeyValuePair<string, string>("ecole", ""),
                new KeyValuePair<string, string>("naïve", "n11"),
                new KeyValuePair<string, string>("тест", "n11")
            };
        }

        private static async Task DataTextCreateCorpusAsync(DataTextContext ctx, CancellationToken token)
        {
            foreach (KeyValuePair<string, string> entry in DataTextCorpus())
            {
                Node node = new Node
                {
                    TenantGUID = ctx.TenantGuid,
                    GraphGUID = ctx.GraphGuid,
                    Name = entry.Key,
                    Data = entry.Value == null ? null : DataTextJson(entry.Value)
                };

                if (entry.Key == "n1" || entry.Key == "n2") node.Labels = new List<string> { "person" };
                if (entry.Key == "n2") node.Tags = new NameValueCollection(StringComparer.InvariantCultureIgnoreCase) { { "role", "admin" } };
                await ctx.Client.Node.Create(node, token).ConfigureAwait(false);
            }
        }

        private static async Task<List<string>> DataTextNodeNamesAsync(
            DataTextContext ctx,
            string? dataQuery,
            CancellationToken token,
            List<string>? labels = null,
            NameValueCollection? tags = null,
            Expr? expr = null,
            string? name = null)
        {
            List<string> names = new List<string>();
            await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, name!, labels!, tags!, expr!, dataQuery!, EnumerationOrderEnum.CreatedDescending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                names.Add(n.Name);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static async Task<List<string>> DataTextEdgeNamesAsync(DataTextContext ctx, string dataQuery, CancellationToken token)
        {
            List<string> names = new List<string>();
            await foreach (Edge e in ctx.Client.Edge.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null!, null!, null!, null!, dataQuery, EnumerationOrderEnum.CreatedDescending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                names.Add(e.Name);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static async Task<List<string>> DataTextGraphNamesAsync(DataTextContext ctx, string dataQuery, CancellationToken token)
        {
            List<string> names = new List<string>();
            await foreach (Graph g in ctx.Client.Graph.ReadMany(ctx.TenantGuid, null!, null!, null!, null!, dataQuery, EnumerationOrderEnum.CreatedDescending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                names.Add(g.Name);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static bool DataTextIsOmega(string name)
        {
            int i = Int32.Parse(name.Substring(1));
            return i % 6 == 5;
        }

        private static JsonElement DataTextJson(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                return doc.RootElement.Clone();
            }
        }

        private static void DataTextCollectStrings(JsonElement element, List<string> into)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    into.Add(element.GetString() ?? "");
                    break;
                case JsonValueKind.Object:
                    foreach (JsonProperty p in element.EnumerateObject()) DataTextCollectStrings(p.Value, into);
                    break;
                case JsonValueKind.Array:
                    foreach (JsonElement e in element.EnumerateArray()) DataTextCollectStrings(e, into);
                    break;
            }
        }

        private static void DataTextAssertParseError(string text, string fragment)
        {
            try
            {
                DataQuery.Parse(text);
            }
            catch (ArgumentException e)
            {
                AssertTrue(e.Message.Contains(fragment, StringComparison.Ordinal), "Parse error for [" + (text.Length > 40 ? text.Substring(0, 40) + "..." : text) + "] mentions '" + fragment + "' (was: " + e.Message + ")");
                return;
            }

            throw new InvalidOperationException("Expected DataQuery.Parse to reject [" + text + "] with a message containing '" + fragment + "'.");
        }

        private static string DataTextGuid(string body)
        {
            using (JsonDocument doc = JsonDocument.Parse(body))
            {
                return doc.RootElement.GetProperty("GUID").GetString() ?? throw new InvalidOperationException("Response has no GUID: " + body);
            }
        }

        private static List<string> DataTextNamesFromArray(string body, string property)
        {
            List<string> names = new List<string>();
            using (JsonDocument doc = JsonDocument.Parse(body))
            {
                if (doc.RootElement.TryGetProperty(property, out JsonElement array) && array.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in array.EnumerateArray()) names.Add(item.GetProperty("Name").GetString() ?? "");
                }
            }

            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static GraphRepositoryBase DataTextPostgresqlRepository(string connectionString, string schema)
        {
            return GraphRepositoryFactory.Create(new DatabaseSettings
            {
                Type = DatabaseTypeEnum.Postgresql,
                ConnectionString = connectionString,
                Schema = schema
            });
        }

        private static LiteGraphClient DataTextPostgresqlClient(string connectionString, string schema)
        {
            return new LiteGraphClient(DataTextPostgresqlRepository(connectionString, schema));
        }

        private static void DataTextSqlite(SqliteConnection conn, string sql)
        {
            using (SqliteCommand cmd = new SqliteCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private static long DataTextSqliteScalar(SqliteConnection conn, string sql)
        {
            using (SqliteCommand cmd = new SqliteCommand(sql, conn))
            {
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        private static async Task DataTextPgExecuteAsync(string connectionString, string sql, CancellationToken token)
        {
            await using (NpgsqlConnection conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync(token).ConfigureAwait(false);
                await using (NpgsqlCommand cmd = new NpgsqlCommand(sql, conn))
                {
                    await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                }
            }
        }

        private static async Task<long> DataTextPgScalarAsync(string connectionString, string sql, CancellationToken token)
        {
            await using (NpgsqlConnection conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync(token).ConfigureAwait(false);
                await using (NpgsqlCommand cmd = new NpgsqlCommand(sql, conn))
                {
                    return Convert.ToInt64(await cmd.ExecuteScalarAsync(token).ConfigureAwait(false));
                }
            }
        }

        private static async Task<string> DataTextPgExplainAsync(string connectionString, string sql, CancellationToken token)
        {
            List<string> lines = new List<string>();
            await using (NpgsqlConnection conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync(token).ConfigureAwait(false);
                await using (NpgsqlCommand cmd = new NpgsqlCommand(sql, conn))
                await using (NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    do
                    {
                        while (await reader.ReadAsync(token).ConfigureAwait(false)) lines.Add(reader.GetValue(0)?.ToString() ?? "");
                    }
                    while (await reader.NextResultAsync(token).ConfigureAwait(false));
                }
            }

            return String.Join(" | ", lines);
        }

        private sealed class DataTextContext : IAsyncDisposable
        {
            public string Provider { get; private set; } = "";
            public GraphRepositoryBase Repo { get; private set; } = null!;
            public LiteGraphClient Client { get; private set; } = null!;
            public Guid TenantGuid { get; private set; }
            public Guid GraphGuid { get; private set; }
            public string Schema { get { return _Schema; } }
            public string ConnectionString { get { return _ConnectionString; } }

            private string _DatabasePath = "";
            private string _ConnectionString = "";
            private string _Schema = "";

            public static async Task<DataTextContext> CreateAsync(string provider, string label, CancellationToken token)
            {
                DataTextContext ctx = new DataTextContext { Provider = provider };

                if (provider == "Sqlite")
                {
                    Directory.CreateDirectory(_DataTextArtifactDirectory);
                    ctx._DatabasePath = Path.Combine(_DataTextArtifactDirectory, label + "-" + Guid.NewGuid().ToString("N") + ".db");
                    ctx.Repo = new SqliteGraphRepository(ctx._DatabasePath, false);
                }
                else
                {
                    ctx._ConnectionString = Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable)!;
                    ctx._Schema = "lg_fts_" + label + "_" + Guid.NewGuid().ToString("N").Substring(0, 10);
                    ctx.Repo = DataTextPostgresqlRepository(ctx._ConnectionString, ctx._Schema);
                }

                ctx.Client = new LiteGraphClient(ctx.Repo, null, new CachingSettings { Enable = false }, null, true);
                ctx.Client.InitializeRepository();
                AssertTrue(ctx.Repo.SupportsDataTextSearch, provider + " repository reports data text search support");

                TenantMetadata tenant = await ctx.Client.Tenant.Create(new TenantMetadata { Name = "fts " + label }, token).ConfigureAwait(false);
                Graph graph = await ctx.Client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "fts " + label }, token).ConfigureAwait(false);
                ctx.TenantGuid = tenant.GUID;
                ctx.GraphGuid = graph.GUID;
                return ctx;
            }

            public string Table(string table)
            {
                return Provider == "Sqlite" ? table : "\"" + _Schema + "\"." + table;
            }

            public void ExecuteRaw(string sql)
            {
                if (Provider == "Sqlite")
                {
                    using (SqliteConnection conn = new SqliteConnection("Data Source=" + _DatabasePath + ";Pooling=false"))
                    {
                        conn.Open();
                        DataTextSqlite(conn, sql);
                    }
                }
                else
                {
                    DataTextPgExecuteAsync(_ConnectionString, sql, CancellationToken.None).GetAwaiter().GetResult();
                }
            }

            public long SqliteScalar(string sql)
            {
                using (SqliteConnection conn = new SqliteConnection("Data Source=" + _DatabasePath + ";Pooling=false"))
                {
                    conn.Open();
                    return DataTextSqliteScalar(conn, sql);
                }
            }

            public async ValueTask DisposeAsync()
            {
                Client?.Dispose();

                if (Provider == "Sqlite")
                {
                    SqliteConnection.ClearAllPools();
                    try { File.Delete(_DatabasePath); } catch (IOException) { }
                }
                else
                {
                    await ScaleOutDropSchemaAsync(_ConnectionString, _Schema, CancellationToken.None).ConfigureAwait(false);
                }
            }
        }

        #endregion
    }
}
