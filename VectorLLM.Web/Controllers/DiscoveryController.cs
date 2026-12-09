using Microsoft.AspNetCore.Mvc;
using VectorLLM.AI;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DiscoveryController(MovieStudioService studio) : ControllerBase
{
    [HttpPost("vector-algebra")]
    public async Task<ActionResult<VectorAlgebraResponse>> SolveVectorAlgebra([FromBody] VectorAlgebraRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Equation) && (request.Terms is null || request.Terms.Count == 0))
            return BadRequest(new { message = "Provide either an 'equation' string or structured 'terms'." });

        var response = await studio.SolveVectorAlgebraAsync(request);
        if (response.Operands.Count == 0)
            return BadRequest(new { message = "Could not parse any valid vector operands from the request." });

        return Ok(response);
    }

    [HttpPost("group-blend")]
    public async Task<ActionResult<GroupBlendResponse>> BlendGroup([FromBody] GroupBlendRequest request)
    {
        if (request.Participants is null || request.Participants.Count < 2)
            return BadRequest(new { message = "At least 2 participants are required for Group Movie Night blending." });

        var response = await studio.BlendGroupAsync(request);
        if (response.Participants.Count < 2)
            return BadRequest(new { message = "At least 2 valid participants with names and preferences are required." });

        return Ok(response);
    }

    [HttpPost("semantic-bridge")]
    public ActionResult<SemanticBridgeResponse> BuildSemanticBridge([FromBody] SemanticBridgeRequest request)
    {
        if (!studio.Index.TryGetById(request.StartFilmId, out var start))
            return NotFound(new { message = $"Start film #{request.StartFilmId} not found." });

        if (!studio.Index.TryGetById(request.EndFilmId, out var end))
            return NotFound(new { message = $"Destination film #{request.EndFilmId} not found." });

        int steps = Math.Clamp(request.IntermediateSteps, 1, 8);
        var path = SemanticAnalytics.BuildSemanticBridge(studio.Index, request.StartFilmId, request.EndFilmId, steps);
        var profile = studio.GetProfileSnapshot();

        return Ok(new SemanticBridgeResponse(
            StartFilm: ApiMapper.ToDto(start.Film, profile),
            EndFilm: ApiMapper.ToDto(end.Film, profile),
            Steps: path.Select(s => new BridgeStepDto(
                StepIndex: s.StepIndex,
                Film: ApiMapper.ToDto(s.Film, profile),
                SimilarityToPrevious: s.SimilarityToPrevious,
                ProgressT: s.ProgressT,
                IsEndpoint: s.IsEndpoint)).ToList()));
    }
}
