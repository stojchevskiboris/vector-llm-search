using System.Diagnostics;
using VectorLLM.Models;

namespace VectorLLM.AI;

/// <summary>
/// Advanced AI vector intelligence features:
/// - Vector Algebra ("Movie A + concept - Movie B")
/// - Fair Group Movie Night (Max-Min fairness across multiple tastes)
/// - Semantic Movie Bridge (smooth vector interpolation path from Movie A -> Movie B)
/// - Personalized Rocchio Taste Recommender + Bubble-Breaker Serendipity mode
/// - Unsupervised K-Means++ Cosine Clustering with automatic TF-IDF labeling
/// - 2D PCA Semantic Galaxy Projection
/// - Near-Duplicate Plot Twin Detector & SIMD Search Benchmark
/// </summary>
public static class SemanticAnalytics
{
    public static List<SearchResult> SolveVectorEquation(
        FilmVectorIndex index,
        IReadOnlyList<VectorAlgebraTerm> terms,
        int topK = 8,
        SearchFilter? filter = null)
    {
        var combined = VectorMath.WeightedCombineNormalized(
            terms.Select(t => (t.NormalizedVector, t.Weight)));

        if (combined is null) return [];

        var excludedIds = terms
            .Where(t => t.SourceFilmId.HasValue)
            .Select(t => t.SourceFilmId!.Value)
            .ToHashSet();

        return index.SearchByVector(combined, topK, filter, excludedIds, useMmr: true);
    }

    /// <summary>
    /// Finds movies that maximize group satisfaction using Max-Min Fairness:
    /// Fairness = 0.60 * min(participant similarities) + 0.40 * avg(participant similarities).
    /// </summary>
    public static List<GroupMatchResult> FindFairGroupMatches(
        FilmVectorIndex index,
        IReadOnlyList<(string Name, float[] NormalizedVector)> participants,
        int topK = 6,
        SearchFilter? filter = null)
    {
        if (participants.Count == 0 || index.Count == 0) return [];

        var results = new List<GroupMatchResult>(index.Count);

        foreach (var item in index.Items)
        {
            if (filter is not null && !MatchesSimpleFilter(item.Film, filter))
                continue;

            var pScores = new List<(string Participant, float Score)>(participants.Count);
            float sum = 0f;
            float min = float.PositiveInfinity;

            foreach (var (name, vec) in participants)
            {
                float sim = VectorMath.Dot(vec, item.NormalizedVector);
                pScores.Add((name, sim));
                sum += sim;
                if (sim < min) min = sim;
            }

            float avg = sum / participants.Count;
            float fairness = 0.60f * min + 0.40f * avg;

            results.Add(new GroupMatchResult
            {
                Film = item.Film,
                FairnessScore = fairness,
                AverageScore = avg,
                MinParticipantScore = min,
                ParticipantScores = pScores
            });
        }

        return results
            .OrderByDescending(r => r.FairnessScore)
            .Take(topK)
            .ToList();
    }

    /// <summary>
    /// Computes a smooth semantic stepping-stone path between two movies
    /// by sampling normalized chord waypoints and balancing target progression with hop smoothness.
    /// </summary>
    public static List<BridgeStep> BuildSemanticBridge(
        FilmVectorIndex index,
        int startFilmId,
        int endFilmId,
        int intermediateSteps = 4)
    {
        if (!index.TryGetById(startFilmId, out var start) ||
            !index.TryGetById(endFilmId, out var end))
        {
            return [];
        }

        var path = new List<BridgeStep>
        {
            new()
            {
                StepIndex = 0,
                Film = start.Film,
                SimilarityToPrevious = 1f,
                ProgressT = 0f,
                IsEndpoint = true
            }
        };

        if (startFilmId == endFilmId) return path;

        var usedIds = new HashSet<int> { startFilmId, endFilmId };
        var prevVec = start.NormalizedVector;
        int steps = Math.Clamp(intermediateSteps, 1, 8);

        for (int s = 1; s <= steps; s++)
        {
            float t = (float)s / (steps + 1);
            var waypoint = VectorMath.LerpNormalized(start.NormalizedVector, end.NormalizedVector, t);

            IndexedFilm? best = null;
            float bestScore = float.NegativeInfinity;

            foreach (var candidate in index.Items)
            {
                if (usedIds.Contains(candidate.Film.film_id)) continue;

                float toWaypoint = VectorMath.Dot(candidate.NormalizedVector, waypoint);
                float toPrev = VectorMath.Dot(candidate.NormalizedVector, prevVec);
                float toEnd = VectorMath.Dot(candidate.NormalizedVector, end.NormalizedVector);

                // Reward proximity to the ideal waypoint + smooth transition from previous hop + forward drift
                float score = 0.55f * toWaypoint + 0.30f * toPrev + 0.15f * toEnd;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best is null) break;

            usedIds.Add(best.Film.film_id);
            path.Add(new BridgeStep
            {
                StepIndex = path.Count,
                Film = best.Film,
                SimilarityToPrevious = VectorMath.Dot(prevVec, best.NormalizedVector),
                ProgressT = t,
                IsEndpoint = false
            });
            prevVec = best.NormalizedVector;
        }

        path.Add(new BridgeStep
        {
            StepIndex = path.Count,
            Film = end.Film,
            SimilarityToPrevious = VectorMath.Dot(prevVec, end.NormalizedVector),
            ProgressT = 1f,
            IsEndpoint = true
        });

        return path;
    }

    /// <summary>
    /// Computes a Rocchio personal taste vector: normalize(mean(liked) - 0.35 * mean(disliked)),
    /// then recommends unseen films with per-pick explanations.
    /// In serendipity mode, surfaces films outside your usual semantic comfort zone.
    /// </summary>
    public static List<RecommendationResult> RecommendForUser(
        FilmVectorIndex index,
        UserProfile profile,
        int topK = 8,
        bool serendipityMode = false)
    {
        var likedItems = profile.LikedFilmIds
            .Select(id => index.TryGetById(id, out var item) ? item : null)
            .Where(item => item is not null)
            .Cast<IndexedFilm>()
            .ToList();

        if (likedItems.Count == 0) return [];

        var dislikedItems = profile.DislikedFilmIds
            .Select(id => index.TryGetById(id, out var item) ? item : null)
            .Where(item => item is not null)
            .Cast<IndexedFilm>()
            .ToList();

        var terms = new List<(float[] Vector, float Weight)>();
        float likeWeight = 1.0f / likedItems.Count;
        foreach (var l in likedItems)
            terms.Add((l.NormalizedVector, likeWeight));

        if (dislikedItems.Count > 0)
        {
            float dislikeWeight = -0.35f / dislikedItems.Count;
            foreach (var d in dislikedItems)
                terms.Add((d.NormalizedVector, dislikeWeight));
        }

        var tasteVector = VectorMath.WeightedCombineNormalized(terms);
        if (tasteVector is null) return [];

        var excluded = new HashSet<int>(profile.LikedFilmIds);
        foreach (var id in profile.DislikedFilmIds) excluded.Add(id);

        if (serendipityMode)
        {
            // "Stretch your horizons": find sweet-spot films moderately novel (similarity ~0.10 to 0.35),
            // avoiding hated themes, using MMR diversity.
            var candidates = index.Items
                .Where(item => !excluded.Contains(item.Film.film_id))
                .Select(item =>
                {
                    float sim = VectorMath.Dot(tasteVector, item.NormalizedVector);
                    // Peak score around sim == 0.22 (interesting bridge outside bubble, not pure noise)
                    float noveltyScore = 1f - MathF.Abs(sim - 0.22f);
                    return (Item: item, Sim: sim, NoveltyScore: noveltyScore);
                })
                .OrderByDescending(x => x.NoveltyScore)
                .Take(topK * 4)
                .ToList();

            var diverse = new List<(IndexedFilm Item, float Sim)>();
            foreach (var c in candidates)
            {
                if (diverse.Count >= topK) break;
                bool tooClose = diverse.Any(d => VectorMath.Dot(d.Item.NormalizedVector, c.Item.NormalizedVector) > 0.78f);
                if (!tooClose) diverse.Add((c.Item, c.Sim));
            }

            return diverse.Select(d => new RecommendationResult
            {
                Film = d.Item.Film,
                TasteScore = d.Sim,
                IsSerendipityPick = true,
                InfluencedBy = FindTopInfluencers(d.Item, likedItems, 2)
            }).ToList();
        }

        // Standard Rocchio personalized recommendations with mild diversity
        var scored = index.Items
            .Where(item => !excluded.Contains(item.Film.film_id))
            .Select(item => (Item: item, Score: VectorMath.Dot(tasteVector, item.NormalizedVector)))
            .OrderByDescending(x => x.Score)
            .Take(topK * 3)
            .ToList();

        var picks = new List<(IndexedFilm Item, float Score)>();
        foreach (var s in scored)
        {
            if (picks.Count >= topK) break;
            bool nearDup = picks.Any(p => VectorMath.Dot(p.Item.NormalizedVector, s.Item.NormalizedVector) > 0.88f);
            if (!nearDup) picks.Add(s);
        }

        return picks.Select(p => new RecommendationResult
        {
            Film = p.Item.Film,
            TasteScore = p.Score,
            IsSerendipityPick = false,
            InfluencedBy = FindTopInfluencers(p.Item, likedItems, 2)
        }).ToList();
    }

    /// <summary>
    /// Unsupervised spherical K-Means++ clustering on normalized film embeddings
    /// with automatic TF-IDF cluster labeling.
    /// </summary>
    public static List<MovieCluster> DiscoverClusters(FilmVectorIndex index, int requestedK = 6, int maxIterations = 25, int seed = 42)
    {
        int n = index.Count;
        if (n == 0) return [];

        int k = Math.Clamp(requestedK, 2, Math.Min(12, n));
        int dim = index.VectorDimensions;
        var rng = new Random(seed);

        // 1. K-Means++ initialization (cosine distance = 1 - dot)
        var centroids = new List<float[]>(k);
        centroids.Add(index.Items[rng.Next(n)].NormalizedVector.ToArray());

        var minDistSq = new double[n];
        while (centroids.Count < k)
        {
            double totalWeight = 0;
            for (int i = 0; i < n; i++)
            {
                float bestSim = float.NegativeInfinity;
                foreach (var c in centroids)
                {
                    float sim = VectorMath.Dot(index.Items[i].NormalizedVector, c);
                    if (sim > bestSim) bestSim = sim;
                }
                double dist = Math.Max(0.0, 1.0 - bestSim);
                minDistSq[i] = dist * dist;
                totalWeight += minDistSq[i];
            }

            if (totalWeight <= 1e-12)
            {
                centroids.Add(index.Items[rng.Next(n)].NormalizedVector.ToArray());
                continue;
            }

            double threshold = rng.NextDouble() * totalWeight;
            double cumulative = 0;
            int chosen = n - 1;
            for (int i = 0; i < n; i++)
            {
                cumulative += minDistSq[i];
                if (cumulative >= threshold)
                {
                    chosen = i;
                    break;
                }
            }
            centroids.Add(index.Items[chosen].NormalizedVector.ToArray());
        }

        // 2. Lloyd iterations (spherical K-Means)
        var assignments = new int[n];
        for (int iter = 0; iter < maxIterations; iter++)
        {
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                int bestCluster = 0;
                float bestSim = float.NegativeInfinity;
                for (int c = 0; c < k; c++)
                {
                    float sim = VectorMath.Dot(index.Items[i].NormalizedVector, centroids[c]);
                    if (sim > bestSim)
                    {
                        bestSim = sim;
                        bestCluster = c;
                    }
                }
                if (assignments[i] != bestCluster)
                {
                    assignments[i] = bestCluster;
                    changed = true;
                }
            }

            if (!changed && iter > 0) break;

            // Recompute unit-normalized centroids
            var sums = new float[k][];
            var counts = new int[k];
            for (int c = 0; c < k; c++) sums[c] = new float[dim];

            for (int i = 0; i < n; i++)
            {
                int c = assignments[i];
                counts[c]++;
                var vec = index.Items[i].NormalizedVector;
                for (int d = 0; d < dim; d++) sums[c][d] += vec[d];
            }

            for (int c = 0; c < k; c++)
            {
                if (counts[c] > 0)
                {
                    VectorMath.NormalizeInPlace(sums[c]);
                    centroids[c] = sums[c];
                }
            }
        }

        // 3. Assemble labeled clusters with TF-IDF keywords and representative movies
        var clusters = new List<MovieCluster>(k);
        for (int c = 0; c < k; c++)
        {
            var members = new List<IndexedFilm>();
            for (int i = 0; i < n; i++)
            {
                if (assignments[i] == c) members.Add(index.Items[i]);
            }

            if (members.Count == 0) continue;

            // Compute cluster cohesion & representative films closest to centroid
            var memberSims = members
                .Select(m => (Member: m, Sim: VectorMath.Dot(m.NormalizedVector, centroids[c])))
                .OrderByDescending(x => x.Sim)
                .ToList();

            float cohesion = memberSims.Average(x => x.Sim);

            // Distinctive keywords by aggregated TF-IDF inside the cluster
            var termScores = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            var genreCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var m in members)
            {
                foreach (var (term, tf) in m.TermFrequencies)
                {
                    if (term.Length < 3 || int.TryParse(term, out _)) continue;
                    termScores[term] = termScores.GetValueOrDefault(term) + tf * index.GetIdf(term);
                }

                foreach (var genre in m.Film.Categories)
                {
                    genreCounts[genre] = genreCounts.GetValueOrDefault(genre) + 1;
                }
            }

            var topKeywords = termScores
                .OrderByDescending(kv => kv.Value)
                .Take(4)
                .Select(kv => kv.Key)
                .ToList();

            var topGenres = genreCounts
                .OrderByDescending(kv => kv.Value)
                .Take(2)
                .Select(kv => kv.Key)
                .ToList();

            string label = BuildClusterLabel(topGenres, topKeywords, c + 1);

            clusters.Add(new MovieCluster
            {
                ClusterId = clusters.Count,
                Label = label,
                TopKeywords = topKeywords,
                TopGenres = topGenres,
                Centroid = centroids[c],
                Members = members,
                RepresentativeFilms = memberSims.Take(4).Select(x => x.Member.Film).ToList(),
                Cohesion = cohesion
            });
        }

        return clusters.OrderByDescending(c => c.Members.Count).ToList();
    }

    public static List<GalaxyPoint> ProjectGalaxy(IReadOnlyList<MovieCluster> clusters)
    {
        var allMembers = new List<(IndexedFilm Member, int ClusterId)>();
        for (int ci = 0; ci < clusters.Count; ci++)
        {
            foreach (var m in clusters[ci].Members)
            {
                allMembers.Add((m, ci));
            }
        }

        if (allMembers.Count == 0) return [];

        var coords = VectorMath.ProjectTo2DPca(allMembers.Select(x => x.Member.NormalizedVector).ToList());
        var points = new List<GalaxyPoint>(allMembers.Count);
        for (int i = 0; i < allMembers.Count; i++)
        {
            points.Add(new GalaxyPoint
            {
                Film = allMembers[i].Member.Film,
                ClusterId = allMembers[i].ClusterId,
                X = coords[i].X,
                Y = coords[i].Y
            });
        }

        return points;
    }

    /// <summary>
    /// Finds the highest-similarity movie pairs ("plot twins") across the entire catalog.
    /// </summary>
    public static List<DuplicatePair> FindClosestPairs(FilmVectorIndex index, int topK = 8)
    {
        int n = index.Count;
        if (n < 2) return [];

        var best = new List<DuplicatePair>(topK + 1);
        float minTracked = float.NegativeInfinity;

        for (int i = 0; i < n; i++)
        {
            var vi = index.Items[i].NormalizedVector;
            for (int j = i + 1; j < n; j++)
            {
                float sim = VectorMath.Dot(vi, index.Items[j].NormalizedVector);
                if (best.Count < topK || sim > minTracked)
                {
                    best.Add(new DuplicatePair
                    {
                        FilmA = index.Items[i].Film,
                        FilmB = index.Items[j].Film,
                        Similarity = sim
                    });

                    if (best.Count > topK)
                    {
                        best.Sort((a, b) => b.Similarity.CompareTo(a.Similarity));
                        best.RemoveAt(best.Count - 1);
                        minTracked = best[^1].Similarity;
                    }
                }
            }
        }

        best.Sort((a, b) => b.Similarity.CompareTo(a.Similarity));
        return best;
    }

    public static (double QueriesPerSecond, double AvgLatencyMs, int VectorsScanned) RunSimdBenchmark(FilmVectorIndex index, int iterations = 250)
    {
        if (index.Count == 0) return (0, 0, 0);

        var probe = index.Items[0].NormalizedVector;
        var sw = Stopwatch.StartNew();
        float sink = 0f;

        for (int iter = 0; iter < iterations; iter++)
        {
            for (int i = 0; i < index.Count; i++)
            {
                sink += VectorMath.Dot(probe, index.Items[i].NormalizedVector);
            }
        }

        sw.Stop();
        _ = sink; // prevent dead-code elimination

        double totalMs = Math.Max(0.001, sw.Elapsed.TotalMilliseconds);
        double avgMs = totalMs / iterations;
        double qps = 1000.0 / avgMs;
        return (qps, avgMs, index.Count * iterations);
    }

    private static List<(string LikedTitle, float Similarity)> FindTopInfluencers(
        IndexedFilm candidate,
        List<IndexedFilm> likedItems,
        int take)
    {
        return likedItems
            .Select(l => (LikedTitle: l.Film.title, Similarity: VectorMath.Dot(candidate.NormalizedVector, l.NormalizedVector)))
            .OrderByDescending(x => x.Similarity)
            .Take(take)
            .ToList();
    }

    private static string BuildClusterLabel(List<string> topGenres, List<string> topKeywords, int fallbackNum)
    {
        if (topGenres.Count > 0 && topKeywords.Count > 0)
        {
            var prettyKeywords = topKeywords.Take(2).Select(Capitalize);
            return $"{string.Join("/", topGenres)} — {string.Join(", ", prettyKeywords)}";
        }

        if (topKeywords.Count > 0)
        {
            return string.Join(" · ", topKeywords.Take(3).Select(Capitalize));
        }

        return $"Theme Cluster #{fallbackNum}";
    }

    private static string Capitalize(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static bool MatchesSimpleFilter(Film f, SearchFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Rating) &&
            !string.Equals(f.rating, filter.Rating, StringComparison.OrdinalIgnoreCase))
            return false;

        if (filter.MaxLength.HasValue && (!f.length.HasValue || f.length.Value > filter.MaxLength.Value))
            return false;

        if (filter.MinLength.HasValue && (!f.length.HasValue || f.length.Value < filter.MinLength.Value))
            return false;

        if (filter.MaxRentalRate.HasValue && (!f.rental_rate.HasValue || f.rental_rate.Value > filter.MaxRentalRate.Value))
            return false;

        return true;
    }
}
