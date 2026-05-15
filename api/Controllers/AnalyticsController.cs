namespace WebApi.Controllers;

using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

[ApiController]
[Route("[controller]")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analyticsService;

    public AnalyticsController(IAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    [HttpGet("players")]
    public async Task<IActionResult> GetPlayerStats()
    {
        var stats = await _analyticsService.GetPlayerStats();
        return Ok(stats);
    }
}
