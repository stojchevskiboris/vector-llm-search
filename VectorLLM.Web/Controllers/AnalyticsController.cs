using Microsoft.AspNetCore.Mvc;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AnalyticsController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<EngineStatusResponse> GetStatus()
    {
        var s = engine.GetEngineStats();
        return Ok(new EngineStatusResponse(
            IsReady: s.IsReady,
            IsDemoMode: s.IsDemoMode,
            ModeDescription: s.ModeDescription,
            FilmCount: s.FilmCount,
            VectorDimensions: s.VectorDimensions,
            VectorMemoryKb: s.VectorMemoryKb,
            QueryCacheCount: s.QueryCacheCount,
            QueryCacheHits: s.QueryCacheHits,
            TotalQueries: s.TotalQueries,
            ConciergeProvider: s.ConciergeProvider,
            HasExternalLlm: s.HasExternalLlm,
            LikedCount: s.LikedCount,
            DislikedCount: s.DislikedCount,
            WatchlistCount: s.WatchlistCount,
            SearchHistoryCount: s.SearchHistoryCount,
            EnrichmentStats: s.EnrichmentStats,
            RuntimeStats: s.RuntimeStats is null
                ? null
                : new RuntimeStatsDto(s.RuntimeStats.AverageMinutes, s.RuntimeStats.ShortestMinutes, s.RuntimeStats.LongestMinutes),
            RatingDistribution: s.RatingDistribution.Select(b => new DistributionBucketDto(b.Label, b.Count)).ToList(),
            GenreDistribution: s.GenreDistribution.Select(b => new DistributionBucketDto(b.Label, b.Count)).ToList()));
    }

    [HttpGet("clusters")]
    public ActionResult<ClusterGalaxyResponse> GetClustersAndGalaxy([FromQuery] int? k = null)
    {
        var snapshot = engine.GetClustersAndGalaxy(k);
        var profile = engine.GetProfileSnapshot();

        var clusterDtos = snapshot.Clusters.Select((c, idx) => new MovieClusterDto(
            ClusterId: idx,
            Label: c.Label,
            TopKeywords: c.TopKeywords,
            TopGenres: c.TopGenres,
            MemberCount: c.Members.Count,
            Cohesion: c.Cohesion,
            RepresentativeFilms: c.RepresentativeFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList())).ToList();

        var pointDtos = snapshot.GalaxyPoints.Select(p => new GalaxyPointDto(
            FilmId: p.Film.film_id,
            Title: p.Film.title,
            Rating: p.Film.rating,
            Length: p.Film.length,
            Categories: p.Film.Categories.ToList(),
            ClusterId: p.ClusterId,
            X: p.X,
            Y: p.Y)).ToList();

        return Ok(new ClusterGalaxyResponse(snapshot.RequestedK, clusterDtos, pointDtos));
    }

    [HttpGet("clusters/{clusterId:int}")]
    public ActionResult<ClusterDetailResponse> GetClusterDetail(
        int clusterId,
        [FromQuery] int? k = null,
        [FromQuery] int limit = 20)
    {
        var detail = engine.GetClusterMembers(clusterId, k, limit);
        if (detail is null)
            return NotFound(new { message = $"Cluster #{clusterId} not found." });

        var profile = engine.GetProfileSnapshot();
        var clusterDto = new MovieClusterDto(
            ClusterId: detail.ClusterId,
            Label: detail.Cluster.Label,
            TopKeywords: detail.Cluster.TopKeywords,
            TopGenres: detail.Cluster.TopGenres,
            MemberCount: detail.Cluster.Members.Count,
            Cohesion: detail.Cluster.Cohesion,
            RepresentativeFilms: detail.Cluster.RepresentativeFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList());

        return Ok(new ClusterDetailResponse(
            clusterDto,
            detail.Members.Select(r => r.ToDto(profile)).ToList()));
    }

    [HttpGet("plot-twins")]
    public ActionResult<PlotTwinsResponse> GetPlotTwins([FromQuery] int topK = 8)
    {
        var twins = engine.FindPlotTwins(topK);
        var profile = engine.GetProfileSnapshot();

        return Ok(new PlotTwinsResponse(
            PairsScanned: twins.PairsScanned,
            ElapsedMs: twins.ElapsedMs,
            Pairs: twins.Pairs.Select(p => new DuplicatePairDto(
                ApiMapper.ToDto(p.FilmA, profile),
                ApiMapper.ToDto(p.FilmB, profile),
                p.Similarity)).ToList()));
    }

    [HttpPost("benchmark")]
    public ActionResult<SimdBenchmarkResponse> RunBenchmark([FromQuery] int iterations = 250)
    {
        var bench = engine.RunSimdBenchmark(iterations);
        return Ok(new SimdBenchmarkResponse(
            Iterations: bench.Iterations,
            VectorsScanned: bench.VectorsScanned,
            AvgLatencyMs: bench.AvgLatencyMs,
            QueriesPerSecond: bench.QueriesPerSecond,
            QueryCacheHits: bench.QueryCacheHits,
            TotalQueries: bench.TotalQueries));
    }

    [HttpPost("reembed")]
    public async Task<ActionResult<ReembedResponse>> ReembedCatalog(CancellationToken cancellationToken)
    {
        try
        {
            var res = await engine.ReembedCatalogAsync(cancellationToken: cancellationToken);
            return Ok(new ReembedResponse(res.UpdatedCount, res.TotalIndexed, res.ElapsedMs, res.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
