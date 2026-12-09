using VectorLLM.AI;
using VectorLLM.Models;

namespace VectorLLM.Services;

/// <summary>
/// Unified, reusable application service contract encapsulating all AI movie search,
/// RAG concierge, vector discovery, personalization, clustering, analytics, and export logic.
/// Shared across Console CLI, ASP.NET Core Web API, and automated tests.
/// </summary>
public interface IMovieStudioEngine : IAsyncDisposable
{
    bool IsReady { get; }
    bool IsDemoMode { get; }
    string ModeDescription { get; }
    AiSettings AiSettings { get; }
    FilmVectorIndex Index { get; }
    EmbeddingEngine Embedder { get; }
    MetadataEnrichmentStats EnrichmentStats { get; }

    // Lifecycle & indexing
    Task<CatalogInitializationResult> InitializeAsync(
        CatalogInitializationOptions options,
        Action<int, int, string>? onEmbeddingProgress = null,
        CancellationToken cancellationToken = default);

    CatalogInitializationResult InitializeDemo(string? profilePath = null, AiSettings? aiSettings = null);

    Task<ReembedExecutionResult> ReembedCatalogAsync(
        Action<int, int, string>? onProgress = null,
        CancellationToken cancellationToken = default);

    // Catalog & similarity
    CatalogPageResult BrowseCatalog(CatalogQuery query);
    Film? GetFilmById(int filmId);
    bool ContainsFilm(int filmId);
    List<Film> ResolveFilms(IEnumerable<int> filmIds);
    List<Film> FindFilmsByTitle(string query, int limit = 10);
    List<SearchResult> FindSimilarFilms(int filmId, int topK = 8);
    List<SearchResult> FindOppositeFilms(int filmId, int topK = 6);

    // Hybrid search & filter parsing
    ParsedQuery ParseQuery(string rawQuery, SearchFilter? baseFilter = null);
    Task<SearchExecutionResult> SearchAsync(string rawQuery, SearchFilter? baseFilter = null, bool recordHistory = true);

    // AI Movie Concierge (multi-turn RAG)
    ConciergeStatusSnapshot GetConciergeStatus();
    Task<ConciergeTurnResponse> SendConciergeMessageAsync(
        string sessionId,
        string message,
        Action<string>? onStreamToken = null);
    Task ResetConciergeSessionAsync(string sessionId);
    IReadOnlyList<SearchResult> GetConciergeLastResults(string sessionId);

    // Vector discovery lab
    Task<AlgebraExecutionResult> SolveVectorAlgebraEquationAsync(string equation, int topK = 8, SearchFilter? filter = null);
    Task<AlgebraExecutionResult> SolveVectorAlgebraTermsAsync(IReadOnlyList<AlgebraOperandInput> terms, int topK = 8, SearchFilter? filter = null);
    Task<GroupBlendExecutionResult> BlendGroupAsync(IReadOnlyList<GroupParticipantSpec> participants, int topK = 6, SearchFilter? filter = null);
    SemanticBridgeExecutionResult? BuildSemanticBridge(int startFilmId, int endFilmId, int intermediateSteps = 3);

    // Personalization & user profile
    List<RecommendationResult> GetRecommendations(int topK = 8, bool serendipityMode = false);
    UserProfile GetProfileSnapshot();
    ResolvedUserProfile GetResolvedProfile();
    FilmProfileStatus GetFilmStatus(int filmId);
    ProfileToggleResult ToggleLike(int filmId);
    ProfileToggleResult ToggleDislike(int filmId);
    ProfileToggleResult ToggleWatchlist(int filmId);

    // Clusters, 2D PCA galaxy, plot twins & analytics
    int GetRecommendedClusterCount();
    ClusterGalaxySnapshot GetClustersAndGalaxy(int? requestedK = null);
    ClusterMembersResult? GetClusterMembers(int clusterId, int? requestedK = null, int limit = 20);
    PlotTwinsSnapshot FindPlotTwins(int topK = 8);
    SimdBenchmarkSnapshot RunSimdBenchmark(int iterations = 250);
    EngineStatsSnapshot GetEngineStats();

    // Exports
    ExportFileResult ExportFilms(string title, IEnumerable<int> filmIds, string format, string filePrefix = "export");
    ExportFileResult ExportWatchlist(string format);
    string ExportFilmsToFile(string title, IEnumerable<Film> films, string format, string outputPath);
}
