namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;

    /// <summary>
    /// One paged read under test: a name, the number of rows it must return, and a function that runs it with an order
    /// and skip count and returns the GUIDs read, in order.
    /// </summary>
    internal class PaginationRead
    {
        #region Public-Members

        /// <summary>
        /// Name used in assertion messages.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Rows the read returns without skip.
        /// </summary>
        public int ExpectedCount { get; }

        /// <summary>
        /// Runs the read with an order and skip count.
        /// </summary>
        public Func<EnumerationOrderEnum, int, CancellationToken, Task<List<Guid>>> Run { get; }

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="expectedCount">Rows the read returns without skip.</param>
        /// <param name="run">Function that runs the read.</param>
        /// <exception cref="ArgumentNullException">Thrown when the name or function is null.</exception>
        public PaginationRead(string name, int expectedCount, Func<EnumerationOrderEnum, int, CancellationToken, Task<List<Guid>>> run)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            ExpectedCount = expectedCount;
            Run = run ?? throw new ArgumentNullException(nameof(run));
        }

        #endregion

        #region Public-Methods

        #endregion

        #region Private-Methods

        #endregion
    }
}
