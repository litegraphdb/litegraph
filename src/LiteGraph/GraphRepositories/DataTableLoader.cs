namespace LiteGraph.GraphRepositories
{
    using System;
    using System.Data;

    /// <summary>
    /// Loads query results into a <see cref="DataTable"/> by reading rows directly from the data reader.
    /// <see cref="DataTable.Load(IDataReader)"/> is not used because it calls <see cref="IDataReader.GetSchemaTable"/>,
    /// which Microsoft.Data.Sqlite answers by running a query per result column that reads every row of the source table
    /// (to find the column's most common storage type), so a single indexed read cost one full table scan per column.
    /// Npgsql answers it with an extra catalog query per result.
    /// Behavior kept from <see cref="DataTable.Load(IDataReader)"/>: column names (empty names become <c>Column1</c>,
    /// <c>Column2</c>, ...; repeated names get a numeric suffix, <c>guid</c>, <c>guid1</c>, ...), rows in the
    /// <see cref="DataRowState.Unchanged"/> state, and advancing the reader to the next result set afterwards (closing it
    /// when there is none). Not kept: primary key and unique constraints from the reader's schema, and with them the
    /// merging of rows that share a key; every row the query returns is in the table.
    /// Thread safety: stateless; the table and reader are not thread-safe and must not be shared during the call.
    /// </summary>
    internal static class DataTableLoader
    {
        #region Public-Members

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        #endregion

        #region Public-Methods

        /// <summary>
        /// Load the reader's current result set into the table, then advance the reader to its next result set, closing
        /// the reader when there is none.
        /// </summary>
        /// <param name="table">Empty table without columns.</param>
        /// <param name="reader">Data reader positioned at the result set to load.</param>
        /// <param name="typedColumns">
        /// True to type each column with <see cref="IDataRecord.GetFieldType(int)"/>, for providers whose result columns have
        /// one type (PostgreSQL). False to create <see cref="object"/> columns that keep each value as the reader returns it,
        /// for providers whose values can differ in type from row to row within one column (SQLite).
        /// </param>
        /// <exception cref="ArgumentNullException">Thrown when table or reader is null.</exception>
        /// <exception cref="ArgumentException">Thrown when the table already has columns.</exception>
        internal static void Load(DataTable table, IDataReader reader, bool typedColumns)
        {
            ArgumentNullException.ThrowIfNull(table);
            ArgumentNullException.ThrowIfNull(reader);
            if (table.Columns.Count > 0) throw new ArgumentException("The table must not have columns before it is loaded.", nameof(table));

            int fieldCount = reader.IsClosed ? 0 : reader.FieldCount;
            if (fieldCount > 0)
            {
                for (int i = 0; i < fieldCount; i++)
                {
                    Type type = typedColumns ? reader.GetFieldType(i) : typeof(object);
                    table.Columns.Add(new DataColumn(UniqueColumnName(table, reader.GetName(i), i), type ?? typeof(object)));
                }

                object[] values = new object[fieldCount];
                table.BeginLoadData();
                try
                {
                    while (reader.Read())
                    {
                        reader.GetValues(values);
                        table.LoadDataRow(values, true);
                    }
                }
                finally
                {
                    table.EndLoadData();
                }
            }

            if (!reader.IsClosed && !reader.NextResult()) reader.Close();
        }

        #endregion

        #region Private-Methods

        private static string UniqueColumnName(DataTable table, string name, int ordinal)
        {
            if (String.IsNullOrEmpty(name))
            {
                int index = ordinal + 1;
                while (table.Columns.Contains("Column" + index)) index++;
                return "Column" + index;
            }

            if (!table.Columns.Contains(name)) return name;

            int suffix = 1;
            while (table.Columns.Contains(name + suffix)) suffix++;
            return name + suffix;
        }

        #endregion
    }
}
