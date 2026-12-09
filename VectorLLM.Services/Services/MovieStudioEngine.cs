using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using VectorLLM.AI;
using VectorLLM.Models;

namespace VectorLLM.Services;

/// <summary>
/// Thread-safe, host-agnostic implementation of <see cref="IMovieStudioEngine"/>.
/// Houses all business logic and reusable orchestration methods once so both
/// CLI and Web API consumers stay thin and never duplicate logic.
/// </summary>
public sealed class MovieStudioEngine : IMovieStudioEngine
{
    private readonly object _profileLock = new();
    private readonly object _clusterLock = new();
    private readonly SemaphoreSlim _reembedLock = new(1, 1);
    private readonly ConcurrentDictionary<string, ConciergeSessionHolder> _conciergeSessions = new(StringComparer.OrdinalIgnoreCase);

    private EmbeddingEngine _embedder = new(text => EmbeddingEngine.DeterministicLocalEmbed(text));
    private FilmVectorIndex _index = new();
    private UserProfileStore _profileStore = new();
    private MetadataEnrichmentStats _enrichmentStats = new();
    private AiSettings _aiSettings = new();
    private string? _connectionString;
    private readonly Dictionary<int, List<MovieCluster>> _clusterCache = new();

    public bool IsReady { get; private set; }
    public bool IsDemoMode { get; private set; }
    public string ModeDescription { get; private set; } = "Initializing...";
    public AiSettings AiSettings => _aiSettings;
    public FilmVectorIndex Index => _index;
    public EmbeddingEngine Embedder => _embedder;
    public MetadataEnrichmentStats EnrichmentStats => _enrichmentStats;

    public async Task<CatalogInitializationResult> InitializeAsync(
        CatalogInitializationOptions options,
        Action<int, int, string>? onEmbeddingProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        _aiSettings = options.AiSettings ?? new AiSettings();
        _connectionString = options.ConnectionString;
        _profileStore = new UserProfileStore(
            string.IsNullOrWhiteSpace(options.ProfilePath) ? null : options.ProfilePath);

        if (!options.ForceDemoMode && !string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            try
            {
                var sw = Stopwatch.StartNew();
                await using var db = AppDbContext.Create(options.ConnectionString);
                var onnxEmbedder = new EmbeddingEngine();

                await db.EnsureEmbeddingsColumnAsync();
                await Service.GenerateAndSaveEmbeddings(
                    db,
                    sharedEngine: onnxEmbedder,
                    includeRichMetadata: true,
                    forceReembedAll: false,
                    onProgress: onEmbeddingProgress);

                var films = await db.Films
                    .Where(f => f.embeddings != null)
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);

                var stats = await db.EnrichFilmMetadataAsync(films);

                var index = new FilmVectorIndex();
                index.Build(films);

                await ReplaceEngineStateAsync(onnxEmbedder, index, stats, isDemoMode: false);
                sw.Stop();

                return new CatalogInitializationResult
                {
                    IsDemoMode = false,
                    IndexedCount = _index.Count,
                    VectorDimensions = _index.VectorDimensions,
                    ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1),
                    ModeDescription = ModeDescription,
                    EnrichmentStats = stats
                };
            }
            catch (Exception ex) when (options.FallbackToDemoOnDbError)
            {
                var fallback = InitializeDemoCore(databaseError: ex);
                return fallback;
            }
        }

        return InitializeDemoCore(databaseError: null);
    }

    public CatalogInitializationResult InitializeDemo(string? profilePath = null, AiSettings? aiSettings = null)
    {
        if (aiSettings is not null) _aiSettings = aiSettings;
        if (!string.IsNullOrWhiteSpace(profilePath)) _profileStore = new UserProfileStore(profilePath);
        return InitializeDemoCore(databaseError: null);
    }

    private CatalogInitializationResult InitializeDemoCore(Exception? databaseError)
    {
        var sw = Stopwatch.StartNew();
        var demoEmbedder = new EmbeddingEngine(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var demoFilms = DemoCatalogProvider.CreateCatalog(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var index = new FilmVectorIndex();
        index.Build(demoFilms);

        var stats = new MetadataEnrichmentStats
        {
            CategoryLinksLoaded = demoFilms.Sum(f => f.Categories.Count),
            ActorLinksLoaded = demoFilms.Sum(f => f.Actors.Count),
            LanguagesLoaded = demoFilms.Count(f => !string.IsNullOrWhiteSpace(f.Language))
        };

        var previous = _embedder;
        _embedder = demoEmbedder;
        _index = index;
        _enrichmentStats = stats;
        IsDemoMode = true;
        ModeDescription = $"Demo Mode · {index.Count} Curated Films · Offline Deterministic Vector Engine";
        IsReady = true;
        InvalidateCaches();
        _ = previous.DisposeAsync();
        sw.Stop();

        return new CatalogInitializationResult
        {
            IsDemoMode = true,
            IndexedCount = _index.Count,
            VectorDimensions = _index.VectorDimensions,
            ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1),
            ModeDescription = ModeDescription,
            EnrichmentStats = stats,
            DatabaseError = databaseError
        };
    }

    private async Task ReplaceEngineStateAsync(
        EmbeddingEngine newEmbedder,
        FilmVectorIndex newIndex,
        MetadataEnrichmentStats stats,
        bool isDemoMode)
    {
        var oldEmbedder = _embedder;
        _embedder = newEmbedder;
        _index = newIndex;
        _enrichmentStats = stats;
        IsDemoMode = isDemoMode;
        ModeDescription = isDemoMode
            ? $"Demo Mode · {newIndex.Count} Curated Films · Offline Deterministic Vector Engine"
            : $"SQL Server Sakila · {newIndex.Count:N0} Indexed Vectors ({newIndex.VectorDimensions}D)";
        IsReady = true;
        InvalidateCaches();

        if (!ReferenceEquals(oldEmbedder, newEmbedder))
        {
            await oldEmbedder.DisposeAsync();
        }
    }

    private void InvalidateCaches()
    {
        lock (_clusterLock)
        {
            _clusterCache.Clear();
        }
        _conciergeSessions.Clear();
    }

    public async Task<ReembedExecutionResult> ReembedCatalogAsync(
        Action<int, int, string>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        if (IsDemoMode)
            throw new InvalidOperationException("Catalog re-embedding requires SQL Server mode. Currently running in Demo Mode.");

        if (string.IsNullOrWhiteSpace(_connectionString))
            throw new InvalidOperationException("No SQL Server connection string is configured.");

        await _reembedLock.WaitAsync(cancellationToken);
        try
        {
            var sw = Stopwatch.StartNew();
            await using var db = AppDbContext.Create(_connectionString);

            int updated = await _embedder.GenerateMissingFilmEmbeddingsAsync(
                db,
                includeRichMetadata: true,
                forceReembedAll: true,
                onProgress: onProgress);

            var refreshed = await db.Films
                .Where(f => f.embeddings != null)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var stats = await db.EnrichFilmMetadataAsync(refreshed);

            var rebuilt = new FilmVectorIndex();
            rebuilt.Build(refreshed);

            _index = rebuilt;
            _enrichmentStats = stats;
            ModeDescription = $"SQL Server Sakila · {rebuilt.Count:N0} Indexed Vectors ({rebuilt.VectorDimensions}D)";
            InvalidateCaches();
            sw.Stop();

            return new ReembedExecutionResult
            {
                UpdatedCount = updated,
                TotalIndexed = _index.Count,
                ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1),
                Message = $"Re-embedded {updated:N0} films with rich metadata and rebuilt the in-memory hybrid index."
            };
        }
        finally
        {
            _reembedLock.Release();
        }
    }

    // =========================================================================
    // CATALOG & SIMILARITY
    // =========================================================================

    public CatalogPageResult BrowseCatalog(CatalogQuery query)
    {
        int page = Math.Max(1, query.Page);
        int pageSize = Math.Clamp(query.PageSize, 1, 100);
        var allItems = _index.Items;

        IEnumerable<Film> filtered = !string.IsNullOrWhiteSpace(query.Query)
            ? _index.FindFilmsByTitle(query.Query, limit: Math.Max(100, allItems.Count)).Select(i => i.Film)
            : allItems.Select(i => i.Film).OrderBy(f => f.title, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(query.Rating))
        {
            string r = query.Rating.Trim();
            filtered = filtered.Where(f => string.Equals(f.rating, r, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Genre))
        {
            string g = query.Genre.Trim();
            filtered = filtered.Where(f => f.Categories.Any(c => c.Contains(g, StringComparison.OrdinalIgnoreCase)));
        }

        var matched = filtered.ToList();
        var paged = matched
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var availableRatings = allItems
            .Select(i => i.Film.rating)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r)
            .ToList();

        var availableGenres = allItems
            .SelectMany(i => i.Film.Categories)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g)
            .ToList();

        return new CatalogPageResult
        {
            Items = paged,
            TotalCount = matched.Count,
            Page = page,
            PageSize = pageSize,
            AvailableRatings = availableRatings,
            AvailableGenres = availableGenres
        };
    }

    public Film? GetFilmById(int filmId) =>
        _index.TryGetById(filmId, out var indexed) ? indexed.Film : null;

    public bool ContainsFilm(int filmId) =>
        _index.TryGetById(filmId, out _);

    public List<Film> ResolveFilms(IEnumerable<int> filmIds)
    {
        var list = new List<Film>();
        foreach (int id in filmIds)
        {
            if (_index.TryGetById(id, out var indexed))
                list.Add(indexed.Film);
        }
        return list;
    }

    public List<Film> FindFilmsByTitle(string query, int limit = 10) =>
        _index.FindFilmsByTitle(query, limit).Select(i => i.Film).ToList();

    public List<SearchResult> FindSimilarFilms(int filmId, int topK = 8) =>
        _index.FindSimilarToFilm(filmId, Math.Clamp(topK, 1, 25), findOpposite: false);

    public List<SearchResult> FindOppositeFilms(int filmId, int topK = 6) =>
        _index.FindSimilarToFilm(filmId, Math.Clamp(topK, 1, 25), findOpposite: true);

    // =========================================================================
    // HYBRID SEARCH & FILTER PARSING
    // =========================================================================

    public ParsedQuery ParseQuery(string rawQuery, SearchFilter? baseFilter = null)
    {
        var effectiveBase = baseFilter ?? CreateDefaultFilter();
        return QueryFilterParser.Parse(rawQuery ?? string.Empty, effectiveBase);
    }

    public async Task<SearchExecutionResult> SearchAsync(
        string rawQuery,
        SearchFilter? baseFilter = null,
        bool recordHistory = true)
    {
        var parsed = ParseQuery(rawQuery, baseFilter);
        var sw = Stopwatch.StartNew();

        float[]? queryVec = parsed.EffectiveFilter.Mode == SearchMode.Lexical
            ? null
            : await _embedder.EmbedNormalizedAsync(parsed.CleanSemanticQuery);

        var profile = GetProfileSnapshot();
        var excluded = parsed.EffectiveFilter.ExcludeDisliked ? profile.DislikedFilmIds : null;
        var results = _index.Search(parsed.CleanSemanticQuery, queryVec, parsed.EffectiveFilter, excluded);
        sw.Stop();

        if (recordHistory && !string.IsNullOrWhiteSpace(rawQuery))
        {
            lock (_profileLock)
            {
                _profileStore.RecordSearch(
                    rawQuery,
                    parsed.EffectiveFilter.Mode,
                    results.Count,
                    results.FirstOrDefault()?.Film.title);
            }
        }

        return new SearchExecutionResult
        {
            ParsedQuery = parsed,
            Results = results,
            ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2)
        };
    }

    public SearchFilter CreateDefaultFilter() => new()
    {
        TopK = Math.Clamp(_aiSettings.DefaultTopK, 3, 25),
        Mode = SearchMode.Hybrid
    };

    // =========================================================================
    // AI MOVIE CONCIERGE (MULTI-TURN RAG)
    // =========================================================================

    public ConciergeStatusSnapshot GetConciergeStatus()
    {
        var probe = GetOrCreateConciergeSession("default");
        return new ConciergeStatusSnapshot
        {
            ActiveProviderDescription = probe.Concierge.ActiveProviderDescription,
            HasExternalLlm = probe.Concierge.HasExternalLlm,
            ActiveSessionCount = _conciergeSessions.Count
        };
    }

    public async Task<ConciergeTurnResponse> SendConciergeMessageAsync(
        string sessionId,
        string message,
        Action<string>? onStreamToken = null)
    {
        string key = NormalizeSessionId(sessionId);
        var holder = GetOrCreateConciergeSession(key);

        await holder.Lock.WaitAsync();
        try
        {
            return await holder.Concierge.SendMessageAsync(message, onStreamToken);
        }
        finally
        {
            holder.Lock.Release();
        }
    }

    public async Task ResetConciergeSessionAsync(string sessionId)
    {
        string key = NormalizeSessionId(sessionId);
        if (_conciergeSessions.TryGetValue(key, out var holder))
        {
            await holder.Lock.WaitAsync();
            try
            {
                holder.Concierge.ResetConversation();
            }
            finally
            {
                holder.Lock.Release();
            }
        }
    }

    public IReadOnlyList<SearchResult> GetConciergeLastResults(string sessionId)
    {
        string key = NormalizeSessionId(sessionId);
        return _conciergeSessions.TryGetValue(key, out var holder)
            ? holder.Concierge.LastResults
            : [];
    }

    private ConciergeSessionHolder GetOrCreateConciergeSession(string sessionId)
    {
        return _conciergeSessions.GetOrAdd(sessionId, _ =>
        {
            if (_conciergeSessions.Count > 100)
            {
                foreach (var oldKey in _conciergeSessions.Keys.Take(20))
                {
                    if (!string.Equals(oldKey, "default", StringComparison.OrdinalIgnoreCase))
                        _conciergeSessions.TryRemove(oldKey, out var _);
                }
            }

            return new ConciergeSessionHolder(new RagConcierge(_index, _embedder, _profileStore.Profile, _aiSettings));
        });
    }

    private static string NormalizeSessionId(string? sessionId) =>
        string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId.Trim();

    // =========================================================================
    // VECTOR DISCOVERY LAB (ALGEBRA, GROUP BLENDER, SEMANTIC BRIDGE)
    // =========================================================================

    public async Task<AlgebraExecutionResult> SolveVectorAlgebraEquationAsync(
        string equation,
        int topK = 8,
        SearchFilter? filter = null)
    {
        var (terms, operands) = await VectorAlgebraParser.ResolveEquationAsync(_index, _embedder, equation);
        return ExecuteVectorAlgebra(terms, operands, topK, filter);
    }

    public async Task<AlgebraExecutionResult> SolveVectorAlgebraTermsAsync(
        IReadOnlyList<AlgebraOperandInput> inputs,
        int topK = 8,
        SearchFilter? filter = null)
    {
        var (terms, operands) = await VectorAlgebraParser.ResolveOperandsAsync(_index, _embedder, inputs);
        return ExecuteVectorAlgebra(terms, operands, topK, filter);
    }

    private AlgebraExecutionResult ExecuteVectorAlgebra(
        List<VectorAlgebraTerm> terms,
        List<ResolvedAlgebraOperand> operands,
        int topK,
        SearchFilter? filter)
    {
        if (terms.Count == 0)
        {
            return new AlgebraExecutionResult
            {
                EquationSummary = string.Empty,
                Operands = [],
                Results = []
            };
        }

        var results = SemanticAnalytics.SolveVectorEquation(_index, terms, Math.Clamp(topK, 1, 25), filter);
        return new AlgebraExecutionResult
        {
            EquationSummary = VectorAlgebraParser.FormatEquationSummary(terms),
            Operands = operands,
            Results = results
        };
    }

    public async Task<GroupBlendExecutionResult> BlendGroupAsync(
        IReadOnlyList<GroupParticipantSpec> participants,
        int topK = 6,
        SearchFilter? filter = null)
    {
        var resolved = new List<(string Name, float[] NormalizedVector)>();

        foreach (var p in participants.Take(8))
        {
            if (string.IsNullOrWhiteSpace(p.Name) || (string.IsNullOrWhiteSpace(p.Preference) && !p.FilmId.HasValue))
                continue;

            float[] vec;
            if (p.FilmId.HasValue && _index.TryGetById(p.FilmId.Value, out var byId))
            {
                vec = byId.NormalizedVector;
            }
            else
            {
                string pref = p.Preference.Trim();
                var match = _index.FindFilmsByTitle(pref, 1)
                    .FirstOrDefault(f => f.Film.title.Equals(pref, StringComparison.OrdinalIgnoreCase));

                vec = match is not null
                    ? match.NormalizedVector
                    : await _embedder.EmbedNormalizedAsync(pref);
            }

            resolved.Add((p.Name.Trim(), vec));
        }

        if (resolved.Count < 2)
        {
            return new GroupBlendExecutionResult
            {
                Participants = resolved.Select(p => p.Name).ToList(),
                Picks = []
            };
        }

        var picks = SemanticAnalytics.FindFairGroupMatches(_index, resolved, Math.Clamp(topK, 1, 20), filter);
        return new GroupBlendExecutionResult
        {
            Participants = resolved.Select(p => p.Name).ToList(),
            Picks = picks
        };
    }

    public SemanticBridgeExecutionResult? BuildSemanticBridge(int startFilmId, int endFilmId, int intermediateSteps = 3)
    {
        if (!_index.TryGetById(startFilmId, out var start) ||
            !_index.TryGetById(endFilmId, out var end))
        {
            return null;
        }

        var steps = SemanticAnalytics.BuildSemanticBridge(
            _index,
            startFilmId,
            endFilmId,
            Math.Clamp(intermediateSteps, 1, 8));

        return new SemanticBridgeExecutionResult
        {
            StartFilm = start.Film,
            EndFilm = end.Film,
            Steps = steps
        };
    }

    // =========================================================================
    // PERSONALIZATION & USER PROFILE
    // =========================================================================

    public List<RecommendationResult> GetRecommendations(int topK = 8, bool serendipityMode = false)
    {
        var profile = GetProfileSnapshot();
        return SemanticAnalytics.RecommendForUser(_index, profile, Math.Clamp(topK, 1, 25), serendipityMode);
    }

    public UserProfile GetProfileSnapshot()
    {
        lock (_profileLock)
        {
            var p = _profileStore.Profile;
            return new UserProfile
            {
                LikedFilmIds = [.. p.LikedFilmIds],
                DislikedFilmIds = [.. p.DislikedFilmIds],
                WatchlistFilmIds = [.. p.WatchlistFilmIds],
                SearchHistory = p.SearchHistory.Select(h => new SearchHistoryEntry
                {
                    TimestampUtc = h.TimestampUtc,
                    Query = h.Query,
                    Mode = h.Mode,
                    ResultCount = h.ResultCount,
                    TopMatchTitle = h.TopMatchTitle
                }).ToList(),
                LastUpdatedUtc = p.LastUpdatedUtc
            };
        }
    }

    public ResolvedUserProfile GetResolvedProfile()
    {
        var snapshot = GetProfileSnapshot();
        return new ResolvedUserProfile
        {
            LikedFilms = ResolveFilms(snapshot.LikedFilmIds),
            DislikedFilms = ResolveFilms(snapshot.DislikedFilmIds),
            WatchlistFilms = ResolveFilms(snapshot.WatchlistFilmIds),
            SearchHistory = snapshot.SearchHistory,
            LastUpdatedUtc = snapshot.LastUpdatedUtc
        };
    }

    public FilmProfileStatus GetFilmStatus(int filmId)
    {
        lock (_profileLock)
        {
            var p = _profileStore.Profile;
            return new FilmProfileStatus
            {
                FilmId = filmId,
                IsLiked = p.LikedFilmIds.Contains(filmId),
                IsDisliked = p.DislikedFilmIds.Contains(filmId),
                IsWatchlisted = p.WatchlistFilmIds.Contains(filmId)
            };
        }
    }

    public ProfileToggleResult ToggleLike(int filmId) =>
        ToggleProfileFlag(filmId, "like", () => _profileStore.ToggleLike(filmId));

    public ProfileToggleResult ToggleDislike(int filmId) =>
        ToggleProfileFlag(filmId, "dislike", () => _profileStore.ToggleDislike(filmId));

    public ProfileToggleResult ToggleWatchlist(int filmId) =>
        ToggleProfileFlag(filmId, "watchlist", () => _profileStore.ToggleWatchlist(filmId));

    private ProfileToggleResult ToggleProfileFlag(int filmId, string action, Func<bool> toggle)
    {
        lock (_profileLock)
        {
            bool active = toggle();
            var p = _profileStore.Profile;
            return new ProfileToggleResult
            {
                FilmId = filmId,
                Action = action,
                IsActive = active,
                IsLiked = p.LikedFilmIds.Contains(filmId),
                IsDisliked = p.DislikedFilmIds.Contains(filmId),
                IsWatchlisted = p.WatchlistFilmIds.Contains(filmId)
            };
        }
    }

    // =========================================================================
    // CLUSTERS, 2D PCA GALAXY, PLOT TWINS & ANALYTICS
    // =========================================================================

    public int GetRecommendedClusterCount()
    {
        if (_index.Count < 40)
            return Math.Min(6, Math.Max(3, _index.Count / 4));
        return Math.Clamp(_index.Count / 120, 5, 8);
    }

    public ClusterGalaxySnapshot GetClustersAndGalaxy(int? requestedK = null)
    {
        int k = ResolveClusterCount(requestedK);
        var clusters = GetOrComputeClusters(k);
        var points = SemanticAnalytics.ProjectGalaxy(clusters);

        return new ClusterGalaxySnapshot
        {
            RequestedK = k,
            Clusters = clusters,
            GalaxyPoints = points
        };
    }

    public ClusterMembersResult? GetClusterMembers(int clusterId, int? requestedK = null, int limit = 20)
    {
        int k = ResolveClusterCount(requestedK);
        var clusters = GetOrComputeClusters(k);

        if (clusterId < 0 || clusterId >= clusters.Count)
            return null;

        var cluster = clusters[clusterId];
        var members = cluster.Members
            .Select(m =>
            {
                float sim = VectorMath.Dot(m.NormalizedVector, cluster.Centroid);
                return new SearchResult
                {
                    Film = m.Film,
                    FinalScore = sim,
                    SemanticScore = sim,
                    Reason = $"Cluster cohesion match · Keywords: {string.Join(", ", cluster.TopKeywords.Take(3))}"
                };
            })
            .OrderByDescending(r => r.FinalScore)
            .Take(Math.Clamp(limit, 1, 100))
            .ToList();

        return new ClusterMembersResult
        {
            ClusterId = clusterId,
            Cluster = cluster,
            Members = members
        };
    }

    private int ResolveClusterCount(int? requestedK)
    {
        int maxK = Math.Max(2, Math.Min(12, _index.Count));
        return requestedK.HasValue
            ? Math.Clamp(requestedK.Value, 2, maxK)
            : Math.Clamp(GetRecommendedClusterCount(), 2, maxK);
    }

    private List<MovieCluster> GetOrComputeClusters(int clampedK)
    {
        lock (_clusterLock)
        {
            if (!_clusterCache.TryGetValue(clampedK, out var clusters))
            {
                clusters = SemanticAnalytics.DiscoverClusters(_index, clampedK);
                _clusterCache[clampedK] = clusters;
            }
            return clusters;
        }
    }

    public PlotTwinsSnapshot FindPlotTwins(int topK = 8)
    {
        var sw = Stopwatch.StartNew();
        var pairs = SemanticAnalytics.FindClosestPairs(_index, Math.Clamp(topK, 1, 30));
        sw.Stop();

        long n = _index.Count;
        return new PlotTwinsSnapshot
        {
            PairsScanned = n * (n - 1) / 2,
            ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            Pairs = pairs
        };
    }

    public SimdBenchmarkSnapshot RunSimdBenchmark(int iterations = 250)
    {
        int clamped = Math.Clamp(iterations, 10, 2000);
        var (qps, avgMs, scanned) = SemanticAnalytics.RunSimdBenchmark(_index, clamped);

        return new SimdBenchmarkSnapshot
        {
            Iterations = clamped,
            VectorsScanned = scanned,
            AvgLatencyMs = Math.Round(avgMs, 4),
            QueriesPerSecond = Math.Round(qps, 1),
            QueryCacheHits = _embedder.CacheHits,
            TotalQueries = _embedder.TotalQueries
        };
    }

    public EngineStatsSnapshot GetEngineStats()
    {
        var profile = GetProfileSnapshot();
        var films = _index.Items.Select(i => i.Film).ToList();

        var ratingDist = films
            .GroupBy(f => string.IsNullOrWhiteSpace(f.rating) ? "Unrated" : f.rating!)
            .Select(g => new DistributionBucket { Label = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        var genreDist = films
            .SelectMany(f => f.Categories)
            .GroupBy(c => c, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DistributionBucket { Label = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(12)
            .ToList();

        var lengths = films.Where(f => f.length.HasValue).Select(f => (int)f.length!.Value).ToList();
        RuntimeStats? runtimeStats = lengths.Count > 0
            ? new RuntimeStats
            {
                AverageMinutes = Math.Round(lengths.Average(), 1),
                ShortestMinutes = lengths.Min(),
                LongestMinutes = lengths.Max()
            }
            : null;

        var concierge = GetConciergeStatus();
        double memKb = Math.Round((_index.Count * _index.VectorDimensions * sizeof(float)) / 1024.0, 2);

        return new EngineStatsSnapshot
        {
            IsReady = IsReady,
            IsDemoMode = IsDemoMode,
            ModeDescription = ModeDescription,
            FilmCount = _index.Count,
            VectorDimensions = _index.VectorDimensions,
            VectorMemoryKb = memKb,
            QueryCacheCount = _embedder.CacheCount,
            QueryCacheHits = _embedder.CacheHits,
            TotalQueries = _embedder.TotalQueries,
            ConciergeProvider = concierge.ActiveProviderDescription,
            HasExternalLlm = concierge.HasExternalLlm,
            LikedCount = profile.LikedFilmIds.Count,
            DislikedCount = profile.DislikedFilmIds.Count,
            WatchlistCount = profile.WatchlistFilmIds.Count,
            SearchHistoryCount = profile.SearchHistory.Count,
            EnrichmentStats = _enrichmentStats,
            RuntimeStats = runtimeStats,
            RatingDistribution = ratingDist,
            GenreDistribution = genreDist
        };
    }

    // =========================================================================
    // EXPORTS
    // =========================================================================

    public ExportFileResult ExportFilms(string title, IEnumerable<int> filmIds, string format, string filePrefix = "export")
    {
        var films = ResolveFilms(filmIds);
        return FilmExportService.BuildExportFile(title, films, format, filePrefix);
    }

    public ExportFileResult ExportWatchlist(string format)
    {
        var films = GetResolvedProfile().WatchlistFilms;
        return FilmExportService.BuildExportFile("My AI Movie Watchlist", films, format, "watchlist-export");
    }

    public string ExportFilmsToFile(string title, IEnumerable<Film> films, string format, string outputPath) =>
        FilmExportService.WriteExportToFile(title, films, format, outputPath);

    public async ValueTask DisposeAsync()
    {
        await _embedder.DisposeAsync();
        _reembedLock.Dispose();
    }

    private sealed class ConciergeSessionHolder(RagConcierge concierge)
    {
        public RagConcierge Concierge { get; } = concierge;
        public SemaphoreSlim Lock { get; } = new(1, 1);
    }
}
