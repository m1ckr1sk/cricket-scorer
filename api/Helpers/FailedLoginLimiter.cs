namespace WebApi.Helpers;

using Microsoft.Extensions.Options;

/// <summary>
/// Limits failed logins per account, whatever address they come from. Counts are kept in memory,
/// which is enough while the API runs as a single replica.
/// </summary>
public class FailedLoginLimiter
{
    private readonly Dictionary<string, (int Count, DateTimeOffset ExpiresAt)> _attempts = new(StringComparer.Ordinal);
    private readonly object _lock = new();
    private readonly int _limit;
    private readonly TimeSpan _window;
    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _nextCleanup;

    public FailedLoginLimiter(IOptions<RateLimitSettings> settings, TimeProvider? timeProvider = null)
    {
        _limit = settings.Value.FailedLoginPermitLimit;
        _window = TimeSpan.FromSeconds(settings.Value.FailedLoginWindowSeconds);
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Counts the attempt as failed until <see cref="Reset"/> is called, so attempts made at the
    /// same time cannot get past the limit.
    /// </summary>
    public bool TryStartAttempt(string username)
    {
        lock (_lock)
        {
            var now = _timeProvider.GetUtcNow();
            RemoveExpired(now);

            if (!_attempts.TryGetValue(username, out var entry) || entry.ExpiresAt <= now)
                entry = (0, now + _window);

            if (entry.Count >= _limit)
                return false;

            _attempts[username] = (entry.Count + 1, entry.ExpiresAt);
            return true;
        }
    }

    public void Reset(string username)
    {
        lock (_lock)
            _attempts.Remove(username);
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        if (now < _nextCleanup)
            return;

        foreach (var username in _attempts.Where(entry => entry.Value.ExpiresAt <= now).Select(entry => entry.Key).ToList())
            _attempts.Remove(username);

        _nextCleanup = now + _window;
    }
}
