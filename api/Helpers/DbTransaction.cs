namespace WebApi.Helpers;

using System.Transactions;

/// <summary>Runs repository calls so that all of them are saved, or none.</summary>
internal static class DbTransaction
{
    /// <remarks>
    /// Connections opened inside join the transaction by themselves. They must be used one at a time,
    /// because PostgreSQL keeps a transaction on a single connection.
    /// </remarks>
    public static async Task<T> Run<T>(Func<Task<T>> action)
    {
        using var scope = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
            TransactionScopeAsyncFlowOption.Enabled);

        var result = await action();
        scope.Complete();
        return result;
    }
}
