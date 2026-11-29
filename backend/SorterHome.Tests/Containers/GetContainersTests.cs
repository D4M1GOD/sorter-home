using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using SorterHome.Api.Containers;
using SorterHome.Tests.Api;
using SorterHome.Tests.Database;
using SorterHome.Tests.Rooms;

namespace SorterHome.Tests.Containers;

/// <summary>GET /api/rooms/{roomId}/containers and GET /api/containers/{id}.</summary>
public sealed class GetContainersTests(PostgresServer server) : IAsyncLifetime
{
    private SorterHomeApiFactory factory = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() =>
        factory = new SorterHomeApiFactory(await server.MigratedDatabaseAsync("containers_get"));

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    [Fact]
    public async Task Lists_the_containers_of_the_room_in_creation_order_with_their_item_counts()
    {
        var room = TestData.Room();
        // Ids of different milliseconds, so their order is the order of creation.
        var createdAt = DateTimeOffset.UtcNow;
        var second = TestData.Container(room);
        second.Name = "Second";
        second.XMm = 1000;
        second.Rotation = 90;
        second.StackPosition = 0;
        var first = new Domain.Containers.Container
        {
            Id = Guid.CreateVersion7(createdAt.AddMilliseconds(-5)),
            TypeId = ContainersApi.Type,
            Name = "First",
            XMm = 0,
            YMm = 0,
            Rotation = 0,
            StackPosition = 3,
        };
        room.Containers.Add(first);
        // Large quantities: the count is of rows, not a sum of quantities.
        TestData.Item(first, position: 0).Quantity = 500;
        TestData.Item(first, position: 1).Quantity = 900;
        var other = TestData.Room();
        TestData.Item(TestData.Container(other));
        await RoomsApi.SeedAsync(factory.ConnectionString, room, other);

        var response = await factory.CreateClient().GetAsync(ContainersApi.RoomUrl(room.Id), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            [
                new ContainerResponse(first.Id, room.Id, ContainersApi.Type, "First", 0, 0, 0, 3, 2),
                new ContainerResponse(second.Id, room.Id, ContainersApi.Type, "Second", 1000, 0, 90, 0, 0),
            ],
            await ContainersApi.ReadContainersAsync(response));
    }

    [Fact]
    public async Task Lists_nothing_for_an_empty_room()
    {
        var room = TestData.Room();
        await RoomsApi.SeedAsync(factory.ConnectionString, room);

        var response = await factory.CreateClient().GetAsync(ContainersApi.RoomUrl(room.Id), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task Answers_404_for_an_unknown_room()
    {
        var response = await factory.CreateClient().GetAsync(ContainersApi.RoomUrl(Guid.CreateVersion7()), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Answers_404_for_a_room_of_another_household()
    {
        var theirs = TestData.Room(Guid.CreateVersion7());
        TestData.Container(theirs);
        await RoomsApi.SeedAsync(factory.ConnectionString, theirs);

        var response = await factory.CreateClient().GetAsync(ContainersApi.RoomUrl(theirs.Id), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Gets_one_container_with_its_item_count()
    {
        var room = TestData.Room();
        var container = TestData.Container(room);
        TestData.Item(container, position: 0);
        TestData.Item(container, position: 1);
        TestData.Item(container, position: 2);
        await RoomsApi.SeedAsync(factory.ConnectionString, room);

        var response = await factory.CreateClient().GetAsync(ContainersApi.Url(container.Id), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new ContainerResponse(container.Id, room.Id, ContainersApi.Type, "Container 1", 0, 0, 0, 0, 3),
            await ContainersApi.ReadContainerAsync(response));
    }

    [Fact]
    public async Task Answers_404_for_an_unknown_container()
    {
        var response = await factory.CreateClient().GetAsync(ContainersApi.Url(Guid.CreateVersion7()), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Answers_404_for_a_container_of_another_household()
    {
        var theirs = TestData.Room(Guid.CreateVersion7());
        var container = TestData.Container(theirs);
        await RoomsApi.SeedAsync(factory.ConnectionString, theirs);

        var response = await factory.CreateClient().GetAsync(ContainersApi.Url(container.Id), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/containers/box")]
    [InlineData("/api/rooms/garage/containers")]
    public async Task Answers_404_when_an_id_is_not_a_uuid(string url)
    {
        var response = await factory.CreateClient().GetAsync(url, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Lists_with_one_query_that_counts_the_items_in_the_database()
    {
        var household = Guid.CreateVersion7();
        var room = TestData.Room(household);
        TestData.Item(TestData.Container(room));
        await RoomsApi.SeedAsync(factory.ConnectionString, room);
        var sql = new SqlCapture();
        var client = factory.ForHousehold(household)
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(sql)))
            .CreateClient();

        var response = await client.GetAsync(ContainersApi.RoomUrl(room.Id), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The first command only checks that the room exists; the second is the list.
        Assert.Equal(2, sql.Commands.Count);
        var list = sql.Commands[1];
        TestContext.Current.TestOutputHelper?.WriteLine(list);
        Assert.Equal(1, list.Split("count(*)").Length - 1);
        Assert.Contains("household_id", list);
        Assert.Contains("ORDER BY c.id", list);
    }
}
