# Full-Text Search Over Data (v10.3)

LiteGraph 10.3 can find graphs, nodes, and edges by the words in their `Data` JSON. Send a `DataQuery` string with any graph, node, or edge search, read-first, or enumeration request; it is ANDed with every other filter (name, labels, tags, `Expr`) and works on both SQLite and PostgreSQL. The two providers return the same results for ordinary text; the cases where they can differ are listed in [Differences between SQLite and PostgreSQL](#differences-between-sqlite-and-postgresql).

```
POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/search
{
    "Labels": [ "person" ],
    "DataQuery": "\"new york\" engineer*",
    "Ordering": "CreatedDescending"
}
```

Results keep the requested `Ordering`. To rank them by relevance instead, set `"Ordering": "Relevance"`: results come back by TF-IDF score, highest first, and each object carries its score in `TextScore` (see [Relevance ranking](#relevance-ranking-tf-idf)). Paging (`Skip`, `MaxResults`, continuation tokens) and counts (`TotalRecords`, `RecordsRemaining`) apply to the matching objects only.

## Where DataQuery is accepted

| Surface | Where |
|---|---|
| REST search | `POST /v1.0/tenants/{t}/graphs/search`, `.../graphs/{g}/nodes/search`, `.../graphs/{g}/edges/search` (`SearchRequest.DataQuery`) |
| REST read-first | `POST /v1.0/tenants/{t}/graphs/first`, `.../graphs/{g}/nodes/first`, `.../graphs/{g}/edges/first` |
| REST enumeration | `POST /v2.0/tenants/{t}/graphs`, `/v2.0/tenants/{t}/graphs/{g}/nodes`, `/v2.0/tenants/{t}/graphs/{g}/edges` (`EnumerationRequest.DataQuery`) |
| Library (`LiteGraphClient`) | `Graph/Node/Edge.ReadMany(..., expr, dataQuery, ...)`, `ReadFirst(..., expr, dataQuery, ...)`, `Node.ReadMostConnected/ReadLeastConnected(..., expr, dataQuery, ...)`, and `Enumerate(new EnumerationRequest { DataQuery = ... })` |
| MCP | optional `dataQuery` argument on `graph_search`, `graph_readfirst`, `graph_enumerate`, `node_search`, `node_readfirst`, `node_enumerate`, `edge_search`, `edge_readfirst`, `edge_enumerate`; or `DataQuery` inside the serialized request |
| Chat tools | optional `dataQuery` on `graph_search`, `node_search`, `edge_search`; text searches are ranked by relevance |
| SDKs | `DataQuery` and `Relevance` on search, read-first, and v2.0 enumeration in the C# (`Search`, `ReadFirst`, `Enumerate`), JavaScript (`searchNodes`, `readFirstNode`, `enumerateNodes`, and the graph and edge equivalents), and Python (`search`, `read_first`, `enumerate` on `Graph`, `Node`, `Edge`) SDKs |
| Dashboard | "Text in data" field in the graph, node, and edge search dialogs; results are ranked by relevance and show a Relevance column |

A `DataQuery` sent anywhere else is rejected with 400 rather than ignored: the v2.0 enumeration routes for tenants, users, credentials, labels, tags, vectors, backups, and chat objects, and `POST .../nodes/{nodeGuid}/edges`.

## Syntax

| Query | Matches objects whose Data contains |
|---|---|
| `alpha beta` | both `alpha` and `beta`, anywhere (implicit AND) |
| `"new york"` | `new` immediately followed by `york` in one string value |
| `eng*` | a word starting with `eng` (at least 2 characters before `*`) |
| `"lazy do"*` | `lazy` followed by a word starting with `do` |
| `alpha OR beta` | `alpha` or `beta`; `OR` must be uppercase |
| `a b OR c d` | `a` AND (`b` OR `c`) AND `d`: `OR` binds tighter than the implicit AND |

There is no negation and no grouping with parentheses. Lowercase `or`, `and`, `not`, and `near` are ordinary words.

Limits: 1024 characters, 32 terms (a word or a phrase is one term), 16 words in a phrase. A query that breaks a limit, has an unterminated quote, an empty phrase, an `OR` that is not between two terms, a one-character prefix, or no searchable words at all fails with `ArgumentException` in the library and **400 Bad Request** over REST and MCP, with a message naming the problem. Null, empty, or whitespace means no text filter.

The parser is public: `DataQuery.Parse(text)` returns the parsed query (or throws), and `DataQuery.SplitWords(text)` shows how text is split into words.

## Relevance ranking (TF-IDF)

`"Ordering": "Relevance"` ranks the matches of a `DataQuery` by TF-IDF and sets `TextScore` on every returned graph, node, or edge. It works on the search, read-first, and enumeration routes and methods listed above. It requires a non-empty `DataQuery`; without one, and on any other object type, the request fails with 400 (`ArgumentException` in the library). With any other ordering, `TextScore` is null and omitted from JSON.

```
POST /v1.0/tenants/{tenantGuid}/graphs/{graphGuid}/nodes/search
{ "DataQuery": "noise cancelling headphones", "Ordering": "Relevance" }

{ "Nodes": [ { "Name": "Review: Aurora ANC 700 ...", "TextScore": 13.45, ... },
             { "Name": "Aurora ANC 700 Wireless Headphones", "TextScore": 11.50, ... } ] }
```

The score is Lucene's classic TF-IDF (`ClassicSimilarity`, without boosts):

```
score(d) = (1 / sqrt(L(d))) * sum over query terms t of  sqrt(tf(t, d)) * idf(t)^2
idf(t)   = 1 + ln((N + 1) / (df(t) + 1))
```

| Symbol | Meaning |
|---|---|
| tf(t, d) | Occurrences of term t in the string values of d's Data. A phrase counts each place its words appear adjacent and in order within one string value; a prefix counts every word that starts with it. |
| L(d) | Number of words in d's string values (at least 1). Shorter objects with the same matches score higher. |
| N | Number of objects in the collection: the graph for nodes and edges, the tenant for graphs. |
| df(t) | Number of objects in that collection that match t on its own. Rare terms weigh more than common ones. |

Every distinct term of the query counts once, whichever `OR` alternative it is in, so an object that matches more of the alternatives ranks higher. Statistics are per graph (or per tenant), never across tenants, so scores reveal nothing about other tenants' data. Other filters (labels, tags, `Expr`, `Name`) narrow the results but do not change N or df. Ties are broken by GUID ascending, so the order is deterministic.

Scores are computed in .NET from each object's `Data` with one tokenizer, whatever the provider, so when SQLite and PostgreSQL match the same objects they return the same scores and order. `LiteGraph.Helpers.DataTextScorer` is public, so an application can reproduce or explain a score. Scores are comparable within one request only: they change when the collection changes.

Relevance ordering scores every match before returning the first page. `LiteGraphClient.MaxRelevanceCandidates` (default 10,000, up to 1,000,000) caps how many matches one request may rank; a broader query fails with 400 and a message asking for a narrower query or another ordering. Measured costs are in [PERF_SCALE_TESTING.md](../PERF_SCALE_TESTING.md#data-text-search-v103).

## What is indexed

Every JSON **string value** anywhere in `Data`, including inside nested objects and arrays. Keys are not indexed (searching `city` does not match every object with a `city` property), and neither are numbers, booleans, or nulls. `Name`, labels, tags, and vector content are not part of the text index; use the existing filters for those.

Word rules (`DataQuery.SplitWords` in .NET defines them; PostgreSQL follows them exactly, SQLite with the exceptions listed [below](#differences-between-sqlite-and-postgresql)):

- Matching is case-insensitive: words are lowercased with .NET `ToLowerInvariant`, so `İ` (Turkish dotted capital I) stays `İ` and capital sigma becomes `σ`, never final `ς`.
- Diacritics are **not** folded: `café` does not match `cafe`.
- A word is a run of Unicode letters (categories `L*`) and numbers (`Nd`, `Nl`, `No`), so `٣٤٥`, `１２３`, `x²`, `½`, `①`, and `Ⅻ` are words. Full-width letters are not folded to ASCII: `ｓｉｚｅ` does not match `size`.
- Every other character separates words, including combining marks (`Mn`, `Mc`): the Hindi `हिन्दी` is split at its vowel signs into `ह न द`, and a query for `हिन्दी` matches it as that phrase. `foo-bar` is the phrase `"foo bar"`, `ann.smith@example.com` is `"ann smith example com"`, `snake_case` is `"snake case"`, `v10.3` is `"v10 3"`.
- No stemming and no stop words: `engineer` does not match `engineering`, but `engineer*` does.

Phrases are guaranteed only within one string value. Whether a phrase can match across the end of one value and the start of the next depends on the provider (PostgreSQL stores object keys in its own order), so do not rely on it.

## Differences between SQLite and PostgreSQL

Both providers return the same objects for text in the common scripts, and the `DataTextSearch.Parity` and `DataTextSearch.Scripts.Parity` suites check this. Results can differ in these cases:

- **SQLite's tokenizer uses Unicode 6.1 tables.** FTS5's `unicode61` tokenizer, not .NET, decides what a word is on SQLite, so it departs from the rules above in a few places:
  - Combining accents stored as separate characters (decomposed, NFD, text often produced on macOS) are part of a word on SQLite and separators on PostgreSQL. Normalize `Data` to composed form (NFC) before writing it if it may contain such text; the query is always parsed as written.
  - Private-use and unassigned code points, and a few symbols and punctuation marks added to Unicode after 6.1, are word characters on SQLite and separators on PostgreSQL.
  - About twenty letters added after Unicode 6.1 are separators on SQLite.
  - SQLite case-folds rather than lowercases: final sigma `ς` matches `σ`, micro sign `µ` matches Greek `μ`, and letters whose case pairs were added after Unicode 6.1 (for example Cherokee and Georgian Mtavruli) do not match their other case.
- **PostgreSQL limits on its text index.** A document is still stored, but on PostgreSQL:
  - A word of 2048 UTF-8 bytes or more (a long hash or base64 value, say) is not indexed, and a query for it matches nothing.
  - Word positions stop counting at 16,383, so a phrase that starts after about the 16,383rd word of a document's string values does not match. Single words still match.
  - A lexeme may record at most 256 positions, so a phrase built from a word repeated more than 256 times in one document may not match at the later occurrences.
  - A document whose index entry would exceed 1 MB (roughly a few hundred thousand distinct words) is not indexed at all and is never returned by a `DataQuery`.
  SQLite has none of these limits.
- **Unicode versions.** Word and lowercase rules come from the .NET runtime that runs LiteGraph. PostgreSQL's function is generated from them when the schema migration runs (see below), so a later .NET with newer Unicode tables can differ from it for characters added in that Unicode version.

Relevance scores use the same .NET word rules on both providers, so an object matched only through one of the SQLite differences above has a term frequency of 0 for that term.

## How it works

### SQLite (FTS5)

Each of `graphs`, `nodes`, and `edges` gets two companion tables, created at startup by `SqliteGraphRepository.EnsureDataTextIndex()`:

- `<table>_ftsmap (id INTEGER PRIMARY KEY, guid UNIQUE)` gives every object a stable integer id. An `INTEGER PRIMARY KEY` survives `VACUUM`; the implicit rowid of the base table does not.
- `<table>_fts`, a contentless FTS5 table (`content=''`, `contentless_delete=1`, tokenizer `unicode61 remove_diacritics 0`) keyed by that id. It stores the index only, not a second copy of the text.

`AFTER INSERT`, `AFTER UPDATE OF data`, and `AFTER DELETE` triggers keep both in sync on every write path (create, create-many, update, delete, delete-many, graph and tenant cascades, transactions, imports) and for any other program that writes to the file. The triggers extract string values with `json_tree` and index nothing for invalid JSON instead of failing the write. They delete by id rather than with `MATCH`, which SQLite does not allow in triggers when `trusted_schema` is off.

A search adds `AND <table>.guid IN (SELECT m.guid FROM <table>_ftsmap m WHERE m.id IN (SELECT rowid FROM <table>_fts WHERE <table>_fts MATCH '...'))` to the existing query.

If the SQLite library in use was built without FTS5 (the bundled `e_sqlite3` includes it), startup logs a warning, `SupportsDataTextSearch` is false, and `DataQuery` requests fail with `NotSupportedException` (400 over REST). Everything else works.

### PostgreSQL (tsvector and GIN)

Schema migrations 3 and 4 (recorded in `schemamigrations`, each run once under the `schema` lock) create:

- `<schema>.litegraph_data_tsv(text)`, an immutable function that applies the .NET word rules exactly:
  - It extracts every string value with `jsonb_path_query`. Invalid JSON yields an empty vector.
  - It replaces each run of characters that are not Unicode letters or numbers with a space. The character class is a list of explicit code point ranges generated from .NET when the migration runs, so it does not depend on the database's `LC_CTYPE`, collation, or Unicode version.
  - It lowercases with the `pg_c_utf8` collation (PostgreSQL 17+) or `und-x-icu`, else the database default. When the migration runs, LiteGraph asks the server how it lowercases every word character and corrects each one that differs from .NET (for example `İ`, letters newer than the server's Unicode tables, and ICU's context-dependent final sigma).
  - It builds the `tsvector` from `'word':position` literals instead of `to_tsvector`, so PostgreSQL's locale-dependent text search parser is not involved.
- One GIN expression index per table, `idx_<table>_data_tsv ON <table> USING GIN (litegraph_data_tsv(data))`, built with `CREATE INDEX CONCURRENTLY`. There is no new column, no table rewrite, and writes continue while it builds.

Migration 4 (10.3.1) replaces the 10.3.0 function, which used `[[:alnum:]]`, the collation's lowercasing, and `to_tsvector`, and rebuilds the three indexes with `REINDEX INDEX CONCURRENTLY`. A schema created by 10.3.1 or later gets the current function from migration 3 and skips the rebuild.

A search adds `AND <schema>.litegraph_data_tsv(<table>.data) @@ '...'::tsquery`, which matches the index expression, so PostgreSQL uses the index. The words in the `tsquery` literal are already split and lowercased by `DataQuery`, so the server does not parse them again.

### Both

The query text is parsed in C# into terms and re-emitted as FTS5 or tsquery syntax; words contain only letters and numbers, so user text never reaches the database as operators or SQL. Nodes keep no state: in cluster mode every node queries the same database index.

`GraphRepositoryBase.SupportsDataTextSearch` reports whether a repository can evaluate `DataQuery`, and the health endpoints report it as `DataTextSearch`.

## Upgrading and capacity

Existing databases are indexed automatically on the first start of 10.3, and a 10.3.0 PostgreSQL schema is reindexed once on the first start of 10.3.1; see [UPGRADE.md](UPGRADE.md#upgrading-from-v102-to-v103-in-place). In a cluster, finish the rolling upgrade before clients send `DataQuery`: a 10.2 node ignores the property and returns unfiltered results. Check `DataTextSearch` in `GET /v1.0/health/ready` on each node.

Measured costs are in [PERF_SCALE_TESTING.md](../PERF_SCALE_TESTING.md#data-text-search-v103). On PostgreSQL, run `ANALYZE` on the node, edge, and graph tables after a large import: until statistics are refreshed (autovacuum does it, normally within a minute), the planner may evaluate the text function row by row, about 1 second per 100,000 nodes in the graph.

## Not included in 10.3

- BM25 or other ranking functions, and per-field boosts.
- Stemming, stop words, language configurations, fuzzy matching, diacritic folding.
- Indexing `Name`, labels, tags, or vector content.
- `DataQuery` in vector search and in the graph query language.
