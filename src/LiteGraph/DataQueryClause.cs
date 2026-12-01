namespace LiteGraph
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// One clause of a <see cref="DataQuery"/>: one or more alternative terms joined by OR.
    /// Instances are immutable and safe for concurrent use.
    /// </summary>
    public class DataQueryClause
    {
        #region Public-Members

        /// <summary>
        /// Alternative terms; the clause matches when any of them matches.  Contains at least one term.
        /// </summary>
        public IReadOnlyList<DataQueryTerm> Alternatives
        {
            get
            {
                return _Alternatives;
            }
        }

        #endregion

        #region Private-Members

        private readonly List<DataQueryTerm> _Alternatives;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate the clause.
        /// </summary>
        /// <param name="alternatives">Alternative terms; must contain at least one term and no null entries.</param>
        /// <exception cref="ArgumentNullException">Thrown when alternatives is null.</exception>
        /// <exception cref="ArgumentException">Thrown when alternatives is empty or contains null.</exception>
        public DataQueryClause(IEnumerable<DataQueryTerm> alternatives)
        {
            ArgumentNullException.ThrowIfNull(alternatives);
            List<DataQueryTerm> list = alternatives.ToList();
            if (list.Count < 1) throw new ArgumentException("A data query clause must contain at least one term.", nameof(alternatives));
            if (list.Any(t => t == null)) throw new ArgumentException("A data query clause cannot contain a null term.", nameof(alternatives));
            _Alternatives = list;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Canonical text of the clause, for example <c>alpha OR beta</c>.
        /// </summary>
        /// <returns>Canonical text.</returns>
        public override string ToString()
        {
            return String.Join(" OR ", _Alternatives.Select(a => a.ToString()));
        }

        #endregion

        #region Private-Methods

        #endregion
    }
}
