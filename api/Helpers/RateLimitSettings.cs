namespace WebApi.Helpers;

public class RateLimitSettings
{
    public int AnonymousWritePermitLimit { get; set; } = 10;
    public int AnonymousWriteWindowSeconds { get; set; } = 60;
    public int FailedLoginPermitLimit { get; set; } = 10;
    public int FailedLoginWindowSeconds { get; set; } = 900;
    public int AuthenticatedReadPermitLimit { get; set; } = 120;
    public int AuthenticatedReadWindowSeconds { get; set; } = 60;
    public int AuthenticatedWritePermitLimit { get; set; } = 30;
    public int AuthenticatedWriteWindowSeconds { get; set; } = 60;
}
