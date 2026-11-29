namespace SorterHome.Domain.Containers;

/// <summary>
/// Where a container sits on the plan: what the rule "inside the room walls" needs, and nothing
/// else. The room reads it to know how small it can be.
/// </summary>
public sealed record ContainerPlacement(string TypeId, int XMm, int YMm, int Rotation)
{
    /// <summary>The footprint, or null when the type is unknown or the rotation is not 0 or 90.</summary>
    public Footprint? Footprint =>
        ContainerTypes.Find(TypeId) is { } type && Container.IsValidRotation(Rotation)
            ? type.FootprintFor(Rotation)
            : null;

    /// <summary>
    /// Whether the container ends at or before the right wall of a room this wide. It is compared
    /// with a subtraction, never by adding x and the width: a sum of two ints can overflow and wrap
    /// around to a negative number.
    /// </summary>
    public bool FitsWidth(int roomWidthMm) =>
        Footprint is { } footprint && XMm <= roomWidthMm - footprint.WidthMm;

    /// <summary>Like <see cref="FitsWidth"/>, for the bottom wall.</summary>
    public bool FitsDepth(int roomDepthMm) =>
        Footprint is { } footprint && YMm <= roomDepthMm - footprint.DepthMm;
}
