using Microsoft.AspNetCore.Mvc;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class RecommendationsController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpGet]
    public ActionResult<RecommendationsResponse> GetRecommendations(
        [FromQuery] int topK = 8,
        [FromQuery] bool serendipity = false)
    {
        var profile = engine.GetProfileSnapshot();
        var recs = engine.GetRecommendations(topK, serendipity);

        return Ok(new RecommendationsResponse(
            SerendipityMode: serendipity,
            LikedCount: profile.LikedFilmIds.Count,
            DislikedCount: profile.DislikedFilmIds.Count,
            Items: recs.Select(r => new RecommendationDto(
                Film: ApiMapper.ToDto(r.Film, profile),
                TasteScore: r.TasteScore,
                IsSerendipityPick: r.IsSerendipityPick,
                InfluencedBy: r.InfluencedBy
                    .Select(i => new TasteInfluencerDto(i.LikedTitle, i.Similarity))
                    .ToList())).ToList()));
    }
}
