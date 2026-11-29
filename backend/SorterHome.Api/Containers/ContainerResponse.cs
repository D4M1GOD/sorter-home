namespace SorterHome.Api.Containers;

/// <summary>
/// A container as the API returns it. The item count is a number of rows, not a sum of
/// quantities; the items themselves are not included.
/// </summary>
public sealed record ContainerResponse(
    Guid Id,
    Guid RoomId,
    string TypeId,
    string Name,
    int XMm,
    int YMm,
    int Rotation,
    int StackPosition,
    int ItemCount);
