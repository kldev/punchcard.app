using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Assignments;

/// <summary>
/// POST /api/assignments: a manager or an owner assigns an employee to a project from one day to another (no last day:
/// open); 201 with the id, the assignment at Location. Refused, all at once with 400: the end before the start (51022),
/// outside the project or the employment (51024), overlapping another assignment of the person to the project (51025).
/// An employee that does not exist is 404 (51404), a project 404 (51401); a closed project is 409 (51912); anyone else
/// gets 403 (51300).
/// </summary>
public static class CreateAssignment
{
    public sealed record Request(
        [property: Required] long EmployeeId,
        [property: Required, MaxLength(ProjectColumns.Code)] string ProjectCode,
        [property: Required] DateOnly From,
        DateOnly? To = null
    );

    public sealed record Response(long Id);

    public sealed record Command(long EmployeeId, string ProjectCode, DateOnly From, DateOnly? To) : ICommand<long>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Assignments.Create, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(CreateAssignment))
            .WithSummary("Assign an employee to a project");

    private static async Task<Created<Response>> Endpoint(Request request, ISender sender, CancellationToken ct)
    {
        var id = await sender.Send(new Command(request.EmployeeId, request.ProjectCode, request.From, request.To), ct);
        return TypedResults.Created(ApiEndpoints.Assignments.OneOf(id), new Response(id));
    }

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, long>
    {
        public async ValueTask<long> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(
                new AssignmentCreate(
                    command.EmployeeId,
                    ProjectCode.OfRoute(command.ProjectCode),
                    command.From,
                    command.To
                ),
                ct
            );
    }
}

/// <summary>
/// PUT /api/assignments/{id}/dates: the first and the last day of an assignment (no last day: open). The same dates
/// again change nothing; 204 either way. Refused as at the start (400: 51022, 51024, 51025), an assignment that does not
/// exist (404, 51402), one of a closed project (409, 51912); anyone but a manager or an owner gets 403.
/// </summary>
public static class ChangeAssignmentDates
{
    public sealed record Request([property: Required] DateOnly From, DateOnly? To = null);

    public sealed record Command(long Id, DateOnly From, DateOnly? To) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Assignments.Dates, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ChangeAssignmentDates))
            .WithSummary("Change the first and the last day of an assignment");

    private static async Task<NoContent> Endpoint(long id, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, request.From, request.To), ct);
        return TypedResults.NoContent();
    }

    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new AssignmentDatesChange(command.Id, command.From, command.To), ct);
    }
}

/// <summary>
/// DELETE /api/assignments/{id}: removes an assignment made by mistake; 204. Refused: an assignment that does not exist
/// (404, 51402), one of a closed project (409, 51912); anyone but a manager or an owner gets 403. To stop someone
/// working on a project, end the assignment instead (/dates).
/// </summary>
public static class DeleteAssignment
{
    public sealed record Command(long Id) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Assignments.One, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(DeleteAssignment))
            .WithSummary("Remove an assignment made by mistake");

    private static async Task<NoContent> Endpoint(long id, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id), ct);
        return TypedResults.NoContent();
    }

    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new AssignmentDelete(command.Id), ct);
    }
}
