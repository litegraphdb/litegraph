namespace LiteGraph
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// One term of a <see cref="DataQuery"/>: a single word or a phrase of consecutive words, optionally ending in a prefix match.
    /// Instances are immutable and safe for concurrent use.
    /// </summary>
    public class DataQueryTerm
    {
        #region Public-Members

        /// <summary>
        /// Normalized (lowercase) words of the term, in order.  Contains at least one word; each word consists only of
        /// Unicode letters and digits.  A term with more than one word matches the words as a phrase (adjacent and in order).
        /// </summary>
        public IReadOnlyList<string> Words
        {
            get
            {
                return _Words;
            }
        }

        /// <summary>
        /// True if the last word matches as a prefix (any word that starts with it).
        /// </summary>
        public bool Prefix
        {
            get
            {
                return _Prefix;
            }
        }

        /// <summary>
        /// True if the term has more than one word and therefore matches as a phrase.
        /// </summary>
        public bool IsPhrase
        {
            get
            {
                return _Words.Count > 1;
            }
        }

        #endregion

        #region Private-Members

        private readonly List<string> _Words;
        private readonly bool _Prefix;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate the term.
        /// </summary>
        /// <param name="words">Normalized words; must contain at least one non-empty word.</param>
        /// <param name="prefix">True if the last word matches as a prefix.</param>
        /// <exception cref="ArgumentNullException">Thrown when words is null.</exception>
        /// <exception cref="ArgumentException">Thrown when words is empty or contains an empty word.</exception>
        public DataQueryTerm(IEnumerable<string> words, bool prefix)
        {
            ArgumentNullException.ThrowIfNull(words);
            List<string> list = words.ToList();
            if (list.Count < 1) throw new ArgumentException("A data query term must contain at least one word.", nameof(words));
            if (list.Any(w => String.IsNullOrEmpty(w))) throw new ArgumentException("A data query term cannot contain an empty word.", nameof(words));
            _Words = list;
            _Prefix = prefix;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Canonical text of the term, for example <c>"new york"</c> or <c>eng*</c>.
        /// </summary>
        /// <returns>Canonical text.</returns>
        public override string ToString()
        {
            string body = String.Join(" ", _Words);
            if (_Words.Count > 1) body = "\"" + body + "\"";
            return _Prefix ? body + "*" : body;
        }

        #endregion

        #region Private-Methods

        #endregion
    }
}
