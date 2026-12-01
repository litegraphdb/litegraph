namespace LiteGraph.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using LiteGraph.Serialization;

    /// <summary>
    /// TF-IDF relevance scoring for <see cref="DataQuery"/> matches (Lucene ClassicSimilarity without boosts):
    /// <c>score(d) = (1 / sqrt(L(d))) * sum over query terms t of sqrt(tf(t, d)) * idf(t)^2</c>, where
    /// <c>idf(t) = 1 + ln((N + 1) / (df(t) + 1))</c>.
    /// <para>
    /// tf(t, d) is the number of occurrences of term t in the string values of d's Data (a phrase counts each place its
    /// words appear adjacent and in order within one string value; a prefix counts every word that starts with it),
    /// L(d) is the number of words in d's string values (at least 1), N is the number of objects in the collection (the
    /// graph for nodes and edges, the tenant for graphs), and df(t) is the number of objects in that collection that
    /// match t on its own.  Every distinct term in the query counts once, whichever OR alternative it is in.
    /// </para>
    /// The scorer is stateless and thread-safe; scores are computed in .NET, so they are identical on every provider.
    /// </summary>
    public static class DataTextScorer
    {
        #region Public-Members

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        #endregion

        #region Public-Methods

        /// <summary>
        /// Distinct scoring terms of a query, in first-appearance order.
        /// </summary>
        /// <param name="query">Parsed query.</param>
        /// <returns>Distinct terms.</returns>
        /// <exception cref="ArgumentNullException">Thrown when query is null.</exception>
        public static List<DataQueryTerm> ScoringTerms(DataQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);
            List<DataQueryTerm> ret = new List<DataQueryTerm>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (DataQueryClause clause in query.Clauses)
            {
                foreach (DataQueryTerm term in clause.Alternatives)
                {
                    if (seen.Add(term.ToString())) ret.Add(term);
                }
            }

            return ret;
        }

        /// <summary>
        /// Inverse document frequency: <c>1 + ln((N + 1) / (df + 1))</c>.
        /// </summary>
        /// <param name="collectionSize">Number of objects in the collection (N); negative values are treated as 0.</param>
        /// <param name="documentFrequency">Number of objects matching the term (df); negative values are treated as 0.</param>
        /// <returns>IDF, always greater than 0.</returns>
        public static double InverseDocumentFrequency(long collectionSize, long documentFrequency)
        {
            long n = Math.Max(0, collectionSize);
            long df = Math.Max(0, documentFrequency);
            return 1.0 + Math.Log((n + 1.0) / (df + 1.0));
        }

        /// <summary>
        /// Split Data into words per JSON string value, using the <see cref="DataQuery.SplitWords"/> rules.
        /// </summary>
        /// <param name="data">Data as a <see cref="JsonElement"/>, a JSON string, or any value the serializer can write; null yields no values.</param>
        /// <param name="serializer">Serializer used when data is not already a JsonElement; may be null when it is.</param>
        /// <returns>One word list per non-empty string value, in document order.</returns>
        public static List<List<string>> ValueWords(object data, Serializer serializer)
        {
            List<List<string>> ret = new List<List<string>>();
            if (data == null) return ret;

            if (data is JsonElement element)
            {
                CollectValueWords(element, ret);
                return ret;
            }

            string json = (data is string s) ? s : serializer?.SerializeJson(data, false);
            if (String.IsNullOrEmpty(json)) return ret;

            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    CollectValueWords(doc.RootElement, ret);
                }
            }
            catch (JsonException)
            {
                // Data that is not valid JSON is not indexed, so it has no words.
            }

            return ret;
        }

        /// <summary>
        /// Count the occurrences of a term in the given string values.
        /// </summary>
        /// <param name="valueWords">Word lists from <see cref="ValueWords"/>.</param>
        /// <param name="term">Term.</param>
        /// <returns>Occurrences (tf).</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static int TermFrequency(List<List<string>> valueWords, DataQueryTerm term)
        {
            ArgumentNullException.ThrowIfNull(valueWords);
            ArgumentNullException.ThrowIfNull(term);

            int n = term.Words.Count;
            int count = 0;
            foreach (List<string> words in valueWords)
            {
                for (int i = 0; i + n <= words.Count; i++)
                {
                    bool match = true;
                    for (int j = 0; j < n && match; j++)
                    {
                        bool last = (j == n - 1);
                        match = (last && term.Prefix)
                            ? words[i + j].StartsWith(term.Words[j], StringComparison.Ordinal)
                            : String.Equals(words[i + j], term.Words[j], StringComparison.Ordinal);
                    }

                    if (match) count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Score one object.
        /// </summary>
        /// <param name="valueWords">Word lists from <see cref="ValueWords"/>.</param>
        /// <param name="terms">Scoring terms from <see cref="ScoringTerms"/>.</param>
        /// <param name="idf">IDF per term, parallel to terms.</param>
        /// <returns>TF-IDF score, 0 or greater.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="ArgumentException">Thrown when terms and idf have different lengths.</exception>
        public static double Score(List<List<string>> valueWords, IReadOnlyList<DataQueryTerm> terms, IReadOnlyList<double> idf)
        {
            ArgumentNullException.ThrowIfNull(valueWords);
            ArgumentNullException.ThrowIfNull(terms);
            ArgumentNullException.ThrowIfNull(idf);
            if (terms.Count != idf.Count) throw new ArgumentException("Each scoring term needs exactly one IDF value.", nameof(idf));

            int length = Math.Max(1, valueWords.Sum(w => w.Count));
            double sum = 0;
            for (int i = 0; i < terms.Count; i++)
            {
                int tf = TermFrequency(valueWords, terms[i]);
                if (tf > 0) sum += Math.Sqrt(tf) * idf[i] * idf[i];
            }

            return sum / Math.Sqrt(length);
        }

        #endregion

        #region Private-Methods

        private static void CollectValueWords(JsonElement element, List<List<string>> into)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    List<string> words = DataQuery.SplitWords(element.GetString());
                    if (words.Count > 0) into.Add(words);
                    break;
                case JsonValueKind.Object:
                    foreach (JsonProperty property in element.EnumerateObject()) CollectValueWords(property.Value, into);
                    break;
                case JsonValueKind.Array:
                    foreach (JsonElement item in element.EnumerateArray()) CollectValueWords(item, into);
                    break;
            }
        }

        #endregion
    }
}
