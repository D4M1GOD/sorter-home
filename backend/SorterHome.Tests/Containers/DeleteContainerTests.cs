using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using SorterHome.Tests.Api;
using SorterHome.Tests.Database;
using SorterHome.Tests.Rooms;

namespace SorterHome.Tests.Containers;

/// <summary>DELETE /api/containers/{id}.</summary>
public sealed class DeleteContainerTests(PostgresServer server) : IAsyncLifetime
{
    private SorterHomeApiFactory factory = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() =>
        factory = new SorterHomeApiFactory(await server.MigratedDatabaseAsync("containers_delete"));

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    [Fact]
    public async Task Deletes_the_container_and_answers_204_with_no_body()
    {
        var room = TestData.Room();
        var container = TestData.Container(room);
        await RoomsApi.SeedAsync(factory.ConnectionString, room);
        var client = factory.CreateClient();

        var response = await client.DeleteAsync(ContainersApi.Url(container.Id), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ContainersApi.Url(container.Id), Token)).StatusCode);
    }

    [Fact]
    public async Task Deletes_its_items_and_keeps_the_rest_of_the_room()
    {
        var room = TestData.Room();
        var deleted = TestData.Container(room);
        TestData.Item(deleted, position: 0);
        TestData.Item(deleted, position: 1);
        var kept = TestData.Container(room);
        kept.XMm = 1000;
        TestData.Item(kept);
        await RoomsApi.SeedAsync(factory.ConnectionString, room);
        var client = factory.CreateClient();

        var response = await client.DeleteAsync(ContainersApi.Url(deleted.Id), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await ContainersApi.CountAsync(
            factory.ConnectionString,
            $"SELECT count(*)::int AS \"Value\" FROM items WHERE container_id = {deleted.Id}"));
        var saved = await RoomsApi.ReadRoomAsync(await client.GetAsync($"{RoomsApi.Url}/{room.Id}", Token));
        Assert.Equal((1, 1), (saved.ContainerCount, saved.ItemCount));
    }

    [Fact]
    public async Task Leaves_a_gap_in_the_stack()
    {
        var room = TestData.Room();
        var bottom = TestData.Container(room);
        var middle = TestData.Container(room);
        middle.StackPosition = 1;
        var top = TestData.Container(room);
        top.StackPosition = 2;
        await RoomsApi.SeedAsync(factory.ConnectionString, room);

        await factory.CreateClient().DeleteAsync(ContainersApi.Url(middle.Id), Token);

        Assert.Equal(2, (await ContainersApi.FindSavedAsync(factory.ConnectionString, top.Id))!.StackPosition);
        Assert.Equal(0, (await ContainersApi.FindSavedAsync(factory.ConnectionString, bottom.Id))!.StackPosition);
    }

    [Fact]
    public async Task Answers_404_for_an_unknown_id()
    {
        var response = await factory.CreateClient().DeleteAsync(ContainersApi.Url(Guid.CreateVersion7()), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Answers_404_for_a_container_of_another_household_and_keeps_it()
    {
        var theirs = TestData.Room(Guid.CreateVersion7());
        var container = TestData.Container(theirs);
        await RoomsApi.SeedAsync(factory.ConnectionString, theirs);

        var response = await factory.CreateClient().DeleteAsync(ContainersApi.Url(container.Id), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotNull(await ContainersApi.FindSavedAsync(factory.ConnectionString, container.Id));
    }

    [Fact]
    public async Task A_second_delete_answers_404()
    {
        var room = TestData.Room();
        var container = TestData.Container(room);
        await RoomsApi.SeedAsync(factory.ConnectionString, room);
        var client = factory.CreateClient();
        await client.DeleteAsync(ContainersApi.Url(container.Id), Token);

        var response = await client.DeleteAsync(ContainersApi.Url(container.Id), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Deletes_with_one_command_limited_to_the_household()
    {
        var household = Guid.CreateVersion7();
        var room = TestData.Room(household);
        var container = TestData.Container(room);
        await RoomsApi.SeedAsync(factory.ConnectionString, room);
        var sql = new SqlCapture();
        var client = factory.ForHousehold(household)
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(sql)))
            .CreateClient();

        var response = await client.DeleteAsync(ContainersApi.Url(container.Id), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var command = Assert.Single(sql.Commands);
        TestContext.Current.TestOutputHelper?.WriteLine(command);
        Assert.StartsWith("DELETE FROM containers", command[command.IndexOf("DELETE", StringComparison.Ordinal)..]);
        Assert.Contains("household_id", command);
    }
}
