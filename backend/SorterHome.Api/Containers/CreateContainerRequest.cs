namespace SorterHome.Api.Containers;

/// <summary>
/// The body of POST /api/rooms/{roomId}/containers. A missing or null name gets the automatic name
/// ("Container N"); every other field is required. They may be null so that a missing field gets
/// its "is required" message from the Domain instead of a misleading 0.
/// </summary>
public sealed record CreateContainerRequest(
    string? TypeId,
    string? Name,
    int? XMm,
    int? YMm,
    int? Rotation,
    int? StackPosition);
