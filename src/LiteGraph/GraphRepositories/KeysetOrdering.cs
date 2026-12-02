namespace LiteGraph.GraphRepositories
{
    using System;
    using System.Text;

    /// <summary>
    /// Builds deterministic ORDER BY clauses and matching continuation (marker) predicates for enumeration queries.
    /// Every ordering must end with a unique column (the row GUID) so that rows sharing a sort value, such as objects
    /// created in the same microsecond, are returned in a stable order. Without a unique final key, databases may return
    /// tied rows in a different order on each query, so LIMIT/OFFSET pages and marker-based continuation can skip or
    /// repeat rows.
    /// Thread safety: all methods are stateless and safe to call concurrently.
    /// </summary>
    internal static class KeysetOrdering
    {
        #region Public-Members

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        #endregion

        #region Public-Methods

        /// <summary>
        /// Build an ORDER BY clause over the supplied columns, all in the same direction.
        /// </summary>
        /// <param name="descending">True to sort descending, false to sort ascending.</param>
        /// <param name="columns">Sort columns, most significant first. The last column must be unique.</param>
        /// <returns>ORDER BY clause with a trailing space.</returns>
        /// <exception cref="ArgumentException">Thrown when no columns are supplied.</exception>
        internal static string OrderBy(bool descending, params string[] columns)
        {
            if (columns == null || columns.Length < 1) throw new ArgumentException("At least one sort column is required.", nameof(columns));

            string direction = descending ? " DESC" : " ASC";
            StringBuilder sb = new StringBuilder("ORDER BY ");
            for (int i = 0; i < columns.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(columns[i]).Append(direction);
            }

            return sb.Append(' ').ToString();
        }

        /// <summary>
        /// Build a predicate selecting the rows that follow a marker row in the ordering produced by
        /// <see cref="OrderBy(bool, string[])"/> with the same direction and columns. For columns (a, b) this yields
        /// (a &gt;= va AND ((a &gt; va) OR (a = va AND b &gt; vb))) for ascending order, and the same with &lt;= and &lt; for
        /// descending order. The leading bound is implied by the expansion and is there so the database can seek an index.
        /// </summary>
        /// <param name="descending">True if the ordering is descending, false if ascending.</param>
        /// <param name="columns">Sort columns, most significant first, matching the ORDER BY clause.</param>
        /// <param name="literals">SQL literals holding the marker row's value for each column, already quoted and sanitized.</param>
        /// <returns>Parenthesized predicate.</returns>
        /// <exception cref="ArgumentException">Thrown when no columns are supplied or the column and literal counts differ.</exception>
        internal static string After(bool descending, string[] columns, string[] literals)
        {
            if (columns == null || columns.Length < 1) throw new ArgumentException("At least one sort column is required.", nameof(columns));
            if (literals == null || literals.Length != columns.Length) throw new ArgumentException("A marker literal is required for each sort column.", nameof(literals));

            string comparison = descending ? " < " : " > ";
            StringBuilder sb = new StringBuilder("(");

            // A bound on the leading column alone, implied by the expansion below, lets the database seek an index on
            // (..., leading column, ...) to the marker instead of filtering every earlier row (PostgreSQL does not derive
            // a range from the OR expansion by itself).
            if (columns.Length > 1)
                sb.Append(columns[0]).Append(descending ? " <= " : " >= ").Append(literals[0]).Append(" AND (");

            for (int i = 0; i < columns.Length; i++)
            {
                if (i > 0) sb.Append(" OR ");
                sb.Append('(');
                for (int j = 0; j < i; j++)
                {
                    sb.Append(columns[j]).Append(" = ").Append(literals[j]).Append(" AND ");
                }

                sb.Append(columns[i]).Append(comparison).Append(literals[i]).Append(')');
            }

            if (columns.Length > 1) sb.Append(')');
            return sb.Append(')').ToString();
        }

        /// <summary>
        /// True when the paged read loops can continue the ordering from the last row of a page with a
        /// <see cref="KeysetMarker"/>: the creation-time and GUID orderings, whose columns are present and non-null in
        /// every table. Other orderings continue with OFFSET.
        /// </summary>
        /// <param name="order">Enumeration order.</param>
        /// <returns>True if keyset continuation is used for the order.</returns>
        internal static bool SupportsRowMarker(EnumerationOrderEnum order)
        {
            return order == EnumerationOrderEnum.CreatedAscending
                || order == EnumerationOrderEnum.CreatedDescending
                || order == EnumerationOrderEnum.GuidAscending
                || order == EnumerationOrderEnum.GuidDescending;
        }

        /// <summary>
        /// Build the tail of a single-table page query that already ends in a WHERE clause: an optional continuation
        /// predicate, the ORDER BY clause, and LIMIT/OFFSET.
        /// For orders where <see cref="SupportsRowMarker(EnumerationOrderEnum)"/> is true the ORDER BY clause is built
        /// here over unqualified createdutc and guid columns; with a marker the page starts after the marker row and no
        /// OFFSET is used, so the database seeks the (tenantguid[, graphguid], createdutc, guid) index instead of sorting
        /// or skipping earlier rows. Other orders use <paramref name="offsetOrderBy"/> with LIMIT and OFFSET, unchanged.
        /// </summary>
        /// <param name="order">Enumeration order.</param>
        /// <param name="offsetOrderBy">Complete ORDER BY clause used for orders without keyset continuation.</param>
        /// <param name="batchSize">Maximum rows in the page; must be at least 1.</param>
        /// <param name="skip">Rows to skip when <paramref name="marker"/> is null; must be zero or more.</param>
        /// <param name="marker">Last row of the previous page, or null for the first page.</param>
        /// <returns>Query tail including the terminating semicolon.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="offsetOrderBy"/> is null or empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="batchSize"/> is less than 1 or
        /// <paramref name="skip"/> is negative.</exception>
        internal static string PageClause(EnumerationOrderEnum order, string offsetOrderBy, int batchSize, int skip, KeysetMarker marker)
        {
            if (String.IsNullOrEmpty(offsetOrderBy)) throw new ArgumentNullException(nameof(offsetOrderBy));
            if (batchSize < 1) throw new ArgumentOutOfRangeException(nameof(batchSize));
            if (skip < 0) throw new ArgumentOutOfRangeException(nameof(skip));

            if (!SupportsRowMarker(order))
            {
                string orderBy = offsetOrderBy.EndsWith(" ", StringComparison.Ordinal) ? offsetOrderBy : offsetOrderBy + " ";
                return orderBy + "LIMIT " + batchSize + " OFFSET " + skip + ";";
            }

            bool descending = order == EnumerationOrderEnum.CreatedDescending || order == EnumerationOrderEnum.GuidDescending;
            bool byCreated = order == EnumerationOrderEnum.CreatedAscending || order == EnumerationOrderEnum.CreatedDescending;
            string[] columns = byCreated ? new string[] { "createdutc", "guid" } : new string[] { "guid" };

            StringBuilder sb = new StringBuilder();
            if (marker != null)
            {
                string[] literals = byCreated
                    ? new string[] { KeysetMarker.Literal(marker.CreatedUtc), KeysetMarker.Literal(marker.Guid) }
                    : new string[] { KeysetMarker.Literal(marker.Guid) };
                sb.Append("AND ").Append(After(descending, columns, literals)).Append(' ');
            }

            sb.Append(OrderBy(descending, columns)).Append("LIMIT ").Append(batchSize);
            if (marker == null && skip > 0) sb.Append(" OFFSET ").Append(skip);
            return sb.Append(';').ToString();
        }

        #endregion

        #region Private-Methods

        #endregion
    }
}
