namespace WebApi.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Models.Matches;
using WebApi.Services;

[ApiController]
[Route("[controller]")]
[EnableRateLimiting("read")]
public class MatchController : ControllerBase
{
    /// <summary>Also set in the web server (nginx.conf) and on the match setup page (helpers.ts).</summary>
    private const int MaxCricsheetBytes = 5 * 1024 * 1024;

    private IMatchService _matchService;

    public MatchController(IMatchService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var matches = await _matchService.GetAll();
        return Ok(matches);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var match = await _matchService.GetById(id);
        return Ok(match);
    }

    [HttpPost]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Create(CreateRequest model)
    {
        var newMatchId = await _matchService.Create(model);
        return Ok(new { MatchId = newMatchId });
    }

    [HttpPost("cricsheet")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    [RequestSizeLimit(MaxCricsheetBytes)]
    public async Task<IActionResult> CreateCricsheet(CricsheetMatchDocument model)
    {
        var newMatchId = await _matchService.CreateCricsheet(model);
        return Ok(new { MatchId = newMatchId });
    }

    [HttpPost("setup")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> CreateSetup(SetupRequest model)
    {
        var setup = await _matchService.CreateSetup(model);
        return Ok(setup);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Update(int id, UpdateRequest model)
    {
        await _matchService.Update(id, model);
        return Ok(new { message = "match updated" });
    }

    [HttpPut("{id}/cricsheet")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    [RequestSizeLimit(MaxCricsheetBytes)]
    public async Task<IActionResult> UpdateCricsheet(int id, CricsheetMatchDocument model)
    {
        var document = await _matchService.UpdateCricsheet(id, model);
        return Ok(document);
    }

    [HttpPut("{id}/setup")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> UpdateSetup(int id, SetupRequest model)
    {
        var setup = await _matchService.UpdateSetup(id, model);
        return Ok(setup);
    }

    [HttpGet("{id}/setup")]
    public async Task<IActionResult> GetSetup(int id)
    {
        var setup = await _matchService.GetSetup(id);
        return Ok(setup);
    }

    [HttpGet("{id}/cricsheet")]
    public async Task<IActionResult> GetCricsheet(int id)
    {
        var document = await _matchService.GetCricsheet(id);
        return Ok(document);
    }

    [HttpGet("{id}/live")]
    public async Task<IActionResult> GetLive(int id)
    {
        var liveState = await _matchService.GetLive(id);
        return Ok(liveState);
    }

    [HttpGet("{id}/summary")]
    public async Task<IActionResult> GetSummary(int id)
    {
        var summary = await _matchService.GetSummary(id);
        return Ok(summary);
    }

    [HttpPost("{id}/live/innings")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> StartInnings(int id, StartLiveInningsRequest model)
    {
        var liveState = await _matchService.StartInnings(id, model);
        return Ok(liveState);
    }

    [HttpPost("{id}/live/delivery")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> RecordDelivery(int id, RecordDeliveryRequest model)
    {
        var liveState = await _matchService.RecordDelivery(id, model);
        return Ok(liveState);
    }

    [HttpPost("{id}/live/strike")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> UpdateStriker(int id, UpdateStrikerRequest model)
    {
        var liveState = await _matchService.UpdateStriker(id, model);
        return Ok(liveState);
    }

    [HttpPost("{id}/live/control")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> UpdateMatchControl(int id, MatchControlRequest model)
    {
        var liveState = await _matchService.UpdateMatchControl(id, model);
        return Ok(liveState);
    }

    [HttpPost("{id}/live/undo")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> UndoLastDelivery(
        int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UndoRequest? model = null)
    {
        var liveState = await _matchService.UndoLastDelivery(id, model);
        return Ok(liveState);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Delete(int id)
    {
        await _matchService.Delete(id);
        return Ok(new { message = "match deleted" });
    }

    [HttpDelete]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> DeleteAll()
    {
        await _matchService.DeleteAll();
        return Ok(new { message = "all matches deleted" });
    }
}
