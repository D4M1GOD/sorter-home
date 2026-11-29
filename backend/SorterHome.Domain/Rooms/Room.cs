using SorterHome.Domain.Containers;
using SorterHome.Domain.Validation;

namespace SorterHome.Domain.Rooms;

/// <summary>
/// A named area drawn as a floor plan with real dimensions. All lengths are whole millimeters.
/// The API creates and changes rooms only through <see cref="Create"/> and <see cref="Update"/>,
/// which apply the rules. The setters stay public for EF Core and for the database tests.
/// </summary>
public sealed class Room
{
    public const int NameMaxLength = 60;

    /// <summary>4 ft, rounded to whole millimeters.</summary>
    public const int MinSizeMm = 1219;

    /// <summary>100 ft.</summary>
    public const int MaxSizeMm = 30480;

    /// <summary>The width of a new room: 12 ft (FR-1b).</summary>
    public const int DefaultWidthMm = 3658;

    /// <summary>The depth of a new room: 10 ft (FR-1b).</summary>
    public const int DefaultDepthMm = 3048;

    public const string NameRequired = "Room name is required.";
    public const string NameTooLong = "Room name must have at most 60 characters.";
    public const string WidthRequired = "Width is required.";
    public const string WidthOutOfRange = "Width must be from 1219 to 30480 mm.";
    public const string DepthRequired = "Depth is required.";
    public const string DepthOutOfRange = "Depth must be from 1219 to 30480 mm.";
    public const string WidthTooSmallForContainers = "Width can't be smaller than the containers inside the room.";
    public const string DepthTooSmallForContainers = "Depth can't be smaller than the containers inside the room.";

    /// <summary>Created by the application, time ordered (UUID version 7).</summary>
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>The household that owns the room. Its containers and items belong to it too.</summary>
    public Guid HouseholdId { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Left-to-right size of the plan.</summary>
    public int WidthMm { get; set; }

    /// <summary>Front-to-back size of the plan.</summary>
    public int DepthMm { get; set; }

    public List<Container> Containers { get; } = [];

    /// <summary>
    /// A new room of the household with the default size. The name is trimmed; it is required
    /// and has at most 60 characters (counted like the frontend: UTF-16 characters).
    /// </summary>
    public static Result<Room> Create(string? name, Guid householdId)
    {
        var errors = new List<ValidationError>();
        var trimmed = CheckName(name, errors);
        if (errors.Count > 0)
        {
            return Result<Room>.Failure(errors);
        }

        return Result<Room>.Success(new Room
        {
            HouseholdId = householdId,
            Name = trimmed,
            WidthMm = DefaultWidthMm,
            DepthMm = DefaultDepthMm,
        });
    }

    /// <summary>
    /// Changes the name and the size. <paramref name="containers"/> are the places of every
    /// container of this room: the room cannot be smaller than them (FR-4c); touching a wall is
    /// allowed. A container of an unknown type (only possible with data edited by hand) is ignored.
    /// Returns every rule the input breaks; when there is any, nothing changes.
    /// </summary>
    public IReadOnlyList<ValidationError> Update(
        string? name,
        int? widthMm,
        int? depthMm,
        IEnumerable<ContainerPlacement> containers)
    {
        var errors = new List<ValidationError>();
        var trimmed = CheckName(name, errors);
        var widthValid = CheckSize(widthMm, nameof(WidthMm), WidthRequired, WidthOutOfRange, errors);
        var depthValid = CheckSize(depthMm, nameof(DepthMm), DepthRequired, DepthOutOfRange, errors);
        if (widthValid || depthValid)
        {
            var known = containers.Where(container => container.Footprint is not null).ToList();
            if (widthValid && known.Any(container => !container.FitsWidth(widthMm!.Value)))
            {
                errors.Add(new ValidationError(nameof(WidthMm), WidthTooSmallForContainers));
            }

            if (depthValid && known.Any(container => !container.FitsDepth(depthMm!.Value)))
            {
                errors.Add(new ValidationError(nameof(DepthMm), DepthTooSmallForContainers));
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        Name = trimmed;
        WidthMm = widthMm!.Value;
        DepthMm = depthMm!.Value;
        return [];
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

    /// <summary>Returns whether the size is valid.</summary>
    private static bool CheckSize(
        int? sizeMm,
        string field,
        string required,
        string outOfRange,
        List<ValidationError> errors)
    {
        if (sizeMm is null)
        {
            errors.Add(new ValidationError(field, required));
            return false;
        }

        if (sizeMm < MinSizeMm || sizeMm > MaxSizeMm)
        {
            errors.Add(new ValidationError(field, outOfRange));
            return false;
        }

        return true;
    }
}
