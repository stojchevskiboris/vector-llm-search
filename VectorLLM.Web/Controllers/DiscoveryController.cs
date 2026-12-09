using Microsoft.AspNetCore.Mvc;
using VectorLLM.Models;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DiscoveryController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpPost("vector-algebra")]
    public async Task<ActionResult<VectorAlgebraResponse>> SolveVectorAlgebra([FromBody] VectorAlgebraRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Equation) && (request.Terms is null || request.Terms.Count == 0))
            return BadRequest(new { message = "Provide either an 'equation' string or structured 'terms'." });

        var filter = request.Filter?.ToModel(request.TopK);
        var execution = request.Terms is { Count: > 0 }
            ? await engine.SolveVectorAlgebraTermsAsync(
                request.Terms.Select(t => new AlgebraOperandInput { Query = t.Query, FilmId = t.FilmId, Weight = t.Weight }).ToList(),
                request.TopK,
                filter)
            : await engine.SolveVectorAlgebraEquationAsync(request.Equation!, request.TopK, filter);

        if (execution.Operands.Count == 0)
            return BadRequest(new { message = "Could not parse any valid vector operands from the request." });

        var profile = engine.GetProfileSnapshot();
        return Ok(new VectorAlgebraResponse(
            EquationSummary: execution.EquationSummary,
            Operands: execution.Operands.Select(o => new ResolvedOperandDto(o.Label, o.Weight, o.IsFilm, o.SourceFilmId)).ToList(),
            Results: execution.Results.Select(r => r.ToDto(profile)).ToList()));
    }

    [HttpPost("group-blend")]
    public async Task<ActionResult<GroupBlendResponse>> BlendGroup([FromBody] GroupBlendRequest request)
    {
        if (request.Participants is null || request.Participants.Count < 2)
            return BadRequest(new { message = "At least 2 participants are required for Group Movie Night blending." });

        var specs = request.Participants
            .Select(p => new GroupParticipantSpec { Name = p.Name, Preference = p.Preference, FilmId = p.FilmId })
            .ToList();

        var result = await engine.BlendGroupAsync(specs, request.TopK, request.Filter?.ToModel(request.TopK));
        if (result.Participants.Count < 2)
            return BadRequest(new { message = "At least 2 valid participants with names and preferences are required." });

        var profile = engine.GetProfileSnapshot();
        return Ok(new GroupBlendResponse(
            Participants: result.Participants,
            Picks: result.Picks.Select(g => new GroupMatchDto(
                Film: ApiMapper.ToDto(g.Film, profile),
                FairnessScore: g.FairnessScore,
                AverageScore: g.AverageScore,
                MinParticipantScore: g.MinParticipantScore,
                ParticipantScores: g.ParticipantScores
                    .Select(ps => new ParticipantScoreDto(ps.Participant, ps.Score))
                    .ToList())).ToList()));
    }

    [HttpPost("semantic-bridge")]
    public ActionResult<SemanticBridgeResponse> BuildSemanticBridge([FromBody] SemanticBridgeRequest request)
    {
        var result = engine.BuildSemanticBridge(request.StartFilmId, request.EndFilmId, request.IntermediateSteps);
        if (result is null)
            return NotFound(new { message = $"Could not locate start film #{request.StartFilmId} or destination film #{request.EndFilmId}." });

        var profile = engine.GetProfileSnapshot();
        return Ok(new SemanticBridgeResponse(
            StartFilm: ApiMapper.ToDto(result.StartFilm, profile),
            EndFilm: ApiMapper.ToDto(result.EndFilm, profile),
            Steps: result.Steps.Select(s => new BridgeStepDto(
                StepIndex: s.StepIndex,
                Film: ApiMapper.ToDto(s.Film, profile),
                SimilarityToPrevious: s.SimilarityToPrevious,
                ProgressT: s.ProgressT,
                IsEndpoint: s.IsEndpoint)).ToList()));
    }
}
