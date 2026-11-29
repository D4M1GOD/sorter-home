using SorterHome.Domain.Containers;
using SorterHome.Domain.Rooms;
using SorterHome.Domain.Validation;

namespace SorterHome.Tests.Containers;

/// <summary>
/// The rules of a container, in the Domain alone: no database, no API. The room is 3658 × 3048 mm
/// and a Tough Box is 775 × 521 mm (521 × 775 rotated).
/// </summary>
public sealed class ContainerTests
{
    private const string Type = "tough-box-27-gal";
    private static readonly Room Room = Room.Create("Garage", Guid.CreateVersion7()).Value!;

    [Fact]
    public void Create_sets_every_field_and_a_time_ordered_id()
    {
        var result = Container.Create(Room, [], Type, "Tools", 100, 200, 90, 2);

        Assert.Empty(result.Errors);
        var container = Assert.IsType<Container>(result.Value);
        Assert.Equal(7, container.Id.Version);
        Assert.Equal(
            (Room.Id, Type, "Tools", 100, 200, 90, 2),
            (container.RoomId, container.TypeId, container.Name, container.XMm, container.YMm, container.Rotation, container.StackPosition));
    }

    [Fact]
    public void Create_gives_the_automatic_name_when_the_name_is_null()
    {
        var container = Container.Create(Room, ["Container 1", "container 2"], Type, null, 0, 0, 0, 0).Value!;

        Assert.Equal("Container 3", container.Name);
    }

    [Fact]
    public void Create_trims_the_name_and_accepts_60_characters()
    {
        var container = Container.Create(Room, [], Type, "  " + new string('a', 60) + " ", 0, 0, 0, 0).Value!;

        Assert.Equal(new string('a', 60), container.Name);
    }

    [Theory]
    [InlineData("", Container.NameRequired)]
    [InlineData("   ", Container.NameRequired)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", Container.NameTooLong)]
    public void Create_rejects_a_name_that_comes_and_is_not_valid(string name, string message)
    {
        var result = Container.Create(Room, [], Type, name, 0, 0, 0, 0);

        Assert.Null(result.Value);
        Assert.Equal([new ValidationError("Name", message)], result.Errors);
    }

    [Theory]
    [InlineData(null, Container.TypeIdRequired)]
    [InlineData("", Container.TypeIdRequired)]
    [InlineData("crate", Container.TypeIdUnknown)]
    [InlineData("Tough-Box-27-Gal", Container.TypeIdUnknown)]
    public void Create_requires_a_known_type(string? typeId, string message)
    {
        var result = Container.Create(Room, [], typeId, "Tools", 0, 0, 0, 0);

        Assert.Equal([new ValidationError("TypeId", message)], result.Errors);
    }

    [Fact]
    public void Create_requires_every_field_and_returns_every_error_at_once()
    {
        var result = Container.Create(Room, [], null, " ", null, null, null, null);

        Assert.Null(result.Value);
        Assert.Equal(
            [
                new ValidationError("TypeId", Container.TypeIdRequired),
                new ValidationError("Name", Container.NameRequired),
                new ValidationError("XMm", Container.XRequired),
                new ValidationError("YMm", Container.YRequired),
                new ValidationError("Rotation", Container.RotationRequired),
                new ValidationError("StackPosition", Container.StackPositionRequired),
            ],
            result.Errors);
    }

    [Fact]
    public void Create_rejects_negative_values_and_another_rotation()
    {
        var result = Container.Create(Room, [], Type, "Tools", -1, -1, 45, -1);

        Assert.Equal(
            [
                new ValidationError("XMm", Container.XNegative),
                new ValidationError("YMm", Container.YNegative),
                new ValidationError("Rotation", Container.RotationInvalid),
                new ValidationError("StackPosition", Container.StackPositionNegative),
            ],
            result.Errors);
    }

    [Theory]
    [InlineData(180)]
    [InlineData(270)]
    [InlineData(-90)]
    public void Create_accepts_only_0_and_90(int rotation)
    {
        Assert.Equal(
            [new ValidationError("Rotation", Container.RotationInvalid)],
            Container.Create(Room, [], Type, "Tools", 0, 0, rotation, 0).Errors);
    }

    [Theory]
    [InlineData(0, 3658 - 775, 3048 - 521)]
    [InlineData(90, 3658 - 521, 3048 - 775)]
    public void Create_accepts_a_container_that_touches_the_right_and_bottom_walls(int rotation, int xMm, int yMm)
    {
        Assert.Empty(Container.Create(Room, [], Type, "Tools", xMm, yMm, rotation, 0).Errors);
    }

    [Theory]
    [InlineData(0, 3658 - 775 + 1, 0, "XMm", Container.OutsideWidth)]
    [InlineData(90, 3658 - 521 + 1, 0, "XMm", Container.OutsideWidth)]
    [InlineData(0, 0, 3048 - 521 + 1, "YMm", Container.OutsideDepth)]
    [InlineData(90, 0, 3048 - 775 + 1, "YMm", Container.OutsideDepth)]
    public void Create_rejects_a_container_1_mm_outside_a_wall(int rotation, int xMm, int yMm, string field, string message)
    {
        Assert.Equal(
            [new ValidationError(field, message)],
            Container.Create(Room, [], Type, "Tools", xMm, yMm, rotation, 0).Errors);
    }

    [Fact]
    public void Create_does_not_overflow_with_the_largest_position()
    {
        Assert.Equal(
            [
                new ValidationError("XMm", Container.OutsideWidth),
                new ValidationError("YMm", Container.OutsideDepth),
            ],
            Container.Create(Room, [], Type, "Tools", int.MaxValue, int.MaxValue, 0, 0).Errors);
    }

    [Fact]
    public void Create_does_not_measure_the_walls_without_a_valid_type_or_rotation()
    {
        Assert.Equal(
            [new ValidationError("TypeId", Container.TypeIdUnknown)],
            Container.Create(Room, [], "crate", "Tools", 9000, 9000, 0, 0).Errors);
        Assert.Equal(
            [new ValidationError("Rotation", Container.RotationInvalid)],
            Container.Create(Room, [], Type, "Tools", 9000, 9000, 45, 0).Errors);
    }

    [Fact]
    public void Create_accepts_a_large_stack_position()
    {
        Assert.Empty(Container.Create(Room, [], Type, "Tools", 0, 0, 0, int.MaxValue).Errors);
    }

    [Fact]
    public void Update_changes_the_name_and_the_place()
    {
        var container = NewContainer();

        var errors = container.Update(Room, " Shelf ", 1000, 500, 90, 1);

        Assert.Empty(errors);
        Assert.Equal(
            ("Shelf", 1000, 500, 90, 1),
            (container.Name, container.XMm, container.YMm, container.Rotation, container.StackPosition));
    }

    [Fact]
    public void Update_requires_every_field()
    {
        var container = NewContainer();

        Assert.Equal(
            [
                new ValidationError("Name", Container.NameRequired),
                new ValidationError("XMm", Container.XRequired),
                new ValidationError("YMm", Container.YRequired),
                new ValidationError("Rotation", Container.RotationRequired),
                new ValidationError("StackPosition", Container.StackPositionRequired),
            ],
            container.Update(Room, null, null, null, null, null));
    }

    [Fact]
    public void Update_changes_nothing_when_a_rule_is_broken()
    {
        var container = NewContainer();

        var errors = container.Update(Room, "Shelf", 3658, 0, 0, 0);

        Assert.Equal([new ValidationError("XMm", Container.OutsideWidth)], errors);
        Assert.Equal(("Tools", 0, 0), (container.Name, container.XMm, container.YMm));
    }

    [Fact]
    public void Update_rejects_a_stored_type_that_is_unknown()
    {
        var container = NewContainer();
        container.TypeId = "crate";

        Assert.Equal(
            [new ValidationError("TypeId", Container.TypeIdUnknown)],
            container.Update(Room, "Tools", 0, 0, 0, 0));
    }

    [Fact]
    public void Move_changes_only_the_place()
    {
        var container = NewContainer();

        Assert.Empty(container.Move(Room, 10, 20, 90, 3));
        Assert.Equal(("Tools", 10, 20, 90, 3), (container.Name, container.XMm, container.YMm, container.Rotation, container.StackPosition));
    }

    [Fact]
    public void Move_changes_nothing_when_a_rule_is_broken()
    {
        var container = NewContainer();

        var errors = container.Move(Room, 10, 3048 - 775 + 1, 90, 3);

        Assert.Equal([new ValidationError("YMm", Container.OutsideDepth)], errors);
        Assert.Equal((0, 0, 0, 0), (container.XMm, container.YMm, container.Rotation, container.StackPosition));
    }

    private static Container NewContainer() => Container.Create(Room, [], Type, "Tools", 0, 0, 0, 0).Value!;
}
