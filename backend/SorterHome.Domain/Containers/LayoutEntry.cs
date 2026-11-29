namespace SorterHome.Domain.Containers;

/// <summary>
/// One container of a layout change: its id and its new place. Every field may be null, so a
/// missing one gets its "is required" message.
/// </summary>
public sealed record LayoutEntry(Guid? Id, int? XMm, int? YMm, int? Rotation, int? StackPosition);
