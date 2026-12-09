using System.Text;
using System.Text.Json;
using VectorLLM.Models;

namespace VectorLLM.Services;

public sealed class UserProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;
    public UserProfile Profile { get; private set; }

    public UserProfileStore(string? customPath = null)
    {
        _filePath = customPath ?? Path.Combine(Directory.GetCurrentDirectory(), "user-profile.json");
        Profile = Load();
    }

    private UserProfile Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize<UserProfile>(json, JsonOptions);
                if (loaded is not null) return loaded;
            }
        }
        catch
        {
            // Ignore malformed profile file and start fresh
        }

        return new UserProfile();
    }

    public void Save()
    {
        try
        {
            Profile.LastUpdatedUtc = DateTime.UtcNow;
            string json = JsonSerializer.Serialize(Profile, JsonOptions);
            File.WriteAllText(_filePath, json, Encoding.UTF8);
        }
        catch
        {
            // Avoid crashing interactive flows on read-only paths
        }
    }

    public bool ToggleLike(int filmId)
    {
        Profile.DislikedFilmIds.Remove(filmId);
        bool added = Profile.LikedFilmIds.Add(filmId);
        if (!added) Profile.LikedFilmIds.Remove(filmId);
        Save();
        return added;
    }

    public bool ToggleDislike(int filmId)
    {
        Profile.LikedFilmIds.Remove(filmId);
        bool added = Profile.DislikedFilmIds.Add(filmId);
        if (!added) Profile.DislikedFilmIds.Remove(filmId);
        Save();
        return added;
    }

    public bool ToggleWatchlist(int filmId)
    {
        bool added = Profile.WatchlistFilmIds.Add(filmId);
        if (!added) Profile.WatchlistFilmIds.Remove(filmId);
        Save();
        return added;
    }

    public void RecordSearch(string query, SearchMode mode, int resultCount, string? topMatchTitle)
    {
        if (string.IsNullOrWhiteSpace(query)) return;

        Profile.SearchHistory.Insert(0, new SearchHistoryEntry
        {
            TimestampUtc = DateTime.UtcNow,
            Query = query.Trim(),
            Mode = mode.ToString(),
            ResultCount = resultCount,
            TopMatchTitle = topMatchTitle
        });

        if (Profile.SearchHistory.Count > 30)
        {
            Profile.SearchHistory.RemoveRange(30, Profile.SearchHistory.Count - 30);
        }

        Save();
    }

    public static string ExportFilmsToMarkdown(string title, IEnumerable<Film> films, string outputPath) =>
        FilmExportService.WriteExportToFile(title, films, "markdown", outputPath);

    public static string ExportFilmsToJson(IEnumerable<Film> films, string outputPath) =>
        FilmExportService.WriteExportToFile("Movie Export", films, "json", outputPath);
}
