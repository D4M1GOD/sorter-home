using SorterHome.Domain.Rooms;
using SorterHome.Domain.Validation;

namespace SorterHome.Domain.Containers;

/// <summary>
/// Changes the place of several containers of one room at once (move or rotate a stack, reorder
/// it, take a container out of it): all of them or none.
/// </summary>
public static class ContainerLayout
{
    /// <summary>The field of the list; the errors of one entry are "Containers[i].Field".</summary>
    public const string ContainersField = "Containers";

    public const string ContainersRequired = "Containers are required.";
    public const string ContainersEmpty = "At least one container is required.";
    public const string EntryRequired = "Container is required.";
    public const string IdRequired = "Container id is required.";
    public const string IdRepeated = "This container appears more than once.";
    public const string NotInRoom = "This container is not in this room.";

    /// <summary>
    /// Checks every entry, and only when none breaks a rule moves the containers. The list has only
    /// the containers that change. <paramref name="containersOfRoom"/> are the containers of
    /// <paramref name="room"/> with the ids of the entries (others are not needed). An id that is
    /// repeated is reported at its second place. Returns every rule broken, with the index of its
    /// entry; when there is any, nothing changes.
    /// </summary>
    public static IReadOnlyList<ValidationError> Apply(
        Room room,
        IReadOnlyList<LayoutEntry?>? entries,
        IReadOnlyDictionary<Guid, Container> containersOfRoom)
    {
        if (entries is null)
        {
            return [new ValidationError(ContainersField, ContainersRequired)];
        }

        if (entries.Count == 0)
        {
            return [new ValidationError(ContainersField, ContainersEmpty)];
        }

        var errors = new List<ValidationError>();
        var seen = new HashSet<Guid>();
        var moves = new List<(Container Container, LayoutEntry Entry)>();
        for (var index = 0; index < entries.Count; index++)
        {
            var prefix = $"{ContainersField}[{index}]";
            var entry = entries[index];
            if (entry is null)
            {
                errors.Add(new ValidationError(prefix, EntryRequired));
                continue;
            }

            var idField = $"{prefix}.{nameof(LayoutEntry.Id)}";
            if (entry.Id is not { } id)
            {
                errors.Add(new ValidationError(idField, IdRequired));
                continue;
            }

            if (!seen.Add(id))
            {
                errors.Add(new ValidationError(idField, IdRepeated));
                continue;
            }

            if (!containersOfRoom.TryGetValue(id, out var container) || container.RoomId != room.Id)
            {
                errors.Add(new ValidationError(idField, NotInRoom));
                continue;
            }

            var entryErrors = container.CheckMove(room, entry.XMm, entry.YMm, entry.Rotation, entry.StackPosition);
            errors.AddRange(entryErrors.Select(error => error with { Field = $"{prefix}.{error.Field}" }));
            moves.Add((container, entry));
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        foreach (var (container, entry) in moves)
        {
            container.Move(room, entry.XMm, entry.YMm, entry.Rotation, entry.StackPosition);
        }

        return [];
    }
}
