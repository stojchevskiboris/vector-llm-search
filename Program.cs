using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using VectorLLM.AI;
using VectorLLM.Diagnostics;
using VectorLLM.Models;
using VectorLLM.Services;
using VectorLLM.UI;

namespace VectorLLM;

class Program
{
    public static IConfiguration Config { get; private set; } = null!;

    static async Task<int> Main(string[] args)
    {
        ConsoleUi.ConfigureConsole();

        Config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .Build();

        // Automated verification suite (--verify)
        if (args.Any(a => a.Equals("--verify", StringComparison.OrdinalIgnoreCase)))
        {
            return await SelfTestSuite.RunAllAsync();
        }

        bool forceDemo = args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));

        try
        {
            Console.Title = "🎬 AI Movie Discovery Studio";
        }
        catch
        {
            // Ignore in headless/redirected environments
        }

        var aiSettings = Config.GetSection("AI").Get<AiSettings>() ?? new AiSettings();
        var profileStore = new UserProfileStore();

        if (forceDemo)
        {
            await LaunchDemoStudioAsync(profileStore, aiSettings);
            return 0;
        }

        ConsoleUi.SafeClear();
        ConsoleUi.PrintBanner("Initializing Vector Engine & Sakila Catalog...");

        await using var embedder = new EmbeddingEngine();
        var index = new FilmVectorIndex();
        AppDbContext? db = null;

        try
        {
            db = new AppDbContext();
            var sw = Stopwatch.StartNew();

            ConsoleUi.WriteColored("\n  🔌 Connecting to SQL Server Sakila database...", ConsoleColor.Cyan);
            await db.EnsureEmbeddingsColumnAsync();
            await Service.GenerateAndSaveEmbeddings(db, embedder);

            var films = db.Films.Where(f => f.embeddings != null).ToList();
            var enrichStats = await db.EnrichFilmMetadataAsync(films);

            index.Build(films);
            sw.Stop();

            ConsoleUi.WriteColored(
                $"  ✅ Loaded {index.Count:N0} films ({index.VectorDimensions}D vectors) in {sw.Elapsed.TotalMilliseconds:F0} ms.",
                ConsoleColor.Green);

            if (enrichStats.HasAny)
            {
                ConsoleUi.WriteColored(
                    $"  🏷️  Sakila Metadata Enriched: {enrichStats.CategoryLinksLoaded:N0} genre links · " +
                    $"{enrichStats.ActorLinksLoaded:N0} cast links · {enrichStats.LanguagesLoaded:N0} languages.",
                    ConsoleColor.Cyan);
            }

            var shell = new AppShell(db, embedder, index, profileStore, aiSettings, isDemoMode: false);
            await shell.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            ConsoleUi.WriteColored($"\n  ⚠️ Could not connect to SQL Server: {ex.Message}", ConsoleColor.Red);
            ConsoleUi.WriteColored("  💡 Tip: Check 'ConnectionStrings:DefaultConnection' in appsettings.json, or try the built-in Demo Mode!", ConsoleColor.Yellow);

            Console.Write("\n  🚀 Launch built-in 24-film Offline Demo Studio instead? (Y/n): ");
            string? answer = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(answer) || answer is "y" or "yes")
            {
                await LaunchDemoStudioAsync(profileStore, aiSettings);
                return 0;
            }
            return 1;
        }
        finally
        {
            db?.Dispose();
        }
    }

    private static async Task LaunchDemoStudioAsync(UserProfileStore profileStore, AiSettings aiSettings)
    {
        await using var embedder = new EmbeddingEngine(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var demoFilms = DemoCatalogProvider.CreateCatalog(text => EmbeddingEngine.DeterministicLocalEmbed(text));
        var index = new FilmVectorIndex();
        index.Build(demoFilms);

        var shell = new AppShell(
            db: null,
            embedder: embedder,
            index: index,
            profileStore: profileStore,
            aiSettings: aiSettings,
            isDemoMode: true);

        await shell.RunAsync();
    }
}
