namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using Touchstone.Core;

    /// <summary>
    /// TF-IDF relevance ranking for DataQuery (Ordering = Relevance) and a realistic corpus test.  Expected match sets and
    /// scores come from an oracle written here independently of the library (its own tokenizer, matcher, and TF-IDF), so a
    /// bug shared by the library's scorer and the providers would still be caught.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region DataTextRanking-Cases

        private const double _DataTextScoreTolerance = 1e-9;

        private static IEnumerable<TestCaseDescriptor> DataTextRankingCases(bool skipPg, string? pgReason)
        {
            foreach (string provider in new[] { "Sqlite", "Postgresql" })
            {
                bool skip = provider == "Postgresql" && skipPg;
                string? reason = provider == "Postgresql" ? pgReason : null;
                yield return DataTextCase("Ranking." + provider, "TF-IDF relevance ordering: formula, term rarity, repetition, length, ties, paging, filters, limits (" + provider + ")", ct => ExecuteDataTextRankingAsync(provider, ct), skip, reason);
                yield return DataTextCase("Corpus." + provider, "Realistic 120-document corpus: match sets and TF-IDF scores against an independent oracle, plus judged relevance (" + provider + ")", ct => ExecuteDataTextCorpusAsync(provider, ct), skip, reason);
            }

            yield return DataTextCase("Corpus.Parity", "SQLite and PostgreSQL return identical relevance order and scores on the realistic corpus", ExecuteDataTextCorpusParityAsync, skipPg, pgReason);
            yield return DataTextCase("Ranking.Rest", "REST and MCP relevance ordering returns TextScore in score order; Relevance without DataQuery is 400", ExecuteDataTextRankingRestAsync);
        }

        private static async Task ExecuteDataTextRankingAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "ranking", token).ConfigureAwait(false))
            {
                Dictionary<string, string> docs = new Dictionary<string, string>
                {
                    { "r1", "apple banana" },
                    { "r2", "apple apple banana" },
                    { "r3", "apple banana cherry date elderberry fig grape" },
                    { "r4", "banana kiwi" },
                    { "x1", "banana pear" },
                    { "x2", "kiwi pear" },
                    { "t1", "mango papaya" },
                    { "t2", "mango papaya" },
                    { "z1", "melon" }
                };

                foreach (KeyValuePair<string, string> d in docs)
                {
                    await ctx.Client.Node.Create(new Node
                    {
                        TenantGUID = ctx.TenantGuid,
                        GraphGUID = ctx.GraphGuid,
                        Name = d.Key,
                        Labels = d.Key.StartsWith("r", StringComparison.Ordinal) ? new List<string> { "red" } : null,
                        Data = DataTextJson("{\"t\":\"" + d.Value + "\"}")
                    }, token).ConfigureAwait(false);
                }

                Dictionary<string, List<List<string>>> oracleDocs = docs.ToDictionary(d => d.Key, d => new List<List<string>> { DataTextOracleWords(d.Value) });

                // Exact scores and order for a range of queries, against the independent oracle.
                foreach (string q in new[] { "apple", "banana", "banana OR kiwi", "apple banana", "\"apple banana\"", "app*", "pear", "mango", "kiwi pear", "ap* OR melon" })
                {
                    List<Node> actual = await DataTextRelevanceAsync(ctx, q, token).ConfigureAwait(false);
                    DataTextAssertOracleRanking(oracleDocs, q, actual, provider + " ranking [" + q + "]");
                }

                List<string> apple = (await DataTextRelevanceAsync(ctx, "apple", token).ConfigureAwait(false)).Select(n => n.Name).ToList();
                AssertEqual("r2,r1,r3", String.Join(",", apple), "More occurrences rank higher (r2) and longer documents rank lower (r3)");

                List<string> rarity = (await DataTextRelevanceAsync(ctx, "banana OR kiwi", token).ConfigureAwait(false)).Select(n => n.Name).ToList();
                AssertTrue(rarity.IndexOf("x2") < rarity.IndexOf("x1"), "The rarer term (kiwi) outranks the common term (banana) in equal-length documents: " + String.Join(",", rarity));
                AssertEqual("r4", rarity[0], "A document with both OR alternatives ranks first");

                List<Node> ties = await DataTextRelevanceAsync(ctx, "mango", token).ConfigureAwait(false);
                AssertEqual(2, ties.Count, "Two tied documents");
                AssertTrue(ties[0].TextScore == ties[1].TextScore, "Identical documents score identically");
                AssertTrue(String.CompareOrdinal(ties[0].GUID.ToString("D"), ties[1].GUID.ToString("D")) < 0, "Ties are broken by GUID ascending");

                // ReadMany, ReadFirst, and Enumerate agree; Skip and continuation tokens page through the same order.
                List<Node> readMany = new List<Node>();
                await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null!, null!, null!, null!, "banana OR kiwi OR pear", EnumerationOrderEnum.Relevance, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    readMany.Add(n);
                AssertTrue(readMany.All(n => n.TextScore.HasValue && n.TextScore > 0), "ReadMany sets TextScore on every result");
                AssertTrue(readMany.Zip(readMany.Skip(1), (a, b) => a.TextScore >= b.TextScore).All(x => x), "ReadMany results are in descending score order");
                AssertTrue(readMany.All(n => n.Data == null), "Data is still omitted when includeData is false");

                List<string> skipped = new List<string>();
                await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null!, null!, null!, null!, "banana OR kiwi OR pear", EnumerationOrderEnum.Relevance, 3, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    skipped.Add(n.Name);
                AssertEqual(String.Join(",", readMany.Skip(3).Select(n => n.Name)), String.Join(",", skipped), "Skip applies to the ranked order");

                Node? first = await ctx.Client.Node.ReadFirst(ctx.TenantGuid, ctx.GraphGuid, null!, null!, null!, null!, "banana OR kiwi OR pear", EnumerationOrderEnum.Relevance, true, false, token).ConfigureAwait(false);
                AssertEqual(readMany[0].GUID, first?.GUID, "ReadFirst returns the top-ranked object");
                AssertTrue(first?.Data != null && first.TextScore == readMany[0].TextScore, "ReadFirst includes data when asked and the same score");

                List<string> paged = new List<string>();
                Guid? continuation = null;
                for (int page = 0; page < 10; page++)
                {
                    EnumerationResult<Node> er = await ctx.Client.Node.Enumerate(new EnumerationRequest
                    {
                        TenantGUID = ctx.TenantGuid,
                        GraphGUID = ctx.GraphGuid,
                        DataQuery = "banana OR kiwi OR pear",
                        Ordering = EnumerationOrderEnum.Relevance,
                        MaxResults = 2,
                        ContinuationToken = continuation
                    }, token).ConfigureAwait(false);
                    AssertEqual((long)readMany.Count, er.TotalRecords, "Relevance enumeration TotalRecords");
                    paged.AddRange(er.Objects.Select(n => n.Name));
                    AssertEqual((long)(readMany.Count - paged.Count), er.RecordsRemaining, "Relevance enumeration RecordsRemaining");
                    AssertTrue(er.Objects.All(n => n.TextScore.HasValue), "Enumerate sets TextScore");
                    if (er.EndOfResults) break;
                    continuation = er.ContinuationToken;
                }

                AssertEqual(String.Join(",", readMany.Select(n => n.Name)), String.Join(",", paged), "Continuation pages follow the ranked order exactly once");

                // Filters narrow the results but not the collection statistics: IDF is per graph.
                List<Node> filtered = new List<Node>();
                await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null!, new List<string> { "red" }, null!, null!, "banana", EnumerationOrderEnum.Relevance, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                    filtered.Add(n);
                List<Node> unfiltered = await DataTextRelevanceAsync(ctx, "banana", token).ConfigureAwait(false);
                AssertEqual("r1,r2,r3,r4", String.Join(",", filtered.Select(n => n.Name).OrderBy(n => n, StringComparer.Ordinal)), "Label filter applies with relevance ordering");
                foreach (Node n in filtered)
                    AssertTrue(n.TextScore == unfiltered.Single(u => u.GUID == n.GUID).TextScore, "Filtering does not change a score (IDF is per graph): " + n.Name);

                // Non-relevance orderings do not score.
                List<Node> plain = await DataTextReadManyAsync(ctx, "banana", EnumerationOrderEnum.CreatedDescending, token).ConfigureAwait(false);
                AssertTrue(plain.All(n => n.TextScore == null), "TextScore is null without relevance ordering");

                // Misuse is rejected rather than ignored.
                await AssertThrowsAsync<ArgumentException>(async () => await DataTextReadManyAsync(ctx, null, EnumerationOrderEnum.Relevance, token).ConfigureAwait(false), "Relevance without DataQuery is rejected (ReadMany)");
                await AssertThrowsAsync<ArgumentException>(async () => await ctx.Client.Node.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, Ordering = EnumerationOrderEnum.Relevance }, token).ConfigureAwait(false), "Relevance without DataQuery is rejected (Enumerate)");
                await AssertThrowsAsync<ArgumentException>(async () => await ctx.Client.Label.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, Ordering = EnumerationOrderEnum.Relevance }, token).ConfigureAwait(false), "Relevance on label enumeration is rejected");
                await AssertThrowsAsync<ArgumentException>(async () =>
                {
                    await foreach (Node n in ctx.Repo.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null, null, null, null, "banana", EnumerationOrderEnum.Relevance, 0, token).WithCancellation(token).ConfigureAwait(false)) { }
                }, "The repository rejects Relevance instead of ignoring it");

                int originalCap = ctx.Client.MaxRelevanceCandidates;
                try
                {
                    ctx.Client.MaxRelevanceCandidates = 3;
                    await AssertThrowsAsync<ArgumentException>(async () => await DataTextRelevanceAsync(ctx, "banana", token).ConfigureAwait(false), "More matches than MaxRelevanceCandidates is rejected");
                    List<Node> withinCap = await DataTextRelevanceAsync(ctx, "apple", token).ConfigureAwait(false);
                    AssertEqual(3, withinCap.Count, "Exactly MaxRelevanceCandidates matches is allowed");
                }
                finally
                {
                    ctx.Client.MaxRelevanceCandidates = originalCap;
                }

                // Edges and graphs rank the same way.
                Node a = await ctx.Client.Node.ReadFirst(ctx.TenantGuid, ctx.GraphGuid, "z1", null!, null!, null!, EnumerationOrderEnum.CreatedDescending, false, false, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = a.GUID, To = a.GUID, Name = "e-long", Data = DataTextJson("{\"t\":\"supplier ships parts weekly to the main plant\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Edge.Create(new Edge { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, From = a.GUID, To = a.GUID, Name = "e-short", Data = DataTextJson("{\"t\":\"supplier\"}") }, token).ConfigureAwait(false);
                EnumerationResult<Edge> edges = await ctx.Client.Edge.Enumerate(new EnumerationRequest { TenantGUID = ctx.TenantGuid, GraphGUID = ctx.GraphGuid, DataQuery = "supplier", Ordering = EnumerationOrderEnum.Relevance }, token).ConfigureAwait(false);
                AssertEqual("e-short,e-long", String.Join(",", edges.Objects.Select(e => e.Name)), "Edges rank by TF-IDF");

                await ctx.Client.Graph.Create(new Graph { TenantGUID = ctx.TenantGuid, Name = "g-long", Data = DataTextJson("{\"t\":\"inventory of every warehouse in the region\"}") }, token).ConfigureAwait(false);
                await ctx.Client.Graph.Create(new Graph { TenantGUID = ctx.TenantGuid, Name = "g-short", Data = DataTextJson("{\"t\":\"warehouse inventory\"}") }, token).ConfigureAwait(false);
                Graph? topGraph = await ctx.Client.Graph.ReadFirst(ctx.TenantGuid, null!, null!, null!, null!, "warehouse", EnumerationOrderEnum.Relevance, false, false, token).ConfigureAwait(false);
                AssertEqual("g-short", topGraph?.Name, "Graphs rank by TF-IDF");
                AssertTrue(topGraph?.TextScore > 0, "Graph TextScore is set");
            }
        }

        private static async Task ExecuteDataTextCorpusAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "corpus", token).ConfigureAwait(false))
            {
                List<DataTextCorpusDocument> corpus = DataTextLoadCorpus();
                await DataTextIngestCorpusAsync(ctx, corpus, token).ConfigureAwait(false);
                Dictionary<string, List<List<string>>> oracleDocs = corpus.ToDictionary(d => d.Name, d => DataTextOracleValues(d.Data));

                // 1. Judged relevance: what a person would expect at the top.
                await DataTextAssertTopAsync(ctx, "noise cancelling headphones", 2, new[] { "prod-anc-headphones", "art-anc-review" }, token).ConfigureAwait(false);
                await DataTextAssertTopAsync(ctx, "battery drain", 3, new[] { "art-firmware-recall", "tkt-1001", "emp-noah" }, token).ConfigureAwait(false);
                await DataTextAssertTopAsync(ctx, "\"password reset\"", 2, new[] { "tkt-1003", "tkt-1020" }, token).ConfigureAwait(false);
                await DataTextAssertTopAsync(ctx, "photo*", 2, new[] { "emp-yuki", "art-photo-tips" }, token).ConfigureAwait(false);
                await DataTextAssertTopAsync(ctx, "wireless OR kayak", 2, new[] { "prod-kayak", "tkt-1023" }, token).ConfigureAwait(false);
                await DataTextAssertTopAsync(ctx, "espresso machine", 3, new[] { "prod-espresso", "tkt-1004" }, token).ConfigureAwait(false);
                await DataTextAssertTopAsync(ctx, "camping OR hiking", 4, new[] { "prod-hiking-boots", "art-camping-checklist" }, token).ConfigureAwait(false);

                List<string> tokyo = (await DataTextRelevanceAsync(ctx, "tokyo", token).ConfigureAwait(false)).Select(n => n.Name).ToList();
                AssertEqual("art-tokyo-store", tokyo.FirstOrDefault(), "The article about Tokyo ranks above people who live there");

                List<string> kubernetes = (await DataTextRelevanceAsync(ctx, "kubernetes", token).ConfigureAwait(false)).Select(n => n.Name).ToList();
                AssertEqual("art-kubernetes-migration", kubernetes.First(), "The Kubernetes migration article ranks first");
                AssertEqual("emp-lucas", kubernetes.Last(), "A single mention in a skills list ranks last");

                List<string> vegan = (await DataTextRelevanceAsync(ctx, "vegan", token).ConfigureAwait(false)).Select(n => n.Name).ToList();
                AssertEqual(7, vegan.Count, "Every vegan document matches");
                AssertEqual("art-vegan-menu", vegan[0], "The vegan recipe roundup ranks first");

                List<string> chocolateCake = (await DataTextRelevanceAsync(ctx, "chocolate cake", token).ConfigureAwait(false)).Select(n => n.Name).ToList();
                AssertEqual("art-chocolate,rcp-choc-cake,rcp-vegan-choc-cake", String.Join(",", chocolateCake.OrderBy(n => n, StringComparer.Ordinal)), "Both words are required: brownies (no cake) are excluded");
                AssertEqual("rcp-vegan-choc-cake", chocolateCake.Last(), "The cake that mentions chocolate least ranks last");

                // 2. Exact match sets and TF-IDF scores against the independent oracle for judged and generated queries.
                List<string> queries = DataTextCorpusQueries(oracleDocs);
                int strictChecked = 0;
                int boundedChecked = 0;
                int scored = 0;
                foreach (string q in queries)
                {
                    DataQuery parsed = DataQuery.Parse(q);
                    HashSet<string> strict = DataTextOracleMatches(oracleDocs, parsed, false);
                    HashSet<string> loose = DataTextOracleMatches(oracleDocs, parsed, true);
                    List<Node> actual = await DataTextRelevanceAsync(ctx, q, token).ConfigureAwait(false);
                    HashSet<string> actualSet = new HashSet<string>(actual.Select(n => n.Name));

                    if (strict.SetEquals(loose))
                    {
                        AssertTrue(actualSet.SetEquals(strict), provider + " match set for [" + q + "]: expected " + DataTextJoin(strict) + " got " + DataTextJoin(actualSet));
                        strictChecked++;
                    }
                    else
                    {
                        AssertTrue(strict.IsSubsetOf(actualSet) && actualSet.IsSubsetOf(loose), provider + " match set for [" + q + "] is between the within-value and any-position bounds");
                        boundedChecked++;
                    }

                    if (DataTextUnambiguous(oracleDocs, parsed))
                    {
                        DataTextAssertOracleRanking(oracleDocs, q, actual, provider + " corpus [" + q + "]");
                        scored++;
                    }
                }

                AssertTrue(strictChecked >= 400, "At least 400 queries had exact expected match sets (" + strictChecked + ", plus " + boundedChecked + " bounded)");
                AssertTrue(scored >= 400, "At least 400 queries had their order and scores checked against the oracle (" + scored + ")");
            }
        }

        private static async Task ExecuteDataTextCorpusParityAsync(CancellationToken token)
        {
            await using (DataTextContext sqlite = await DataTextContext.CreateAsync("Sqlite", "corpusparity", token).ConfigureAwait(false))
            await using (DataTextContext postgres = await DataTextContext.CreateAsync("Postgresql", "corpusparity", token).ConfigureAwait(false))
            {
                List<DataTextCorpusDocument> corpus = DataTextLoadCorpus();
                await DataTextIngestCorpusAsync(sqlite, corpus, token).ConfigureAwait(false);
                await DataTextIngestCorpusAsync(postgres, corpus, token).ConfigureAwait(false);
                Dictionary<string, List<List<string>>> oracleDocs = corpus.ToDictionary(d => d.Name, d => DataTextOracleValues(d.Data));

                int compared = 0;
                foreach (string q in DataTextCorpusQueries(oracleDocs))
                {
                    List<Node> a = await DataTextRelevanceAsync(sqlite, q, token).ConfigureAwait(false);
                    List<Node> b = await DataTextRelevanceAsync(postgres, q, token).ConfigureAwait(false);
                    AssertEqual(String.Join(",", a.Select(n => n.Name)), String.Join(",", b.Select(n => n.Name).ToList()), "Same set and order on both providers [" + q + "]");
                    for (int i = 0; i < a.Count; i++)
                        AssertTrue(Math.Abs(a[i].TextScore!.Value - b[i].TextScore!.Value) < _DataTextScoreTolerance, "Same score on both providers [" + q + "] " + a[i].Name);
                    compared++;
                }

                AssertTrue(compared >= 500, "Compared " + compared + " queries");
            }
        }

        private static async Task ExecuteDataTextRankingRestAsync(CancellationToken token)
        {
            await InitializeMcpServer().ConfigureAwait(false);
            string endpoint = RequireEndpoint();
            string tenantGuid = await ProvisionTenantAsync(endpoint, "fts-rank-" + Guid.NewGuid().ToString("N").Substring(0, 8), token).ConfigureAwait(false);
            HttpOutcome graph = await AuthRestAsync(HttpMethod.Put, endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs", _AdminBearerToken, "{\"Name\":\"fts ranking\"}", token).ConfigureAwait(false);
            string graphGuid = DataTextGuid(graph.Body);
            string nodes = endpoint + "/v1.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/nodes";

            await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"once-long\",\"Data\":{\"t\":\"router setup guide for the office network and printers\"}}", token).ConfigureAwait(false);
            await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"twice\",\"Data\":{\"t\":\"router reset, then router update\"}}", token).ConfigureAwait(false);
            await AuthRestAsync(HttpMethod.Put, nodes, _AdminBearerToken, "{\"Name\":\"other\",\"Data\":{\"t\":\"printer toner\"}}", token).ConfigureAwait(false);

            HttpOutcome search = await AuthRestAsync(HttpMethod.Post, nodes + "/search", _AdminBearerToken, "{\"DataQuery\":\"router\",\"Ordering\":\"Relevance\"}", token).ConfigureAwait(false);
            AssertEqual(200, search.Status, "Relevance search succeeds (" + search.Body + ")");
            using (JsonDocument doc = JsonDocument.Parse(search.Body))
            {
                JsonElement items = doc.RootElement.GetProperty("Nodes");
                AssertEqual(2, items.GetArrayLength(), "Two matches");
                AssertEqual("twice", items[0].GetProperty("Name").GetString(), "Higher score first over REST");
                AssertTrue(items[0].GetProperty("TextScore").GetDouble() > items[1].GetProperty("TextScore").GetDouble(), "TextScore is returned and descending");
            }

            HttpOutcome enumerate = await AuthRestAsync(HttpMethod.Post, endpoint + "/v2.0/tenants/" + tenantGuid + "/graphs/" + graphGuid + "/nodes", _AdminBearerToken, "{\"DataQuery\":\"router OR printer*\",\"Ordering\":\"Relevance\",\"MaxResults\":1}", token).ConfigureAwait(false);
            AssertEqual(200, enumerate.Status, "Relevance enumeration succeeds (" + enumerate.Body + ")");
            using (JsonDocument doc = JsonDocument.Parse(enumerate.Body))
            {
                AssertEqual(3L, doc.RootElement.GetProperty("TotalRecords").GetInt64(), "All three match router OR printer*");
                AssertTrue(doc.RootElement.GetProperty("Objects")[0].TryGetProperty("TextScore", out _), "Enumerated objects carry TextScore");
                AssertTrue(!doc.RootElement.GetProperty("EndOfResults").GetBoolean(), "More pages remain");
            }

            HttpOutcome plain = await AuthRestAsync(HttpMethod.Post, nodes + "/search", _AdminBearerToken, "{\"DataQuery\":\"router\"}", token).ConfigureAwait(false);
            AssertTrue(!plain.Body.Contains("TextScore"), "TextScore is omitted without relevance ordering");

            HttpOutcome missing = await AuthRestAsync(HttpMethod.Post, nodes + "/search", _AdminBearerToken, "{\"Ordering\":\"Relevance\"}", token).ConfigureAwait(false);
            AssertEqual(400, missing.Status, "Relevance without DataQuery is 400 (" + missing.Body + ")");

            string request = "{\"TenantGUID\":\"" + tenantGuid + "\",\"GraphGUID\":\"" + graphGuid + "\",\"Ordering\":\"Relevance\"}";
            string result = await CallMcpToolAsync<string>("node_search", new Dictionary<string, object> { { "searchRequest", request }, { "dataQuery", "router" } }, 0, token).ConfigureAwait(false);
            using (JsonDocument doc = JsonDocument.Parse(result))
            {
                AssertEqual("twice", doc.RootElement.GetProperty("Nodes")[0].GetProperty("Name").GetString(), "MCP node_search honors relevance ordering");
            }
        }

        #endregion

        #region DataTextRanking-Helpers

        private sealed class DataTextCorpusDocument
        {
            public string Name { get; set; } = "";
            public List<string> Labels { get; set; } = new List<string>();
            public JsonElement Data { get; set; }
        }

        private static List<DataTextCorpusDocument> DataTextLoadCorpus()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Corpora", "datatext-corpus.json");
            List<DataTextCorpusDocument> ret = new List<DataTextCorpusDocument>();
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                foreach (JsonElement d in doc.RootElement.GetProperty("documents").EnumerateArray())
                {
                    ret.Add(new DataTextCorpusDocument
                    {
                        Name = d.GetProperty("name").GetString() ?? "",
                        Labels = d.GetProperty("labels").EnumerateArray().Select(l => l.GetString() ?? "").ToList(),
                        Data = d.GetProperty("data").Clone()
                    });
                }
            }

            return ret;
        }

        private static async Task DataTextIngestCorpusAsync(DataTextContext ctx, List<DataTextCorpusDocument> corpus, CancellationToken token)
        {
            // Deterministic GUIDs (from the document name) so ties break identically on every provider and run.
            List<Node> nodes = corpus.Select(d => new Node
            {
                GUID = DataTextStableGuid(d.Name),
                TenantGUID = ctx.TenantGuid,
                GraphGUID = ctx.GraphGuid,
                Name = d.Name,
                Labels = d.Labels,
                Data = d.Data
            }).ToList();
            await ctx.Client.Node.CreateMany(ctx.TenantGuid, ctx.GraphGuid, nodes, token).ConfigureAwait(false);
        }

        private static Guid DataTextStableGuid(string name)
        {
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes("litegraph-corpus:" + name)));
            }
        }

        private static List<string> DataTextCorpusQueries(Dictionary<string, List<List<string>>> docs)
        {
            // Deterministic: every distinct word, two-letter and three-letter prefixes, adjacent-word phrases, AND pairs
            // from one document, and OR pairs across documents, sampled evenly.
            List<string> words = docs.Values.SelectMany(v => v).SelectMany(w => w).Distinct().OrderBy(w => w, StringComparer.Ordinal).ToList();
            List<string> phrases = docs.Values.SelectMany(v => v).SelectMany(w => w.Zip(w.Skip(1), (a, b) => a + " " + b)).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
            List<string> ret = new List<string>
            {
                "noise cancelling headphones", "battery drain", "\"password reset\"", "photo*", "wireless OR kayak", "espresso machine",
                "camping OR hiking", "tokyo", "kubernetes", "vegan", "chocolate cake", "refund", "\"two factor authentication\"",
                "firmware OR bluetooth", "coffee espresso grinder", "\"noise cancelling\"", "laptop OR tablet OR monitor", "curry rice"
            };

            ret.AddRange(DataTextSample(words, 250));
            ret.AddRange(DataTextSample(words.Where(w => w.Length >= 4).Select(w => w.Substring(0, 2) + "*").Distinct().ToList(), 40));
            ret.AddRange(DataTextSample(words.Where(w => w.Length >= 5).Select(w => w.Substring(0, 3) + "*").Distinct().ToList(), 40));
            ret.AddRange(DataTextSample(phrases, 120).Select(p => "\"" + p + "\""));

            List<string> names = docs.Keys.OrderBy(n => n, StringComparer.Ordinal).ToList();
            for (int i = 0; i < names.Count; i += 2)
            {
                List<string> docWords = docs[names[i]].SelectMany(w => w).Distinct().ToList();
                if (docWords.Count >= 2) ret.Add(docWords[docWords.Count / 3] + " " + docWords[(2 * docWords.Count) / 3]);
            }

            for (int i = 0; i + 7 < words.Count && ret.Count < 640; i += 13)
                ret.Add(words[i] + " OR " + words[i + 7]);

            return ret.Distinct().ToList();
        }

        private static List<string> DataTextSample(List<string> items, int count)
        {
            if (items.Count <= count) return items;
            List<string> ret = new List<string>();
            double step = (double)items.Count / count;
            for (int i = 0; i < count; i++) ret.Add(items[(int)(i * step)]);
            return ret;
        }

        private static async Task<List<Node>> DataTextRelevanceAsync(DataTextContext ctx, string dataQuery, CancellationToken token)
        {
            EnumerationResult<Node> er = await ctx.Client.Node.Enumerate(new EnumerationRequest
            {
                TenantGUID = ctx.TenantGuid,
                GraphGUID = ctx.GraphGuid,
                DataQuery = dataQuery,
                Ordering = EnumerationOrderEnum.Relevance,
                MaxResults = 1000
            }, token).ConfigureAwait(false);
            return er.Objects;
        }

        private static async Task<List<Node>> DataTextReadManyAsync(DataTextContext ctx, string? dataQuery, EnumerationOrderEnum order, CancellationToken token)
        {
            List<Node> ret = new List<Node>();
            await foreach (Node n in ctx.Client.Node.ReadMany(ctx.TenantGuid, ctx.GraphGuid, null!, null!, null!, null!, dataQuery!, order, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                ret.Add(n);
            return ret;
        }

        private static async Task DataTextAssertTopAsync(DataTextContext ctx, string query, int k, string[] expected, CancellationToken token)
        {
            List<string> top = (await DataTextRelevanceAsync(ctx, query, token).ConfigureAwait(false)).Select(n => n.Name).Take(k).ToList();
            foreach (string e in expected)
                AssertTrue(top.Contains(e), "Judged relevance [" + query + "]: " + e + " is in the top " + k + " (" + String.Join(",", top) + ")");
        }

        // ---- Independent oracle (does not use the library's scorer or matcher) ----

        private static List<string> DataTextOracleWords(string text)
        {
            List<string> ret = new List<string>();
            StringBuilder current = new StringBuilder();
            foreach (Rune r in text.EnumerateRunes())
            {
                UnicodeCategory c = Rune.GetUnicodeCategory(r);
                bool letterOrNumber = c <= UnicodeCategory.OtherLetter || (c >= UnicodeCategory.DecimalDigitNumber && c <= UnicodeCategory.OtherNumber);
                if (letterOrNumber) current.Append(r.ToString());
                else if (current.Length > 0) { ret.Add(current.ToString().ToLowerInvariant()); current.Clear(); }
            }

            if (current.Length > 0) ret.Add(current.ToString().ToLowerInvariant());
            return ret;
        }

        private static List<List<string>> DataTextOracleValues(JsonElement element)
        {
            List<List<string>> ret = new List<List<string>>();
            List<string> strings = new List<string>();
            DataTextCollectStrings(element, strings);
            foreach (string s in strings)
            {
                List<string> w = DataTextOracleWords(s);
                if (w.Count > 0) ret.Add(w);
            }

            return ret;
        }

        private static int DataTextOracleTf(List<List<string>> values, DataQueryTerm term)
        {
            int count = 0;
            List<string> t = term.Words.ToList();
            foreach (List<string> v in values)
            {
                for (int i = 0; i + t.Count <= v.Count; i++)
                {
                    bool ok = true;
                    for (int j = 0; j < t.Count; j++)
                    {
                        bool last = j == t.Count - 1;
                        string w = v[i + j];
                        if (last && term.Prefix ? !w.StartsWith(t[j], StringComparison.Ordinal) : w != t[j]) { ok = false; break; }
                    }

                    if (ok) count++;
                }
            }

            return count;
        }

        private static bool DataTextOracleTermMatches(List<List<string>> values, DataQueryTerm term, bool loose)
        {
            if (!loose || term.Words.Count == 1) return DataTextOracleTf(values, term) > 0;
            // Loose bound for phrases: every phrase word appears somewhere (the providers may join values in any order).
            List<string> all = values.SelectMany(v => v).ToList();
            for (int j = 0; j < term.Words.Count; j++)
            {
                bool last = j == term.Words.Count - 1;
                string w = term.Words[j];
                if (!all.Any(x => last && term.Prefix ? x.StartsWith(w, StringComparison.Ordinal) : x == w)) return false;
            }

            return true;
        }

        private static HashSet<string> DataTextOracleMatches(Dictionary<string, List<List<string>>> docs, DataQuery query, bool loose)
        {
            return new HashSet<string>(docs.Where(d => query.Clauses.All(c => c.Alternatives.Any(t => DataTextOracleTermMatches(d.Value, t, loose)))).Select(d => d.Key));
        }

        private static bool DataTextUnambiguous(Dictionary<string, List<List<string>>> docs, DataQuery query)
        {
            foreach (DataQueryTerm t in query.Clauses.SelectMany(c => c.Alternatives))
            {
                int strict = docs.Count(d => DataTextOracleTermMatches(d.Value, t, false));
                int loose = docs.Count(d => DataTextOracleTermMatches(d.Value, t, true));
                if (strict != loose) return false;
            }

            return DataTextOracleMatches(docs, query, false).SetEquals(DataTextOracleMatches(docs, query, true));
        }

        private static void DataTextAssertOracleRanking(Dictionary<string, List<List<string>>> docs, string q, List<Node> actual, string label)
        {
            DataQuery query = DataQuery.Parse(q);
            List<DataQueryTerm> terms = new List<DataQueryTerm>();
            foreach (DataQueryTerm t in query.Clauses.SelectMany(c => c.Alternatives))
                if (!terms.Any(x => x.ToString() == t.ToString())) terms.Add(t);

            int n = docs.Count;
            Dictionary<string, double> idf = terms.ToDictionary(
                t => t.ToString(),
                t => 1.0 + Math.Log((n + 1.0) / (docs.Count(d => DataTextOracleTf(d.Value, t) > 0) + 1.0)));

            Dictionary<string, double> expected = new Dictionary<string, double>();
            foreach (string name in DataTextOracleMatches(docs, query, false))
            {
                List<List<string>> v = docs[name];
                double length = Math.Max(1, v.Sum(x => x.Count));
                double sum = 0;
                foreach (DataQueryTerm t in terms)
                {
                    int tf = DataTextOracleTf(v, t);
                    if (tf > 0) sum += Math.Sqrt(tf) * idf[t.ToString()] * idf[t.ToString()];
                }

                expected[name] = sum / Math.Sqrt(length);
            }

            AssertEqual(expected.Count, actual.Count, label + ": match count");
            foreach (Node node in actual)
            {
                AssertTrue(expected.ContainsKey(node.Name), label + ": unexpected match " + node.Name);
                AssertTrue(node.TextScore.HasValue && Math.Abs(node.TextScore.Value - expected[node.Name]) < _DataTextScoreTolerance * Math.Max(1, expected[node.Name]),
                    label + ": score of " + node.Name + " is " + node.TextScore + ", oracle " + expected[node.Name]);
            }

            for (int i = 1; i < actual.Count; i++)
            {
                Node prev = actual[i - 1];
                Node cur = actual[i];
                double a = prev.TextScore!.Value;
                double b = cur.TextScore!.Value;
                bool ordered = a > b || (a == b && String.CompareOrdinal(prev.GUID.ToString("D"), cur.GUID.ToString("D")) < 0);
                AssertTrue(ordered, label + ": results are ordered by score, then GUID (" + prev.Name + " before " + cur.Name + ")");
            }
        }

        private static string DataTextJoin(IEnumerable<string> names)
        {
            return "[" + String.Join(",", names.OrderBy(n => n, StringComparer.Ordinal)) + "]";
        }

        #endregion
    }
}
