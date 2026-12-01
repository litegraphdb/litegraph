namespace LiteGraph.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph.Serialization;

    /// <summary>
    /// Ranks the objects that match a <see cref="DataQuery"/> by TF-IDF (<see cref="DataTextScorer"/>) for
    /// <see cref="EnumerationOrderEnum.Relevance"/>.  Every match is scored before results are returned, so the number of
    /// matches a relevance-ordered request may have is limited by <see cref="LiteGraphClient.MaxRelevanceCandidates"/>.
    /// Stateless and thread-safe.
    /// </summary>
    internal static class DataTextRanker
    {
        #region Internal-Methods

        internal static void ValidateRelevanceRequest(string dataQuery)
        {
            if (String.IsNullOrWhiteSpace(dataQuery))
                throw new ArgumentException("Relevance ordering requires a DataQuery.");
        }

        internal static async Task<List<T>> RankAsync<T>(
            DataQuery query,
            IAsyncEnumerable<T> candidates,
            Func<T, object> getData,
            Func<T, Guid> getGuid,
            Action<T, double> setScore,
            Func<string, CancellationToken, Task<long>> documentFrequency,
            long collectionSize,
            int maxCandidates,
            Serializer serializer,
            CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(query);
            ArgumentNullException.ThrowIfNull(candidates);

            List<DataQueryTerm> terms = DataTextScorer.ScoringTerms(query);
            List<double> idf = new List<double>(terms.Count);
            foreach (DataQueryTerm term in terms)
            {
                token.ThrowIfCancellationRequested();
                long df = await documentFrequency(term.ToString(), token).ConfigureAwait(false);
                idf.Add(DataTextScorer.InverseDocumentFrequency(collectionSize, df));
            }

            List<KeyValuePair<double, T>> scored = new List<KeyValuePair<double, T>>();
            await foreach (T candidate in candidates.WithCancellation(token).ConfigureAwait(false))
            {
                if (scored.Count >= maxCandidates)
                    throw new ArgumentException(
                        "DataQuery matches more than " + maxCandidates + " objects, the most that relevance ordering scores in one request. "
                        + "Narrow the query or filters, or use another ordering.");

                double score = DataTextScorer.Score(DataTextScorer.ValueWords(getData(candidate), serializer), terms, idf);
                scored.Add(new KeyValuePair<double, T>(score, candidate));
            }

            List<T> ranked = scored
                .OrderByDescending(s => s.Key)
                .ThenBy(s => getGuid(s.Value).ToString("D"), StringComparer.Ordinal)
                .Select(s =>
                {
                    setScore(s.Value, s.Key);
                    return s.Value;
                })
                .ToList();

            return ranked;
        }

        internal static List<T> Page<T>(List<T> ranked, EnumerationRequest query, Func<T, Guid> getGuid, out EnumerationResult<T> result)
        {
            result = new EnumerationResult<T> { MaxResults = query.MaxResults };
            result.Timestamp.Start = DateTime.UtcNow;

            int start = query.Skip;
            if (query.ContinuationToken != null)
            {
                int index = ranked.FindIndex(o => getGuid(o) == query.ContinuationToken.Value);
                if (index < 0)
                    throw new KeyNotFoundException("The object associated with the supplied marker GUID " + query.ContinuationToken.Value + " could not be found.");
                start = index + 1;
            }

            List<T> page = ranked.Skip(start).Take(query.MaxResults).ToList();
            long consumed = Math.Min(ranked.Count, (long)start + page.Count);

            result.TotalRecords = ranked.Count;
            result.RecordsRemaining = ranked.Count - consumed;
            result.Objects = page;
            if (result.RecordsRemaining > 0 && page.Count > 0)
            {
                result.ContinuationToken = getGuid(page[page.Count - 1]);
                result.EndOfResults = false;
            }
            else
            {
                result.ContinuationToken = null;
                result.EndOfResults = true;
            }

            result.Timestamp.End = DateTime.UtcNow;
            return page;
        }

        #endregion
    }
}
