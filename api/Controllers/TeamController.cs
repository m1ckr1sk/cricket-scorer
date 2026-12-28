namespace WebApi.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Models.Teams;
using WebApi.Services;

[ApiController]
[Route("[controller]")]
[EnableRateLimiting("read")]
public class TeamController : ControllerBase
{
    private ITeamService _teamService;

    public TeamController(ITeamService teamService)
    {
        _teamService = teamService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var teams = await _teamService.GetAll();
        return Ok(teams);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var team = await _teamService.GetById(id);
        return Ok(team);
    }

    [HttpPost]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Create(CreateRequest model)
    {
        var newTeamhId = await _teamService.Create(model);
        return Ok(new { TeamId = newTeamhId });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Update(int id, UpdateRequest model)
    {
        await _teamService.Update(id, model);
        return Ok(new { message = "Team updated" });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Delete(int id)
    {
        await _teamService.Delete(id);
        return Ok(new { message = "Team deleted" });
    }

    [HttpDelete]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> DeleteAll()
    {
        await _teamService.DeleteAll();
        return Ok(new { message = "all teams deleted" });
    }
}
