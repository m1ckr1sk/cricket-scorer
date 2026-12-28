namespace WebApi.Helpers;

using WebApi.Models.Analytics;

/// <summary>Keeps the last player statistics until the data they were built from changes.</summary>
public sealed class PlayerStatsCache
{
    private sealed record Entry(string Version, PlayerAnalyticsResponse Stats);

    private readonly SemaphoreSlim _building = new(1, 1);
    private volatile Entry? _entry;

    public async Task<PlayerAnalyticsResponse> GetOrBuild(Func<Task<string>> getVersion, Func<Task<PlayerAnalyticsResponse>> build)
    {
        var version = await getVersion();
        if (_entry is { } current && current.Version == version)
            return current.Stats;

        // Everyone else waits for the first request instead of building the same statistics again.
        await _building.WaitAsync();
        try
        {
            // Read before building, so a change made during the build causes another one next time.
            version = await getVersion();
            if (_entry is { } latest && latest.Version == version)
                return latest.Stats;

            var stats = await build();
            _entry = new Entry(version, stats);
            return stats;
        }
        finally
        {
            _building.Release();
        }
    }
}
