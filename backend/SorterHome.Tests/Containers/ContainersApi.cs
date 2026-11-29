using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SorterHome.Api.Containers;
using SorterHome.Domain.Containers;
using SorterHome.Tests.Database;
using SorterHome.Tests.Rooms;

namespace SorterHome.Tests.Containers;

/// <summary>
/// Small helpers to call the containers endpoints with exact JSON and to read their answers. The
/// JSON body and the errors are read with the helpers of <see cref="RoomsApi"/>.
/// </summary>
internal static class ContainersApi
{
    public const string Type = "tough-box-27-gal";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static string RoomUrl(Guid roomId) => $"/api/rooms/{roomId}/containers";

    public static string LayoutUrl(Guid roomId) => $"/api/rooms/{roomId}/containers/layout";

    public static string Url(Guid id) => $"/api/containers/{id}";

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid roomId, string json) =>
        client.PostAsync(RoomUrl(roomId), RoomsApi.Json(json), Token);

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, string json) =>
        client.PutAsync(Url(id), RoomsApi.Json(json), Token);

    public static Task<HttpResponseMessage> PutLayoutAsync(HttpClient client, Guid roomId, string json) =>
        client.PutAsync(LayoutUrl(roomId), RoomsApi.Json(json), Token);

    /// <summary>The body of a valid POST at this place, with no name.</summary>
    public static string NewContainer(int xMm = 0, int yMm = 0, int rotation = 0, int stackPosition = 0) =>
        $$"""{"typeId":"{{Type}}","xMm":{{xMm}},"yMm":{{yMm}},"rotation":{{rotation}},"stackPosition":{{stackPosition}}}""";

    /// <summary>One entry of a layout body.</summary>
    public static string Entry(Guid id, int xMm, int yMm, int rotation, int stackPosition) =>
        $$"""{"id":"{{id}}","xMm":{{xMm}},"yMm":{{yMm}},"rotation":{{rotation}},"stackPosition":{{stackPosition}}}""";

    public static string Layout(params string[] entries) => $$"""{"containers":[{{string.Join(",", entries)}}]}""";

    public static async Task<ContainerResponse> ReadContainerAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<ContainerResponse>(JsonSerializerOptions.Web, Token)
        ?? throw new InvalidOperationException("The body has no container.");

    public static async Task<ContainerResponse[]> ReadContainersAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<ContainerResponse[]>(JsonSerializerOptions.Web, Token)
        ?? throw new InvalidOperationException("The body has no containers.");

    /// <summary>The container as it is saved, whatever its household (null when it does not exist).</summary>
    public static async Task<Container?> FindSavedAsync(string connectionString, Guid id)
    {
        await using var database = TestDatabase.Open(connectionString);
        return await database.Context.Containers.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(container => container.Id == id, Token);
    }

    /// <summary>Counts rows with plain SQL, without the household filter of EF.</summary>
    public static async Task<int> CountAsync(string connectionString, FormattableString countQuery)
    {
        await using var database = TestDatabase.Open(connectionString);
        return await database.Context.Database.SqlQuery<int>(countQuery).SingleAsync(Token);
    }
}
