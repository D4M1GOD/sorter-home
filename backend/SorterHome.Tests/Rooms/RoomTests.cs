using SorterHome.Domain.Containers;
using SorterHome.Domain.Rooms;
using SorterHome.Domain.Validation;

namespace SorterHome.Tests.Rooms;

/// <summary>The rules of a room, in the Domain alone: no database, no API.</summary>
public sealed class RoomTests
{
    private static readonly Guid Household = Guid.CreateVersion7();

    [Fact]
    public void Create_gives_the_default_size_and_trims_the_name()
    {
        var result = Room.Create("  Garage  ", Household);

        Assert.Empty(result.Errors);
        var room = Assert.IsType<Room>(result.Value);
        Assert.Equal("Garage", room.Name);
        Assert.Equal(3658, room.WidthMm);
        Assert.Equal(3048, room.DepthMm);
    }

    [Fact]
    public void Create_sets_the_household_and_a_time_ordered_id()
    {
        var room = Room.Create("Garage", Household).Value!;

        Assert.Equal(Household, room.HouseholdId);
        Assert.Equal(7, room.Id.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Create_requires_a_name(string? name)
    {
        var result = Room.Create(name, Household);

        Assert.Null(result.Value);
        Assert.Equal([new ValidationError("Name", Room.NameRequired)], result.Errors);
    }

    [Fact]
    public void Create_accepts_60_characters_after_trimming()
    {
        var result = Room.Create("  " + new string('a', 60) + "  ", Household);

        Assert.Equal(60, result.Value!.Name.Length);
    }

    [Fact]
    public void Create_rejects_61_characters()
    {
        var result = Room.Create(new string('a', 61), Household);

        Assert.Null(result.Value);
        Assert.Equal([new ValidationError("Name", Room.NameTooLong)], result.Errors);
    }

    [Fact]
    public void Update_changes_the_three_fields_and_trims_the_name()
    {
        var room = NewRoom();

        var errors = room.Update(" Shed ", 6096, 1524, []);

        Assert.Empty(errors);
        Assert.Equal("Shed", room.Name);
        Assert.Equal(6096, room.WidthMm);
        Assert.Equal(1524, room.DepthMm);
    }

    [Theory]
    [InlineData(1219, 30480)]
    [InlineData(30480, 1219)]
    public void Update_accepts_the_limits(int widthMm, int depthMm)
    {
        var room = NewRoom();

        Assert.Empty(room.Update("Garage", widthMm, depthMm, []));
        Assert.Equal(widthMm, room.WidthMm);
        Assert.Equal(depthMm, room.DepthMm);
    }

    [Theory]
    [InlineData(1218, 3048, "WidthMm", Room.WidthOutOfRange)]
    [InlineData(30481, 3048, "WidthMm", Room.WidthOutOfRange)]
    [InlineData(3658, 1218, "DepthMm", Room.DepthOutOfRange)]
    [InlineData(3658, 30481, "DepthMm", Room.DepthOutOfRange)]
    public void Update_rejects_a_size_out_of_range(int widthMm, int depthMm, string field, string message)
    {
        var room = NewRoom();

        Assert.Equal([new ValidationError(field, message)], room.Update("Garage", widthMm, depthMm, []));
    }

    [Theory]
    [InlineData("name", "Name", Room.NameRequired)]
    [InlineData("width", "WidthMm", Room.WidthRequired)]
    [InlineData("depth", "DepthMm", Room.DepthRequired)]
    public void Update_requires_every_field(string missing, string field, string message)
    {
        var room = NewRoom();

        var errors = room.Update(
            missing == "name" ? null : "Garage",
            missing == "width" ? null : 3658,
            missing == "depth" ? null : 3048,
            []);

        Assert.Equal([new ValidationError(field, message)], errors);
    }

    [Fact]
    public void Update_returns_every_error_at_once()
    {
        var room = NewRoom();

        var errors = room.Update(" ", 1218, null, []);

        Assert.Equal(
            [
                new ValidationError("Name", Room.NameRequired),
                new ValidationError("WidthMm", Room.WidthOutOfRange),
                new ValidationError("DepthMm", Room.DepthRequired),
            ],
            errors);
    }

    [Fact]
    public void Update_changes_nothing_when_a_rule_is_broken()
    {
        var room = NewRoom();

        room.Update("New name", 6096, 30481, []);

        Assert.Equal("Garage", room.Name);
        Assert.Equal(3658, room.WidthMm);
        Assert.Equal(3048, room.DepthMm);
    }

    // A Tough Box is 775 × 521 mm; rotated 90 it is 521 × 775.
    [Theory]
    [InlineData(0, 2000 + 775, 3048)]
    [InlineData(90, 2000 + 521, 3048)]
    public void Update_accepts_a_room_that_touches_a_container(int rotation, int widthMm, int depthMm)
    {
        var room = NewRoom();

        var errors = room.Update("Garage", widthMm, depthMm, [Placement(2000, 0, rotation)]);

        Assert.Empty(errors);
        Assert.Equal(widthMm, room.WidthMm);
    }

    [Theory]
    [InlineData(0, 2000 + 775 - 1)]
    [InlineData(90, 2000 + 521 - 1)]
    public void Update_rejects_a_width_smaller_than_a_container(int rotation, int widthMm)
    {
        var room = NewRoom();

        var errors = room.Update("Garage", widthMm, 3048, [Placement(2000, 0, rotation)]);

        Assert.Equal([new ValidationError("WidthMm", Room.WidthTooSmallForContainers)], errors);
        Assert.Equal(3658, room.WidthMm);
    }

    [Theory]
    [InlineData(0, 1500 + 521)]
    [InlineData(90, 1500 + 775)]
    public void Update_checks_the_depth_with_the_rotation(int rotation, int fittingDepthMm)
    {
        var room = NewRoom();

        Assert.Equal(
            [new ValidationError("DepthMm", Room.DepthTooSmallForContainers)],
            room.Update("Garage", 3658, fittingDepthMm - 1, [Placement(0, 1500, rotation)]));
        Assert.Empty(room.Update("Garage", 3658, fittingDepthMm, [Placement(0, 1500, rotation)]));
    }

    [Fact]
    public void Update_reports_the_width_and_the_depth_once_each()
    {
        var room = NewRoom();

        var errors = room.Update(
            "Garage",
            1219,
            1219,
            [Placement(2000, 0, 0), Placement(2500, 2000, 0), Placement(0, 2000, 90)]);

        Assert.Equal(
            [
                new ValidationError("WidthMm", Room.WidthTooSmallForContainers),
                new ValidationError("DepthMm", Room.DepthTooSmallForContainers),
            ],
            errors);
    }

    [Fact]
    public void Update_gives_only_the_range_error_for_a_size_out_of_range()
    {
        var room = NewRoom();

        var errors = room.Update("Garage", 1218, 3048, [Placement(2000, 0, 0)]);

        Assert.Equal([new ValidationError("WidthMm", Room.WidthOutOfRange)], errors);
    }

    [Fact]
    public void Update_ignores_a_container_of_an_unknown_type()
    {
        var room = NewRoom();

        var errors = room.Update("Garage", 1219, 1219, [new ContainerPlacement("crate", 9000, 9000, 0)]);

        Assert.Empty(errors);
    }

    [Fact]
    public void Update_does_not_overflow_with_a_huge_position()
    {
        var room = NewRoom();

        var errors = room.Update("Garage", 3658, 3048, [Placement(int.MaxValue, int.MaxValue, 0)]);

        Assert.Equal(
            [
                new ValidationError("WidthMm", Room.WidthTooSmallForContainers),
                new ValidationError("DepthMm", Room.DepthTooSmallForContainers),
            ],
            errors);
    }

    private static ContainerPlacement Placement(int xMm, int yMm, int rotation) =>
        new(ContainerTypes.ToughBox27Gal.Id, xMm, yMm, rotation);

    private static Room NewRoom() => Room.Create("Garage", Household).Value!;
}
