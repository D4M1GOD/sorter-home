using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SorterHome.Api.Validation;
using SorterHome.Domain.Containers;
using SorterHome.Infrastructure.Database;
using SorterHome.Infrastructure.Rooms;

namespace SorterHome.Api.Containers;

/// <summary>
/// The containers of the rooms of the current household. The routes are nested under the room
/// only where the room is needed (list, create, layout); a container never changes room. The
/// rules live in <see cref="Container"/> and <see cref="ContainerLayout"/>; this controller only
/// reads and writes. Every query goes through the household filter, so a container or room of
/// another household answers 404. Every write that depends on the size of the room locks the room
/// row first (<see cref="RoomLocks"/>), inside a transaction.
/// </summary>
[ApiController]
[Route("api")]
public sealed class ContainersController(SorterHomeDbContext db) : ControllerBase
{
    /// <summary>A container with its item count, computed by the database in the same query.</summary>
    private static readonly Expression<Func<Container, ContainerResponse>> ToResponse = container => new ContainerResponse(
        container.Id,
        container.RoomId,
        container.TypeId,
        container.Name,
        container.XMm,
        container.YMm,
        container.Rotation,
        container.StackPosition,
        container.Items.Count);

    /// <summary>The containers of a room, in the order they were created (the ids are time ordered).</summary>
    [HttpGet("rooms/{roomId:guid}/containers")]
    [ProducesResponseType<IEnumerable<ContainerResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<ContainerResponse>>> GetAll(
        Guid roomId,
        CancellationToken cancellationToken)
    {
        if (!await db.Rooms.AnyAsync(room => room.Id == roomId, cancellationToken))
        {
            return NotFound();
        }

        return await db.Containers
            .Where(container => container.RoomId == roomId)
            .OrderBy(container => container.Id)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);
    }

    [HttpGet("containers/{id:guid}")]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContainerResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var container = await FindResponseAsync(id, cancellationToken);
        return container is null ? NotFound() : container;
    }

    /// <summary>Adds a container to a room. Without a name it gets "Container N".</summary>
    [HttpPost("rooms/{roomId:guid}/containers")]
    [Consumes("application/json")]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContainerResponse>> Create(
        Guid roomId,
        CreateContainerRequest request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockRoomAsync(roomId, cancellationToken);
        var room = await db.Rooms.SingleOrDefaultAsync(r => r.Id == roomId, cancellationToken);
        if (room is null)
        {
            return NotFound();
        }

        // Only the names: what the automatic name needs.
        var names = await db.Containers
            .Where(container => container.RoomId == roomId)
            .Select(container => container.Name)
            .ToListAsync(cancellationToken);
        var result = Container.Create(
            room,
            names,
            request.TypeId,
            request.Name,
            request.XMm,
            request.YMm,
            request.Rotation,
            request.StackPosition);
        if (result.Value is not { } container)
        {
            return this.ValidationProblem(result.Errors);
        }

        db.Containers.Add(container);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // A new container has no items yet.
        var response = new ContainerResponse(
            container.Id,
            container.RoomId,
            container.TypeId,
            container.Name,
            container.XMm,
            container.YMm,
            container.Rotation,
            container.StackPosition,
            0);
        return CreatedAtAction(nameof(Get), new { id = container.Id }, response);
    }

    /// <summary>Changes the name and the place: always the five fields. The type never changes.</summary>
    [HttpPut("containers/{id:guid}")]
    [Consumes("application/json")]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContainerResponse>> Update(
        Guid id,
        UpdateContainerRequest request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockRoomOfContainerAsync(id, cancellationToken);
        var container = await db.Containers
            .Include(c => c.Room)
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (container?.Room is not { } room)
        {
            return NotFound();
        }

        var errors = container.Update(
            room,
            request.Name,
            request.XMm,
            request.YMm,
            request.Rotation,
            request.StackPosition);
        if (errors.Count > 0)
        {
            return this.ValidationProblem(errors);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The container was deleted after it was read and before it was saved.
            return NotFound();
        }

        await transaction.CommitAsync(cancellationToken);
        var response = await FindResponseAsync(id, cancellationToken);
        return response is null ? NotFound() : response;
    }

    /// <summary>
    /// Changes the place of several containers of the room at once: all of them or none. The list
    /// has only the containers that change. Answers those containers, in creation order.
    /// </summary>
    [HttpPut("rooms/{roomId:guid}/containers/layout")]
    [Consumes("application/json")]
    [ProducesResponseType<IEnumerable<ContainerResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<ContainerResponse>>> UpdateLayout(
        Guid roomId,
        UpdateContainerLayoutRequest request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockRoomAsync(roomId, cancellationToken);
        var room = await db.Rooms.SingleOrDefaultAsync(r => r.Id == roomId, cancellationToken);
        if (room is null)
        {
            return NotFound();
        }

        var entries = request.Containers?
            .Select(entry => entry is null
                ? null
                : new LayoutEntry(entry.Id, entry.XMm, entry.YMm, entry.Rotation, entry.StackPosition))
            .ToList();
        var ids = entries?
            .Where(entry => entry?.Id is not null)
            .Select(entry => entry!.Id!.Value)
            .Distinct()
            .ToList() ?? [];
        // One query for the containers of this room that the list names; any other id is not here.
        var containers = await db.Containers
            .Where(container => container.RoomId == roomId && ids.Contains(container.Id))
            .ToDictionaryAsync(container => container.Id, cancellationToken);

        var errors = ContainerLayout.Apply(room, entries, containers);
        if (errors.Count > 0)
        {
            return this.ValidationProblem(errors);
        }

        try
        {
            // EF sends every UPDATE in this transaction: all of them are saved, or none.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A container was deleted after it was read and before it was saved: nothing is saved.
            return NotFound();
        }

        await transaction.CommitAsync(cancellationToken);
        return await db.Containers
            .Where(container => ids.Contains(container.Id))
            .OrderBy(container => container.Id)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Deletes a container. The database deletes its items (cascade); their photos are cleaned in
    /// step 5.5. The levels of its stack are not renumbered: a gap in the stack positions stays.
    /// </summary>
    [HttpDelete("containers/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await db.Containers
            .Where(container => container.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? NotFound() : NoContent();
    }

    private Task<ContainerResponse?> FindResponseAsync(Guid id, CancellationToken cancellationToken) =>
        db.Containers
            .Where(container => container.Id == id)
            .Select(ToResponse)
            .SingleOrDefaultAsync(cancellationToken);
}
