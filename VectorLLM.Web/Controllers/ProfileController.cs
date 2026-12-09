using Microsoft.AspNetCore.Mvc;
using VectorLLM.Web.Models;
using VectorLLM.Web.Services;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ProfileController(MovieStudioService studio) : ControllerBase
{
    [HttpGet]
    public ActionResult<ProfileResponse> GetProfile()
    {
        var profile = studio.GetProfileSnapshot();

        List<FilmDto> Resolve(IEnumerable<int> ids)
        {
            var list = new List<FilmDto>();
            foreach (int id in ids)
            {
                if (studio.Index.TryGetById(id, out var item))
                    list.Add(ApiMapper.ToDto(item.Film, profile));
            }
            return list;
        }

        return Ok(new ProfileResponse(
            LikedFilms: Resolve(profile.LikedFilmIds),
            DislikedFilms: Resolve(profile.DislikedFilmIds),
            WatchlistFilms: Resolve(profile.WatchlistFilmIds),
            SearchHistory: profile.SearchHistory,
            LastUpdatedUtc: profile.LastUpdatedUtc));
    }

    [HttpPost("likes/{filmId:int}/toggle")]
    public ActionResult<ProfileToggleResponse> ToggleLike(int filmId)
    {
        if (!studio.Index.TryGetById(filmId, out _))
            return NotFound(new { message = $"Film #{filmId} was not found." });

        return Ok(studio.ToggleLike(filmId));
    }

    [HttpPost("dislikes/{filmId:int}/toggle")]
    public ActionResult<ProfileToggleResponse> ToggleDislike(int filmId)
    {
        if (!studio.Index.TryGetById(filmId, out _))
            return NotFound(new { message = $"Film #{filmId} was not found." });

        return Ok(studio.ToggleDislike(filmId));
    }

    [HttpPost("watchlist/{filmId:int}/toggle")]
    public ActionResult<ProfileToggleResponse> ToggleWatchlist(int filmId)
    {
        if (!studio.Index.TryGetById(filmId, out _))
            return NotFound(new { message = $"Film #{filmId} was not found." });

        return Ok(studio.ToggleWatchlist(filmId));
    }

    [HttpGet("watchlist/export")]
    public IActionResult ExportWatchlist([FromQuery] string format = "markdown")
    {
        var profile = studio.GetProfileSnapshot();
        var films = profile.WatchlistFilmIds
            .Select(id => studio.Index.TryGetById(id, out var item) ? item.Film : null)
            .Where(f => f is not null)
            .Cast<Film>()
            .ToList();

        if (films.Count == 0)
            return BadRequest(new { message = "Your watchlist is empty." });

        var (bytes, contentType, fileName) = studio.BuildExportFile("My AI Movie Watchlist", films, format, "watchlist-export");
        return File(bytes, contentType, fileName);
    }
}
