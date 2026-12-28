namespace WebApi.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Models.Clubs;
using WebApi.Services;

[ApiController]
[Route("[controller]")]
[EnableRateLimiting("read")]
public class ClubController : ControllerBase
{
    private readonly IClubService _clubService;

    public ClubController(IClubService clubService)
    {
        _clubService = clubService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var clubs = await _clubService.GetAll();
        return Ok(clubs);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var club = await _clubService.GetById(id);
        return Ok(club);
    }

    [HttpPost]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Create(CreateRequest model)
    {
        var newClubId = await _clubService.Create(model);
        return Ok(new { ClubId = newClubId });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "admin,scorer")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Update(int id, UpdateRequest model)
    {
        await _clubService.Update(id, model);
        return Ok(new { message = "club updated" });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> Delete(int id)
    {
        await _clubService.Delete(id);
        return Ok(new { message = "club deleted" });
    }

    [HttpDelete]
    [Authorize(Roles = "admin")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> DeleteAll()
    {
        await _clubService.DeleteAll();
        return Ok(new { message = "all clubs deleted" });
    }
}
