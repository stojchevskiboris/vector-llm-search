using Microsoft.AspNetCore.Mvc;
using VectorLLM.AI;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class RecommendationsController(MovieStudioService studio) : ControllerBase
{
    [HttpGet]
    public ActionResult<RecommendationsResponse> GetRecommendations(
        [FromQuery] int topK = 8,
        [FromQuery] bool serendipity = false)
    {
        var profile = studio.GetProfileSnapshot();
        var recs = SemanticAnalytics.RecommendForUser(
            studio.Index,
            profile,
            topK: Math.Clamp(topK, 1, 25),
            serendipityMode: serendipity);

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
