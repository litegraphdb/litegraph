namespace LiteGraph.GraphRepositories.Postgresql
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Globalization;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Npgsql;

    public partial class PostgresqlGraphRepository
    {
        /// <summary>
        /// Schema migration version that converts vectors.embeddings from BYTEA to pgvector.
        /// </summary>
        internal const int MigrationPgvectorEmbeddings = 1;

        /// <summary>
        /// Schema migration version that enforces unique built-in role names and unique chat turn sequences.
        /// </summary>
        internal const int MigrationIntegrityConstraints = 2;

        /// <summary>
        /// Schema migration version that adds the litegraph_data_tsv function and GIN expression indexes for data text search.
        /// </summary>
        internal const int MigrationDataTextIndex = 3;

        /// <summary>
        /// Schema migration version that rebuilds litegraph_data_tsv with the .NET word and lowercase rules and reindexes.
        /// </summary>
        internal const int MigrationDataTextWordRules = 4;

        /// <summary>
        /// Schema migration version that adds (tenantguid[, graphguid], createdutc, guid) indexes so paged reads in creation
        /// order seek an index instead of sorting the tenant's or graph's rows for every page (issue #40).
        /// </summary>
        internal const int MigrationEnumerationOrderIndexes = 5;

        /// <summary>
        /// Indexes added by migration 5, as table, index name, and column list.
        /// </summary>
        internal static readonly string[][] EnumerationOrderIndexes =
        {
            new string[] { "graphs", "idx_graphs_tenantguid_createdutc_guid", "tenantguid, createdutc, guid" },
            new string[] { "nodes", "idx_nodes_tenantguid_createdutc_guid", "tenantguid, createdutc, guid" },
            new string[] { "nodes", "idx_nodes_tenantguid_graphguid_createdutc_guid", "tenantguid, graphguid, createdutc, guid" },
            new string[] { "edges", "idx_edges_tenantguid_createdutc_guid", "tenantguid, createdutc, guid" },
            new string[] { "edges", "idx_edges_tenantguid_graphguid_createdutc_guid", "tenantguid, graphguid, createdutc, guid" },
            new string[] { "labels", "idx_labels_tenantguid_createdutc_guid", "tenantguid, createdutc, guid" },
            new string[] { "labels", "idx_labels_tenantguid_graphguid_createdutc_guid", "tenantguid, graphguid, createdutc, guid" },
            new string[] { "tags", "idx_tags_tenantguid_createdutc_guid", "tenantguid, createdutc, guid" },
            new string[] { "tags", "idx_tags_tenantguid_graphguid_createdutc_guid", "tenantguid, graphguid, createdutc, guid" },
            new string[] { "vectors", "idx_vectors_tenantguid_createdutc_guid", "tenantguid, createdutc, guid" },
            new string[] { "vectors", "idx_vectors_tenantguid_graphguid_createdutc_guid", "tenantguid, graphguid, createdutc, guid" }
        };

        /// <summary>
        /// Tables whose Data column is indexed for data text search.
        /// </summary>
        internal static readonly string[] DataTextTables = { "graphs", "nodes", "edges" };

        private async Task EnsureVectorExtensionAsync(CancellationToken token)
        {
            DataTable existing = await ExecuteNativeQueryAsync(
                "SELECT extversion FROM pg_extension WHERE extname = 'vector';", false, token).ConfigureAwait(false);

            if (existing == null || existing.Rows.Count < 1)
            {
                try
                {
                    await ExecuteNativeQueryAsync("CREATE EXTENSION IF NOT EXISTS vector;", false, token).ConfigureAwait(false);
                    Logging.Log(SeverityEnum.Info, "created the pgvector extension in database " + Settings.DatabaseName);
                }
                catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InsufficientPrivilege)
                {
                    throw new InvalidOperationException(
                        "LiteGraph requires the pgvector extension, and the database role '" + Settings.Username + "' is not permitted to create it. "
                        + "Ask a database administrator to run 'CREATE EXTENSION vector;' in database '" + Settings.DatabaseName + "', then restart LiteGraph.", e);
                }
                catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UndefinedFile || e.SqlState == PostgresErrorCodes.FeatureNotSupported)
                {
                    throw new InvalidOperationException(
                        "LiteGraph requires the pgvector extension, which is not installed on this PostgreSQL server. "
                        + "Use a PostgreSQL image that includes it (for example pgvector/pgvector:pg17) or install pgvector, then restart LiteGraph.", e);
                }
            }

            // Connections opened before the extension existed cached a type map without 'vector'.
            await _DataSource.ReloadTypesAsync(token).ConfigureAwait(false);
        }

        private async Task EnsureSchemaMigrationsTableAsync(CancellationToken token)
        {
            await ExecuteNativeQueryAsync(
                "CREATE TABLE IF NOT EXISTS " + QualifiedTable("schemamigrations") + " ("
                + "version INT PRIMARY KEY, "
                + "description TEXT NOT NULL, "
                + "appliedutc VARCHAR(64) NOT NULL"
                + ");",
                false,
                token).ConfigureAwait(false);
        }

        private async Task<bool> IsMigrationAppliedAsync(int version, CancellationToken token)
        {
            DataTable result = await ExecuteNativeQueryAsync(
                "SELECT version FROM " + QualifiedTable("schemamigrations") + " WHERE version = " + version + ";",
                false,
                token).ConfigureAwait(false);
            return result != null && result.Rows.Count > 0;
        }

        private string RecordMigrationSql(int version, string description)
        {
            return "INSERT INTO " + QualifiedTable("schemamigrations") + " (version, description, appliedutc) VALUES ("
                + version + ", "
                + "'" + Sanitizer.Sanitize(description) + "', "
                + "'" + DateTime.UtcNow.ToString(TimestampFormat, CultureInfo.InvariantCulture) + "') "
                + "ON CONFLICT (version) DO NOTHING;";
        }

        private async Task MigrateEmbeddingsToPgvectorAsync(CancellationToken token)
        {
            if (await IsMigrationAppliedAsync(MigrationPgvectorEmbeddings, token).ConfigureAwait(false)) return;

            string vectors = QualifiedTable("vectors");
            string columnType = await GetColumnTypeAsync("vectors", "embeddings", token).ConfigureAwait(false);

            if (String.Equals(columnType, "vector", StringComparison.OrdinalIgnoreCase))
            {
                // New installation: the table was created with a pgvector column.
                await ExecuteNativeQueryAsync(RecordMigrationSql(MigrationPgvectorEmbeddings, "vectors.embeddings stored as pgvector"), false, token).ConfigureAwait(false);
                return;
            }

            if (!String.Equals(columnType, "bytea", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected type '" + columnType + "' for column vectors.embeddings in schema " + Schema + "; expected bytea or vector.");

            Logging.Log(SeverityEnum.Info, "migrating vectors.embeddings from BYTEA to pgvector in schema " + Schema + "; this runs once and may take a while for large vector sets");

            await ExecuteNativeQueryAsync("ALTER TABLE " + vectors + " ADD COLUMN IF NOT EXISTS embeddings_pgvector vector;", false, token).ConfigureAwait(false);

            string lastGuid = "";
            long converted = 0;
            long skipped = 0;

            while (true)
            {
                token.ThrowIfCancellationRequested();

                DataTable batch = await ExecuteNativeQueryAsync(
                    "SELECT guid, embeddings FROM " + vectors + " "
                    + "WHERE guid > '" + Sanitizer.Sanitize(lastGuid) + "' "
                    + "AND embeddings_pgvector IS NULL AND embeddings IS NOT NULL "
                    + "ORDER BY guid ASC LIMIT " + EmbeddingMigrationBatchSize + ";",
                    false,
                    token).ConfigureAwait(false);

                if (batch == null || batch.Rows.Count < 1) break;

                List<string> values = new List<string>();
                foreach (DataRow row in batch.Rows)
                {
                    string guid = row["guid"].ToString();
                    lastGuid = guid;

                    byte[] blob = row["embeddings"] as byte[];
                    if (blob == null || blob.Length < 4 || blob.Length % 4 != 0)
                    {
                        skipped++;
                        Logging.Log(SeverityEnum.Warn, "skipping vector " + guid + " during pgvector migration: stored embedding is empty or not a float32 array");
                        continue;
                    }

                    List<float> floats = Converters.BlobToVector(blob);
                    if (floats.Count < 1)
                    {
                        skipped++;
                        Logging.Log(SeverityEnum.Warn, "skipping vector " + guid + " during pgvector migration: stored embedding is empty or not a float32 array");
                        continue;
                    }

                    string text;
                    try
                    {
                        text = Converters.VectorToText(floats);
                    }
                    catch (ArgumentException e)
                    {
                        skipped++;
                        Logging.Log(SeverityEnum.Warn, "skipping vector " + guid + " during pgvector migration: " + e.Message);
                        continue;
                    }

                    values.Add("('" + Sanitizer.Sanitize(guid) + "', '" + text + "', " + floats.Count.ToString(CultureInfo.InvariantCulture) + ")");
                }

                if (values.Count > 0)
                {
                    StringBuilder update = new StringBuilder();
                    update.Append("UPDATE " + vectors + " AS v SET embeddings_pgvector = d.e::vector, dimensionality = d.dims ");
                    update.Append("FROM (VALUES ");
                    update.Append(String.Join(", ", values));
                    update.Append(") AS d(guid, e, dims) WHERE v.guid = d.guid;");
                    await ExecuteNativeQueryAsync(update.ToString(), true, token).ConfigureAwait(false);
                    converted += values.Count;
                }

                Logging.Log(SeverityEnum.Info, "pgvector migration progress: " + converted + " converted, " + skipped + " skipped");
                if (batch.Rows.Count < EmbeddingMigrationBatchSize) break;
            }

            await ExecuteNativeQueryAsync(
                "ALTER TABLE " + vectors + " DROP COLUMN embeddings; "
                + "ALTER TABLE " + vectors + " RENAME COLUMN embeddings_pgvector TO embeddings; "
                + RecordMigrationSql(MigrationPgvectorEmbeddings, "vectors.embeddings converted from BYTEA to pgvector"),
                true,
                token).ConfigureAwait(false);

            Logging.Log(SeverityEnum.Info, "pgvector migration complete: " + converted + " converted, " + skipped + " skipped");
        }

        private async Task EnsureIntegrityConstraintsAsync(CancellationToken token)
        {
            if (await IsMigrationAppliedAsync(MigrationIntegrityConstraints, token).ConfigureAwait(false)) return;

            string roles = QualifiedTable("authorizationroles");
            string userRoles = QualifiedTable("userroleassignments");
            string credentialScopes = QualifiedTable("credentialscopeassignments");
            string turns = QualifiedTable("chatturns");

            // Concurrent first starts could seed a built-in role more than once.  Keep the oldest copy of each built-in
            // (tenant, name) pair (user-defined roles are never touched), re-point assignments at it, and delete the rest before adding the unique index.
            string dedupeRoles =
                "WITH ranked AS ("
                + "SELECT guid, FIRST_VALUE(guid) OVER (PARTITION BY COALESCE(tenantguid, ''), name ORDER BY createdutc ASC NULLS LAST, guid ASC) AS keeper "
                + "FROM " + roles + " WHERE builtin = 1), "
                + "dupes AS (SELECT guid, keeper FROM ranked WHERE guid <> keeper) "
                + "UPDATE " + userRoles + " AS u SET roleguid = dupes.keeper FROM dupes WHERE u.roleguid = dupes.guid; "
                + "WITH ranked AS ("
                + "SELECT guid, FIRST_VALUE(guid) OVER (PARTITION BY COALESCE(tenantguid, ''), name ORDER BY createdutc ASC NULLS LAST, guid ASC) AS keeper "
                + "FROM " + roles + " WHERE builtin = 1), "
                + "dupes AS (SELECT guid, keeper FROM ranked WHERE guid <> keeper) "
                + "UPDATE " + credentialScopes + " AS c SET roleguid = dupes.keeper FROM dupes WHERE c.roleguid = dupes.guid; "
                + "WITH ranked AS ("
                + "SELECT guid, FIRST_VALUE(guid) OVER (PARTITION BY COALESCE(tenantguid, ''), name ORDER BY createdutc ASC NULLS LAST, guid ASC) AS keeper "
                + "FROM " + roles + " WHERE builtin = 1) "
                + "DELETE FROM " + roles + " WHERE guid IN (SELECT guid FROM ranked WHERE guid <> keeper); "
                + "CREATE UNIQUE INDEX IF NOT EXISTS " + QuoteIdentifier("uq_authorizationroles_tenant_name") + " ON " + roles + " ((COALESCE(tenantguid, '')), name) WHERE builtin = 1;";

            // Two nodes appending to one thread could both take MAX(sequence) + 1.  Renumber any thread with
            // duplicate sequences in (sequence, created, guid) order before adding the unique index.
            string dedupeTurns =
                "WITH dupthreads AS (SELECT threadguid FROM " + turns + " GROUP BY threadguid, sequence HAVING COUNT(*) > 1), "
                + "renumbered AS (SELECT guid, ROW_NUMBER() OVER (PARTITION BY threadguid ORDER BY sequence ASC, createdutc ASC, guid ASC) AS rn "
                + "FROM " + turns + " WHERE threadguid IN (SELECT threadguid FROM dupthreads)) "
                + "UPDATE " + turns + " AS t SET sequence = renumbered.rn FROM renumbered WHERE t.guid = renumbered.guid; "
                + "CREATE UNIQUE INDEX IF NOT EXISTS " + QuoteIdentifier("uq_chatturns_thread_sequence") + " ON " + turns + " (threadguid, sequence);";

            await ExecuteNativeQueryAsync(
                dedupeRoles + " " + dedupeTurns + " "
                + RecordMigrationSql(MigrationIntegrityConstraints, "unique built-in role names and unique chat turn sequences"),
                true,
                token).ConfigureAwait(false);
        }

        private async Task<bool> EnsureDataTextIndexAsync(CancellationToken token)
        {
            if (await IsMigrationAppliedAsync(MigrationDataTextIndex, token).ConfigureAwait(false)) return false;

            Logging.Log(SeverityEnum.Info, "creating data text search indexes in schema " + Schema + "; this runs once and builds without blocking writes");

            await CreateDataTextFunctionAsync(token).ConfigureAwait(false);

            foreach (string table in DataTextTables)
            {
                token.ThrowIfCancellationRequested();
                string indexName = "idx_" + table + "_data_tsv";

                // A failed CREATE INDEX CONCURRENTLY leaves an INVALID index behind; drop it so it is rebuilt.
                DataTable invalid = await ExecuteNativeQueryAsync(
                    "SELECT c.relname FROM pg_index i "
                    + "INNER JOIN pg_class c ON c.oid = i.indexrelid "
                    + "INNER JOIN pg_namespace n ON n.oid = c.relnamespace "
                    + "WHERE n.nspname = '" + Sanitizer.Sanitize(Schema) + "' "
                    + "AND c.relname = '" + indexName + "' "
                    + "AND NOT i.indisvalid;",
                    false,
                    token).ConfigureAwait(false);

                if (invalid != null && invalid.Rows.Count > 0)
                {
                    Logging.Log(SeverityEnum.Warn, "dropping invalid index " + indexName + " left by an interrupted build; it will be rebuilt");
                    await ExecuteUntimedStatementAsync(
                        "DROP INDEX CONCURRENTLY IF EXISTS " + QuoteIdentifier(Schema) + "." + QuoteIdentifier(indexName) + ";",
                        token).ConfigureAwait(false);
                }

                DateTime started = DateTime.UtcNow;

                // CONCURRENTLY must run as its own statement outside a transaction block.  No new column, no table rewrite.
                await ExecuteUntimedStatementAsync(
                    "CREATE INDEX CONCURRENTLY IF NOT EXISTS " + QuoteIdentifier(indexName) + " "
                    + "ON " + QualifiedTable(table) + " USING GIN (" + QuoteIdentifier(Schema) + ".litegraph_data_tsv(data));",
                    token).ConfigureAwait(false);

                // Gather statistics for the new index expression so the first searches are planned well.
                await ExecuteUntimedStatementAsync("ANALYZE " + QualifiedTable(table) + ";", token).ConfigureAwait(false);

                Logging.Log(SeverityEnum.Info, "data text index " + indexName + " ready in " + (long)(DateTime.UtcNow - started).TotalMilliseconds + "ms");
            }

            await ExecuteNativeQueryAsync(
                RecordMigrationSql(MigrationDataTextIndex, "litegraph_data_tsv function and GIN indexes for data text search"),
                false,
                token).ConfigureAwait(false);

            return true;
        }

        private async Task EnsureDataTextWordRulesAsync(bool functionCurrent, CancellationToken token)
        {
            if (await IsMigrationAppliedAsync(MigrationDataTextWordRules, token).ConfigureAwait(false)) return;

            // When migration 3 ran in this same start, it already built the indexes with the current function.
            if (!functionCurrent)
            {
                Logging.Log(SeverityEnum.Info, "rebuilding data text search indexes in schema " + Schema + " with the current word rules; this runs once and does not block writes");

                await CreateDataTextFunctionAsync(token).ConfigureAwait(false);

                foreach (string table in DataTextTables)
                {
                    token.ThrowIfCancellationRequested();
                    string indexName = "idx_" + table + "_data_tsv";

                    // An interrupted REINDEX CONCURRENTLY leaves an INVALID <index>_ccnew index behind; drop it.
                    DataTable leftovers = await ExecuteNativeQueryAsync(
                        "SELECT c.relname FROM pg_index i "
                        + "INNER JOIN pg_class c ON c.oid = i.indexrelid "
                        + "INNER JOIN pg_namespace n ON n.oid = c.relnamespace "
                        + "WHERE n.nspname = '" + Sanitizer.Sanitize(Schema) + "' "
                        + "AND c.relname LIKE '" + indexName + "\\_ccnew%' "
                        + "AND NOT i.indisvalid;",
                        false,
                        token).ConfigureAwait(false);

                    if (leftovers != null)
                    {
                        foreach (DataRow row in leftovers.Rows)
                        {
                            string leftover = row["relname"].ToString();
                            Logging.Log(SeverityEnum.Warn, "dropping invalid index " + leftover + " left by an interrupted rebuild");
                            await ExecuteUntimedStatementAsync(
                                "DROP INDEX CONCURRENTLY IF EXISTS " + QuoteIdentifier(Schema) + "." + QuoteIdentifier(leftover) + ";",
                                token).ConfigureAwait(false);
                        }
                    }

                    DateTime started = DateTime.UtcNow;

                    await ExecuteUntimedStatementAsync(
                        "CREATE INDEX CONCURRENTLY IF NOT EXISTS " + QuoteIdentifier(indexName) + " "
                        + "ON " + QualifiedTable(table) + " USING GIN (" + QuoteIdentifier(Schema) + ".litegraph_data_tsv(data));",
                        token).ConfigureAwait(false);

                    // REINDEX CONCURRENTLY builds a replacement with the new function and swaps it in; writes continue.
                    await ExecuteUntimedStatementAsync(
                        "REINDEX INDEX CONCURRENTLY " + QuoteIdentifier(Schema) + "." + QuoteIdentifier(indexName) + ";",
                        token).ConfigureAwait(false);

                    await ExecuteUntimedStatementAsync("ANALYZE " + QualifiedTable(table) + ";", token).ConfigureAwait(false);

                    Logging.Log(SeverityEnum.Info, "data text index " + indexName + " rebuilt in " + (long)(DateTime.UtcNow - started).TotalMilliseconds + "ms");
                }
            }

            await ExecuteNativeQueryAsync(
                RecordMigrationSql(MigrationDataTextWordRules, "litegraph_data_tsv uses the .NET word and lowercase rules"),
                false,
                token).ConfigureAwait(false);
        }

        private async Task EnsureEnumerationOrderIndexesAsync(CancellationToken token)
        {
            if (await IsMigrationAppliedAsync(MigrationEnumerationOrderIndexes, token).ConfigureAwait(false)) return;

            Logging.Log(SeverityEnum.Info, "creating enumeration order indexes in schema " + Schema + "; this runs once and builds without blocking writes");

            foreach (string[] index in EnumerationOrderIndexes)
            {
                token.ThrowIfCancellationRequested();
                string table = index[0];
                string indexName = index[1];

                // A failed CREATE INDEX CONCURRENTLY leaves an INVALID index behind; drop it so it is rebuilt.
                DataTable invalid = await ExecuteNativeQueryAsync(
                    "SELECT c.relname FROM pg_index i "
                    + "INNER JOIN pg_class c ON c.oid = i.indexrelid "
                    + "INNER JOIN pg_namespace n ON n.oid = c.relnamespace "
                    + "WHERE n.nspname = '" + Sanitizer.Sanitize(Schema) + "' "
                    + "AND c.relname = '" + indexName + "' "
                    + "AND NOT i.indisvalid;",
                    false,
                    token).ConfigureAwait(false);

                if (invalid != null && invalid.Rows.Count > 0)
                {
                    Logging.Log(SeverityEnum.Warn, "dropping invalid index " + indexName + " left by an interrupted build; it will be rebuilt");
                    await ExecuteUntimedStatementAsync(
                        "DROP INDEX CONCURRENTLY IF EXISTS " + QuoteIdentifier(Schema) + "." + QuoteIdentifier(indexName) + ";",
                        token).ConfigureAwait(false);
                }

                DateTime started = DateTime.UtcNow;

                // CONCURRENTLY must run as its own statement outside a transaction block.  Writes continue during the build.
                await ExecuteUntimedStatementAsync(
                    "CREATE INDEX CONCURRENTLY IF NOT EXISTS " + QuoteIdentifier(indexName) + " "
                    + "ON " + QualifiedTable(table) + " (" + index[2] + ");",
                    token).ConfigureAwait(false);

                Logging.Log(SeverityEnum.Info, "enumeration order index " + indexName + " ready in " + (long)(DateTime.UtcNow - started).TotalMilliseconds + "ms");
            }

            await ExecuteNativeQueryAsync(
                RecordMigrationSql(MigrationEnumerationOrderIndexes, "tenantguid, graphguid, createdutc, guid indexes for paged reads"),
                false,
                token).ConfigureAwait(false);
        }

        private async Task CreateDataTextFunctionAsync(CancellationToken token)
        {
            // The function splits and lowercases text exactly as DataQuery.SplitWords does in .NET, so the stored lexemes are
            // the words the query parser produces:
            //   1. Every JSON string value is extracted (keys, numbers, booleans, and nulls are not).  Invalid JSON yields an
            //      empty vector instead of failing the write.
            //   2. Every run of characters that are not Unicode letters or numbers (DataQuery.IsWordRune) becomes a space.  The
            //      bracket expression lists explicit code point ranges generated from .NET, so it does not depend on the
            //      database's LC_CTYPE, collation, or Unicode version.
            //   3. Text is lowercased with a Unicode collation (pg_c_utf8 or und-x-icu, else the database default).  Characters
            //      that this server lowercases differently from .NET ToLowerInvariant (for example U+0130, letters newer than
            //      the server's Unicode tables, and capital sigma, which ICU lowercases by context) are swapped for private-use
            //      placeholders first and replaced with the .NET result afterwards.
            //   4. The tsvector is built from 'word':position literals rather than to_tsvector, so PostgreSQL's locale-dependent
            //      text search parser never sees the words.  PostgreSQL clamps positions above 16383; words of 2048 UTF-8 bytes
            //      or more cannot be stored and are skipped (their position still counts).
            // COST 10000 tells the planner that calling the function per row is expensive, so it uses the GIN index even
            // when statistics are stale (for example right after a bulk load) instead of filtering rows one by one.
            string collation = await SelectDataTextCollationAsync(token).ConfigureAwait(false);
            string collate = collation == null ? "" : " COLLATE " + QuoteIdentifier(collation);
            if (collation == null)
                Logging.Log(SeverityEnum.Warn, "neither pg_c_utf8 nor und-x-icu collation is available; data text search lowercases with the database locale and corrects each difference from .NET");

            StringBuilder wordClass = new StringBuilder();
            List<string> wordChars = new List<string>();
            int rangeStart = -1;
            int rangeEnd = -1;
            for (int cp = 0; cp <= 0x10FFFF; cp++)
            {
                if (cp >= 0xD800 && cp <= 0xDFFF) continue;
                if (!DataQuery.IsWordRune(new Rune(cp))) continue;
                wordChars.Add(Char.ConvertFromUtf32(cp));
                if (rangeStart >= 0 && cp == rangeEnd + 1)
                {
                    rangeEnd = cp;
                    continue;
                }

                AppendDataTextRange(wordClass, rangeStart, rangeEnd);
                rangeStart = cp;
                rangeEnd = cp;
            }

            AppendDataTextRange(wordClass, rangeStart, rangeEnd);

            Dictionary<string, string> serverLower = await ReadServerLowercaseAsync(wordChars, collate, token).ConfigureAwait(false);

            StringBuilder from = new StringBuilder();
            StringBuilder placeholders = new StringBuilder();
            StringBuilder to = new StringBuilder();
            int corrections = 0;
            foreach (string c in wordChars)
            {
                string expected = c.ToLowerInvariant();
                string actual = serverLower.TryGetValue(c, out string lowered) ? lowered : c;
                if (expected == actual && c != "Σ") continue;

                from.Append(c);
                placeholders.Append(Char.ConvertFromUtf32(0xF0000 + corrections));
                to.Append(expected);
                corrections++;
            }

            Logging.Log(SeverityEnum.Debug, "data text search corrects " + corrections + " lowercase mappings to match .NET");

            // Word characters, placeholders, and their lowercase forms never include a quote or backslash.
            await ExecuteNativeQueryAsync(
                "CREATE OR REPLACE FUNCTION " + QuoteIdentifier(Schema) + ".litegraph_data_tsv(d TEXT) RETURNS tsvector "
                + "LANGUAGE plpgsql IMMUTABLE PARALLEL SAFE COST 10000 SET search_path = pg_catalog, pg_temp AS $litegraph$ "
                + "DECLARE t TEXT; v TEXT; "
                + "BEGIN "
                + "IF d IS NULL THEN RETURN ''::tsvector; END IF; "
                + "SELECT string_agg(x #>> '{}', ' ') INTO t FROM jsonb_path_query(d::jsonb, 'strict $.**') AS x WHERE jsonb_typeof(x) = 'string'; "
                + "IF t IS NULL THEN RETURN ''::tsvector; END IF; "
                + "t := regexp_replace(t COLLATE \"C\", '[^" + wordClass + "]+', ' ', 'g'); "
                + "t := translate(t, '" + from + "', '" + placeholders + "'); "
                + "t := lower(t" + collate + "); "
                + "t := translate(t, '" + placeholders + "', '" + to + "'); "
                + "SELECT string_agg('''' || w || ''':' || LEAST(n, 16383), ' ') INTO v "
                + "FROM regexp_split_to_table(btrim(t), ' ') WITH ORDINALITY AS s(w, n) WHERE w <> '' AND octet_length(w) < 2048; "
                + "IF v IS NULL THEN RETURN ''::tsvector; END IF; "
                + "RETURN v::tsvector; "
                + "EXCEPTION WHEN others THEN RETURN ''::tsvector; "
                + "END $litegraph$;",
                false,
                token).ConfigureAwait(false);
        }

        private async Task<Dictionary<string, string>> ReadServerLowercaseAsync(List<string> wordChars, string collate, CancellationToken token)
        {
            // Every word character that this server's lower() changes, with its lowercase form, in one round trip.
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);

            await using (NpgsqlConnection conn = await _DataSource.OpenConnectionAsync(token).ConfigureAwait(false))
            await using (NpgsqlCommand cmd = new NpgsqlCommand(
                "SELECT c, lower(c" + collate + ") AS l FROM unnest(@chars) AS c WHERE lower(c" + collate + ") <> c;", conn))
            {
                cmd.Parameters.AddWithValue("chars", wordChars.ToArray());
                await using (NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                        ret[reader.GetString(0)] = reader.GetString(1);
                }
            }

            return ret;
        }

        private static void AppendDataTextRange(StringBuilder sb, int start, int end)
        {
            if (start < 0) return;
            sb.Append(Char.ConvertFromUtf32(start));
            if (end == start) return;
            if (end > start + 1) sb.Append('-');
            sb.Append(Char.ConvertFromUtf32(end));
        }

        private async Task<string> SelectDataTextCollationAsync(CancellationToken token)
        {
            // pg_c_utf8 (PostgreSQL 17+) uses simple Unicode case mapping, the same as .NET ToLowerInvariant and SQLite
            // unicode61; und-x-icu is the fallback on older servers built with ICU.
            DataTable result = await ExecuteNativeQueryAsync(
                "SELECT collname FROM pg_collation WHERE collname IN ('pg_c_utf8', 'und-x-icu') "
                + "AND collencoding IN (-1, pg_char_to_encoding('UTF8')) "
                + "ORDER BY CASE collname WHEN 'pg_c_utf8' THEN 0 ELSE 1 END LIMIT 1;",
                false,
                token).ConfigureAwait(false);

            if (result == null || result.Rows.Count < 1) return null;
            return result.Rows[0]["collname"].ToString();
        }

        private async Task ExecuteUntimedStatementAsync(string statement, CancellationToken token)
        {
            // Index builds on large tables can run far longer than CommandTimeoutSeconds; a client-side timeout would cancel
            // the build and leave an INVALID index.  Runs one native statement on its own connection with no command timeout.
            if (Logging.LogQueries) Logging.Log(SeverityEnum.Debug, "query: " + statement);

            await using (NpgsqlConnection conn = await _DataSource.OpenConnectionAsync(token).ConfigureAwait(false))
            await using (NpgsqlCommand cmd = new NpgsqlCommand(statement, conn))
            {
                cmd.CommandTimeout = 0;
                await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            }
        }

        private async Task<string> GetColumnTypeAsync(string table, string column, CancellationToken token)
        {
            DataTable result = await ExecuteNativeQueryAsync(
                "SELECT udt_name FROM information_schema.columns "
                + "WHERE table_schema = '" + Sanitizer.Sanitize(Schema) + "' "
                + "AND table_name = '" + Sanitizer.Sanitize(table) + "' "
                + "AND column_name = '" + Sanitizer.Sanitize(column) + "';",
                false,
                token).ConfigureAwait(false);

            if (result == null || result.Rows.Count < 1) return null;
            return result.Rows[0]["udt_name"].ToString();
        }

        internal string QualifiedTable(string table)
        {
            return QuoteIdentifier(Schema) + "." + QuoteIdentifier(table);
        }
    }
}
