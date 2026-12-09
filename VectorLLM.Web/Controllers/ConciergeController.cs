using Microsoft.AspNetCore.Mvc;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ConciergeController(MovieStudioService studio) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<ConciergeStatusResponse> GetStatus()
    {
        return Ok(studio.GetConciergeStatus());
    }

    [HttpPost("chat")]
    public async Task<ActionResult<ConciergeChatResponse>> Chat([FromBody] ConciergeChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Message cannot be empty." });

        string sessionId = string.IsNullOrWhiteSpace(request.SessionId)
            ? "default"
            : request.SessionId.Trim();

        var response = await studio.SendConciergeMessageAsync(sessionId, request.Message);
        return Ok(response);
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset([FromBody] ConciergeResetRequest? request = null)
    {
        await studio.ResetConciergeSessionAsync(request?.SessionId);
        return Ok(new { message = "Conversation memory and vector context reset." });
    }
}
