using Microsoft.AspNetCore.Mvc;
using VectorLLM.Models;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class FilmsController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpGet]
    public ActionResult<FilmCatalogResponse> GetFilms(
        [FromQuery] string? query = null,
        [FromQuery] string? rating = null,
        [FromQuery] string? genre = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 24)
    {
        var result = engine.BrowseCatalog(new CatalogQuery
        {
            Query = query,
            Rating = rating,
            Genre = genre,
            Page = page,
            PageSize = pageSize
        });

        var profile = engine.GetProfileSnapshot();
        return Ok(new FilmCatalogResponse(
            Items: result.Items.Select(f => ApiMapper.ToDto(f, profile)).ToList(),
            TotalCount: result.TotalCount,
            Page: result.Page,
            PageSize: result.PageSize,
            AvailableRatings: result.AvailableRatings,
            AvailableGenres: result.AvailableGenres));
    }

    [HttpGet("{id:int}")]
    public ActionResult<FilmDto> GetFilmById(int id)
    {
        var film = engine.GetFilmById(id);
        if (film is null)
            return NotFound(new { message = $"Film #{id} was not found in the indexed catalog." });

        return Ok(ApiMapper.ToDto(film, engine.GetProfileSnapshot()));
    }

    [HttpGet("{id:int}/similar")]
    public ActionResult<IReadOnlyList<SearchResultDto>> GetSimilarFilms(int id, [FromQuery] int topK = 8)
    {
        if (!engine.ContainsFilm(id))
            return NotFound(new { message = $"Film #{id} was not found in the indexed catalog." });

        var profile = engine.GetProfileSnapshot();
        var results = engine.FindSimilarFilms(id, topK);
        return Ok(results.Select(r => r.ToDto(profile)).ToList());
    }

    [HttpGet("{id:int}/opposites")]
    public ActionResult<IReadOnlyList<SearchResultDto>> GetOppositeFilms(int id, [FromQuery] int topK = 6)
    {
        if (!engine.ContainsFilm(id))
            return NotFound(new { message = $"Film #{id} was not found in the indexed catalog." });

        var profile = engine.GetProfileSnapshot();
        var results = engine.FindOppositeFilms(id, topK);
        return Ok(results.Select(r => r.ToDto(profile)).ToList());
    }
}
