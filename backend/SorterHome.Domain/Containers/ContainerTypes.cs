namespace SorterHome.Domain.Containers;

/// <summary>
/// Every container type the app knows. They are code, not data, and they match the frontend's
/// <c>CONTAINER_TYPES</c> (frontend/src/app/core/container.model.ts): change both together.
/// </summary>
public static class ContainerTypes
{
    /// <summary>
    /// Tough Box 27 gal: 30.5 × 20.5 in outside. Rounded like the frontend (Math.round of
    /// inches × 25.4): 774.7 → 775 mm and 520.7 → 521 mm.
    /// </summary>
    public static readonly ContainerType ToughBox27Gal = new("tough-box-27-gal", 775, 521);

    public static IReadOnlyList<ContainerType> All { get; } = [ToughBox27Gal];

    /// <summary>The type with exactly this id (no trimming, case counts), or null.</summary>
    public static ContainerType? Find(string? id) =>
        All.FirstOrDefault(type => string.Equals(type.Id, id, StringComparison.Ordinal));
}
