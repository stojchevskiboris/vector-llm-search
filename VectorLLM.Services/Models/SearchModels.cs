namespace VectorLLM.Models;

public enum SearchMode
{
    Hybrid,
    Semantic,
    Lexical
}

public sealed class SearchFilter
{
    public string? Rating { get; set; }
    public string? Genre { get; set; }
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
    public decimal? MaxRentalRate { get; set; }
    public string? ReleaseYear { get; set; }
    public bool ExcludeDisliked { get; set; } = true;
    public bool UseMmrDiversity { get; set; } = false;
    public float MmrLambda { get; set; } = 0.72f;
    public SearchMode Mode { get; set; } = SearchMode.Hybrid;
    public int TopK { get; set; } = 8;

    public bool HasActiveConstraints =>
        !string.IsNullOrWhiteSpace(Rating) ||
        !string.IsNullOrWhiteSpace(Genre) ||
        MinLength.HasValue ||
        MaxLength.HasValue ||
        MaxRentalRate.HasValue ||
        !string.IsNullOrWhiteSpace(ReleaseYear);

    public SearchFilter Clone() => new()
    {
        Rating = Rating,
        Genre = Genre,
        MinLength = MinLength,
        MaxLength = MaxLength,
        MaxRentalRate = MaxRentalRate,
        ReleaseYear = ReleaseYear,
        ExcludeDisliked = ExcludeDisliked,
        UseMmrDiversity = UseMmrDiversity,
        MmrLambda = MmrLambda,
        Mode = Mode,
        TopK = TopK
    };

    public string FormatSummary()
    {
        var pills = new List<string> { $"Mode:{Mode}", $"Top:{TopK}" };
        if (UseMmrDiversity) pills.Add("MMR:On");
        if (!string.IsNullOrWhiteSpace(Rating)) pills.Add($"Rating:{Rating}");
        if (!string.IsNullOrWhiteSpace(Genre)) pills.Add($"Genre:{Genre}");
        if (MinLength.HasValue) pills.Add($"Min:{MinLength}m");
        if (MaxLength.HasValue) pills.Add($"Max:{MaxLength}m");
        if (MaxRentalRate.HasValue) pills.Add($"Price<=${MaxRentalRate:F2}");
        if (!string.IsNullOrWhiteSpace(ReleaseYear)) pills.Add($"Year:{ReleaseYear}");
        return string.Join(" | ", pills);
    }
}

public sealed class ParsedQuery
{
    public string OriginalQuery { get; init; } = string.Empty;
    public string CleanSemanticQuery { get; init; } = string.Empty;
    public SearchFilter EffectiveFilter { get; init; } = new();
    public List<string> ExtractedHints { get; init; } = [];
}

public sealed class IndexedFilm
{
    public required Film Film { get; init; }
    public required float[] NormalizedVector { get; init; }
    public required Dictionary<string, int> TermFrequencies { get; init; }
    public required int DocumentLength { get; init; }
    public required string SearchableTextLower { get; init; }
}

public sealed class SearchResult
{
    public required Film Film { get; init; }
    public float FinalScore { get; init; }
    public float SemanticScore { get; init; }
    public float LexicalScore { get; init; }
    public List<string> MatchedTerms { get; init; } = [];
    public string? Reason { get; init; }
}

public sealed class VectorAlgebraTerm
{
    public required string Label { get; init; }
    public float Weight { get; init; } = 1.0f;
    public required float[] NormalizedVector { get; init; }
    public int? SourceFilmId { get; init; }
}

public sealed class GroupMatchResult
{
    public required Film Film { get; init; }
    public float FairnessScore { get; init; }
    public float AverageScore { get; init; }
    public float MinParticipantScore { get; init; }
    public List<(string Participant, float Score)> ParticipantScores { get; init; } = [];
}

public sealed class BridgeStep
{
    public int StepIndex { get; init; }
    public required Film Film { get; init; }
    public float SimilarityToPrevious { get; init; }
    public float ProgressT { get; init; }
    public bool IsEndpoint { get; init; }
}

public sealed class MovieCluster
{
    public int ClusterId { get; init; }
    public required string Label { get; init; }
    public List<string> TopKeywords { get; init; } = [];
    public List<string> TopGenres { get; init; } = [];
    public required float[] Centroid { get; init; }
    public List<IndexedFilm> Members { get; init; } = [];
    public List<Film> RepresentativeFilms { get; init; } = [];
    public float Cohesion { get; init; }
}

public sealed class GalaxyPoint
{
    public required Film Film { get; init; }
    public int ClusterId { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
}

public sealed class DuplicatePair
{
    public required Film FilmA { get; init; }
    public required Film FilmB { get; init; }
    public float Similarity { get; init; }
}

public sealed class RecommendationResult
{
    public required Film Film { get; init; }
    public float TasteScore { get; init; }
    public List<(string LikedTitle, float Similarity)> InfluencedBy { get; init; } = [];
    public bool IsSerendipityPick { get; init; }
}

public sealed class AiSettings
{
    public string Provider { get; set; } = "Auto"; // Auto | Ollama | OpenAI | AzureOpenAI | Offline
    public string ModelId { get; set; } = "llama3.2";
    public string Endpoint { get; set; } = "http://localhost:11434/v1";
    public string ApiKey { get; set; } = string.Empty;
    public string AzureDeployment { get; set; } = string.Empty;
    public int DefaultTopK { get; set; } = 8;
}
