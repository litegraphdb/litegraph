namespace LiteGraph.GraphRepositories
{
    using System;
    using System.Data;

    /// <summary>
    /// The sort key of the last row of a page, used by the paged read loops (ReadAllInTenant, ReadAllInGraph, and the
    /// unfiltered ReadMany paths) to ask for the rows that follow it instead of skipping rows with OFFSET.
    /// The values are taken verbatim from the row as stored, never re-formatted from the parsed object, so the marker
    /// compares equal to the stored value of its own row on every provider.
    /// Thread safety: immutable after construction; safe to share.
    /// </summary>
    internal sealed class KeysetMarker
    {
        #region Public-Members

        /// <summary>
        /// The row's stored createdutc value, never null.
        /// </summary>
        internal string CreatedUtc { get; }

        /// <summary>
        /// The row's stored guid value, never null.
        /// </summary>
        internal string Guid { get; }

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate the marker.
        /// </summary>
        /// <param name="createdUtc">Stored createdutc value.</param>
        /// <param name="guid">Stored guid value.</param>
        /// <exception cref="ArgumentNullException">Thrown when either value is null.</exception>
        internal KeysetMarker(string createdUtc, string guid)
        {
            CreatedUtc = createdUtc ?? throw new ArgumentNullException(nameof(createdUtc));
            Guid = guid ?? throw new ArgumentNullException(nameof(guid));
        }

        /// <summary>
        /// Build a marker from a result row that has createdutc and guid columns.
        /// </summary>
        /// <param name="row">Last row of a page.</param>
        /// <returns>Marker, or null when the row lacks either column or either value is null, in which case the caller
        /// must continue with OFFSET.</returns>
        internal static KeysetMarker FromRow(DataRow row)
        {
            if (row == null) return null;
            DataColumnCollection columns = row.Table.Columns;
            if (!columns.Contains("createdutc") || !columns.Contains("guid")) return null;

            object created = row["createdutc"];
            object guid = row["guid"];
            if (created == null || created == DBNull.Value || guid == null || guid == DBNull.Value) return null;

            string createdText = created.ToString();
            string guidText = guid.ToString();
            if (String.IsNullOrEmpty(createdText) || String.IsNullOrEmpty(guidText)) return null;
            return new KeysetMarker(createdText, guidText);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Quote a value as a SQL string literal, doubling embedded single quotes.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Quoted literal.</returns>
        internal static string Literal(string value)
        {
            return "'" + (value ?? String.Empty).Replace("'", "''") + "'";
        }

        #endregion

        #region Private-Methods

        #endregion
    }
}
