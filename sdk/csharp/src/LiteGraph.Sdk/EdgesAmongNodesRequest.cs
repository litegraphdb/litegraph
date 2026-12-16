namespace LiteGraph.Sdk
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Request for the edges whose from and to nodes are both in a set of nodes.
    /// Used to draw the edges among the nodes already shown on a canvas.
    /// This class is not thread-safe.
    /// </summary>
    public class EdgesAmongNodesRequest
    {
        #region Public-Members

        /// <summary>
        /// Default maximum number of edges returned: 10,000.
        /// </summary>
        public const int DefaultMaxResults = 10000;

        /// <summary>
        /// Largest permitted value for <see cref="MaxResults"/>: 100,000.
        /// </summary>
        public const int MaximumMaxResults = 100000;

        /// <summary>
        /// Largest permitted number of distinct node GUIDs in one request: 1,000.
        /// </summary>
        public const int MaximumNodeGuids = 1000;

        /// <summary>
        /// Node GUIDs.  An edge is returned when both its from and to nodes are in this list (self-loops included).
        /// At least one and at most <see cref="MaximumNodeGuids"/> distinct GUIDs are required; duplicates are removed.
        /// Default is an empty list.  Setting null stores an empty list.
        /// </summary>
        public List<Guid> NodeGUIDs
        {
            get
            {
                return _NodeGUIDs;
            }
            set
            {
                _NodeGUIDs = value ?? new List<Guid>();
            }
        }

        /// <summary>
        /// Maximum number of edges to return.
        /// Default is 10,000; minimum is 1; maximum is 100,000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is less than 1 or greater than 100,000.</exception>
        public int MaxResults
        {
            get
            {
                return _MaxResults;
            }
            set
            {
                if (value < 1 || value > MaximumMaxResults)
                    throw new ArgumentOutOfRangeException(nameof(MaxResults), "MaxResults must be between 1 and " + MaximumMaxResults + ".");
                _MaxResults = value;
            }
        }

        #endregion

        #region Private-Members

        private List<Guid> _NodeGUIDs = new List<Guid>();
        private int _MaxResults = DefaultMaxResults;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        public EdgesAmongNodesRequest()
        {

        }

        #endregion

        #region Public-Methods

        #endregion

        #region Private-Methods

        #endregion
    }
}
