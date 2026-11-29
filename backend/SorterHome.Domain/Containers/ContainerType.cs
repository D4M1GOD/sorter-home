namespace SorterHome.Domain.Containers;

/// <summary>
/// A kind of container, with its footprint seen from above with rotation 0, in whole
/// millimeters. The same types exist in the frontend (<c>CONTAINER_TYPES</c>): change both together.
/// </summary>
public sealed record ContainerType(string Id, int WidthMm, int DepthMm)
{
    /// <summary>The footprint on the plan. A rotation of 90 swaps the width and the depth.</summary>
    public Footprint FootprintFor(int rotation) =>
        rotation == Container.Rotation90 ? new Footprint(DepthMm, WidthMm) : new Footprint(WidthMm, DepthMm);
}

/// <summary>The rectangle a container takes on the plan: left to right and front to back.</summary>
public readonly record struct Footprint(int WidthMm, int DepthMm);
