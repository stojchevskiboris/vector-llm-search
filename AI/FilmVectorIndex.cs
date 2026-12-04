using VectorLLM.Models;

namespace VectorLLM.AI;

/// <summary>
/// High-performance in-memory hybrid index combining SIMD dense vector search,
/// BM25 lexical ranking, Reciprocal Rank Fusion (RRF), structured filtering,
/// and Maximal Marginal Relevance (MMR) diversity re-ranking.
/// </summary>
public sealed class FilmVectorIndex
{
    private readonly List<IndexedFilm> _items = [];
    private readonly Dictionary<int, IndexedFilm> _byId = [];
    private readonly Dictionary<string, float> _idf = new(StringComparer.OrdinalIgnoreCase);
    private float _avgDocLength = 1f;

    public IReadOnlyList<IndexedFilm> Items => _items;
    public int Count => _items.Count;
    public int VectorDimensions => _items.Count > 0 ? _items[0].NormalizedVector.Length : 0;

    public void Build(IEnumerable<Film> films)
    {
        _items.Clear();
        _byId.Clear();
        _idf.Clear();

        var docFreq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        long totalDocLen = 0;

        foreach (var film in films)
        {
            if (film.embeddings is null || film.embeddings.Length < sizeof(float))
                continue;

            var normalizedVec = VectorMath.DecodeAndNormalize(film.embeddings);
            string fullText = string.Join(" ", new[]
            {
                film.title,
                film.title, // slight natural boost for title terms
                film.description ?? "",
                string.Join(" ", film.Categories),
                string.Join(" ", film.Actors),
                film.rating ?? "",
                film.special_features ?? ""
            });

            var tokens = TextTokenizer.Tokenize(fullText);
            var tf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var token in tokens)
            {
                tf[token] = tf.GetValueOrDefault(token) + 1;
            }

            foreach (var uniqueTerm in tf.Keys)
            {
                docFreq[uniqueTerm] = docFreq.GetValueOrDefault(uniqueTerm) + 1;
            }

            totalDocLen += tokens.Count;

            var indexed = new IndexedFilm
            {
                Film = film,
                NormalizedVector = normalizedVec,
                TermFrequencies = tf,
                DocumentLength = Math.Max(1, tokens.Count),
                SearchableTextLower = fullText.ToLowerInvariant()
            };

            _items.Add(indexed);
            _byId[film.film_id] = indexed;
        }

        int n = Math.Max(1, _items.Count);
        _avgDocLength = Math.Max(1f, (float)totalDocLen / n);

        foreach (var (term, df) in docFreq)
        {
            // Standard BM25 IDF with smoothing
            _idf[term] = MathF.Log(1f + (n - df + 0.5f) / (df + 0.5f));
        }
    }

    public bool TryGetById(int filmId, out IndexedFilm indexed) => _byId.TryGetValue(filmId, out indexed!);

    public float GetIdf(string term) => _idf.TryGetValue(term, out float val) ? val : 0f;

    public List<IndexedFilm> FindFilmsByTitle(string query, int limit = 10)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        string q = query.Trim();

        return _items
            .Select(item =>
            {
                string title = item.Film.title;
                int rank =
                    title.Equals(q, StringComparison.OrdinalIgnoreCase) ? 100 :
                    title.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 80 :
                    title.Contains(q, StringComparison.OrdinalIgnoreCase) ? 60 :
                    FuzzySubsequenceMatch(title, q) ? 30 : 0;
                return (Item: item, Rank: rank);
            })
            .Where(x => x.Rank > 0)
            .OrderByDescending(x => x.Rank)
            .ThenBy(x => x.Item.Film.title.Length)
            .Take(limit)
            .Select(x => x.Item)
            .ToList();
    }

    public List<SearchResult> Search(
        string query,
        float[]? queryVector,
        SearchFilter filter,
        IReadOnlySet<int>? excludedFilmIds = null)
    {
        var candidates = FilterCandidates(filter, excludedFilmIds);
        if (candidates.Count == 0) return [];

        var queryTokens = TextTokenizer.Tokenize(query);
        string queryLower = query.Trim().ToLowerInvariant();

        // Compute semantic and BM25 scores for all eligible candidates
        var scored = new List<(IndexedFilm Item, float SemScore, float LexScore, List<string> MatchedTerms)>(candidates.Count);
        float maxLex = 0f;

        foreach (var item in candidates)
        {
            float sem = queryVector is not null && queryVector.Length == item.NormalizedVector.Length
                ? Math.Clamp(VectorMath.Dot(queryVector, item.NormalizedVector), -1f, 1f)
                : 0f;

            var (lex, matched) = ComputeBm25(item, queryTokens, queryLower);
            if (lex > maxLex) maxLex = lex;
            scored.Add((item, sem, lex, matched));
        }

        // Compute ranks for Reciprocal Rank Fusion (RRF)
        const float rrfK = 40f;
        var semOrder = scored
            .Select((s, idx) => (idx, s.SemScore))
            .OrderByDescending(x => x.SemScore)
            .Select((x, rank) => (x.idx, rank: rank + 1))
            .ToDictionary(x => x.idx, x => x.rank);

        var lexOrder = scored
            .Select((s, idx) => (idx, s.LexScore))
            .OrderByDescending(x => x.LexScore)
            .Select((x, rank) => (x.idx, rank: rank + 1))
            .ToDictionary(x => x.idx, x => x.rank);

        var combined = new List<(IndexedFilm Item, float FinalScore, float SemScore, float NormLex, List<string> Matched)>(scored.Count);

        for (int i = 0; i < scored.Count; i++)
        {
            var (item, sem, lex, matched) = scored[i];
            float normLex = maxLex > 1e-6f ? lex / maxLex : 0f;

            float finalScore = filter.Mode switch
            {
                SearchMode.Semantic => sem,
                SearchMode.Lexical => normLex,
                _ => ComputeHybridScore(sem, normLex, semOrder[i], lexOrder[i], rrfK, lex > 0f)
            };

            combined.Add((item, finalScore, sem, normLex, matched));
        }

        // If Lexical mode, drop zero-hit entries unless nothing matched
        if (filter.Mode == SearchMode.Lexical && combined.Any(c => c.NormLex > 0f))
        {
            combined = combined.Where(c => c.NormLex > 0f).ToList();
        }

        var ranked = combined.OrderByDescending(c => c.FinalScore).ToList();

        List<(IndexedFilm Item, float FinalScore, float SemScore, float NormLex, List<string> Matched)> selected;
        if (filter.UseMmrDiversity && filter.Mode != SearchMode.Lexical && ranked.Count > filter.TopK)
        {
            selected = ApplyMmrReranking(ranked, filter.TopK, filter.MmrLambda);
        }
        else
        {
            selected = ranked.Take(filter.TopK).ToList();
        }

        return selected.Select(s => new SearchResult
        {
            Film = s.Item.Film,
            FinalScore = s.FinalScore,
            SemanticScore = s.SemScore,
            LexicalScore = s.NormLex,
            MatchedTerms = s.Matched,
            Reason = BuildMatchExplanation(s.SemScore, s.NormLex, s.Matched, filter.Mode)
        }).ToList();
    }

    public List<SearchResult> SearchByVector(
        float[] targetNormalizedVector,
        int topK = 8,
        SearchFilter? filter = null,
        IReadOnlySet<int>? excludedFilmIds = null,
        bool useMmr = false,
        float mmrLambda = 0.72f)
    {
        var effectiveFilter = filter ?? new SearchFilter { TopK = topK, Mode = SearchMode.Semantic };
        var candidates = FilterCandidates(effectiveFilter, excludedFilmIds);
        if (candidates.Count == 0) return [];

        var ranked = candidates
            .Select(item =>
            {
                float score = VectorMath.Dot(targetNormalizedVector, item.NormalizedVector);
                return (Item: item, FinalScore: score, SemScore: score, NormLex: 0f, Matched: new List<string>());
            })
            .OrderByDescending(x => x.FinalScore)
            .ToList();

        var selected = useMmr && ranked.Count > topK
            ? ApplyMmrReranking(ranked, topK, mmrLambda)
            : ranked.Take(topK).ToList();

        return selected.Select(s => new SearchResult
        {
            Film = s.Item.Film,
            FinalScore = s.FinalScore,
            SemanticScore = s.SemScore,
            LexicalScore = 0f,
            Reason = $"Vector similarity {s.SemScore:P1}"
        }).ToList();
    }

    public List<SearchResult> FindSimilarToFilm(int filmId, int topK = 6, bool findOpposite = false)
    {
        if (!_byId.TryGetValue(filmId, out var source)) return [];

        var query = _items
            .Where(item => item.Film.film_id != filmId)
            .Select(item => (Item: item, Score: VectorMath.Dot(source.NormalizedVector, item.NormalizedVector)));

        var ordered = findOpposite
            ? query.OrderBy(x => x.Score).Take(topK)
            : query.OrderByDescending(x => x.Score).Take(topK);

        return ordered.Select(x => new SearchResult
        {
            Film = x.Item.Film,
            FinalScore = x.Score,
            SemanticScore = x.Score,
            Reason = findOpposite
                ? $"Semantic contrast ({x.Score:P1} similarity to {source.Film.title})"
                : $"Similar plot & vibe to {source.Film.title}"
        }).ToList();
    }

    private static float ComputeHybridScore(float sem, float normLex, int semRank, int lexRank, float rrfK, bool hasLexHit)
    {
        // RRF rank fusion normalized to [0, 1] + calibrated semantic/lexical blend
        float maxRrf = 1f / (rrfK + 1f) + (hasLexHit ? 1f / (rrfK + 1f) : 0f);
        float rrf = 1f / (rrfK + semRank) + (hasLexHit ? 1f / (rrfK + lexRank) : 0f);
        float normRrf = maxRrf > 0f ? rrf / maxRrf : 0f;

        // Blend keeps score intuitive while giving RRF ranking benefits when lexical hits exist
        return hasLexHit
            ? 0.55f * Math.Max(0f, sem) + 0.25f * normLex + 0.20f * normRrf
            : 0.85f * Math.Max(0f, sem) + 0.15f * normRrf;
    }

    private (float Score, List<string> MatchedTerms) ComputeBm25(IndexedFilm item, List<string> queryTokens, string queryLower)
    {
        if (queryTokens.Count == 0) return (0f, []);

        const float k1 = 1.5f;
        const float b = 0.75f;
        float score = 0f;
        var matched = new List<string>();

        foreach (var token in queryTokens.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!item.TermFrequencies.TryGetValue(token, out int tf))
                continue;

            float idf = GetIdf(token);
            float denom = tf + k1 * (1f - b + b * (item.DocumentLength / _avgDocLength));
            score += idf * ((tf * (k1 + 1f)) / denom);
            matched.Add(token);
        }

        // Exact phrase / title boost
        if (queryLower.Length >= 3)
        {
            if (item.Film.title.Equals(queryLower, StringComparison.OrdinalIgnoreCase))
                score += 6.0f;
            else if (item.Film.title.Contains(queryLower, StringComparison.OrdinalIgnoreCase))
                score += 2.5f;
        }

        return (score, matched);
    }

    private List<IndexedFilm> FilterCandidates(SearchFilter filter, IReadOnlySet<int>? excludedFilmIds)
    {
        var list = new List<IndexedFilm>(_items.Count);

        foreach (var item in _items)
        {
            var f = item.Film;
            if (excludedFilmIds is not null && excludedFilmIds.Contains(f.film_id))
                continue;

            if (!string.IsNullOrWhiteSpace(filter.Rating) &&
                !string.Equals(f.rating, filter.Rating, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!string.IsNullOrWhiteSpace(filter.Genre))
            {
                bool genreMatch = f.Categories.Any(c => c.Contains(filter.Genre, StringComparison.OrdinalIgnoreCase))
                    || (f.description?.Contains(filter.Genre, StringComparison.OrdinalIgnoreCase) ?? false);
                if (!genreMatch) continue;
            }

            if (filter.MinLength.HasValue && (!f.length.HasValue || f.length.Value < filter.MinLength.Value))
                continue;

            if (filter.MaxLength.HasValue && (!f.length.HasValue || f.length.Value > filter.MaxLength.Value))
                continue;

            if (filter.MaxRentalRate.HasValue && (!f.rental_rate.HasValue || f.rental_rate.Value > filter.MaxRentalRate.Value))
                continue;

            if (!string.IsNullOrWhiteSpace(filter.ReleaseYear) &&
                !string.Equals(f.release_year?.Trim(), filter.ReleaseYear.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            list.Add(item);
        }

        return list;
    }

    private static List<(IndexedFilm Item, float FinalScore, float SemScore, float NormLex, List<string> Matched)> ApplyMmrReranking(
        List<(IndexedFilm Item, float FinalScore, float SemScore, float NormLex, List<string> Matched)> ranked,
        int topK,
        float lambda)
    {
        int poolSize = Math.Min(ranked.Count, Math.Max(topK * 5, 40));
        var pool = ranked.Take(poolSize).ToList();
        var selected = new List<(IndexedFilm Item, float FinalScore, float SemScore, float NormLex, List<string> Matched)>(topK);

        if (pool.Count == 0) return selected;

        // Always pick the top relevant item first
        selected.Add(pool[0]);
        pool.RemoveAt(0);

        while (selected.Count < topK && pool.Count > 0)
        {
            int bestIdx = 0;
            float bestMmr = float.NegativeInfinity;

            for (int i = 0; i < pool.Count; i++)
            {
                var candidate = pool[i];
                float maxSimToSelected = float.NegativeInfinity;
                for (int j = 0; j < selected.Count; j++)
                {
                    float sim = VectorMath.Dot(candidate.Item.NormalizedVector, selected[j].Item.NormalizedVector);
                    if (sim > maxSimToSelected) maxSimToSelected = sim;
                }

                float mmr = lambda * candidate.FinalScore - (1f - lambda) * maxSimToSelected;
                if (mmr > bestMmr)
                {
                    bestMmr = mmr;
                    bestIdx = i;
                }
            }

            selected.Add(pool[bestIdx]);
            pool.RemoveAt(bestIdx);
        }

        return selected;
    }

    private static string BuildMatchExplanation(float semScore, float normLex, List<string> matchedTerms, SearchMode mode)
    {
        var parts = new List<string>();
        if (mode != SearchMode.Lexical)
            parts.Add($"Semantic {semScore:P0}");
        if (matchedTerms.Count > 0)
            parts.Add($"Keywords: {string.Join(", ", matchedTerms.Take(4))}");
        else if (mode == SearchMode.Hybrid)
            parts.Add("Pure conceptual match");

        return string.Join(" · ", parts);
    }

    private static bool FuzzySubsequenceMatch(string text, string query)
    {
        int qi = 0;
        for (int ti = 0; ti < text.Length && qi < query.Length; ti++)
        {
            if (char.ToLowerInvariant(text[ti]) == char.ToLowerInvariant(query[qi]))
                qi++;
        }
        return qi == query.Length;
    }
}
