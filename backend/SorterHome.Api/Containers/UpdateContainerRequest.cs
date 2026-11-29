namespace SorterHome.Api.Containers;

/// <summary>
/// The body of PUT /api/containers/{id}: always the five fields. The type never changes, so a
/// "typeId" in the body is ignored like any unknown field.
/// </summary>
public sealed record UpdateContainerRequest(
    string? Name,
    int? XMm,
    int? YMm,
    int? Rotation,
    int? StackPosition);
