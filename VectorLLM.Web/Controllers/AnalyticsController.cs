using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VectorLLM.AI;
using VectorLLM.Models;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AnalyticsController(MovieStudioService studio) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<EngineStatusResponse> GetStatus()
    {
        return Ok(studio.GetEngineStatus());
    }

    [HttpGet("clusters")]
    public ActionResult<ClusterGalaxyResponse> GetClustersAndGalaxy([FromQuery] int? k = null)
    {
        int defaultK = studio.Index.Count < 40
            ? Math.Min(6, Math.Max(3, studio.Index.Count / 4))
            : Math.Clamp(studio.Index.Count / 120, 5, 8);

        int requestedK = k.HasValue ? Math.Clamp(k.Value, 2, Math.Min(12, Math.Max(2, studio.Index.Count))) : defaultK;
        var clusters = studio.GetOrComputeClusters(requestedK);
        var galaxyPoints = SemanticAnalytics.ProjectGalaxy(clusters);
        var profile = studio.GetProfileSnapshot();

        var clusterDtos = clusters.Select((c, idx) => new MovieClusterDto(
            ClusterId: idx,
            Label: c.Label,
            TopKeywords: c.TopKeywords,
            TopGenres: c.TopGenres,
            MemberCount: c.Members.Count,
            Cohesion: c.Cohesion,
            RepresentativeFilms: c.RepresentativeFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList())).ToList();

        var pointDtos = galaxyPoints.Select(p => new GalaxyPointDto(
            FilmId: p.Film.film_id,
            Title: p.Film.title,
            Rating: p.Film.rating,
            Length: p.Film.length,
            Categories: p.Film.Categories.ToList(),
            ClusterId: p.ClusterId,
            X: p.X,
            Y: p.Y)).ToList();

        return Ok(new ClusterGalaxyResponse(requestedK, clusterDtos, pointDtos));
    }

    [HttpGet("clusters/{clusterId:int}")]
    public ActionResult<ClusterDetailResponse> GetClusterDetail(
        int clusterId,
        [FromQuery] int? k = null,
        [FromQuery] int limit = 20)
    {
        int defaultK = studio.Index.Count < 40
            ? Math.Min(6, Math.Max(3, studio.Index.Count / 4))
            : Math.Clamp(studio.Index.Count / 120, 5, 8);

        int requestedK = k.HasValue ? Math.Clamp(k.Value, 2, Math.Min(12, Math.Max(2, studio.Index.Count))) : defaultK;
        var clusters = studio.GetOrComputeClusters(requestedK);

        if (clusterId < 0 || clusterId >= clusters.Count)
            return NotFound(new { message = $"Cluster #{clusterId} not found." });

        var cluster = clusters[clusterId];
        var profile = studio.GetProfileSnapshot();

        var members = cluster.Members
            .Select(m =>
            {
                float sim = VectorMath.Dot(m.NormalizedVector, cluster.Centroid);
                return new SearchResult
                {
                    Film = m.Film,
                    FinalScore = sim,
                    SemanticScore = sim,
                    Reason = $"Cluster cohesion match · Keywords: {string.Join(", ", cluster.TopKeywords.Take(3))}"
                };
            })
            .OrderByDescending(r => r.FinalScore)
            .Take(Math.Clamp(limit, 1, 100))
            .Select(r => r.ToDto(profile))
            .ToList();

        var clusterDto = new MovieClusterDto(
            ClusterId: clusterId,
            Label: cluster.Label,
            TopKeywords: cluster.TopKeywords,
            TopGenres: cluster.TopGenres,
            MemberCount: cluster.Members.Count,
            Cohesion: cluster.Cohesion,
            RepresentativeFilms: cluster.RepresentativeFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList());

        return Ok(new ClusterDetailResponse(clusterDto, members));
    }

    [HttpGet("plot-twins")]
    public ActionResult<PlotTwinsResponse> GetPlotTwins([FromQuery] int topK = 8)
    {
        var sw = Stopwatch.StartNew();
        var pairs = SemanticAnalytics.FindClosestPairs(studio.Index, Math.Clamp(topK, 1, 30));
        sw.Stop();

        var profile = studio.GetProfileSnapshot();
        long n = studio.Index.Count;
        long pairsScanned = n * (n - 1) / 2;

        return Ok(new PlotTwinsResponse(
            PairsScanned: pairsScanned,
            ElapsedMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            Pairs: pairs.Select(p => new DuplicatePairDto(
                ApiMapper.ToDto(p.FilmA, profile),
                ApiMapper.ToDto(p.FilmB, profile),
                p.Similarity)).ToList()));
    }

    [HttpPost("benchmark")]
    public ActionResult<SimdBenchmarkResponse> RunBenchmark([FromQuery] int iterations = 250)
    {
        int clamped = Math.Clamp(iterations, 10, 2000);
        var (qps, avgMs, scanned) = SemanticAnalytics.RunSimdBenchmark(studio.Index, clamped);

        return Ok(new SimdBenchmarkResponse(
            Iterations: clamped,
            VectorsScanned: scanned,
            AvgLatencyMs: Math.Round(avgMs, 4),
            QueriesPerSecond: Math.Round(qps, 1),
            QueryCacheHits: studio.Embedder.CacheHits,
            TotalQueries: studio.Embedder.TotalQueries));
    }

    [HttpPost("reembed")]
    public async Task<ActionResult<ReembedResponse>> ReembedCatalog(CancellationToken cancellationToken)
    {
        try
        {
            var result = await studio.ReembedCatalogAsync(cancellationToken);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
