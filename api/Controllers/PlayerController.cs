namespace WebApi.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Models.Players;
using WebApi.Services;

[ApiController]
[Route("[controller]")]
[EnableRateLimiting("read")]
public class PlayerController : ControllerBase
{
    private IPlayerService _playerService;

    public PlayerController(IPlayerService playerService)
    {
        _playerService = playerService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var players = await _playerService.GetAll();
        return Ok(players);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var player = await _playerService.GetById(id);
        return Ok(player);
    }

    [HttpPost]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Create(CreateRequest model)
    {
        var newPlayerId = await _playerService.Create(model);
        return Ok(new { PlayerId = newPlayerId });
    }

    [HttpPost("bulk")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> CreateMany(CreateManyRequest model)
    {
        var playerIds = await _playerService.CreateMany(model);
        return Ok(new { PlayerIds = playerIds });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Update(int id, UpdateRequest model)
    {
        await _playerService.Update(id, model);
        return Ok(new { message = "player updated" });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Delete(int id)
    {
        await _playerService.Delete(id);
        return Ok(new { message = "player deleted" });
    }

    [HttpDelete()]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> DeleteAll()
    {
        await _playerService.DeleteAll();
        return Ok(new { message = "player deleted" });
    }
}
