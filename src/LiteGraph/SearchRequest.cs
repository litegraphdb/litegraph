namespace LiteGraph
{
    using ExpressionTree;
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Linq;

    /// <summary>
    /// Search request.
    /// </summary>
    public class SearchRequest
    {
        #region Public-Members

        /// <summary>
        /// Tenant GUID.
        /// </summary>
        public Guid TenantGUID { get; set; } = default(Guid);

        /// <summary>
        /// Graph GUID.
        /// </summary>
        public Guid GraphGUID { get; set; } = default(Guid);

        /// <summary>
        /// Ordering.
        /// </summary>
        public EnumerationOrderEnum Ordering { get; set; } = EnumerationOrderEnum.CreatedDescending;

        /// <summary>
        /// Maximum number of results to retrieve.
        /// </summary>
        public int MaxResults
        {
            get
            {
                return _MaxResults;
            }
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException(nameof(MaxResults));
                _MaxResults = value;
            }
        }

        /// <summary>
        /// The number of records to skip.
        /// </summary>
        public int Skip
        {
            get
            {
                return _Skip;
            }
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(Skip));
                _Skip = value;
            }
        }

        /// <summary>
        /// Include data.
        /// </summary>
        public bool IncludeData { get; set; } = false;

        /// <summary>
        /// Include subordinates.
        /// </summary>
        public bool IncludeSubordinates { get; set; } = false;

        /// <summary>
        /// Name on which to match.
        /// </summary>
        public string Name { get; set; } = null;

        /// <summary>
        /// Search labels.
        /// </summary>
        public List<string> Labels
        {
            get
            {
                return _Labels;
            }
            set
            {
                if (value == null) value = new List<string>();
                _Labels = value;
            }
        }

        /// <summary>
        /// Search tags.
        /// </summary>
        public NameValueCollection Tags
        {
            get
            {
                return _Tags;
            }
            set
            {
                if (value == null) value = new NameValueCollection(StringComparer.InvariantCultureIgnoreCase);
                _Tags = value;
            }
        }

        /// <summary>
        /// Expression.
        /// </summary>
        public Expr Expr { get; set; } = null;

        /// <summary>
        /// Full-text query over the string values in the Data property, or null for no text filter.
        /// Syntax: words are ANDed (alpha beta), double quotes match a phrase ("new york"), a trailing asterisk
        /// matches a prefix of at least two characters (eng*), and uppercase OR between two terms matches either
        /// (alpha OR beta; OR binds tighter than the implicit AND).  Matching is case-insensitive, does not fold
        /// diacritics, and treats every character that is not a letter or digit as a word separator.  JSON keys,
        /// numbers, and booleans are not indexed.  Maximum 1024 characters and 32 terms; see <see cref="LiteGraph.DataQuery"/>.
        /// An invalid query causes the search to fail with an <see cref="ArgumentException"/>.
        /// Default: null.
        /// </summary>
        public string DataQuery { get; set; } = null;

        #endregion

        #region Private-Members

        private int _MaxResults = 100;
        private int _Skip = 0;
        private List<string> _Labels = new List<string>();
        private NameValueCollection _Tags = new NameValueCollection(StringComparer.InvariantCultureIgnoreCase);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate the object.
        /// </summary>
        public SearchRequest()
        {

        }

        #endregion

        #region Public-Methods

        #endregion

        #region Private-Methods

        #endregion
    }
}
