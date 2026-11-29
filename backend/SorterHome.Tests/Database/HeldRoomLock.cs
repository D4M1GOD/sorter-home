using Npgsql;

namespace SorterHome.Tests.Database;

/// <summary>
/// Holds the lock of a room row from another connection, as a request that is still running
/// would: a transaction with SELECT ... FOR UPDATE. A test starts a request, waits until the
/// database shows it waiting for this lock, changes the data in this same transaction if it wants,
/// and releases the lock. Nothing depends on a fixed sleep: the waits poll the database, with a
/// generous timeout only to fail instead of hanging.
/// </summary>
internal sealed class HeldRoomLock : IAsyncDisposable
{
    /// <summary>Only to fail instead of hanging: the waits normally end in milliseconds.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly string connectionString;
    private readonly NpgsqlConnection connection;
    private readonly NpgsqlTransaction transaction;

    private HeldRoomLock(string connectionString, NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        // Kept apart: after opening, NpgsqlConnection.ConnectionString no longer has the password.
        this.connectionString = connectionString;
        this.connection = connection;
        this.transaction = transaction;
    }

    public static async Task<HeldRoomLock> TakeAsync(string connectionString, Guid roomId)
    {
        var token = TestContext.Current.CancellationToken;
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        var transaction = await connection.BeginTransactionAsync(token);
        var held = new HeldRoomLock(connectionString, connection, transaction);
        await held.ExecuteAsync($"SELECT 1 FROM rooms WHERE id = '{roomId}' FOR UPDATE");
        return held;
    }

    /// <summary>Runs SQL inside the transaction that holds the lock.</summary>
    public async Task ExecuteAsync(string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Waits until another connection of the same database is waiting for a lock, which is the
    /// request blocked by this one. Fails after <see cref="Timeout"/>.
    /// </summary>
    public async Task WaitUntilSomeoneWaitsAsync(Task request)
    {
        var token = TestContext.Current.CancellationToken;
        await using var observer = new NpgsqlConnection(connectionString);
        await observer.OpenAsync(token);
        await using var command = new NpgsqlCommand(
            """
            SELECT count(*) FROM pg_stat_activity
            WHERE datname = current_database() AND wait_event_type = 'Lock' AND pid <> @holder
            """,
            observer);
        command.Parameters.AddWithValue("holder", connection.ProcessID);
        var deadline = DateTime.UtcNow + Timeout;
        while ((long)(await command.ExecuteScalarAsync(token))! == 0)
        {
            if (request.IsCompleted)
            {
                await request;
                throw new InvalidOperationException("The request finished without waiting for the lock.");
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("No connection started waiting for the room lock.");
            }

            await Task.Delay(20, token);
        }
    }

    /// <summary>Commits what was done in the transaction, and so releases the lock.</summary>
    public Task ReleaseAsync() => transaction.CommitAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        await connection.DisposeAsync();
    }
}
