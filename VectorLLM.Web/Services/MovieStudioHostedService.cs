using Microsoft.Extensions.Options;
using VectorLLM.Models;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Services;

/// <summary>
/// Lightweight ASP.NET Core hosted service that bootstraps the shared
/// <see cref="IMovieStudioEngine"/> singleton on application startup.
/// </summary>
public sealed class MovieStudioHostedService(
    IMovieStudioEngine engine,
    IConfiguration configuration,
    IOptions<CatalogOptions> catalogOptions,
    IOptions<AiSettings> aiSettings,
    ILogger<MovieStudioHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var opts = catalogOptions.Value;
        bool forceDemo = opts.ForceDemoMode ||
            string.Equals(Environment.GetEnvironmentVariable("VECTORLLM_DEMO"), "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Environment.GetEnvironmentVariable("VECTORLLM_DEMO"), "1", StringComparison.OrdinalIgnoreCase);

        string profilePath = string.IsNullOrWhiteSpace(opts.ProfilePath)
            ? Path.Combine(AppContext.BaseDirectory, "user-profile.json")
            : opts.ProfilePath;

        var result = await engine.InitializeAsync(
            new CatalogInitializationOptions
            {
                ConnectionString = configuration.GetConnectionString("DefaultConnection"),
                ForceDemoMode = forceDemo,
                FallbackToDemoOnDbError = opts.FallbackToDemoOnDbError,
                ProfilePath = profilePath,
                AiSettings = aiSettings.Value
            },
            cancellationToken: cancellationToken);

        if (result.DatabaseError is not null)
        {
            logger.LogWarning(
                result.DatabaseError,
                "Could not connect to SQL Server; fell back to Demo Catalog ({Count} films, {Dim}D vectors).",
                result.IndexedCount,
                result.VectorDimensions);
        }
        else
        {
            logger.LogInformation(
                "Initialized MovieStudioEngine ({Mode}) with {Count} films ({Dim}D vectors) in {Ms:F0} ms.",
                result.IsDemoMode ? "Demo" : "SQL Server",
                result.IndexedCount,
                result.VectorDimensions,
                result.ElapsedMs);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
