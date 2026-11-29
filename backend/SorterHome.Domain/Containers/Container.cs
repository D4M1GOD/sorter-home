using SorterHome.Domain.Items;
using SorterHome.Domain.Rooms;
using SorterHome.Domain.Validation;

namespace SorterHome.Domain.Containers;

/// <summary>
/// A physical box placed on the plan of a room. All lengths are whole millimeters. The API
/// creates and changes containers only through <see cref="Create"/>, <see cref="Update"/> and
/// <see cref="Move"/>, which apply the rules: a known type, a valid name, and the footprint inside
/// the room walls. Overlaps and stacks are checked by the frontend (step 5.9 may add them here).
/// The setters stay public for EF Core and for the database tests.
/// </summary>
public sealed class Container
{
    public const int NameMaxLength = 60;
    public const int TypeIdMaxLength = 40;
    public const int Rotation0 = 0;
    public const int Rotation90 = 90;

    public const string TypeIdRequired = "Container type is required.";
    public const string TypeIdUnknown = "Unknown container type.";
    public const string NameRequired = "Container name is required.";
    public const string NameTooLong = "Container name must have at most 60 characters.";
    public const string XRequired = "X position is required.";
    public const string XNegative = "X position must be 0 or more.";
    public const string YRequired = "Y position is required.";
    public const string YNegative = "Y position must be 0 or more.";
    public const string RotationRequired = "Rotation is required.";
    public const string RotationInvalid = "Rotation must be 0 or 90.";
    public const string StackPositionRequired = "Stack position is required.";
    public const string StackPositionNegative = "Stack position must be 0 or more.";
    public const string OutsideWidth = "The container must fit inside the room width.";
    public const string OutsideDepth = "The container must fit inside the room depth.";

    /// <summary>Created by the application, time ordered (UUID version 7).</summary>
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid RoomId { get; set; }

    public Room? Room { get; set; }

    /// <summary>The kind of container, for example "tough-box-27-gal" (see <see cref="ContainerTypes"/>).</summary>
    public string TypeId { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>Top-left corner of the footprint; the room's top-left corner is 0,0.</summary>
    public int XMm { get; set; }

    public int YMm { get; set; }

    /// <summary>Degrees: 0 or 90. 90 swaps the length and width of the footprint.</summary>
    public int Rotation { get; set; }

    /// <summary>Place in its stack, counted from the bottom: 0 is the bottom container.</summary>
    public int StackPosition { get; set; }

    public List<Item> Items { get; } = [];

    /// <summary>Where the container sits, for the rule "inside the room walls".</summary>
    public ContainerPlacement Placement => new(TypeId, XMm, YMm, Rotation);

    public static bool IsValidRotation(int rotation) => rotation is Rotation0 or Rotation90;

    /// <summary>
    /// A new container in the room. When <paramref name="name"/> is null it gets the automatic name
    /// (<see cref="ContainerNames.Next"/>, from <paramref name="namesInRoom"/>); otherwise the name is
    /// trimmed, required and at most 60 characters (UTF-16 characters, like the frontend). Every
    /// other field is required. Returns every rule the input breaks.
    /// </summary>
    public static Result<Container> Create(
        Room room,
        IEnumerable<string> namesInRoom,
        string? typeId,
        string? name,
        int? xMm,
        int? yMm,
        int? rotation,
        int? stackPosition)
    {
        var errors = new List<ValidationError>();
        var type = CheckType(typeId, errors);
        var finalName = name is null ? ContainerNames.Next(namesInRoom) : CheckName(name, errors);
        CheckPlace(room, type, xMm, yMm, rotation, stackPosition, errors);
        if (errors.Count > 0)
        {
            return Result<Container>.Failure(errors);
        }

        return Result<Container>.Success(new Container
        {
            RoomId = room.Id,
            TypeId = type!.Id,
            Name = finalName,
            XMm = xMm!.Value,
            YMm = yMm!.Value,
            Rotation = rotation!.Value,
            StackPosition = stackPosition!.Value,
        });
    }

    /// <summary>
    /// Changes the name and the place; the type never changes. <paramref name="room"/> is the room
    /// of this container. Returns every rule the input breaks; when there is any, nothing changes.
    /// </summary>
    public IReadOnlyList<ValidationError> Update(
        Room room,
        string? name,
        int? xMm,
        int? yMm,
        int? rotation,
        int? stackPosition)
    {
        var errors = new List<ValidationError>();
        var type = CheckStoredType(errors);
        var trimmed = CheckName(name, errors);
        CheckPlace(room, type, xMm, yMm, rotation, stackPosition, errors);
        if (errors.Count > 0)
        {
            return errors;
        }

        Name = trimmed;
        SetPlace(xMm, yMm, rotation, stackPosition);
        return [];
    }

    /// <summary>
    /// Changes only the place (position, rotation and stack position), as the layout of a room
    /// does. Returns every rule the input breaks; when there is any, nothing changes.
    /// </summary>
    public IReadOnlyList<ValidationError> Move(Room room, int? xMm, int? yMm, int? rotation, int? stackPosition)
    {
        var errors = CheckMove(room, xMm, yMm, rotation, stackPosition);
        if (errors.Count == 0)
        {
            SetPlace(xMm, yMm, rotation, stackPosition);
        }

        return errors;
    }

    /// <summary>The rules of <see cref="Move"/>, without changing anything.</summary>
    internal List<ValidationError> CheckMove(Room room, int? xMm, int? yMm, int? rotation, int? stackPosition)
    {
        var errors = new List<ValidationError>();
        var type = CheckStoredType(errors);
        CheckPlace(room, type, xMm, yMm, rotation, stackPosition, errors);
        return errors;
    }

    private void SetPlace(int? xMm, int? yMm, int? rotation, int? stackPosition)
    {
        XMm = xMm!.Value;
        YMm = yMm!.Value;
        Rotation = rotation!.Value;
        StackPosition = stackPosition!.Value;
    }

    private static ContainerType? CheckType(string? typeId, List<ValidationError> errors)
    {
        if (string.IsNullOrEmpty(typeId))
        {
            errors.Add(new ValidationError(nameof(TypeId), TypeIdRequired));
            return null;
        }

        var type = ContainerTypes.Find(typeId);
        if (type is null)
        {
            errors.Add(new ValidationError(nameof(TypeId), TypeIdUnknown));
        }

        return type;
    }

    /// <summary>A stored type that the code does not know can only come from data edited by hand.</summary>
    private ContainerType? CheckStoredType(List<ValidationError> errors)
    {
        var type = ContainerTypes.Find(TypeId);
        if (type is null)
        {
            errors.Add(new ValidationError(nameof(TypeId), TypeIdUnknown));
        }

        return type;
    }

    private static string CheckName(string? name, List<ValidationError> errors)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            errors.Add(new ValidationError(nameof(Name), NameRequired));
        }
        else if (trimmed.Length > NameMaxLength)
        {
            errors.Add(new ValidationError(nameof(Name), NameTooLong));
        }

        return trimmed;
    }

    /// <summary>
    /// Every field of the place is required. The footprint must be inside the room walls; that is
    /// checked only when the type, the rotation and that coordinate are valid, because otherwise
    /// there is nothing to measure. Touching a wall is inside.
    /// </summary>
    private static void CheckPlace(
        Room room,
        ContainerType? type,
        int? xMm,
        int? yMm,
        int? rotation,
        int? stackPosition,
        List<ValidationError> errors)
    {
        Footprint? footprint = type is not null && rotation is { } r && IsValidRotation(r)
            ? type.FootprintFor(r)
            : null;

        if (xMm is null)
        {
            errors.Add(new ValidationError(nameof(XMm), XRequired));
        }
        else if (xMm < 0)
        {
            errors.Add(new ValidationError(nameof(XMm), XNegative));
        }
        else if (footprint is { } f && xMm > room.WidthMm - f.WidthMm)
        {
            // A subtraction, not x + width: that sum could overflow an int.
            errors.Add(new ValidationError(nameof(XMm), OutsideWidth));
        }

        if (yMm is null)
        {
            errors.Add(new ValidationError(nameof(YMm), YRequired));
        }
        else if (yMm < 0)
        {
            errors.Add(new ValidationError(nameof(YMm), YNegative));
        }
        else if (footprint is { } f && yMm > room.DepthMm - f.DepthMm)
        {
            errors.Add(new ValidationError(nameof(YMm), OutsideDepth));
        }

        if (rotation is null)
        {
            errors.Add(new ValidationError(nameof(Rotation), RotationRequired));
        }
        else if (!IsValidRotation(rotation.Value))
        {
            errors.Add(new ValidationError(nameof(Rotation), RotationInvalid));
        }

        if (stackPosition is null)
        {
            errors.Add(new ValidationError(nameof(StackPosition), StackPositionRequired));
        }
        else if (stackPosition < 0)
        {
            errors.Add(new ValidationError(nameof(StackPosition), StackPositionNegative));
        }
    }
}
