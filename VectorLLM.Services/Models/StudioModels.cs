using VectorLLM.AI;

namespace VectorLLM.Models;

public sealed class CatalogInitializationOptions
{
    public string? ConnectionString { get; set; }
    public bool ForceDemoMode { get; set; }
    public bool FallbackToDemoOnDbError { get; set; } = true;
    public string? ProfilePath { get; set; }
    public AiSettings AiSettings { get; set; } = new();
}

public sealed class CatalogInitializationResult
{
    public bool IsDemoMode { get; init; }
    public int IndexedCount { get; init; }
    public int VectorDimensions { get; init; }
    public double ElapsedMs { get; init; }
    public string ModeDescription { get; init; } = string.Empty;
    public MetadataEnrichmentStats EnrichmentStats { get; init; } = new();
    public Exception? DatabaseError { get; init; }
}

public sealed class CatalogQuery
{
    public string? Query { get; init; }
    public string? Rating { get; init; }
    public string? Genre { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 24;
}

public sealed class CatalogPageResult
{
    public required IReadOnlyList<Film> Items { get; init; }
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public required IReadOnlyList<string> AvailableRatings { get; init; }
    public required IReadOnlyList<string> AvailableGenres { get; init; }
}

public sealed class SearchExecutionResult
{
    public required ParsedQuery ParsedQuery { get; init; }
    public required List<SearchResult> Results { get; init; }
    public double ElapsedMs { get; init; }
}

public sealed class ConciergeStatusSnapshot
{
    public required string ActiveProviderDescription { get; init; }
    public bool HasExternalLlm { get; init; }
    public int ActiveSessionCount { get; init; }
}

public sealed class AlgebraOperandInput
{
    public string? Query { get; init; }
    public int? FilmId { get; init; }
    public float Weight { get; init; } = 1.0f;
}

public sealed class ResolvedAlgebraOperand
{
    public required string Label { get; init; }
    public float Weight { get; init; }
    public bool IsFilm { get; init; }
    public int? SourceFilmId { get; init; }
}

public sealed class AlgebraExecutionResult
{
    public required string EquationSummary { get; init; }
    public required List<ResolvedAlgebraOperand> Operands { get; init; }
    public required List<SearchResult> Results { get; init; }
}

public sealed class GroupParticipantSpec
{
    public required string Name { get; init; }
    public string Preference { get; init; } = string.Empty;
    public int? FilmId { get; init; }
}

public sealed class GroupBlendExecutionResult
{
    public required List<string> Participants { get; init; }
    public required List<GroupMatchResult> Picks { get; init; }
}

public sealed class SemanticBridgeExecutionResult
{
    public required Film StartFilm { get; init; }
    public required Film EndFilm { get; init; }
    public required List<BridgeStep> Steps { get; init; }
}

public sealed class FilmProfileStatus
{
    public int FilmId { get; init; }
    public bool IsLiked { get; init; }
    public bool IsDisliked { get; init; }
    public bool IsWatchlisted { get; init; }
}

public sealed class ProfileToggleResult
{
    public int FilmId { get; init; }
    public required string Action { get; init; }
    public bool IsActive { get; init; }
    public bool IsLiked { get; init; }
    public bool IsDisliked { get; init; }
    public bool IsWatchlisted { get; init; }
}

public sealed class ResolvedUserProfile
{
    public required List<Film> LikedFilms { get; init; }
    public required List<Film> DislikedFilms { get; init; }
    public required List<Film> WatchlistFilms { get; init; }
    public required List<SearchHistoryEntry> SearchHistory { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
}

public sealed class ClusterGalaxySnapshot
{
    public int RequestedK { get; init; }
    public required List<MovieCluster> Clusters { get; init; }
    public required List<GalaxyPoint> GalaxyPoints { get; init; }
}

public sealed class ClusterMembersResult
{
    public int ClusterId { get; init; }
    public required MovieCluster Cluster { get; init; }
    public required List<SearchResult> Members { get; init; }
}

public sealed class PlotTwinsSnapshot
{
    public long PairsScanned { get; init; }
    public double ElapsedMs { get; init; }
    public required List<DuplicatePair> Pairs { get; init; }
}

public sealed class SimdBenchmarkSnapshot
{
    public int Iterations { get; init; }
    public int VectorsScanned { get; init; }
    public double AvgLatencyMs { get; init; }
    public double QueriesPerSecond { get; init; }
    public long QueryCacheHits { get; init; }
    public long TotalQueries { get; init; }
}

public sealed class ReembedExecutionResult
{
    public int UpdatedCount { get; init; }
    public int TotalIndexed { get; init; }
    public double ElapsedMs { get; init; }
    public required string Message { get; init; }
}

public sealed class DistributionBucket
{
    public required string Label { get; init; }
    public int Count { get; init; }
}

public sealed class RuntimeStats
{
    public double AverageMinutes { get; init; }
    public int ShortestMinutes { get; init; }
    public int LongestMinutes { get; init; }
}

public sealed class EngineStatsSnapshot
{
    public bool IsReady { get; init; }
    public bool IsDemoMode { get; init; }
    public required string ModeDescription { get; init; }
    public int FilmCount { get; init; }
    public int VectorDimensions { get; init; }
    public double VectorMemoryKb { get; init; }
    public int QueryCacheCount { get; init; }
    public long QueryCacheHits { get; init; }
    public long TotalQueries { get; init; }
    public required string ConciergeProvider { get; init; }
    public bool HasExternalLlm { get; init; }
    public int LikedCount { get; init; }
    public int DislikedCount { get; init; }
    public int WatchlistCount { get; init; }
    public int SearchHistoryCount { get; init; }
    public required MetadataEnrichmentStats EnrichmentStats { get; init; }
    public RuntimeStats? RuntimeStats { get; init; }
    public required List<DistributionBucket> RatingDistribution { get; init; }
    public required List<DistributionBucket> GenreDistribution { get; init; }
}

public sealed class ExportFileResult
{
    public required byte[] Content { get; init; }
    public required string ContentType { get; init; }
    public required string FileName { get; init; }
}
