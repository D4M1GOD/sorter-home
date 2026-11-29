namespace SorterHome.Api.Containers;

/// <summary>
/// The body of PUT /api/rooms/{roomId}/containers/layout: only the containers that change. The
/// errors of one entry have the key "containers[i].field", with the index of the entry.
/// </summary>
public sealed record UpdateContainerLayoutRequest(IReadOnlyList<ContainerLayoutEntry?>? Containers);
