namespace Test.Shared
{
    using System;
    using LiteGraph;
    using LiteGraph.GraphRepositories;

    /// <summary>
    /// Repository, client, and database location for one paged read test run.
    /// </summary>
    internal class PaginationContext
    {
        #region Public-Members

        /// <summary>
        /// Provider name used in assertion messages.
        /// </summary>
        public string ProviderName { get; }

        /// <summary>
        /// Repository under test.
        /// </summary>
        public GraphRepositoryBase Repo { get; }

        /// <summary>
        /// Client over the repository.
        /// </summary>
        public LiteGraphClient Client { get; }

        /// <summary>
        /// SQLite database file, or null for PostgreSQL.
        /// </summary>
        public string? Filename { get; }

        /// <summary>
        /// PostgreSQL connection string, or null for SQLite.
        /// </summary>
        public string? ConnectionString { get; }

        /// <summary>
        /// PostgreSQL schema, or null for SQLite.
        /// </summary>
        public string? Schema { get; }

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="providerName">Provider name.</param>
        /// <param name="repo">Repository.</param>
        /// <param name="client">Client.</param>
        /// <param name="filename">SQLite file, or null.</param>
        /// <param name="connectionString">PostgreSQL connection string, or null.</param>
        /// <param name="schema">PostgreSQL schema, or null.</param>
        /// <exception cref="ArgumentNullException">Thrown when the provider name, repository, or client is null.</exception>
        public PaginationContext(string providerName, GraphRepositoryBase repo, LiteGraphClient client, string? filename, string? connectionString, string? schema)
        {
            ProviderName = providerName ?? throw new ArgumentNullException(nameof(providerName));
            Repo = repo ?? throw new ArgumentNullException(nameof(repo));
            Client = client ?? throw new ArgumentNullException(nameof(client));
            Filename = filename;
            ConnectionString = connectionString;
            Schema = schema;
        }

        #endregion

        #region Public-Methods

        #endregion

        #region Private-Methods

        #endregion
    }
}
