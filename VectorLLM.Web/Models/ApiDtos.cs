using System.Text.Json.Serialization;
using VectorLLM.Models;

namespace VectorLLM.Web.Models;

public sealed record FilmDto(
    int FilmId,
    string Title,
    string? Description,
    string? ReleaseYear,
    string? Rating,
    short? Length,
    decimal? RentalRate,
    decimal? ReplacementCost,
    byte? RentalDuration,
    string? SpecialFeatures,
    string? Language,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Actors,
    bool IsLiked,
    bool IsDisliked,
    bool IsWatchlisted);

public sealed record FilmCatalogResponse(
    IReadOnlyList<FilmDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<string> AvailableRatings,
    IReadOnlyList<string> AvailableGenres);

public sealed record SearchFilterDto(
    string? Rating = null,
    string? Genre = null,
    int? MinLength = null,
    int? MaxLength = null,
    decimal? MaxRentalRate = null,
    string? ReleaseYear = null,
    bool ExcludeDisliked = true,
    bool UseMmrDiversity = false,
    float MmrLambda = 0.72f,
    SearchMode Mode = SearchMode.Hybrid,
    int TopK = 8);

public sealed record SearchRequest(
    string Query,
    SearchFilterDto? Filter = null,
    bool RecordHistory = true);

public sealed record ParsedQueryResponse(
    string OriginalQuery,
    string CleanSemanticQuery,
    SearchFilterDto EffectiveFilter,
    IReadOnlyList<string> ExtractedHints);

public sealed record SearchResultDto(
    FilmDto Film,
    float FinalScore,
    float SemanticScore,
    float LexicalScore,
    IReadOnlyList<string> MatchedTerms,
    string? Reason);

public sealed record SearchResponse(
    string OriginalQuery,
    string CleanSemanticQuery,
    SearchFilterDto EffectiveFilter,
    IReadOnlyList<string> ExtractedHints,
    double ElapsedMs,
    IReadOnlyList<SearchResultDto> Results);

public sealed record ExportFilmsRequest(
    string? Title,
    IReadOnlyList<int> FilmIds,
    string Format = "markdown");

public sealed record ConciergeStatusResponse(
    string ActiveProviderDescription,
    bool HasExternalLlm,
    int ActiveSessionCount);

public sealed record ConciergeChatRequest(
    string Message,
    string? SessionId = null);

public sealed record ConciergeChatResponse(
    string SessionId,
    string AssistantReply,
    IReadOnlyList<SearchResultDto> GroundedFilms,
    bool UsedExternalLlm,
    string ModeLabel,
    IReadOnlyList<string> ActiveSteeringNotes);

public sealed record ConciergeResetRequest(string? SessionId = null);

public sealed record VectorAlgebraTermInput(
    string? Query = null,
    int? FilmId = null,
    float Weight = 1.0f);

public sealed record VectorAlgebraRequest(
    string? Equation = null,
    IReadOnlyList<VectorAlgebraTermInput>? Terms = null,
    int TopK = 8,
    SearchFilterDto? Filter = null);

public sealed record ResolvedOperandDto(
    string Label,
    float Weight,
    bool IsFilm,
    int? SourceFilmId);

public sealed record VectorAlgebraResponse(
    string EquationSummary,
    IReadOnlyList<ResolvedOperandDto> Operands,
    IReadOnlyList<SearchResultDto> Results);

public sealed record GroupParticipantInput(
    string Name,
    string Preference,
    int? FilmId = null);

public sealed record GroupBlendRequest(
    IReadOnlyList<GroupParticipantInput> Participants,
    int TopK = 6,
    SearchFilterDto? Filter = null);

public sealed record ParticipantScoreDto(
    string Participant,
    float Score);

public sealed record GroupMatchDto(
    FilmDto Film,
    float FairnessScore,
    float AverageScore,
    float MinParticipantScore,
    IReadOnlyList<ParticipantScoreDto> ParticipantScores);

public sealed record GroupBlendResponse(
    IReadOnlyList<string> Participants,
    IReadOnlyList<GroupMatchDto> Picks);

public sealed record SemanticBridgeRequest(
    int StartFilmId,
    int EndFilmId,
    int IntermediateSteps = 3);

public sealed record BridgeStepDto(
    int StepIndex,
    FilmDto Film,
    float SimilarityToPrevious,
    float ProgressT,
    bool IsEndpoint);

public sealed record SemanticBridgeResponse(
    FilmDto StartFilm,
    FilmDto EndFilm,
    IReadOnlyList<BridgeStepDto> Steps);

public sealed record TasteInfluencerDto(
    string LikedTitle,
    float Similarity);

public sealed record RecommendationDto(
    FilmDto Film,
    float TasteScore,
    bool IsSerendipityPick,
    IReadOnlyList<TasteInfluencerDto> InfluencedBy);

public sealed record RecommendationsResponse(
    bool SerendipityMode,
    int LikedCount,
    int DislikedCount,
    IReadOnlyList<RecommendationDto> Items);

public sealed record ProfileResponse(
    IReadOnlyList<FilmDto> LikedFilms,
    IReadOnlyList<FilmDto> DislikedFilms,
    IReadOnlyList<FilmDto> WatchlistFilms,
    IReadOnlyList<SearchHistoryEntry> SearchHistory,
    DateTime LastUpdatedUtc);

public sealed record ProfileToggleResponse(
    int FilmId,
    string Action,
    bool IsActive,
    bool IsLiked,
    bool IsDisliked,
    bool IsWatchlisted);

public sealed record DistributionBucketDto(
    string Label,
    int Count);

public sealed record RuntimeStatsDto(
    double AverageMinutes,
    int ShortestMinutes,
    int LongestMinutes);

public sealed record EngineStatusResponse(
    bool IsReady,
    bool IsDemoMode,
    string ModeDescription,
    int FilmCount,
    int VectorDimensions,
    double VectorMemoryKb,
    int QueryCacheCount,
    long QueryCacheHits,
    long TotalQueries,
    string ConciergeProvider,
    bool HasExternalLlm,
    int LikedCount,
    int DislikedCount,
    int WatchlistCount,
    int SearchHistoryCount,
    MetadataEnrichmentStats EnrichmentStats,
    RuntimeStatsDto? RuntimeStats,
    IReadOnlyList<DistributionBucketDto> RatingDistribution,
    IReadOnlyList<DistributionBucketDto> GenreDistribution);

public sealed record MovieClusterDto(
    int ClusterId,
    string Label,
    IReadOnlyList<string> TopKeywords,
    IReadOnlyList<string> TopGenres,
    int MemberCount,
    float Cohesion,
    IReadOnlyList<FilmDto> RepresentativeFilms);

public sealed record GalaxyPointDto(
    int FilmId,
    string Title,
    string? Rating,
    short? Length,
    IReadOnlyList<string> Categories,
    int ClusterId,
    float X,
    float Y);

public sealed record ClusterGalaxyResponse(
    int RequestedK,
    IReadOnlyList<MovieClusterDto> Clusters,
    IReadOnlyList<GalaxyPointDto> GalaxyPoints);

public sealed record ClusterDetailResponse(
    MovieClusterDto Cluster,
    IReadOnlyList<SearchResultDto> Members);

public sealed record DuplicatePairDto(
    FilmDto FilmA,
    FilmDto FilmB,
    float Similarity);

public sealed record PlotTwinsResponse(
    long PairsScanned,
    double ElapsedMs,
    IReadOnlyList<DuplicatePairDto> Pairs);

public sealed record SimdBenchmarkResponse(
    int Iterations,
    int VectorsScanned,
    double AvgLatencyMs,
    double QueriesPerSecond,
    long QueryCacheHits,
    long TotalQueries);

public sealed record ReembedResponse(
    int UpdatedCount,
    int TotalIndexed,
    double ElapsedMs,
    string Message);

public sealed class CatalogOptions
{
    public bool ForceDemoMode { get; set; }
    public bool FallbackToDemoOnDbError { get; set; } = true;
    public string? ProfilePath { get; set; }
}

public static class ApiMapper
{
    public static FilmDto ToDto(Film film, UserProfile profile) => new(
        FilmId: film.film_id,
        Title: film.title,
        Description: film.description,
        ReleaseYear: film.release_year,
        Rating: film.rating,
        Length: film.length,
        RentalRate: film.rental_rate,
        ReplacementCost: film.replacement_cost,
        RentalDuration: film.rental_duration,
        SpecialFeatures: film.special_features,
        Language: film.Language,
        Categories: film.Categories.ToList(),
        Actors: film.Actors.ToList(),
        IsLiked: profile.LikedFilmIds.Contains(film.film_id),
        IsDisliked: profile.DislikedFilmIds.Contains(film.film_id),
        IsWatchlisted: profile.WatchlistFilmIds.Contains(film.film_id));

    public static SearchFilter ToModel(this SearchFilterDto? dto, int defaultTopK = 8)
    {
        if (dto is null)
        {
            return new SearchFilter
            {
                TopK = Math.Clamp(defaultTopK, 1, 25),
                Mode = SearchMode.Hybrid
            };
        }

        return new SearchFilter
        {
            Rating = string.IsNullOrWhiteSpace(dto.Rating) ? null : dto.Rating.Trim().ToUpperInvariant(),
            Genre = string.IsNullOrWhiteSpace(dto.Genre) ? null : dto.Genre.Trim(),
            MinLength = dto.MinLength,
            MaxLength = dto.MaxLength,
            MaxRentalRate = dto.MaxRentalRate,
            ReleaseYear = string.IsNullOrWhiteSpace(dto.ReleaseYear) ? null : dto.ReleaseYear.Trim(),
            ExcludeDisliked = dto.ExcludeDisliked,
            UseMmrDiversity = dto.UseMmrDiversity,
            MmrLambda = Math.Clamp(dto.MmrLambda, 0.1f, 1.0f),
            Mode = dto.Mode,
            TopK = Math.Clamp(dto.TopK, 1, 50)
        };
    }

    public static SearchFilterDto ToDto(this SearchFilter filter) => new(
        Rating: filter.Rating,
        Genre: filter.Genre,
        MinLength: filter.MinLength,
        MaxLength: filter.MaxLength,
        MaxRentalRate: filter.MaxRentalRate,
        ReleaseYear: filter.ReleaseYear,
        ExcludeDisliked: filter.ExcludeDisliked,
        UseMmrDiversity: filter.UseMmrDiversity,
        MmrLambda: filter.MmrLambda,
        Mode: filter.Mode,
        TopK: filter.TopK);

    public static SearchResultDto ToDto(this SearchResult result, UserProfile profile) => new(
        Film: ToDto(result.Film, profile),
        FinalScore: result.FinalScore,
        SemanticScore: result.SemanticScore,
        LexicalScore: result.LexicalScore,
        MatchedTerms: result.MatchedTerms.ToList(),
        Reason: result.Reason);
}
