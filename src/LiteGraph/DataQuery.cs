namespace LiteGraph
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Parsed full-text query over the string values in an object's Data property (see <see cref="SearchRequest.DataQuery"/>).
    /// <para>
    /// Syntax: whitespace-separated terms are ANDed; <c>"new york"</c> matches a phrase; a trailing <c>*</c> matches a
    /// prefix (<c>eng*</c>); uppercase <c>OR</c> between two terms matches either and binds tighter than the implicit AND,
    /// so <c>a b OR c d</c> means a AND (b OR c) AND d.  There is no negation operator.
    /// </para>
    /// <para>
    /// Normalization (identical on SQLite and PostgreSQL): matching is case-insensitive; diacritics are not folded
    /// (<c>café</c> does not match <c>cafe</c>); every character that is not a Unicode letter or digit separates words,
    /// so <c>foo-bar</c> is the phrase <c>"foo bar"</c> and <c>a.b@c.com</c> is the phrase <c>"a b c com"</c>.
    /// Tokens made only of separators are ignored.
    /// </para>
    /// Instances are immutable and safe for concurrent use; <see cref="Parse"/> is thread-safe.
    /// </summary>
    public class DataQuery
    {
        #region Public-Members

        /// <summary>
        /// Maximum length of the query text, in characters.  Value: 1024.
        /// </summary>
        public const int MaxLength = 1024;

        /// <summary>
        /// Maximum number of terms (words or phrases) in a query.  Value: 32.
        /// </summary>
        public const int MaxTerms = 32;

        /// <summary>
        /// Maximum number of words in one phrase.  Value: 16.
        /// </summary>
        public const int MaxPhraseWords = 16;

        /// <summary>
        /// Minimum length, in characters, of a word used as a prefix.  Value: 2.
        /// </summary>
        public const int MinPrefixLength = 2;

        /// <summary>
        /// Clauses of the query; an object matches when every clause matches.  Contains at least one clause.
        /// </summary>
        public IReadOnlyList<DataQueryClause> Clauses
        {
            get
            {
                return _Clauses;
            }
        }

        #endregion

        #region Private-Members

        private readonly List<DataQueryClause> _Clauses;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate the query from clauses.  Most callers use <see cref="Parse"/> instead.
        /// </summary>
        /// <param name="clauses">Clauses; must contain at least one clause and no null entries.</param>
        /// <exception cref="ArgumentNullException">Thrown when clauses is null.</exception>
        /// <exception cref="ArgumentException">Thrown when clauses is empty or contains null.</exception>
        public DataQuery(IEnumerable<DataQueryClause> clauses)
        {
            ArgumentNullException.ThrowIfNull(clauses);
            List<DataQueryClause> list = clauses.ToList();
            if (list.Count < 1) throw new ArgumentException("A data query must contain at least one clause.", nameof(clauses));
            if (list.Any(c => c == null)) throw new ArgumentException("A data query cannot contain a null clause.", nameof(clauses));
            _Clauses = list;
        }

        /// <summary>
        /// Parse query text.
        /// </summary>
        /// <param name="text">Query text.  Null, empty, or whitespace-only text means no text filter.</param>
        /// <returns>The parsed query, or null when the text is null, empty, or whitespace-only.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the text is longer than <see cref="MaxLength"/>, has an unterminated quote, an empty phrase, an OR that
        /// is not between two terms, a prefix shorter than <see cref="MinPrefixLength"/>, more than <see cref="MaxTerms"/>
        /// terms, a phrase longer than <see cref="MaxPhraseWords"/> words, or no searchable words at all.
        /// </exception>
        public static DataQuery Parse(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return null;
            if (text.Length > MaxLength)
                throw new ArgumentException("DataQuery exceeds the maximum length of " + MaxLength + " characters.", nameof(text));

            text = text.Normalize(NormalizationForm.FormC);

            List<DataQueryTerm> terms = new List<DataQueryTerm>();
            List<bool> orBefore = new List<bool>();
            bool pendingOr = false;
            int i = 0;

            while (i < text.Length)
            {
                if (Char.IsWhiteSpace(text[i]))
                {
                    i++;
                    continue;
                }

                DataQueryTerm term;

                if (text[i] == '"')
                {
                    int close = text.IndexOf('"', i + 1);
                    if (close < 0) throw new ArgumentException("DataQuery has an unterminated quote starting at position " + i + ".", nameof(text));

                    string content = text.Substring(i + 1, close - i - 1);
                    i = close + 1;

                    bool prefix = false;
                    if (i < text.Length && text[i] == '*')
                    {
                        prefix = true;
                        while (i < text.Length && text[i] == '*') i++;
                    }

                    List<string> words = SplitWords(content);
                    if (words.Count < 1) throw new ArgumentException("DataQuery contains an empty phrase.", nameof(text));
                    term = BuildTerm(words, prefix, "\"" + content + "\"");
                }
                else
                {
                    int start = i;
                    while (i < text.Length && !Char.IsWhiteSpace(text[i]) && text[i] != '"') i++;
                    string raw = text.Substring(start, i - start);

                    if (raw == "OR")
                    {
                        if (terms.Count < 1 || pendingOr)
                            throw new ArgumentException("DataQuery has an OR that is not between two terms.", nameof(text));
                        pendingOr = true;
                        continue;
                    }

                    bool prefix = raw.EndsWith("*", StringComparison.Ordinal);
                    List<string> words = SplitWords(raw);
                    if (words.Count < 1) continue;
                    term = BuildTerm(words, prefix, raw);
                }

                terms.Add(term);
                orBefore.Add(pendingOr);
                pendingOr = false;

                if (terms.Count > MaxTerms)
                    throw new ArgumentException("DataQuery exceeds the maximum of " + MaxTerms + " terms.", nameof(text));
            }

            if (pendingOr) throw new ArgumentException("DataQuery has an OR that is not between two terms.", nameof(text));
            if (terms.Count < 1) throw new ArgumentException("DataQuery contains no searchable words.", nameof(text));

            List<DataQueryClause> clauses = new List<DataQueryClause>();
            List<DataQueryTerm> current = new List<DataQueryTerm>();

            for (int t = 0; t < terms.Count; t++)
            {
                if (!orBefore[t] && current.Count > 0)
                {
                    clauses.Add(new DataQueryClause(current));
                    current = new List<DataQueryTerm>();
                }

                current.Add(terms[t]);
            }

            clauses.Add(new DataQueryClause(current));
            return new DataQuery(clauses);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Canonical text of the query, for example <c>"new york" eng* alpha OR beta</c>.  Parsing the canonical text
        /// yields an equivalent query.
        /// </summary>
        /// <returns>Canonical text.</returns>
        public override string ToString()
        {
            return String.Join(" ", _Clauses.Select(c => c.ToString()));
        }

        /// <summary>
        /// Split text into normalized (lowercase) words using the data query word rules: every maximal run of Unicode
        /// letters and digits is a word; everything else is a separator.  Useful for predicting what text will match.
        /// </summary>
        /// <param name="text">Text; null returns an empty list.</param>
        /// <returns>Words in order.</returns>
        public static List<string> SplitWords(string text)
        {
            List<string> ret = new List<string>();
            if (String.IsNullOrEmpty(text)) return ret;

            StringBuilder current = new StringBuilder();
            foreach (Rune rune in text.EnumerateRunes())
            {
                if (IsWordRune(rune))
                {
                    current.Append(rune.ToString());
                }
                else if (current.Length > 0)
                {
                    ret.Add(current.ToString().ToLowerInvariant());
                    current.Clear();
                }
            }

            if (current.Length > 0) ret.Add(current.ToString().ToLowerInvariant());
            return ret;
        }

        #endregion

        #region Private-Methods

        private static DataQueryTerm BuildTerm(List<string> words, bool prefix, string source)
        {
            if (words.Count > MaxPhraseWords)
                throw new ArgumentException("DataQuery phrase '" + source + "' exceeds the maximum of " + MaxPhraseWords + " words.");

            if (prefix && new StringInfo(words[words.Count - 1]).LengthInTextElements < MinPrefixLength)
                throw new ArgumentException("DataQuery prefix '" + source + "' must have at least " + MinPrefixLength + " characters before the asterisk.");

            return new DataQueryTerm(words, prefix);
        }

        internal static bool IsWordRune(Rune rune)
        {
            switch (Rune.GetUnicodeCategory(rune))
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.DecimalDigitNumber:
                case UnicodeCategory.LetterNumber:
                case UnicodeCategory.OtherNumber:
                    return true;
                default:
                    return false;
            }
        }

        #endregion
    }
}
