namespace SorterHome.Api.Containers;

/// <summary>One container of a layout change: its id and its new place, every field required.</summary>
public sealed record ContainerLayoutEntry(
    Guid? Id,
    int? XMm,
    int? YMm,
    int? Rotation,
    int? StackPosition);
