using Microsoft.AspNetCore.Mvc;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class SearchController(MovieStudioService studio) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<SearchResponse>> Search([FromBody] SearchRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return BadRequest(new { message = "Query cannot be empty." });

        var response = await studio.SearchAsync(request);
        return Ok(response);
    }

    [HttpPost("parse")]
    public ActionResult<ParsedQueryResponse> ParseQuery([FromBody] SearchRequest request)
    {
        var parsed = studio.ParseQuery(request.Query ?? string.Empty, request.Filter);
        return Ok(parsed);
    }

    [HttpPost("export")]
    public IActionResult ExportResults([FromBody] ExportFilmsRequest request)
    {
        if (request.FilmIds is null || request.FilmIds.Count == 0)
            return BadRequest(new { message = "At least one filmId is required for export." });

        var films = new List<Film>();
        foreach (int id in request.FilmIds)
        {
            if (studio.Index.TryGetById(id, out var indexed))
                films.Add(indexed.Film);
        }

        if (films.Count == 0)
            return NotFound(new { message = "None of the requested film IDs were found." });

        string title = string.IsNullOrWhiteSpace(request.Title) ? "AI Movie Search Results" : request.Title.Trim();
        var (bytes, contentType, fileName) = studio.BuildExportFile(title, films, request.Format, "search-results");
        return File(bytes, contentType, fileName);
    }
}
