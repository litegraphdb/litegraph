namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using Npgsql;
    using Touchstone.Core;

    /// <summary>
    /// Word rules for DataQuery across scripts (v10.3.1): non-ASCII digits and numbers, Indic and Thai text, Turkish dotted
    /// capital I, Greek sigma, full-width forms, and CJK, on both providers; an exhaustive check that the PostgreSQL
    /// litegraph_data_tsv function splits and lowercases every Unicode code point exactly as DataQuery.SplitWords does;
    /// PostgreSQL size limits; and migration 4, which rebuilds the function and indexes of a 10.3.0 schema.
    /// </summary>
    public static partial class LiteGraphTouchstoneSuites
    {
        #region DataTextWordRules-Cases

        private static IEnumerable<TestCaseDescriptor> DataTextWordRulesCases(bool skipPg, string? pgReason)
        {
            foreach (string provider in new[] { "Sqlite", "Postgresql" })
            {
                bool skip = provider == "Postgresql" && skipPg;
                string? reason = provider == "Postgresql" ? pgReason : null;
                yield return DataTextCase("Scripts." + provider, "Digits, numbers, Indic, Thai, Turkish, Greek, full-width, and CJK text follow the documented word rules (" + provider + ")", ct => ExecuteDataTextScriptsAsync(provider, ct), skip, reason);
            }

            yield return DataTextCase("Scripts.Parity", "SQLite and PostgreSQL agree on every word, prefix, and phrase of the multi-script corpus", ExecuteDataTextScriptsParityAsync, skipPg, pgReason);
            yield return DataTextCase("WordRules.Postgresql", "litegraph_data_tsv splits and lowercases every Unicode code point exactly as DataQuery.SplitWords", ExecuteDataTextWordRulesPostgresqlAsync, skipPg, pgReason);
            yield return DataTextCase("Limits.Postgresql", "Over-long words, long documents, and oversized documents never fail a write or a search on PostgreSQL", ExecuteDataTextLimitsPostgresqlAsync, skipPg, pgReason);
            yield return DataTextCase("UpgradeWordRules.Postgresql", "Migration 4 rebuilds the 10.3.0 function and indexes once, and multi-script text becomes searchable", ExecuteDataTextUpgradeWordRulesAsync, skipPg, pgReason);
        }

        private static List<KeyValuePair<string, string>> DataTextScriptsCorpus()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("w1", "{\"t\":\"order ٣٤٥ shipped\"}"),
                new KeyValuePair<string, string>("w2", "{\"t\":\"Ｓｉｚｅ １２３\"}"),
                new KeyValuePair<string, string>("w3", "{\"t\":\"x² ½ ① Ⅻ\"}"),
                new KeyValuePair<string, string>("w4", "{\"t\":\"हिन्दी भाषा\"}"),
                new KeyValuePair<string, string>("w5", "{\"t\":\"ภาษาอังกฤษ\"}"),
                new KeyValuePair<string, string>("w6", "{\"t\":\"İstanbul and İZMİR\"}"),
                new KeyValuePair<string, string>("w7", "{\"t\":\"ΣΟΦΙΑ ΟΔΟΣ\"}"),
                new KeyValuePair<string, string>("w8", "{\"t\":\"日本語テキスト\"}"),
                new KeyValuePair<string, string>("w9", "{\"t\":\"plain english text\"}")
            };
        }

        private static List<KeyValuePair<string, string>> DataTextScriptsExpectations()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("٣٤٥", "w1"),
                new KeyValuePair<string, string>("345", ""),
                new KeyValuePair<string, string>("１２３", "w2"),
                new KeyValuePair<string, string>("ＳＩＺＥ", "w2"),
                new KeyValuePair<string, string>("ｓｉｚｅ", "w2"),
                new KeyValuePair<string, string>("size", ""),
                new KeyValuePair<string, string>("x²", "w3"),
                new KeyValuePair<string, string>("½", "w3"),
                new KeyValuePair<string, string>("①", "w3"),
                new KeyValuePair<string, string>("Ⅻ", "w3"),
                new KeyValuePair<string, string>("ⅻ", "w3"),
                new KeyValuePair<string, string>("x", ""),
                new KeyValuePair<string, string>("हिन्दी", "w4"),
                new KeyValuePair<string, string>("भाषा", "w4"),
                new KeyValuePair<string, string>("ภาษาอังกฤษ", "w5"),
                new KeyValuePair<string, string>("İstanbul", "w6"),
                new KeyValuePair<string, string>("İSTANBUL", "w6"),
                new KeyValuePair<string, string>("istanbul", ""),
                new KeyValuePair<string, string>("İzmİr", "w6"),
                new KeyValuePair<string, string>("İZMİR", "w6"),
                new KeyValuePair<string, string>("σοφια", "w7"),
                new KeyValuePair<string, string>("ΣΟΦΙΑ", "w7"),
                new KeyValuePair<string, string>("οδοσ", "w7"),
                new KeyValuePair<string, string>("ΟΔΟΣ", "w7"),
                new KeyValuePair<string, string>("日本語テキスト", "w8"),
                new KeyValuePair<string, string>("日本*", "w8"),
                new KeyValuePair<string, string>("english", "w9"),
                new KeyValuePair<string, string>("ΟΔΟΣ OR english", "w7,w9")
            };
        }

        private static async Task DataTextCreateScriptsCorpusAsync(DataTextContext ctx, CancellationToken token)
        {
            foreach (KeyValuePair<string, string> entry in DataTextScriptsCorpus())
            {
                await ctx.Client.Node.Create(new Node
                {
                    TenantGUID = ctx.TenantGuid,
                    GraphGUID = ctx.GraphGuid,
                    Name = entry.Key,
                    Data = DataTextJson(entry.Value)
                }, token).ConfigureAwait(false);
            }
        }

        private static async Task ExecuteDataTextScriptsAsync(string provider, CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync(provider, "scripts", token).ConfigureAwait(false))
            {
                await DataTextCreateScriptsCorpusAsync(ctx, token).ConfigureAwait(false);

                foreach (KeyValuePair<string, string> expectation in DataTextScriptsExpectations())
                {
                    List<string> actual = await DataTextNodeNamesAsync(ctx, expectation.Key, token).ConfigureAwait(false);
                    AssertEqual(expectation.Value, String.Join(",", actual), provider + " query [" + expectation.Key + "]");
                }
            }
        }

        private static async Task ExecuteDataTextScriptsParityAsync(CancellationToken token)
        {
            await using (DataTextContext sqlite = await DataTextContext.CreateAsync("Sqlite", "scriptsparity", token).ConfigureAwait(false))
            await using (DataTextContext postgres = await DataTextContext.CreateAsync("Postgresql", "scriptsparity", token).ConfigureAwait(false))
            {
                await DataTextCreateScriptsCorpusAsync(sqlite, token).ConfigureAwait(false);
                await DataTextCreateScriptsCorpusAsync(postgres, token).ConfigureAwait(false);

                SortedSet<string> queries = new SortedSet<string>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, string> node in DataTextScriptsCorpus())
                {
                    List<string> values = new List<string>();
                    DataTextCollectStrings(JsonDocument.Parse(node.Value).RootElement, values);
                    foreach (string value in values)
                    {
                        List<string> split = DataQuery.SplitWords(value);
                        for (int i = 0; i < split.Count; i++)
                        {
                            queries.Add(split[i]);
                            StringInfo info = new StringInfo(split[i]);
                            if (info.LengthInTextElements >= 3) queries.Add(info.SubstringByTextElements(0, 2) + "*");
                            if (i + 1 < split.Count) queries.Add("\"" + split[i] + " " + split[i + 1] + "\"");
                        }
                    }
                }

                foreach (KeyValuePair<string, string> expectation in DataTextScriptsExpectations()) queries.Add(expectation.Key);

                foreach (string q in queries)
                {
                    List<string> a = await DataTextNodeNamesAsync(sqlite, q, token).ConfigureAwait(false);
                    List<string> b = await DataTextNodeNamesAsync(postgres, q, token).ConfigureAwait(false);
                    AssertEqual(String.Join(",", a), String.Join(",", b), "SQLite and PostgreSQL agree on [" + q + "]");
                }

                AssertTrue(queries.Count > 30, "Parity compared " + queries.Count + " queries");
            }
        }

        private static async Task ExecuteDataTextWordRulesPostgresqlAsync(CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync("Postgresql", "wordrules", token).ConfigureAwait(false))
            await using (NpgsqlConnection conn = new NpgsqlConnection(ctx.ConnectionString))
            {
                await conn.OpenAsync(token).ConfigureAwait(false);

                // Every code point c (except NUL and surrogates) is written as k<hex>c k<hex>: a word character joins the two
                // markers into one word, a separator leaves two.  Each chunk compares the function's tsvector (words and
                // positions) with the tsvector built from DataQuery.SplitWords.
                const int chunkSize = 2000;
                int compared = 0;
                int mismatches = 0;
                List<string> examples = new List<string>();
                List<int> codePoints = new List<int>();
                for (int cp = 1; cp <= 0x10FFFF; cp++)
                {
                    if (cp >= 0xD800 && cp <= 0xDFFF) continue;
                    codePoints.Add(cp);
                }

                for (int start = 0; start < codePoints.Count; start += chunkSize)
                {
                    token.ThrowIfCancellationRequested();
                    StringBuilder text = new StringBuilder();
                    foreach (int cp in codePoints.Skip(start).Take(chunkSize))
                    {
                        string marker = "k" + cp.ToString("x", CultureInfo.InvariantCulture);
                        text.Append(marker).Append(Char.ConvertFromUtf32(cp)).Append(marker).Append(' ');
                    }

                    string value = text.ToString();
                    List<string> words = DataQuery.SplitWords(value);
                    StringBuilder expected = new StringBuilder();
                    for (int i = 0; i < words.Count; i++) expected.Append('\'').Append(words[i]).Append("':").Append(i + 1).Append(' ');

                    string json = "{\"t\":\"" + JsonEncodedText.Encode(value).ToString() + "\"}";
                    await using (NpgsqlCommand cmd = new NpgsqlCommand(
                        "SELECT \"" + ctx.Schema + "\".litegraph_data_tsv(@d)::text, @e::tsvector::text;", conn))
                    {
                        cmd.Parameters.AddWithValue("d", json);
                        cmd.Parameters.AddWithValue("e", expected.ToString());
                        await using (NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                        {
                            await reader.ReadAsync(token).ConfigureAwait(false);
                            string actualTsv = reader.GetString(0);
                            string expectedTsv = reader.GetString(1);
                            if (actualTsv != expectedTsv)
                            {
                                HashSet<string> actualSet = new HashSet<string>(actualTsv.Split(' '), StringComparer.Ordinal);
                                foreach (string lexeme in expectedTsv.Split(' ').Where(l => !actualSet.Contains(l)).Take(5))
                                {
                                    mismatches++;
                                    if (examples.Count < 10) examples.Add(lexeme);
                                }

                                if (mismatches == 0) mismatches++;
                            }
                        }
                    }

                    compared += Math.Min(chunkSize, codePoints.Count - start);
                }

                AssertEqual(0, mismatches, "litegraph_data_tsv matches DataQuery.SplitWords for every code point; first differences (expected lexemes): " + String.Join(" ", examples));
                AssertTrue(compared > 1100000, "Compared " + compared + " code points");
            }
        }

        private static async Task ExecuteDataTextLimitsPostgresqlAsync(CancellationToken token)
        {
            await using (DataTextContext ctx = await DataTextContext.CreateAsync("Postgresql", "limits", token).ConfigureAwait(false))
            {
                string longWord = new string('日', 700);
                StringBuilder manyWords = new StringBuilder();
                for (int i = 0; i < 20000; i++) manyWords.Append("w").Append(i).Append(' ');
                StringBuilder oversized = new StringBuilder();
                for (int i = 0; i < 150000; i++) oversized.Append("oversized").Append(i).Append(' ');

                Dictionary<string, string> docs = new Dictionary<string, string>
                {
                    { "long", "{\"t\":\"alpha " + longWord + " beta\"}" },
                    { "many", "{\"t\":\"" + manyWords + "tail end\"}" },
                    { "huge", "{\"t\":\"" + oversized + "\"}" },
                    { "small", "{\"t\":\"gamma\"}" }
                };

                foreach (KeyValuePair<string, string> doc in docs)
                {
                    await ctx.Client.Node.Create(new Node
                    {
                        TenantGUID = ctx.TenantGuid,
                        GraphGUID = ctx.GraphGuid,
                        Name = doc.Key,
                        Data = DataTextJson(doc.Value)
                    }, token).ConfigureAwait(false);
                }

                AssertEqual("long", String.Join(",", await DataTextNodeNamesAsync(ctx, "alpha beta", token).ConfigureAwait(false)), "Words around an over-long word are indexed");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "\"alpha beta\"", token).ConfigureAwait(false)), "A skipped word still separates a phrase");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, longWord, token).ConfigureAwait(false)), "A word of 2048 bytes or more matches nothing instead of failing");
                AssertEqual("small", String.Join(",", await DataTextNodeNamesAsync(ctx, longWord + " OR gamma", token).ConfigureAwait(false)), "An over-long alternative is dropped from an OR group");
                AssertEqual("many", String.Join(",", await DataTextNodeNamesAsync(ctx, "w19999", token).ConfigureAwait(false)), "Words past position 16383 are indexed");
                AssertEqual("many", String.Join(",", await DataTextNodeNamesAsync(ctx, "\"w100 w101\"", token).ConfigureAwait(false)), "Phrases before position 16383 match");
                AssertEqual("", String.Join(",", await DataTextNodeNamesAsync(ctx, "oversized1", token).ConfigureAwait(false)), "A document over the 1 MB tsvector limit is stored but not indexed (documented limitation)");
                AssertEqual("small", String.Join(",", await DataTextNodeNamesAsync(ctx, "gamma", token).ConfigureAwait(false)), "Other documents are unaffected");
            }
        }

        private static async Task ExecuteDataTextUpgradeWordRulesAsync(CancellationToken token)
        {
            string connectionString = Environment.GetEnvironmentVariable(PostgresqlTestConnectionStringEnvironmentVariable)!;
            string schema = "lg_fts_wr_" + Guid.NewGuid().ToString("N").Substring(0, 12);
            Guid tenantGuid;
            Guid graphGuid;

            try
            {
                using (LiteGraphClient client = DataTextPostgresqlClient(connectionString, schema))
                {
                    client.InitializeRepository();
                    TenantMetadata tenant = await client.Tenant.Create(new TenantMetadata { Name = "word rules" }, token).ConfigureAwait(false);
                    Graph graph = await client.Graph.Create(new Graph { TenantGUID = tenant.GUID, Name = "word rules" }, token).ConfigureAwait(false);
                    tenantGuid = tenant.GUID;
                    graphGuid = graph.GUID;
                    await client.Node.Create(new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "digits", Data = DataTextJson("{\"t\":\"order ٣٤٥\"}") }, token).ConfigureAwait(false);
                    await client.Node.Create(new Node { TenantGUID = tenantGuid, GraphGUID = graphGuid, Name = "turkish", Data = DataTextJson("{\"t\":\"İstanbul\"}") }, token).ConfigureAwait(false);
                }

                AssertEqual(1L, await DataTextPgScalarAsync(connectionString, "SELECT COUNT(*) FROM \"" + schema + "\".schemamigrations WHERE version = 4;", token).ConfigureAwait(false), "A new schema records migration 4");

                // Turn the schema into a 10.3.0 schema: the original function, indexes built with it, and no migration 4 row.
                await DataTextPgExecuteAsync(connectionString,
                    "CREATE OR REPLACE FUNCTION \"" + schema + "\".litegraph_data_tsv(d TEXT) RETURNS tsvector "
                    + "LANGUAGE plpgsql IMMUTABLE PARALLEL SAFE COST 10000 SET search_path = pg_catalog, pg_temp AS $litegraph$ "
                    + "DECLARE t TEXT; BEGIN IF d IS NULL THEN RETURN ''::tsvector; END IF; "
                    + "SELECT string_agg(v #>> '{}', ' ') INTO t FROM jsonb_path_query(d::jsonb, 'strict $.**') AS v WHERE jsonb_typeof(v) = 'string'; "
                    + "IF t IS NULL THEN RETURN ''::tsvector; END IF; "
                    + "RETURN to_tsvector('simple'::regconfig, lower(regexp_replace(t, '[^[:alnum:]]+', ' ', 'g'))); "
                    + "EXCEPTION WHEN others THEN RETURN ''::tsvector; END $litegraph$; "
                    + "REINDEX INDEX \"" + schema + "\".idx_nodes_data_tsv; "
                    + "DELETE FROM \"" + schema + "\".schemamigrations WHERE version = 4;", token).ConfigureAwait(false);

                using (LiteGraphClient client = DataTextPostgresqlClient(connectionString, schema))
                {
                    client.InitializeRepository();
                    List<string> digits = new List<string>();
                    await foreach (Node n in client.Node.ReadMany(tenantGuid, graphGuid, null!, null!, null!, null!, "٣٤٥", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        digits.Add(n.Name);
                    AssertEqual("digits", String.Join(",", digits), "Arabic-Indic digits are searchable after migration 4");

                    List<string> turkish = new List<string>();
                    await foreach (Node n in client.Node.ReadMany(tenantGuid, graphGuid, null!, null!, null!, null!, "istanbul", EnumerationOrderEnum.NameAscending, 0, false, false, token).WithCancellation(token).ConfigureAwait(false))
                        turkish.Add(n.Name);
                    AssertEqual("", String.Join(",", turkish), "Dotted capital I is not lowercased to i, as in .NET");
                }

                AssertEqual(1L, await DataTextPgScalarAsync(connectionString, "SELECT COUNT(*) FROM \"" + schema + "\".schemamigrations WHERE version = 4;", token).ConfigureAwait(false), "Migration 4 is recorded once");
                AssertEqual(0L, await DataTextPgScalarAsync(connectionString,
                    "SELECT COUNT(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = '" + schema + "' AND p.proname = 'litegraph_data_tsv' AND p.prosrc LIKE '%to_tsvector%';", token).ConfigureAwait(false), "The 10.3.0 function body is replaced");
                AssertEqual(0L, await DataTextPgScalarAsync(connectionString,
                    "SELECT COUNT(*) FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = '" + schema + "' AND NOT i.indisvalid;", token).ConfigureAwait(false), "No invalid indexes remain");
                AssertEqual(3L, await DataTextPgScalarAsync(connectionString,
                    "SELECT COUNT(*) FROM pg_indexes WHERE schemaname = '" + schema + "' AND indexname IN ('idx_graphs_data_tsv','idx_nodes_data_tsv','idx_edges_data_tsv');", token).ConfigureAwait(false), "Three GIN indexes exist");

                string plan = await DataTextPgExplainAsync(connectionString,
                    "SET enable_seqscan = off; EXPLAIN SELECT guid FROM \"" + schema + "\".nodes WHERE \"" + schema + "\".litegraph_data_tsv(nodes.data) @@ '''order'''::tsquery;", token).ConfigureAwait(false);
                AssertTrue(plan.Contains("idx_nodes_data_tsv"), "The search expression matches the rebuilt GIN index: " + plan);
            }
            finally
            {
                await ScaleOutDropSchemaAsync(connectionString, schema, token).ConfigureAwait(false);
            }
        }

        #endregion
    }
}
