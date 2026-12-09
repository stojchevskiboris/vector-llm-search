using Microsoft.Extensions.Configuration;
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
        string? connectionString = Config.GetConnectionString("DefaultConnection");
        AppDbContext.DefaultConnectionString = connectionString;

        await using var engine = new MovieStudioEngine();

        if (forceDemo)
        {
            engine.InitializeDemo(aiSettings: aiSettings);
            var demoShell = new AppShell(engine);
            await demoShell.RunAsync();
            return 0;
        }

        ConsoleUi.SafeClear();
        ConsoleUi.PrintBanner("Initializing Vector Engine & Sakila Catalog...");
        ConsoleUi.WriteColored("\n  🔌 Connecting to SQL Server Sakila database...", ConsoleColor.Cyan);

        try
        {
            bool printedProgress = false;
            var initResult = await engine.InitializeAsync(
                new CatalogInitializationOptions
                {
                    ConnectionString = connectionString,
                    ForceDemoMode = false,
                    FallbackToDemoOnDbError = false,
                    AiSettings = aiSettings
                },
                onEmbeddingProgress: (done, total, title) =>
                {
                    printedProgress = true;
                    double progress = (double)done / total;
                    string safeTitle = title.Length > 30 ? title[..29] + "…" : title.PadRight(30);
                    Console.Write($"\r🧠 Processing: [{new string('█', (int)(progress * 20)).PadRight(20, '░')}] {progress:P0} | {safeTitle}");
                });

            if (printedProgress)
            {
                Console.WriteLine();
            }

            ConsoleUi.WriteColored(
                $"  ✅ Loaded {initResult.IndexedCount:N0} films ({initResult.VectorDimensions}D vectors) in {initResult.ElapsedMs:F0} ms.",
                ConsoleColor.Green);

            if (initResult.EnrichmentStats.HasAny)
            {
                ConsoleUi.WriteColored(
                    $"  🏷️  Sakila Metadata Enriched: {initResult.EnrichmentStats.CategoryLinksLoaded:N0} genre links · " +
                    $"{initResult.EnrichmentStats.ActorLinksLoaded:N0} cast links · {initResult.EnrichmentStats.LanguagesLoaded:N0} languages.",
                    ConsoleColor.Cyan);
            }

            var shell = new AppShell(engine);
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
                engine.InitializeDemo(aiSettings: aiSettings);
                var shell = new AppShell(engine);
                await shell.RunAsync();
                return 0;
            }
            return 1;
        }
    }
}
