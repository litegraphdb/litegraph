namespace LiteGraph
{
    /// <summary>
    /// Enumeration order.
    /// </summary>
    public enum EnumerationOrderEnum
    {
        /// <summary>
        /// Created ascending.
        /// </summary>
        CreatedAscending,
        /// <summary>
        /// Created descending.
        /// </summary>
        CreatedDescending,
        /// <summary>
        /// Name ascending.
        /// </summary>
        NameAscending,
        /// <summary>
        /// Name descending.
        /// </summary>
        NameDescending,
        /// <summary>
        /// GUID ascending.
        /// </summary>
        GuidAscending,
        /// <summary>
        /// GUID descending.
        /// </summary>
        GuidDescending,
        /// <summary>
        /// Cost ascending.
        /// </summary>
        CostAscending,
        /// <summary>
        /// Cost descending.
        /// </summary>
        CostDescending,
        /// <summary>
        /// Most connected.
        /// </summary>
        MostConnected,
        /// <summary>
        /// Least connected.
        /// </summary>
        LeastConnected,
        /// <summary>
        /// Relevance to the request's DataQuery, highest first, by TF-IDF score (see <see cref="LiteGraph.Helpers.DataTextScorer"/>);
        /// ties are broken by GUID ascending.  Available only for graph, node, and edge searches, read-first, and
        /// enumeration that include a DataQuery; sets TextScore on each returned object.  Every match is scored before
        /// results are returned, up to <see cref="LiteGraphClient.MaxRelevanceCandidates"/> matches.
        /// </summary>
        Relevance
    }
}
