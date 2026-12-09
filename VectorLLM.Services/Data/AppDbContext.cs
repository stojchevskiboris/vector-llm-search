using System.Data;
using Microsoft.EntityFrameworkCore;

namespace VectorLLM;

public class AppDbContext : DbContext
{
    private readonly string? _connectionString;

    /// <summary>
    /// Optional default connection string for parameterless construction.
    /// </summary>
    public static string? DefaultConnectionString { get; set; }

    public AppDbContext()
    {
    }

    public AppDbContext(string connectionString)
    {
        _connectionString = connectionString;
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public static AppDbContext Create(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new AppDbContext(options);
    }

    public DbSet<Film> Films { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (optionsBuilder.IsConfigured)
            return;

        string? connectionString = _connectionString ?? DefaultConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("No SQL Server connection string was provided to AppDbContext.");

        optionsBuilder.UseSqlServer(connectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Film>().ToTable("film");
    }

    public async Task EnsureEmbeddingsColumnAsync()
    {
        const string sql = """
            IF NOT EXISTS (
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID(N'film')
                  AND name = N'embeddings'
            )
            BEGIN
                ALTER TABLE film ADD embeddings VARBINARY(MAX) NULL;
            END
            """;

        await Database.ExecuteSqlRawAsync(sql);
    }

    /// <summary>
    /// Enriches loaded films with Sakila relational metadata (categories, actors, language)
    /// when those tables exist in the database. Fails gracefully if only the film table exists.
    /// </summary>
    public async Task<MetadataEnrichmentStats> EnrichFilmMetadataAsync(IReadOnlyList<Film> films)
    {
        var stats = new MetadataEnrichmentStats();
        if (films.Count == 0) return stats;

        var byId = films.ToDictionary(f => f.film_id);
        var conn = Database.GetDbConnection();
        bool shouldClose = conn.State != ConnectionState.Open;

        try
        {
            if (shouldClose)
                await conn.OpenAsync();

            // 1. Load film categories
            if (await TableExistsAsync(conn, "category") && await TableExistsAsync(conn, "film_category"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    SELECT fc.film_id, c.name
                    FROM film_category fc
                    INNER JOIN category c ON c.category_id = fc.category_id
                    """;

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    int filmId = Convert.ToInt32(reader.GetValue(0));
                    string categoryName = reader.GetString(1).Trim();
                    if (byId.TryGetValue(filmId, out var film) && !film.Categories.Contains(categoryName, StringComparer.OrdinalIgnoreCase))
                    {
                        film.Categories.Add(categoryName);
                        stats.CategoryLinksLoaded++;
                    }
                }
            }

            // 2. Load film actors
            if (await TableExistsAsync(conn, "actor") && await TableExistsAsync(conn, "film_actor"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    SELECT fa.film_id, a.first_name, a.last_name
                    FROM film_actor fa
                    INNER JOIN actor a ON a.actor_id = fa.actor_id
                    """;

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    int filmId = Convert.ToInt32(reader.GetValue(0));
                    string first = reader.IsDBNull(1) ? "" : reader.GetString(1).Trim();
                    string last = reader.IsDBNull(2) ? "" : reader.GetString(2).Trim();
                    string fullName = $"{first} {last}".Trim();
                    if (!string.IsNullOrWhiteSpace(fullName) && byId.TryGetValue(filmId, out var film))
                    {
                        film.Actors.Add(fullName);
                        stats.ActorLinksLoaded++;
                    }
                }
            }

            // 3. Load languages
            if (await TableExistsAsync(conn, "language"))
            {
                var languages = new Dictionary<int, string>();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT language_id, name FROM language";

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    int langId = Convert.ToInt32(reader.GetValue(0));
                    string name = reader.GetString(1).Trim();
                    languages[langId] = name;
                }

                foreach (var film in films)
                {
                    if (film.language_id.HasValue && languages.TryGetValue(film.language_id.Value, out var lang))
                    {
                        film.Language = lang;
                        stats.LanguagesLoaded++;
                    }
                }
            }
        }
        catch
        {
            // Graceful fallback when optional Sakila relational tables or permissions are absent
        }
        finally
        {
            if (shouldClose && conn.State == ConnectionState.Open)
                await conn.CloseAsync();
        }

        return stats;
    }

    private static async Task<bool> TableExistsAsync(System.Data.Common.DbConnection conn, string tableName)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT CASE WHEN OBJECT_ID(@name) IS NOT NULL THEN 1 ELSE 0 END";
        var param = cmd.CreateParameter();
        param.ParameterName = "@name";
        param.Value = tableName;
        cmd.Parameters.Add(param);
        var result = await cmd.ExecuteScalarAsync();
        return result != null && Convert.ToInt32(result) == 1;
    }
}

public sealed class MetadataEnrichmentStats
{
    public int CategoryLinksLoaded { get; set; }
    public int ActorLinksLoaded { get; set; }
    public int LanguagesLoaded { get; set; }
    public bool HasAny => CategoryLinksLoaded > 0 || ActorLinksLoaded > 0 || LanguagesLoaded > 0;
}
