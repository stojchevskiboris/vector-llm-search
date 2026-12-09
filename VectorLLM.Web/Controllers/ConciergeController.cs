using Microsoft.AspNetCore.Mvc;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ConciergeController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<ConciergeStatusResponse> GetStatus()
    {
        var status = engine.GetConciergeStatus();
        return Ok(new ConciergeStatusResponse(
            status.ActiveProviderDescription,
            status.HasExternalLlm,
            status.ActiveSessionCount));
    }

    [HttpPost("chat")]
    public async Task<ActionResult<ConciergeChatResponse>> Chat([FromBody] ConciergeChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Message cannot be empty." });

        string sessionId = string.IsNullOrWhiteSpace(request.SessionId)
            ? "default"
            : request.SessionId.Trim();

        var turn = await engine.SendConciergeMessageAsync(sessionId, request.Message);
        var profile = engine.GetProfileSnapshot();

        return Ok(new ConciergeChatResponse(
            SessionId: sessionId,
            AssistantReply: turn.AssistantReply,
            GroundedFilms: turn.GroundedFilms.Select(r => r.ToDto(profile)).ToList(),
            UsedExternalLlm: turn.UsedExternalLlm,
            ModeLabel: turn.ModeLabel,
            ActiveSteeringNotes: turn.ActiveSteeringNotes));
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset([FromBody] ConciergeResetRequest? request = null)
    {
        await engine.ResetConciergeSessionAsync(request?.SessionId ?? "default");
        return Ok(new { message = "Conversation memory and vector context reset." });
    }
}
