using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VectorLLM.AI;
using VectorLLM.Models;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Services;

/// <summary>
/// Thread-safe web runtime hosting the shared VectorLLM backend engine:
/// EmbeddingEngine, FilmVectorIndex, UserProfileStore, multi-session RagConcierge,
/// and cached K-Means++ clusters.
/// </summary>
public sealed class MovieStudioService : IHostedService, IAsyncDisposable
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IConfiguration _configuration;
    private readonly CatalogOptions _catalogOptions;
    private readonly AiSettings _aiSettings;
    private readonly ILogger<MovieStudioService> _logger;

    private readonly object _profileLock = new();
    private readonly object _clusterLock = new();
    private readonly SemaphoreSlim _reembedLock = new(1, 1);
    private readonly ConcurrentDictionary<string, ConciergeSessionHolder> _conciergeSessions = new(StringComparer.OrdinalIgnoreCase);

    private EmbeddingEngine _embedder = new(text => EmbeddingEngine.DeterministicLocalEmbed(text));
    private FilmVectorIndex _index = new();
    private UserProfileStore _profileStore = null!;
    private MetadataEnrichmentStats _enrichmentStats = new();
    private Dictionary<int, List<MovieCluster>> _clusterCache = new();

    public bool IsReady { get; private set; }
    public bool IsDemoMode { get; private set; }
    public string ModeDescription { get; private set; } = "Initializing...";
    public AiSettings AiSettings => _aiSettings;

    public MovieStudioService(
        IConfiguration configuration,
        IOptions<CatalogOptions> catalogOptions,
        IOptions<AiSettings> aiSettings,
        ILogger<MovieStudioService> logger)
    {
        _configuration = configuration;
        _catalogOptions = catalogOptions.Value;
        _aiSettings = aiSettings.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        string? profilePath = string.IsNullOrWhiteSpace(_catalogOptions.ProfilePath)
            ? Path.Combine(AppContext.BaseDirectory, "user-profile.json")
            : _catalogOptions.ProfilePath;

        _profileStore = new UserProfileStore(profilePath);

        bool forceDemo = _catalogOptions.ForceDemoMode ||
            string.Equals(Environment.GetEnvironmentVariable("VECTORLLM_DEMO"), "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Environment.GetEnvironmentVariable("VECTORLLM_DEMO"), "1", StringComparison.OrdinalIgnoreCase);

        string? connectionString = _configuration.GetConnectionString("DefaultConnection");

        if (!forceDemo && !string.IsNullOrWhiteSpace(connectionString))
        {
            try
            {
                var sw = Stopwatch.StartNew();
                _logger.LogInformation("Connecting to SQL Server Sakila database...");

                var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlServer(connectionString)
                    .Options;

                await using var db = new AppDbContext(dbOptions);
                var onnxEmbedder = new EmbeddingEngine();

                await db.EnsureEmbeddingsColumnAsync();
                await Service.GenerateAndSaveEmbeddings(db, onnxEmbedder);

                var films = await db.Films
                    .Where(f => f.embeddings != null)
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);

                var stats = await db.EnrichFilmMetadataAsync(films);

                var index = new FilmVectorIndex();
                index.Build(films);

                _embedder = onnxEmbedder;
                _index = index;
                _enrichmentStats = stats;
                IsDemoMode = false;
                ModeDescription = $"SQL Server Sakila · {index.Count:N0} Indexed Vectors ({index.VectorDimensions}D)";
                IsReady = true;

                sw.Stop();
                _logger.LogInformation(
                    "Loaded {Count} films ({Dim}D vectors) from SQL Server in {Ms:F0} ms.",
                    index.Count,
                    index.VectorDimensions,
                    sw.Elapsed.TotalMilliseconds);
                return;
            }
            catch (Exception ex) when (_catalogOptions.FallbackToDemoOnDbError)
            {
                _logger.LogWarning(ex, "Could not connect to SQL Server; falling back to built-in 24-film Demo Catalog.");
            }
        }

        LoadDemoCatalog();
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void LoadDemoCatalog()
    {
        var embedder = new EmbeddingEngine(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var demoFilms = DemoCatalogProvider.CreateCatalog(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var index = new FilmVectorIndex();
        index.Build(demoFilms);

        _embedder = embedder;
        _index = index;
        _enrichmentStats = new MetadataEnrichmentStats
        {
            CategoryLinksLoaded = demoFilms.Sum(f => f.Categories.Count),
            ActorLinksLoaded = demoFilms.Sum(f => f.Actors.Count),
            LanguagesLoaded = demoFilms.Count(f => !string.IsNullOrWhiteSpace(f.Language))
        };
        IsDemoMode = true;
        ModeDescription = $"Demo Mode · {index.Count} Curated Films · Offline Deterministic Vector Engine";
        IsReady = true;

        _logger.LogInformation("Initialized Demo Catalog with {Count} films ({Dim}D vectors).", index.Count, index.VectorDimensions);
    }

    public FilmVectorIndex Index => _index;
    public EmbeddingEngine Embedder => _embedder;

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

    public ProfileToggleResponse ToggleLike(int filmId)
    {
        lock (_profileLock)
        {
            bool active = _profileStore.ToggleLike(filmId);
            var p = _profileStore.Profile;
            return new ProfileToggleResponse(
                filmId,
                "like",
                active,
                p.LikedFilmIds.Contains(filmId),
                p.DislikedFilmIds.Contains(filmId),
                p.WatchlistFilmIds.Contains(filmId));
        }
    }

    public ProfileToggleResponse ToggleDislike(int filmId)
    {
        lock (_profileLock)
        {
            bool active = _profileStore.ToggleDislike(filmId);
            var p = _profileStore.Profile;
            return new ProfileToggleResponse(
                filmId,
                "dislike",
                active,
                p.LikedFilmIds.Contains(filmId),
                p.DislikedFilmIds.Contains(filmId),
                p.WatchlistFilmIds.Contains(filmId));
        }
    }

    public ProfileToggleResponse ToggleWatchlist(int filmId)
    {
        lock (_profileLock)
        {
            bool active = _profileStore.ToggleWatchlist(filmId);
            var p = _profileStore.Profile;
            return new ProfileToggleResponse(
                filmId,
                "watchlist",
                active,
                p.LikedFilmIds.Contains(filmId),
                p.DislikedFilmIds.Contains(filmId),
                p.WatchlistFilmIds.Contains(filmId));
        }
    }

    public void RecordSearch(string query, SearchMode mode, int resultCount, string? topMatchTitle)
    {
        lock (_profileLock)
        {
            _profileStore.RecordSearch(query, mode, resultCount, topMatchTitle);
        }
    }

    public async Task<SearchResponse> SearchAsync(SearchRequest request)
    {
        var baseFilter = request.Filter.ToModel(_aiSettings.DefaultTopK);
        var parsed = QueryFilterParser.Parse(request.Query ?? string.Empty, baseFilter);

        var sw = Stopwatch.StartNew();
        float[]? queryVec = parsed.EffectiveFilter.Mode == SearchMode.Lexical
            ? null
            : await _embedder.EmbedNormalizedAsync(parsed.CleanSemanticQuery);

        var profile = GetProfileSnapshot();
        var excluded = parsed.EffectiveFilter.ExcludeDisliked ? profile.DislikedFilmIds : null;
        var results = _index.Search(parsed.CleanSemanticQuery, queryVec, parsed.EffectiveFilter, excluded);
        sw.Stop();

        if (request.RecordHistory && !string.IsNullOrWhiteSpace(request.Query))
        {
            RecordSearch(
                request.Query,
                parsed.EffectiveFilter.Mode,
                results.Count,
                results.FirstOrDefault()?.Film.title);
        }

        return new SearchResponse(
            OriginalQuery: parsed.OriginalQuery,
            CleanSemanticQuery: parsed.CleanSemanticQuery,
            EffectiveFilter: parsed.EffectiveFilter.ToDto(),
            ExtractedHints: parsed.ExtractedHints,
            ElapsedMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            Results: results.Select(r => r.ToDto(profile)).ToList());
    }

    public ParsedQueryResponse ParseQuery(string query, SearchFilterDto? filter)
    {
        var parsed = QueryFilterParser.Parse(query ?? string.Empty, filter.ToModel(_aiSettings.DefaultTopK));
        return new ParsedQueryResponse(
            parsed.OriginalQuery,
            parsed.CleanSemanticQuery,
            parsed.EffectiveFilter.ToDto(),
            parsed.ExtractedHints);
    }

    public ConciergeStatusResponse GetConciergeStatus()
    {
        var probe = GetOrCreateConciergeSession("default");
        return new ConciergeStatusResponse(
            probe.Concierge.ActiveProviderDescription,
            probe.Concierge.HasExternalLlm,
            _conciergeSessions.Count);
    }

    public async Task<ConciergeChatResponse> SendConciergeMessageAsync(string sessionId, string message)
    {
        string key = string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId.Trim();
        var holder = GetOrCreateConciergeSession(key);

        await holder.Lock.WaitAsync();
        try
        {
            var turn = await holder.Concierge.SendMessageAsync(message);
            var profile = GetProfileSnapshot();
            return new ConciergeChatResponse(
                SessionId: key,
                AssistantReply: turn.AssistantReply,
                GroundedFilms: turn.GroundedFilms.Select(r => r.ToDto(profile)).ToList(),
                UsedExternalLlm: turn.UsedExternalLlm,
                ModeLabel: turn.ModeLabel,
                ActiveSteeringNotes: turn.ActiveSteeringNotes);
        }
        finally
        {
            holder.Lock.Release();
        }
    }

    public async Task ResetConciergeSessionAsync(string? sessionId)
    {
        string key = string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId.Trim();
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

    private ConciergeSessionHolder GetOrCreateConciergeSession(string sessionId)
    {
        return _conciergeSessions.GetOrAdd(sessionId, _id =>
        {
            // Keep session map bounded
            if (_conciergeSessions.Count > 100)
            {
                foreach (var oldKey in _conciergeSessions.Keys.Take(20))
                {
                    if (!string.Equals(oldKey, "default", StringComparison.OrdinalIgnoreCase))
                        _conciergeSessions.TryRemove(oldKey, out _);
                }
            }

            return new ConciergeSessionHolder(new RagConcierge(_index, _embedder, _profileStore.Profile, _aiSettings));
        });
    }

    public async Task<VectorAlgebraResponse> SolveVectorAlgebraAsync(VectorAlgebraRequest request)
    {
        var resolved = new List<VectorAlgebraTerm>();
        var operandDtos = new List<ResolvedOperandDto>();

        if (request.Terms is { Count: > 0 })
        {
            foreach (var term in request.Terms)
            {
                if (term.FilmId.HasValue && _index.TryGetById(term.FilmId.Value, out var filmItem))
                {
                    resolved.Add(new VectorAlgebraTerm
                    {
                        Label = filmItem.Film.title,
                        Weight = term.Weight,
                        NormalizedVector = filmItem.NormalizedVector,
                        SourceFilmId = filmItem.Film.film_id
                    });
                    operandDtos.Add(new ResolvedOperandDto(filmItem.Film.title, term.Weight, true, filmItem.Film.film_id));
                }
                else if (!string.IsNullOrWhiteSpace(term.Query))
                {
                    await ResolveRawAlgebraOperandAsync(term.Weight, term.Query.Trim(), resolved, operandDtos);
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.Equation))
        {
            foreach (var (weight, rawTerm) in ParseAlgebraEquation(request.Equation))
            {
                await ResolveRawAlgebraOperandAsync(weight, rawTerm, resolved, operandDtos);
            }
        }

        if (resolved.Count == 0)
        {
            return new VectorAlgebraResponse(string.Empty, [], []);
        }

        var filter = request.Filter?.ToModel(request.TopK);
        var hits = SemanticAnalytics.SolveVectorEquation(_index, resolved, Math.Clamp(request.TopK, 1, 25), filter);
        var profile = GetProfileSnapshot();

        string summary = string.Join(" ", resolved.Select((t, i) =>
            $"{(i == 0 && t.Weight >= 0 ? "" : t.Weight >= 0 ? "+ " : "- ")}{t.Label}"));

        return new VectorAlgebraResponse(
            EquationSummary: summary,
            Operands: operandDtos,
            Results: hits.Select(r => r.ToDto(profile)).ToList());
    }

    private async Task ResolveRawAlgebraOperandAsync(
        float weight,
        string rawTerm,
        List<VectorAlgebraTerm> resolved,
        List<ResolvedOperandDto> operandDtos)
    {
        var titleMatches = _index.FindFilmsByTitle(rawTerm, limit: 3);
        var exactOrStrong = titleMatches.FirstOrDefault(m =>
            m.Film.title.Equals(rawTerm, StringComparison.OrdinalIgnoreCase) ||
            (rawTerm.Length >= 5 && m.Film.title.Contains(rawTerm, StringComparison.OrdinalIgnoreCase)));

        if (exactOrStrong is not null)
        {
            resolved.Add(new VectorAlgebraTerm
            {
                Label = exactOrStrong.Film.title,
                Weight = weight,
                NormalizedVector = exactOrStrong.NormalizedVector,
                SourceFilmId = exactOrStrong.Film.film_id
            });
            operandDtos.Add(new ResolvedOperandDto(exactOrStrong.Film.title, weight, true, exactOrStrong.Film.film_id));
        }
        else
        {
            var vec = await _embedder.EmbedNormalizedAsync(rawTerm);
            resolved.Add(new VectorAlgebraTerm
            {
                Label = $"\"{rawTerm}\"",
                Weight = weight,
                NormalizedVector = vec
            });
            operandDtos.Add(new ResolvedOperandDto($"\"{rawTerm}\"", weight, false, null));
        }
    }

    public static List<(float Weight, string Term)> ParseAlgebraEquation(string input)
    {
        var result = new List<(float Weight, string Term)>();
        float currentSign = 1.0f;
        var buffer = new StringBuilder();

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            bool isOperator = (c == '+' || c == '-') &&
                              (i == 0 || char.IsWhiteSpace(input[i - 1])) &&
                              (i + 1 < input.Length && (char.IsWhiteSpace(input[i + 1]) || input[i + 1] == '"'));

            if (isOperator)
            {
                Flush(buffer, currentSign, result);
                currentSign = c == '+' ? 1.0f : -0.85f;
            }
            else
            {
                buffer.Append(c);
            }
        }

        Flush(buffer, currentSign, result);
        return result;

        static void Flush(StringBuilder sb, float weight, List<(float, string)> list)
        {
            string term = sb.ToString().Trim().Trim('"', '\'');
            sb.Clear();
            if (!string.IsNullOrWhiteSpace(term))
            {
                list.Add((weight, term));
            }
        }
    }

    public async Task<GroupBlendResponse> BlendGroupAsync(GroupBlendRequest request)
    {
        var participants = new List<(string Name, float[] NormalizedVector)>();

        foreach (var p in request.Participants.Take(8))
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

            participants.Add((p.Name.Trim(), vec));
        }

        if (participants.Count < 2)
        {
            return new GroupBlendResponse(participants.Select(p => p.Name).ToList(), []);
        }

        var filter = request.Filter?.ToModel(request.TopK);
        var picks = SemanticAnalytics.FindFairGroupMatches(_index, participants, Math.Clamp(request.TopK, 1, 20), filter);
        var profile = GetProfileSnapshot();

        return new GroupBlendResponse(
            Participants: participants.Select(p => p.Name).ToList(),
            Picks: picks.Select(g => new GroupMatchDto(
                Film: ApiMapper.ToDto(g.Film, profile),
                FairnessScore: g.FairnessScore,
                AverageScore: g.AverageScore,
                MinParticipantScore: g.MinParticipantScore,
                ParticipantScores: g.ParticipantScores
                    .Select(ps => new ParticipantScoreDto(ps.Participant, ps.Score))
                    .ToList())).ToList());
    }

    public List<MovieCluster> GetOrComputeClusters(int requestedK)
    {
        int clampedK = Math.Clamp(requestedK, 2, Math.Max(2, Math.Min(12, _index.Count)));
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

    public EngineStatusResponse GetEngineStatus()
    {
        var profile = GetProfileSnapshot();
        var films = _index.Items.Select(i => i.Film).ToList();

        var ratingDist = films
            .GroupBy(f => string.IsNullOrWhiteSpace(f.rating) ? "Unrated" : f.rating!)
            .Select(g => new DistributionBucketDto(g.Key, g.Count()))
            .OrderByDescending(x => x.Count)
            .ToList();

        var genreDist = films
            .SelectMany(f => f.Categories)
            .GroupBy(c => c, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DistributionBucketDto(g.Key, g.Count()))
            .OrderByDescending(x => x.Count)
            .Take(12)
            .ToList();

        var lengths = films.Where(f => f.length.HasValue).Select(f => (int)f.length!.Value).ToList();
        RuntimeStatsDto? runtimeStats = lengths.Count > 0
            ? new RuntimeStatsDto(Math.Round(lengths.Average(), 1), lengths.Min(), lengths.Max())
            : null;

        var concierge = GetConciergeStatus();
        double memKb = Math.Round((_index.Count * _index.VectorDimensions * sizeof(float)) / 1024.0, 2);

        return new EngineStatusResponse(
            IsReady: IsReady,
            IsDemoMode: IsDemoMode,
            ModeDescription: ModeDescription,
            FilmCount: _index.Count,
            VectorDimensions: _index.VectorDimensions,
            VectorMemoryKb: memKb,
            QueryCacheCount: _embedder.CacheCount,
            QueryCacheHits: _embedder.CacheHits,
            TotalQueries: _embedder.TotalQueries,
            ConciergeProvider: concierge.ActiveProviderDescription,
            HasExternalLlm: concierge.HasExternalLlm,
            LikedCount: profile.LikedFilmIds.Count,
            DislikedCount: profile.DislikedFilmIds.Count,
            WatchlistCount: profile.WatchlistFilmIds.Count,
            SearchHistoryCount: profile.SearchHistory.Count,
            EnrichmentStats: _enrichmentStats,
            RuntimeStats: runtimeStats,
            RatingDistribution: ratingDist,
            GenreDistribution: genreDist);
    }

    public async Task<ReembedResponse> ReembedCatalogAsync(CancellationToken cancellationToken)
    {
        if (IsDemoMode)
        {
            throw new InvalidOperationException("Catalog re-embedding requires SQL Server mode. Currently running in Demo Mode.");
        }

        string connectionString = _configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing ConnectionStrings:DefaultConnection.");

        await _reembedLock.WaitAsync(cancellationToken);
        try
        {
            var sw = Stopwatch.StartNew();
            var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(connectionString)
                .Options;

            await using var db = new AppDbContext(dbOptions);
            int updated = await _embedder.GenerateMissingFilmEmbeddingsAsync(
                db,
                includeRichMetadata: true,
                forceReembedAll: true);

            var refreshed = await db.Films
                .Where(f => f.embeddings != null)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var stats = await db.EnrichFilmMetadataAsync(refreshed);

            var rebuilt = new FilmVectorIndex();
            rebuilt.Build(refreshed);

            _index = rebuilt;
            _enrichmentStats = stats;

            lock (_clusterLock)
            {
                _clusterCache.Clear();
            }

            _conciergeSessions.Clear();
            sw.Stop();

            return new ReembedResponse(
                UpdatedCount: updated,
                TotalIndexed: _index.Count,
                ElapsedMs: Math.Round(sw.Elapsed.TotalMilliseconds, 1),
                Message: $"Re-embedded {updated:N0} films with rich metadata and rebuilt the in-memory hybrid index.");
        }
        finally
        {
            _reembedLock.Release();
        }
    }

    public (byte[] Content, string ContentType, string FileName) BuildExportFile(
        string title,
        IEnumerable<Film> films,
        string format,
        string filePrefix)
    {
        var list = films.ToList();
        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            var payload = list.Select(f => new
            {
                f.film_id,
                f.title,
                f.release_year,
                f.rating,
                f.length,
                f.rental_rate,
                f.replacement_cost,
                f.description,
                f.special_features,
                categories = f.Categories,
                actors = f.Actors,
                language = f.Language
            });
            string json = JsonSerializer.Serialize(payload, ExportJsonOptions);
            return (Encoding.UTF8.GetBytes(json), "application/json; charset=utf-8", $"{filePrefix}.json");
        }

        var sb = new StringBuilder();
        sb.AppendLine($"# {title}");
        sb.AppendLine($"*Generated by AI Movie Discovery Studio on {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC*");
        sb.AppendLine();

        int idx = 1;
        foreach (var f in list)
        {
            string genres = f.Categories.Count > 0 ? $" · {string.Join(", ", f.Categories)}" : "";
            sb.AppendLine($"## {idx}. {f.title} ({f.release_year ?? "N/A"})");
            sb.AppendLine($"- **Rating:** {f.rating ?? "N/A"} | **Runtime:** {f.length ?? 0} min | **Rental:** ${f.rental_rate ?? 0:F2}{genres}");
            if (f.Actors.Count > 0)
                sb.AppendLine($"- **Cast:** {string.Join(", ", f.Actors.Take(6))}");
            sb.AppendLine($"- **Plot:** {f.description ?? "No description."}");
            sb.AppendLine();
            idx++;
        }

        return (Encoding.UTF8.GetBytes(sb.ToString()), "text/markdown; charset=utf-8", $"{filePrefix}.md");
    }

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
