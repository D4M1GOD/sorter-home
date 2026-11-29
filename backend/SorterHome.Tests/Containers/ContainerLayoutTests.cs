using SorterHome.Domain.Containers;
using SorterHome.Domain.Rooms;
using SorterHome.Domain.Validation;

namespace SorterHome.Tests.Containers;

/// <summary>The layout of several containers at once, in the Domain alone: all of them or none.</summary>
public sealed class ContainerLayoutTests
{
    private readonly Room room = Room.Create("Garage", Guid.CreateVersion7()).Value!;
    private readonly Container bottom;
    private readonly Container top;
    private readonly Dictionary<Guid, Container> containers;

    public ContainerLayoutTests()
    {
        bottom = Container.Create(room, [], "tough-box-27-gal", "Bottom", 0, 0, 0, 0).Value!;
        top = Container.Create(room, [], "tough-box-27-gal", "Top", 0, 0, 0, 1).Value!;
        containers = new() { [bottom.Id] = bottom, [top.Id] = top };
    }

    [Fact]
    public void Moves_every_container_of_the_list()
    {
        var errors = ContainerLayout.Apply(
            room,
            [new LayoutEntry(bottom.Id, 1000, 1500, 90, 0), new LayoutEntry(top.Id, 1000, 1500, 90, 1)],
            containers);

        Assert.Empty(errors);
        Assert.Equal((1000, 1500, 90, 0), (bottom.XMm, bottom.YMm, bottom.Rotation, bottom.StackPosition));
        Assert.Equal((1000, 1500, 90, 1), (top.XMm, top.YMm, top.Rotation, top.StackPosition));
    }

    [Fact]
    public void Accepts_only_the_containers_that_change()
    {
        Assert.Empty(ContainerLayout.Apply(room, [new LayoutEntry(top.Id, 0, 0, 0, 0)], containers));
        Assert.Equal(0, top.StackPosition);
        Assert.Equal(0, bottom.StackPosition);
    }

    [Fact]
    public void Requires_the_list()
    {
        Assert.Equal(
            [new ValidationError("Containers", ContainerLayout.ContainersRequired)],
            ContainerLayout.Apply(room, null, containers));
    }

    [Fact]
    public void Rejects_an_empty_list()
    {
        Assert.Equal(
            [new ValidationError("Containers", ContainerLayout.ContainersEmpty)],
            ContainerLayout.Apply(room, [], containers));
    }

    [Fact]
    public void Reports_every_problem_with_the_index_of_its_entry_and_changes_nothing()
    {
        var errors = ContainerLayout.Apply(
            room,
            [
                new LayoutEntry(bottom.Id, 1000, 0, 0, 0),
                null,
                new LayoutEntry(null, 0, 0, 0, 0),
                new LayoutEntry(bottom.Id, 0, 0, 0, 0),
                new LayoutEntry(Guid.CreateVersion7(), 0, 0, 0, 0),
                new LayoutEntry(top.Id, 3658, null, 0, -1),
            ],
            containers);

        Assert.Equal(
            [
                new ValidationError("Containers[1]", ContainerLayout.EntryRequired),
                new ValidationError("Containers[2].Id", ContainerLayout.IdRequired),
                new ValidationError("Containers[3].Id", ContainerLayout.IdRepeated),
                new ValidationError("Containers[4].Id", ContainerLayout.NotInRoom),
                new ValidationError("Containers[5].XMm", Container.OutsideWidth),
                new ValidationError("Containers[5].YMm", Container.YRequired),
                new ValidationError("Containers[5].StackPosition", Container.StackPositionNegative),
            ],
            errors);
        // The first entry was valid, but nothing moved.
        Assert.Equal(0, bottom.XMm);
    }

    [Fact]
    public void A_container_of_another_room_is_not_in_this_room()
    {
        var otherRoom = Room.Create("Attic", room.HouseholdId).Value!;
        var theirs = Container.Create(otherRoom, [], "tough-box-27-gal", "Theirs", 0, 0, 0, 0).Value!;

        var errors = ContainerLayout.Apply(
            room,
            [new LayoutEntry(theirs.Id, 0, 0, 0, 0)],
            new Dictionary<Guid, Container> { [theirs.Id] = theirs });

        Assert.Equal([new ValidationError("Containers[0].Id", ContainerLayout.NotInRoom)], errors);
    }

    [Fact]
    public void Rejects_a_stored_type_that_is_unknown()
    {
        top.TypeId = "crate";

        Assert.Equal(
            [new ValidationError("Containers[0].TypeId", Container.TypeIdUnknown)],
            ContainerLayout.Apply(room, [new LayoutEntry(top.Id, 0, 0, 0, 0)], containers));
    }
}
