using Microsoft.AspNetCore.Mvc;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class FilmsController(MovieStudioService studio) : ControllerBase
{
    [HttpGet]
    public ActionResult<FilmCatalogResponse> GetFilms(
        [FromQuery] string? query = null,
        [FromQuery] string? rating = null,
        [FromQuery] string? genre = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 24)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var profile = studio.GetProfileSnapshot();
        var allItems = studio.Index.Items;

        IEnumerable<Film> filtered = !string.IsNullOrWhiteSpace(query)
            ? studio.Index.FindFilmsByTitle(query, limit: Math.Max(100, allItems.Count)).Select(i => i.Film)
            : allItems.Select(i => i.Film).OrderBy(f => f.title, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(rating))
        {
            filtered = filtered.Where(f => string.Equals(f.rating, rating.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(genre))
        {
            string g = genre.Trim();
            filtered = filtered.Where(f =>
                f.Categories.Any(c => c.Contains(g, StringComparison.OrdinalIgnoreCase)));
        }

        var matched = filtered.ToList();
        var paged = matched
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(f => ApiMapper.ToDto(f, profile))
            .ToList();

        var availableRatings = allItems
            .Select(i => i.Film.rating)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r)
            .ToList();

        var availableGenres = allItems
            .SelectMany(i => i.Film.Categories)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g)
            .ToList();

        return Ok(new FilmCatalogResponse(
            Items: paged,
            TotalCount: matched.Count,
            Page: page,
            PageSize: pageSize,
            AvailableRatings: availableRatings,
            AvailableGenres: availableGenres));
    }

    [HttpGet("{id:int}")]
    public ActionResult<FilmDto> GetFilmById(int id)
    {
        if (!studio.Index.TryGetById(id, out var indexed))
            return NotFound(new { message = $"Film #{id} was not found in the indexed catalog." });

        var profile = studio.GetProfileSnapshot();
        return Ok(ApiMapper.ToDto(indexed.Film, profile));
    }

    [HttpGet("{id:int}/similar")]
    public ActionResult<IReadOnlyList<SearchResultDto>> GetSimilarFilms(int id, [FromQuery] int topK = 8)
    {
        if (!studio.Index.TryGetById(id, out _))
            return NotFound(new { message = $"Film #{id} was not found in the indexed catalog." });

        var profile = studio.GetProfileSnapshot();
        var results = studio.Index.FindSimilarToFilm(id, Math.Clamp(topK, 1, 25), findOpposite: false);
        return Ok(results.Select(r => r.ToDto(profile)).ToList());
    }

    [HttpGet("{id:int}/opposites")]
    public ActionResult<IReadOnlyList<SearchResultDto>> GetOppositeFilms(int id, [FromQuery] int topK = 6)
    {
        if (!studio.Index.TryGetById(id, out _))
            return NotFound(new { message = $"Film #{id} was not found in the indexed catalog." });

        var profile = studio.GetProfileSnapshot();
        var results = studio.Index.FindSimilarToFilm(id, Math.Clamp(topK, 1, 25), findOpposite: true);
        return Ok(results.Select(r => r.ToDto(profile)).ToList());
    }
}
