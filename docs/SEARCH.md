# Full-Text Search Over Data (v10.3)

LiteGraph 10.3 can find graphs, nodes, and edges by the words in their `Data` JSON. Send a `DataQuery` string with any graph, node, or edge search, read-first, or enumeration request; it is ANDed with every other filter (name, labels, tags, `Expr`) and works the same way on SQLite and PostgreSQL.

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
| SDKs | `DataQuery` on the C#, JavaScript, and Python search and enumeration request models |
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

Scores are computed in .NET from the same tokenizer on every provider, so SQLite and PostgreSQL return identical scores and order. `LiteGraph.Helpers.DataTextScorer` is public, so an application can reproduce or explain a score. Scores are comparable within one request only: they change when the collection changes.

Relevance ordering scores every match before returning the first page. `LiteGraphClient.MaxRelevanceCandidates` (default 10,000, up to 1,000,000) caps how many matches one request may rank; a broader query fails with 400 and a message asking for a narrower query or another ordering. Measured costs are in [PERF_SCALE_TESTING.md](../PERF_SCALE_TESTING.md#data-text-search-v103).

## What is indexed

Every JSON **string value** anywhere in `Data`, including inside nested objects and arrays. Keys are not indexed (searching `city` does not match every object with a `city` property), and neither are numbers, booleans, or nulls. `Name`, labels, tags, and vector content are not part of the text index; use the existing filters for those.

Word rules, identical on both providers:

- Matching is case-insensitive.
- Diacritics are **not** folded: `café` does not match `cafe`.
- Every character that is not a Unicode letter or digit separates words. `foo-bar` is the phrase `"foo bar"`, `ann.smith@example.com` is `"ann smith example com"`, `snake_case` is `"snake case"`, `v10.3` is `"v10 3"`.
- No stemming and no stop words: `engineer` does not match `engineering`, but `engineer*` does.

Phrases are guaranteed only within one string value. Whether a phrase can match across the end of one value and the start of the next depends on the provider (PostgreSQL stores object keys in its own order), so do not rely on it.

## How it works

### SQLite (FTS5)

Each of `graphs`, `nodes`, and `edges` gets two companion tables, created at startup by `SqliteGraphRepository.EnsureDataTextIndex()`:

- `<table>_ftsmap (id INTEGER PRIMARY KEY, guid UNIQUE)` gives every object a stable integer id. An `INTEGER PRIMARY KEY` survives `VACUUM`; the implicit rowid of the base table does not.
- `<table>_fts`, a contentless FTS5 table (`content=''`, `contentless_delete=1`, tokenizer `unicode61 remove_diacritics 0`) keyed by that id. It stores the index only, not a second copy of the text.

`AFTER INSERT`, `AFTER UPDATE OF data`, and `AFTER DELETE` triggers keep both in sync on every write path (create, create-many, update, delete, delete-many, graph and tenant cascades, transactions, imports) and for any other program that writes to the file. The triggers extract string values with `json_tree` and index nothing for invalid JSON instead of failing the write. They delete by id rather than with `MATCH`, which SQLite does not allow in triggers when `trusted_schema` is off.

A search adds `AND <table>.guid IN (SELECT m.guid FROM <table>_ftsmap m WHERE m.id IN (SELECT rowid FROM <table>_fts WHERE <table>_fts MATCH '...'))` to the existing query.

If the SQLite library in use was built without FTS5 (the bundled `e_sqlite3` includes it), startup logs a warning, `SupportsDataTextSearch` is false, and `DataQuery` requests fail with `NotSupportedException` (400 over REST). Everything else works.

### PostgreSQL (tsvector and GIN)

Schema migration 3 (recorded in `schemamigrations`, run once under the `schema` lock) creates:

- `<schema>.litegraph_data_tsv(text)`, an immutable function that extracts every string value with `jsonb_path_query`, replaces each run of non-alphanumeric characters with a space, lowercases, and builds a `simple` tsvector (no stemming, no stop words). Character classes and lowercasing use the `pg_c_utf8` collation (PostgreSQL 17+) or `und-x-icu`, so results do not depend on the database's `LC_CTYPE`; if neither collation exists the database default is used and a warning is logged. Invalid JSON yields an empty vector.
- One GIN expression index per table, `idx_<table>_data_tsv ON <table> USING GIN (litegraph_data_tsv(data))`, built with `CREATE INDEX CONCURRENTLY`. There is no new column, no table rewrite, and writes continue while it builds.

A search adds `AND <schema>.litegraph_data_tsv(<table>.data) @@ to_tsquery('simple', '...')`, which matches the index expression, so PostgreSQL uses the index.

### Both

The query text is parsed in C# into terms and re-emitted as FTS5 or tsquery syntax; words contain only letters and digits, so user text never reaches the database as operators or SQL. Nodes keep no state: in cluster mode every node queries the same database index.

`GraphRepositoryBase.SupportsDataTextSearch` reports whether a repository can evaluate `DataQuery`, and the health endpoints report it as `DataTextSearch`.

## Upgrading and capacity

Existing databases are indexed automatically on the first start of 10.3; see [UPGRADE.md](UPGRADE.md#upgrading-from-v102-to-v103-in-place). In a cluster, finish the rolling upgrade before clients send `DataQuery`: a 10.2 node ignores the property and returns unfiltered results. Check `DataTextSearch` in `GET /v1.0/health/ready` on each node.

Measured costs are in [PERF_SCALE_TESTING.md](../PERF_SCALE_TESTING.md#data-text-search-v103). On PostgreSQL, run `ANALYZE` on the node, edge, and graph tables after a large import: until statistics are refreshed (autovacuum does it, normally within a minute), the planner may evaluate the text function row by row, about 1 second per 100,000 nodes in the graph.

## Not included in 10.3

- BM25 or other ranking functions, and per-field boosts.
- Stemming, stop words, language configurations, fuzzy matching, diacritic folding.
- Indexing `Name`, labels, tags, or vector content.
- `DataQuery` in vector search and in the graph query language.
