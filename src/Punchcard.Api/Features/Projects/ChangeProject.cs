using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Projects;

/// <summary>
/// PUT /api/projects/{code}/name: a manager or an owner renames a project. The same name again changes nothing; 204
/// either way. Refused: a project that does not exist (404, 51401), a closed one (409, 51912); anyone else gets 403.
/// </summary>
public static class RenameProject
{
    public sealed record Request([property: Required, MaxLength(ProjectColumns.Name)] string Name);

    public sealed record Command(string Code, string Name) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Projects.Name, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(RenameProject))
            .WithSummary("Change a project's name");

    private static async Task<NoContent> Endpoint(string code, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(code, request.Name), ct);
        return TypedResults.NoContent();
    }

    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new ProjectRename(ProjectCode.OfRoute(command.Code), command.Name.Trim()), ct);
    }
}

/// <summary>
/// PUT /api/projects/{code}/dates: the first and the last day; no last day while the end is open. The same dates again
/// change nothing; 204 either way. Refused: the end before the start (400, 51022), a project that does not exist (404,
/// 51401), a closed one (409, 51912); anyone but a manager or an owner gets 403.
/// </summary>
public static class ChangeProjectDates
{
    public sealed record Request([property: Required] DateOnly StartsOn, DateOnly? EndsOn = null);

    public sealed record Command(string Code, DateOnly StartsOn, DateOnly? EndsOn) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Projects.Dates, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ChangeProjectDates))
            .WithSummary("Change the first and the last day of a project");

    private static async Task<NoContent> Endpoint(string code, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(code, request.StartsOn, request.EndsOn), ct);
        return TypedResults.NoContent();
    }

    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(
                new ProjectDatesChange(ProjectCode.OfRoute(command.Code), command.StartsOn, command.EndsOn),
                ct
            );
    }
}

/// <summary>
/// PUT /api/projects/{code}/planned-hours: how many hours a project should take, such as 600 or 7.5; null clears it.
/// The same number again changes nothing; 204 either way. Refused: not above 0 or not in quarters of an hour (400,
/// 51023), a project that does not exist (404, 51401), a closed one (409, 51912); anyone but a manager or an owner gets
/// 403.
/// </summary>
public static class ChangePlannedHours
{
    public sealed record Request(decimal? PlannedHours);

    public sealed record Command(string Code, decimal? PlannedHours) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Projects.PlannedHours, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ChangePlannedHours))
            .WithSummary("Change how many hours a project should take");

    private static async Task<NoContent> Endpoint(string code, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(code, request.PlannedHours), ct);
        return TypedResults.NoContent();
    }

    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            var code = ProjectCode.OfRoute(command.Code);
            var (minutes, problem) = PlannedHours.ToMinutes(command.PlannedHours);
            if (problem is not null)
                throw new RefusedException([problem]);

            return await db.CallAsync(new ProjectPlannedHoursChange(code, minutes), ct);
        }
    }
}

/// <summary>
/// PUT /api/projects/{code}/status: moves a project along its flow (docs/domain-library.md, Project status): planned to
/// active, active and on_hold back and forth, any of them to closed; closed is final. The same status again changes
/// nothing; 204 either way. Refused: an unknown status (400, 51028), a change the flow does not allow (409, 51903), a
/// project that does not exist (404, 51401); anyone but a manager or an owner gets 403.
/// </summary>
public static class ChangeProjectStatus
{
    public sealed record Request([property: Required] string Status);

    public sealed record Command(string Code, string Status) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Projects.Status, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ChangeProjectStatus))
            .WithSummary("Start, hold, resume or close a project");

    private static async Task<NoContent> Endpoint(string code, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(code, request.Status), ct);
        return TypedResults.NoContent();
    }

    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            var code = ProjectCode.OfRoute(command.Code);
            ProjectStatus.EnsureKnown(command.Status);
            return await db.CallAsync(new ProjectStatusChange(code, command.Status), ct);
        }
    }
}
