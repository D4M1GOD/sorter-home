using Microsoft.EntityFrameworkCore;
using SorterHome.Infrastructure.Database;

namespace SorterHome.Infrastructure.Rooms;

/// <summary>
/// Locks the row of a room until the current transaction ends (SELECT ... FOR UPDATE). Every write
/// that depends on the size of a room or on its containers takes this lock first, so two of them
/// never check the rules at the same time: for example a room that shrinks and a container that is
/// added near its wall. Call it inside a transaction (BeginTransactionAsync); without one the lock
/// is released at once.
/// </summary>
/// <remarks>
/// It does not filter by household on purpose: locking a row reveals nothing, and the queries that
/// come after it go through the household filter, so a room of another household still answers 404.
/// The interpolated values become SQL parameters, never text pasted into the command.
/// </remarks>
public static class RoomLocks
{
    public static Task LockRoomAsync(
        this SorterHomeDbContext db,
        Guid roomId,
        CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM rooms WHERE id = {roomId} FOR UPDATE",
            cancellationToken);

    /// <summary>Locks the room of a container (nothing when the container does not exist).</summary>
    public static Task LockRoomOfContainerAsync(
        this SorterHomeDbContext db,
        Guid containerId,
        CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM rooms WHERE id = (SELECT room_id FROM containers WHERE id = {containerId}) FOR UPDATE",
            cancellationToken);
}
