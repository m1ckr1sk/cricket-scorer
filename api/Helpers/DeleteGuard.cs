namespace WebApi.Helpers;

using Npgsql;

public static class DeleteGuard
{
    /// <summary>Explains why a record cannot be deleted when other records still refer to it.</summary>
    public static async Task Run(Func<Task> delete, string inUseMessage)
    {
        try
        {
            await delete();
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            throw new AppException(inUseMessage);
        }
    }
}
