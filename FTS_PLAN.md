# Full-Text Search over `Data` — Implementation Plan (target v10.3.0)

Status: implemented on branch `feature/v10.3.0` (2026-12-01). See §15 for where the implementation differs from the
original plan and why. Author: drafted with Claude Code, 2026-12-01.

## 1. Goal and constraints

Let callers find graphs, nodes, and edges by words that appear anywhere in their `Data` JSON, on both
SQLite and PostgreSQL, with the same results on both.

| Constraint | How this plan meets it |
|---|---|
| Works for existing deployments | Index structures are created and back-filled automatically at startup (SQLite: `Ensure…` step; PostgreSQL: numbered migration). No manual steps, no export/import. Downgrade leaves harmless artifacts. |
| Not a heavy lift | One new optional request field, one shared query parser, three SQL fragments per backend, no new routes, no new settings, no ranking. Matching is plugged into the existing `WHERE` clause builders, so ordering, paging, `Skip`, continuation tokens, counts, labels, tags, and `Expr` keep working unchanged. |
| Minor-version API change only | Purely additive: a nullable `DataQuery` property on `SearchRequest` and `EnumerationRequest`, additive interface overloads with default implementations, an optional MCP tool argument. Null fields are not serialized (`JsonIgnoreCondition.WhenWritingNull`), so existing JSON output and baselines are unchanged. |

### Non-goals (v10.3)

- Relevance ranking or scores (`bm25` and `ts_rank` are not comparable; results keep the requested `Ordering`).
- Stemming, stop words, language configurations, fuzzy matching.
- Indexing non-string JSON values (numbers, booleans) — strings only.
- Full-text search on `Name`, labels, tags, or vector `Content` (possible follow-ups, §12).
- Combining `DataQuery` with vector search; graph query DSL (`docs/DSL.md`) support.

## 2. User-facing behavior

### 2.1 Request field

```jsonc
POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/search
{
  "Labels": ["person"],
  "DataQuery": "\"new york\" engineer*",   // new, optional
  "Ordering": "CreatedDescending"
}
```

Applies to:

- `POST …/graphs/search`, `POST …/nodes/search`, `POST …/edges/search` (`SearchRequest`)
- `POST /v2.0/…/enumerate` for graphs, nodes, edges (`EnumerationRequest`)
- Library: `client.Graph/Node/Edge.ReadMany(…)` overloads and `Enumerate(EnumerationRequest)`
- MCP: `graph_search`, `node_search`, `edge_search`, `graph_enumerate`, `node_enumerate`, `edge_enumerate`

`DataQuery` is ANDed with every other filter. `null` or whitespace-only means "no text filter" (today's behavior).

### 2.2 Query syntax (LiteGraph's own, deliberately small)

Parsed in C# by one shared parser, then emitted per backend — users never write FTS5 or tsquery syntax, so the two
backends cannot drift on syntax and there is no injection surface.

| Input | Meaning |
|---|---|
| `alpha beta` | documents containing both `alpha` and `beta` (AND) |
| `"new york"` | the phrase: `new` immediately followed by `york` within one string value |
| `eng*` | prefix: any word starting with `eng` (prefix must be ≥ 2 characters) |
| `alpha OR beta` | either (uppercase `OR`; binds tighter than the implicit AND) |

Normalization, identical on both backends:

- Case-insensitive; Unicode letters and digits are word characters; **everything else is a separator**
  (so `foo-bar` is the two words `foo bar`, `a.b@c.com` is `a b c com`). A bare term containing separators becomes a
  phrase (`foo-bar` → `"foo bar"`).
- Diacritics are **not** folded (`café` ≠ `cafe`) — PostgreSQL `simple` does not fold, so SQLite is configured not to.
- Limits: max 1024 characters, max 32 terms. Exceeding them, an empty phrase, a dangling `OR`, an unterminated quote,
  or a 1-character prefix returns **400 Bad Request** with a specific message (library: `ArgumentException`).

### 2.3 What is indexed

Every JSON **string value** anywhere in `Data` (nested objects and arrays included). Keys are not indexed — searching
`name` does not match every object that has a `name` property. Numbers and booleans are not indexed. Phrases that
span two different string values have unspecified behavior and are excluded from parity guarantees.

## 3. Shared library work (backend-agnostic)

| Item | File(s) |
|---|---|
| `DataQuery` property (nullable string, XML docs with syntax and limits) | `src/LiteGraph/SearchRequest.cs`, `src/LiteGraph/EnumerationRequest.cs` |
| Parser → small AST (`DataQueryTerm`, `DataQueryPhrase`, `DataQueryOr`, …; one class per file per style guide) | new `src/LiteGraph/Search/DataQueryParser.cs` + AST classes |
| Per-backend emitters: `ToFts5Match(ast)` and `ToTsQuery(ast)`; every term is re-quoted/escaped by the emitter | new `src/LiteGraph/GraphRepositories/Sqlite/DataQueryFts5.cs`, `src/LiteGraph/GraphRepositories/Postgresql/DataQueryTsQuery.cs` |
| Validation in client layer (guard clauses, limits) | `src/LiteGraph/Client/Implementations/{Graph,Node,Edge}Methods.cs` |
| Additive `ReadMany(…, string dataQuery, …)` overloads on `IGraphMethods` / `INodeMethods` / `IEdgeMethods` as **default interface methods** that delegate to the existing overload when `dataQuery` is null and throw `NotSupportedException` otherwise — third-party implementers keep compiling. Existing signatures untouched. | `src/LiteGraph/GraphRepositories/Interfaces/*.cs`, client interfaces |
| Thread `dataQuery` through the internal query builders (`NodeQueries`, `EdgeQueries`, `GraphQueries`) next to `Expr`, including `GetRecordCount` so `TotalRecords`/`RecordsRemaining` stay correct | both `Queries/` folders and `Implementations/` |
| AOT metadata: no new serialized types beyond the string property; confirm `LiteGraphJsonContext` regenerates and the parity list needs no change | `Serialization/LiteGraphJsonContext.cs` |

Cache note: client object caches key on GUID, not on queries, so no cache invalidation work is required.

## 4. SQLite (FTS5)

### 4.1 Schema (created in `SqliteGraphRepository`, not in `CreateTablesAndIndices()`)

A new `EnsureDataTextIndex()` step runs after `CreateTablesAndIndices()` alongside the existing `Ensure…` methods
(`SqliteGraphRepository.cs:351-356`). Keeping it out of `CreateTablesAndIndices()` lets it detect "new vs. existing"
and back-fill exactly once.

Per object type (`graphs`, `nodes`, `edges`):

```sql
CREATE VIRTUAL TABLE IF NOT EXISTS 'nodes_fts' USING fts5(
    guid,                 -- tokenized so deletes can use the index (see 4.3)
    text,
    tokenize = 'unicode61 remove_diacritics 0'
);
```

Indexed text expression (strings only, invalid JSON tolerated):

```sql
CASE WHEN json_valid(NEW.data)
     THEN (SELECT group_concat(value, ' ') FROM json_tree(NEW.data) WHERE type = 'text')
     ELSE NULL END
```

### 4.2 Synchronization: triggers

`AFTER INSERT`, `AFTER UPDATE OF data`, `AFTER DELETE` on each base table. Triggers catch every write path
(`Create`, `CreateMany`, `Update`, cascading deletes, transactions, import) with no repository code changes, and keep
working if an older LiteGraph version writes to the same file after a downgrade.

### 4.3 Why key on `guid`, not `rowid`

The base tables use implicit rowids, which `VACUUM`/`VACUUM INTO` (used by backup, `AdminMethods.cs:45`) may
renumber. The FTS row therefore carries the GUID. Deletes use the FTS index itself, not a scan:

```sql
DELETE FROM nodes_fts WHERE nodes_fts MATCH 'guid : "' || OLD.guid || '"';
```

### 4.4 Back-fill for existing databases

If `EnsureDataTextIndex()` creates the table (checked via `sqlite_master`), it back-fills in one transaction:
`INSERT INTO nodes_fts (guid, text) SELECT guid, <expr over data> FROM nodes;` Logged with row count and duration
at `Info`. In-memory mode: the FTS tables live in the database, so `BackupDatabase` load/flush carries them over.

### 4.5 Query fragment

Emitted by `Sqlite/Converters.cs` next to the `Expr` clause:

```sql
AND nodes.guid IN (SELECT guid FROM nodes_fts WHERE nodes_fts MATCH '{text} : (<emitted query>)')
```

The `{text}` column filter ensures user terms never match GUID tokens. The emitted string comes only from the AST.

### 4.6 FTS5 availability

`SQLitePCLRaw.bundle_e_sqlite3` ships with FTS5. `EnsureDataTextIndex()` verifies with
`PRAGMA compile_options` (`ENABLE_FTS5`); if a custom SQLite provider lacks it, log one `Warn`, skip creation, and
make `DataQuery` return a clear `NotSupportedException` → 400. Everything else keeps working.

## 5. PostgreSQL (tsvector + GIN expression index)

### 5.1 Migration 3 (`PostgresqlGraphRepository.Migrations.cs`)

`internal const int MigrationDataTextIndex = 3;` recorded in `schemamigrations`, run under the existing `schema`
lock (so exactly one cluster node performs it).

1. An immutable SQL function in the LiteGraph schema that mirrors SQLite's normalization:

   ```sql
   CREATE OR REPLACE FUNCTION <schema>.litegraph_data_tsv(d TEXT) RETURNS tsvector
   LANGUAGE plpgsql IMMUTABLE PARALLEL SAFE AS $$
   BEGIN
     RETURN to_tsvector('simple', regexp_replace(
       (SELECT string_agg(v #>> '{}', ' ')
          FROM jsonb_path_query(d::jsonb, 'strict $.**') AS v
         WHERE jsonb_typeof(v) = 'string'),
       '[^[:alnum:]]+', ' ', 'g'));
   EXCEPTION WHEN others THEN
     RETURN ''::tsvector;   -- invalid JSON never fails a write or the migration
   END $$;
   ```

   Replacing every non-alphanumeric run with a space before `to_tsvector` neutralizes the PostgreSQL parser's special
   handling of emails, URLs, hyphenated words, and decimals, which is what makes token parity with FTS5 `unicode61`
   achievable.

2. One GIN **expression index** per table, built without blocking writes:

   ```sql
   CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_nodes_data_tsv
       ON <schema>.nodes USING GIN (<schema>.litegraph_data_tsv(data));
   ```

   No new column, no table rewrite, no `ACCESS EXCLUSIVE` lock, no write-path code. `CONCURRENTLY` runs outside a
   transaction; if a previous attempt left an `INVALID` index (`pg_index.indisvalid = false`), drop and recreate it
   before recording the migration.

### 5.2 Query fragment

Emitted by `Postgresql/Converters.cs` in native form (marked so `PostgresqlSqlTranslator` passes it through, with a
translator unit test):

```sql
AND <schema>.litegraph_data_tsv(nodes.data) @@ to_tsquery('simple', '<emitted query>')
```

Emitter output: `a & b`, `new <-> york`, `eng:*`, `(a | b)`; each lexeme single-quoted and escaped.

### 5.3 Cluster mode and rolling upgrades

- Nodes stay stateless; the index lives in the database. No locks on the read path.
- **Rolling-upgrade caveat:** an un-upgraded node ignores the unknown `DataQuery` JSON property and returns
  unfiltered results. Documented in `docs/UPGRADE.md`: finish the rollout before clients send `DataQuery`.
  Server readiness/`/info` exposes a capability flag `DataTextSearch: true` that clients can check.

## 6. Server (`LiteGraph.Server`)

- No new routes. `ServiceHandler.GraphSearch/NodeSearch/EdgeSearch` pass `req.SearchRequest.DataQuery` to the new
  overloads; enumerate handlers need nothing (the request object already flows through).
- Map parser `ArgumentException` and `NotSupportedException` to `ApiErrorEnum.BadRequest` with the parser's message.
- Fix the existing copy/paste `nameof(req.ExistenceRequest)` in `GraphSearch` while there.
- OpenAPI: add `DataQuery` to the `SearchRequest`/`EnumerationRequest` schemas and an example.
- Capability flag (see §5.3) in the server info response; register any new type in
  `LiteGraphServerJsonContext` and `_AotServerParityTypes`.
- Authorization: unchanged — search/enumerate permissions already apply; tenant/graph scoping comes from the base
  query, never from the FTS structures.

## 7. MCP server (`LiteGraph.McpServer`)

- Add optional `dataQuery` (string) with a one-line syntax description to the JSON schemas of `graph_search`,
  `node_search`, `edge_search`, `graph_enumerate`, `node_enumerate`, `edge_enumerate`
  (`Registrations/{Graph,Node,Edge}Registrations.cs`, schema text via `LiteGraphMcpSchema.Parse`).
- Recapture `Mcp.Protocol.ToolsListBaseline` (intended change).
- Chat tools (`ChatToolCatalog`): add `dataQuery` to the node/edge search tool so the chat assistant can use it.

## 8. Dashboard (`dashboard/`)

- `components/search/SearchModal.tsx`, `components/search/type.ts`, `constants.ts`: a "Text in data" input with a
  syntax hint tooltip; sent as `DataQuery`.
- `components/table-filter/AppliedFilter.tsx`: show it as an applied-filter chip.
- Wire through `page/graphs/GraphPage.tsx`, `page/nodes/NodePage.tsx`, `page/edges/EdgePage.tsx` and the API client.
- Show a 400 message inline for syntax errors.
- Jest: update `tests/components/search/constants.test.ts`, `tests/pages/graph/graphs.test.tsx`; add a SearchModal
  test asserting `DataQuery` is sent and the chip renders.
- `dashboard/CHANGELOG.md`.

## 9. SDKs

| SDK | Change | Tests |
|---|---|---|
| C# (`sdk/csharp/src/LiteGraph.Sdk`) | `DataQuery` on the SDK's search/enumeration request models; add to `LiteGraphSdkJsonContext` if a new type appears (it should not) | `Test.Sdk` / `Test.Automated`: search with `DataQuery` |
| JavaScript (`sdk/js`) | request models and `types/base/LiteGraphSdk.d.ts`; JSDoc | `test/{GraphRoutes,nodeRoutes,edgeRoutes}` cases |
| Python (`sdk/python`) | `models/search_node_edge.py`, `models/search_graphs.py`, enumeration models (`data_query` ↔ `DataQuery` alias) | `tests/test_models/test_search_node_edges.py` and graph equivalent |

Each SDK: README example, CHANGELOG entry, minor version bump.

## 10. Tests

All new Touchstone cases run on SQLite always and on PostgreSQL when
`LITEGRAPH_TEST_POSTGRESQL_CONNECTION_STRING` is set; Test.Xunit/Test.Nunit pick them up automatically.

**Parser (pure unit)** — terms, phrases, prefix, `OR`, separators → phrase, Unicode, limits, every error message;
emitter golden strings for FTS5 and tsquery including quote/apostrophe/backslash escaping.

**Library suite `DataTextSearch`** (new `Test.Shared/LiteGraphTouchstoneDataTextSearchSuites.cs`):
- Match on top-level, nested-object, and array string values; keys do not match; numbers do not match.
- Case-insensitivity; diacritics not folded; hyphen/email/URL/decimal inputs tokenize as documented.
- AND, phrase, prefix, `OR`; combined with labels, tags, `Expr`, `Name`.
- Ordering, `Skip`, `MaxResults`, continuation tokens, `TotalRecords`/`RecordsRemaining` correct with `DataQuery`.
- Index stays in sync: create, `CreateMany`, update data, update without data change, delete, graph delete cascade,
  transaction rollback.
- Tenant and graph isolation (identical text in another tenant/graph is not returned).
- Invalid/odd `Data`: null, `"null"`, scalar JSON, invalid JSON — writes succeed, no match, no error.
- Injection: queries containing `'`, `"`, `;`, `--`, FTS5/tsquery operators (`NEAR`, `^`, `&`, `|`, `!`, `:`) are
  treated as text or rejected with 400, never executed.

**Upgrade suite** — open a database created by the 10.2.1 schema (fixture created by running old setup SQL), with
data; start 10.3; assert back-fill and matches. SQLite: idempotent second start (no duplicate rows). PostgreSQL:
migration 3 recorded once; simulated `INVALID` index is repaired. Downgrade smoke: 10.2.1 code writes to an upgraded
SQLite file and the triggers keep FTS in sync.

**Parity suite `ScaleOut.DataTextSearchParity`** — one fixed corpus and ~40 queries; assert the result GUID sets are
identical between SQLite and PostgreSQL (modeled on `ScaleOut.PgvectorSearchParity`).

**Server / MCP / AOT**
- REST: each search route and enumerate route with `DataQuery`; 400 on bad syntax; capability flag present.
- MCP protocol: tools list baseline; tool call with `dataQuery`.
- AOT: `Test.Aot` exercises `DataQuery` on both backends; `Aot.Serialization` / `Aot.Server` baselines should be
  unchanged (null omitted) — any diff is investigated, not blindly recaptured. Run the server-backed suites against
  the native executables (`LITEGRAPH_TEST_SERVER_EXECUTABLE`, `LITEGRAPH_TEST_MCP_EXECUTABLE`).
- Cluster: in `ScaleOutCluster`, two nodes start concurrently against an empty PostgreSQL; migration runs once.

**Performance** (`Test.PerformanceAndScalability` / `PERF_SCALE_TESTING.md`): 100K and 1M nodes — back-fill time,
write-throughput delta with triggers/index (target < 15% on `CreateMany`), query latency for selective and
non-selective terms, database size growth.

## 11. Documentation and release artifacts

| Artifact | Change |
|---|---|
| `README.md` | Feature bullet + short `DataQuery` example |
| `docs/REST_API.md` | `DataQuery` on search and enumerate bodies; syntax table; error cases |
| `docs/MCP_API.md`, `docs/CLAUDE_MCP.md` | `dataQuery` argument on the six tools |
| `docs/STORAGE.md` | SQLite FTS5 tables/triggers; PostgreSQL function + GIN indexes; disk and write overhead |
| `docs/UPGRADE.md` | 10.2 → 10.3: automatic back-fill/migration, expected duration, rolling-upgrade caveat, downgrade notes |
| `docs/CLUSTERING.md` | Migration under `schema` lock; capability flag |
| new `docs/SEARCH.md` (or section in REST_API.md) | Syntax, normalization rules, what is/ isn't indexed, parity guarantees and known non-guarantees |
| `docs/TEST_COVERAGE.md` | New suites |
| `docs/AOT.md` | Only if baselines change |
| `CHANGELOG.md` | v10.3.0 "Added: full-text search over Data (`DataQuery`)…" |
| `LiteGraph.postman_collection.json` | Add `DataQuery` examples to graph/node/edge search and enumerate requests; one "bad syntax" example |
| `DOCKERHUB_README.md` | Feature bullet |
| `CLAUDE.md` | One paragraph under Architecture: where FTS lives per backend and the parity rule |
| XML docs | Regenerate (as in commit `345881e`) |
| Versions | `LiteGraph`, server, MCP, SDKs → 10.3.0 (SDKs per their own scheme); docker image tags |

## 12. Rollout sequence

1. Switch to branch `feature/v10.3.0` (`git switch feature/v10.3.0`, or `git switch -c feature/v10.3.0` from an
   up-to-date `main` if it does not exist yet). All work below happens on this branch; nothing is committed to `main`.
2. Parser + emitters + unit tests (no DB).
3. SQLite: `EnsureDataTextIndex()`, triggers, back-fill, query fragment, library suite.
4. PostgreSQL: migration 3, query fragment, translator test, parity suite, upgrade suite.
5. Client/interface overloads, server handlers, OpenAPI, capability flag, REST tests.
6. MCP + chat tool, baseline recapture.
7. AOT publish and native test runs.
8. SDKs, dashboard, Postman.
9. Docs, CHANGELOG, version bump, perf numbers into `PERF_SCALE_TESTING.md`.

Rough size: library + both backends ~1,000–1,400 lines incl. tests; server/MCP ~150; dashboard ~200; each SDK ~50–100;
docs as above. No new dependencies.

## 13. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Long back-fill on very large existing databases blocks startup | Logged with progress; documented expected rate in UPGRADE.md; PostgreSQL uses `CONCURRENTLY` (writes continue); SQLite back-fill is one transaction measured in the perf suite |
| Tokenizer drift between FTS5 and PostgreSQL | Pre-normalize to alnum-separated words on PostgreSQL; `remove_diacritics 0` on SQLite; parity suite gates releases |
| Write overhead from triggers / GIN maintenance | Measured; GIN `fastupdate` left on (default); documented |
| Un-upgraded cluster node ignores `DataQuery` | UPGRADE.md guidance + capability flag |
| Custom SQLite build without FTS5 | Detected at startup; feature disabled with clear 400 |
| Schema name not `public` | Function and indexes created and referenced schema-qualified; covered by the existing non-default-schema test setup |

## 14. Possible follow-ups

- Relevance ordering (`Ordering = Relevance`), separate per backend, no cross-backend score parity.
- Index `Name`, labels, tags, and vector `Content` text into the same structures.
- `DataQuery` in vector search pre-filtering and in the graph query DSL (`WHERE TEXT('…')`).
- Language-aware stemming as an opt-in per graph.

## 15. Implementation notes (deviations from this plan)

| Plan | Implemented | Why |
|---|---|---|
| §4.1/4.3: FTS5 table with a tokenized `guid` column; triggers delete with `MATCH 'guid : "..."'` | `<table>_ftsmap (id INTEGER PRIMARY KEY, guid UNIQUE)` plus a **contentless** FTS5 table (`content=''`, `contentless_delete=1`) keyed by the map id; triggers delete by rowid | SQLite rejects `MATCH` inside triggers when `trusted_schema` is off ("unsafe use of MATCH()"), which would make writes fail in other SQLite tools. The integer primary key survives `VACUUM`; contentless storage avoids a second copy of the text. |
| §5.1: function uses the database default collation | Function lowercases explicitly and uses `pg_c_utf8` (PG 17+) or `und-x-icu` for `[[:alnum:]]` and `lower()`; falls back to the default with a warning | In a C-locale database the default regex treats every non-ASCII letter as a separator (`Café` → `Caf`) and `to_tsvector` does not lowercase `É`. `pg_c_utf8` uses simple case mapping, matching .NET `ToLowerInvariant` and SQLite. Verified by running the suite against a `LC_CTYPE=C` database. |
| §5.1: index DDL via the normal executor | Index DDL runs on its own connection with no command timeout (`ExecuteUntimedStatementAsync`) | The 30 s default `CommandTimeoutSeconds` would cancel a large build and leave an invalid index, rebuilt on every start. |
| §3: client validation in the client layer | The repository parses (`GraphRepositoryBase.ParseDataQuery`); the client overloads pass through | One place parses for both the client and direct repository callers. |
| §1/§6: baselines unchanged | `Aot.Serialization` (`SearchRequest`, `EnumerationRequest`), `Aot.Server` (`HealthResponse`, chat tools, OpenAPI version), and `Mcp.Protocol.ToolsListBaseline` (9 tools) recaptured | The baseline generator fills every property with sample values, so new properties appear. Each recaptured entry was diffed: only the intended additions changed. |
| §5.3: capability flag in `/info` | `DataTextSearch` in the health responses (`/v1.0/health/live`, `/v1.0/health/ready`) and `HealthResponse` in the C# SDK | There is no `/info` route; readiness is what load balancers and clients already poll. |
| §6: OpenAPI request schemas | Not changed | The OpenAPI document carries route summaries only, no body schemas. |
| §7: six MCP tools | Nine (`*_search`, `*_readfirst`, `*_enumerate`) on all three transports | The read-first tools take the same search request. |
| Not in plan | Function declared `COST 10000`; migration runs `ANALYZE` on each table after its index build | Benchmarks showed the planner filtering rows one by one through the PL/pgSQL function (about 11 µs per row, 1.1 s per 100K) when statistics were stale. A high cost keeps the GIN index preferred; a remaining window right after a bulk load is documented (run `ANALYZE` after large imports). A stored `tsvector` column or side table would remove it at the cost of a heavier migration. |
| Not in plan | Enumerations of other object types and `POST .../nodes/{guid}/edges` reject `DataQuery` with 400 | They share the request types and would otherwise silently ignore the filter. |
| Not in plan | `ScaleOut.PgvectorLegacyMigration` now expects migrations `1,2,3` | It asserted the exact migration list. |
| §1 non-goal: no ranking | TF-IDF relevance ranking added after review (`Ordering = Relevance`, `TextScore`): Lucene ClassicSimilarity computed in .NET over candidates read in one query, with per-graph document frequencies | Requested. Computing scores in .NET instead of with FTS5 `bm25()` / `ts_rank` gives identical scores on both providers and keeps statistics per graph (the database functions use whole-table statistics, which would mix tenants). Cost is bounded by `MaxRelevanceCandidates`. |
| §10: small hand-written corpus | Added a realistic 120-document corpus and an independent oracle (own tokenizer, matcher, and TF-IDF) checking 637 queries | Requested. |
| §11: Docker image tags | Compose defaults moved to `v10.3.0` | Moved when the `v10.3.0` images were built and pushed with `build-all`. |

