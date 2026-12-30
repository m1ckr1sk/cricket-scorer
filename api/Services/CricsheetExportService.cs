namespace WebApi.Services;

using System.Text.Json;
using WebApi.Helpers;
using WebApi.Models.Matches;

public interface ICricsheetExportService
{
    /// <summary>The document a match was imported with, or one built from its deliveries if it is scored here.</summary>
    Task<CricsheetMatchDocument> GetCricsheet(int id);
}

internal class CricsheetExportService : ICricsheetExportService
{
    private readonly ILiveContextLoader _contextLoader;

    public CricsheetExportService(ILiveContextLoader contextLoader)
    {
        _contextLoader = contextLoader;
    }

    public async Task<CricsheetMatchDocument> GetCricsheet(int id)
    {
        var context = await _contextLoader.Load(id);

        if (context.Innings.Count > 0)
            return CricsheetExport.Build(context);

        if (string.IsNullOrWhiteSpace(context.Match.CricsheetJson))
            throw new KeyNotFoundException("cricsheet schema not found for match");

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(context.Match.CricsheetJson)
            ?? throw new AppException("stored cricsheet schema is invalid");

        // An innings that was started but had no balls bowled is not part of the match record.
        document.Innings.RemoveAll(innings => innings.Overs.Count == 0 && innings.Forfeited != true);

        return document;
    }
}
