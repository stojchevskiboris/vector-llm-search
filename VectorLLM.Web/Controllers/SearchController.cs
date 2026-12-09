using Microsoft.AspNetCore.Mvc;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class SearchController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<SearchResponse>> Search([FromBody] SearchRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return BadRequest(new { message = "Query cannot be empty." });

        var filter = request.Filter.ToModel(engine.AiSettings.DefaultTopK);
        var execution = await engine.SearchAsync(request.Query, filter, request.RecordHistory);
        var profile = engine.GetProfileSnapshot();

        return Ok(new SearchResponse(
            OriginalQuery: execution.ParsedQuery.OriginalQuery,
            CleanSemanticQuery: execution.ParsedQuery.CleanSemanticQuery,
            EffectiveFilter: execution.ParsedQuery.EffectiveFilter.ToDto(),
            ExtractedHints: execution.ParsedQuery.ExtractedHints,
            ElapsedMs: execution.ElapsedMs,
            Results: execution.Results.Select(r => r.ToDto(profile)).ToList()));
    }

    [HttpPost("parse")]
    public ActionResult<ParsedQueryResponse> ParseQuery([FromBody] SearchRequest request)
    {
        var parsed = engine.ParseQuery(request.Query ?? string.Empty, request.Filter.ToModel(engine.AiSettings.DefaultTopK));
        return Ok(new ParsedQueryResponse(
            parsed.OriginalQuery,
            parsed.CleanSemanticQuery,
            parsed.EffectiveFilter.ToDto(),
            parsed.ExtractedHints));
    }

    [HttpPost("export")]
    public IActionResult ExportResults([FromBody] ExportFilmsRequest request)
    {
        if (request.FilmIds is null || request.FilmIds.Count == 0)
            return BadRequest(new { message = "At least one filmId is required for export." });

        string title = string.IsNullOrWhiteSpace(request.Title) ? "AI Movie Search Results" : request.Title.Trim();
        var export = engine.ExportFilms(title, request.FilmIds, request.Format, "search-results");
        if (export.Content.Length == 0)
            return NotFound(new { message = "None of the requested film IDs were found." });

        return File(export.Content, export.ContentType, export.FileName);
    }
}
