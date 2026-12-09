using Microsoft.AspNetCore.Mvc;
using VectorLLM.Services;
using VectorLLM.Web.Models;

namespace VectorLLM.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ProfileController(IMovieStudioEngine engine) : ControllerBase
{
    [HttpGet]
    public ActionResult<ProfileResponse> GetProfile()
    {
        var profile = engine.GetProfileSnapshot();
        var resolved = engine.GetResolvedProfile();

        return Ok(new ProfileResponse(
            LikedFilms: resolved.LikedFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList(),
            DislikedFilms: resolved.DislikedFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList(),
            WatchlistFilms: resolved.WatchlistFilms.Select(f => ApiMapper.ToDto(f, profile)).ToList(),
            SearchHistory: resolved.SearchHistory,
            LastUpdatedUtc: resolved.LastUpdatedUtc));
    }

    [HttpPost("likes/{filmId:int}/toggle")]
    public ActionResult<ProfileToggleResponse> ToggleLike(int filmId)
    {
        if (!engine.ContainsFilm(filmId))
            return NotFound(new { message = $"Film #{filmId} was not found." });

        var res = engine.ToggleLike(filmId);
        return Ok(new ProfileToggleResponse(res.FilmId, res.Action, res.IsActive, res.IsLiked, res.IsDisliked, res.IsWatchlisted));
    }

    [HttpPost("dislikes/{filmId:int}/toggle")]
    public ActionResult<ProfileToggleResponse> ToggleDislike(int filmId)
    {
        if (!engine.ContainsFilm(filmId))
            return NotFound(new { message = $"Film #{filmId} was not found." });

        var res = engine.ToggleDislike(filmId);
        return Ok(new ProfileToggleResponse(res.FilmId, res.Action, res.IsActive, res.IsLiked, res.IsDisliked, res.IsWatchlisted));
    }

    [HttpPost("watchlist/{filmId:int}/toggle")]
    public ActionResult<ProfileToggleResponse> ToggleWatchlist(int filmId)
    {
        if (!engine.ContainsFilm(filmId))
            return NotFound(new { message = $"Film #{filmId} was not found." });

        var res = engine.ToggleWatchlist(filmId);
        return Ok(new ProfileToggleResponse(res.FilmId, res.Action, res.IsActive, res.IsLiked, res.IsDisliked, res.IsWatchlisted));
    }

    [HttpGet("watchlist/export")]
    public IActionResult ExportWatchlist([FromQuery] string format = "markdown")
    {
        if (engine.GetProfileSnapshot().WatchlistFilmIds.Count == 0)
            return BadRequest(new { message = "Your watchlist is empty." });

        var export = engine.ExportWatchlist(format);
        return File(export.Content, export.ContentType, export.FileName);
    }
}
