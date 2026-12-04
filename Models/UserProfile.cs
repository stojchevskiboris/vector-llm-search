namespace VectorLLM.Models;

public sealed class SearchHistoryEntry
{
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string Query { get; set; } = string.Empty;
    public string Mode { get; set; } = "Hybrid";
    public int ResultCount { get; set; }
    public string? TopMatchTitle { get; set; }
}

public sealed class UserProfile
{
    public HashSet<int> LikedFilmIds { get; set; } = [];
    public HashSet<int> DislikedFilmIds { get; set; } = [];
    public HashSet<int> WatchlistFilmIds { get; set; } = [];
    public List<SearchHistoryEntry> SearchHistory { get; set; } = [];
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
}
