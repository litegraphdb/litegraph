namespace LiteGraph.Sdk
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
        /// Most connected (nodes only).
        /// </summary>
        MostConnected,
        /// <summary>
        /// Least connected (nodes only).
        /// </summary>
        LeastConnected,
        /// <summary>
        /// Relevance to the request's DataQuery by TF-IDF score, highest first (LiteGraph Server 10.3+).  Requires a
        /// DataQuery; sets TextScore on each returned graph, node, or edge.
        /// </summary>
        Relevance,
    }
}
