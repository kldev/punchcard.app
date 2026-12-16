using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Projects;

/// <summary>
/// POST /api/projects: a manager or an owner adds a project; it starts as planned (docs/domain.md, Project). The code is
/// kept in upper case. Refused, all at once: the code (51020), the name (51021), the end before the start (51022),
/// planned hours not above 0 or not in quarters of an hour (51023), all 400; a taken code is 409 (51908). Anyone else
/// gets 403 (51300).
/// </summary>
public static class CreateProject
{
    public sealed record Request(
        [property: Required, MaxLength(ProjectColumns.Code)] string Code,
        [property: Required, MaxLength(ProjectColumns.Name)] string Name,
        [property: Required] DateOnly StartsOn,
        DateOnly? EndsOn = null,
        decimal? PlannedHours = null
    );

    public sealed record Command(string Code, string Name, DateOnly StartsOn, DateOnly? EndsOn, decimal? PlannedHours)
        : ICommand<ListProjects.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Projects.Create, Endpoint)
            .RequireCapability(Capability.ManageProjects)
            .WithName(nameof(CreateProject))
            .WithSummary("Add a project");

    private static async Task<Created<ListProjects.Response>> Endpoint(
        Request request,
        ISender sender,
        CancellationToken ct
    )
    {
        var created = await sender.Send(
            new Command(request.Code, request.Name, request.StartsOn, request.EndsOn, request.PlannedHours),
            ct
        );
        return TypedResults.Created(ApiEndpoints.Projects.OneOf(created.Code), created);
    }

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, ListProjects.Response>
    {
        public async ValueTask<ListProjects.Response> Handle(Command command, CancellationToken ct)
        {
            var code = ProjectCode.Normalize(command.Code);
            var (minutes, plannedProblem) = PlannedHours.ToMinutes(command.PlannedHours);
            // The rules the procedure cannot see as typed: the code before it is cut, hours before they are minutes.
            if (new[] { ProjectCode.Check(code), plannedProblem }.OfType<Problem>().ToList() is { Count: > 0 } problems)
                throw new RefusedException(problems);

            var name = command.Name.Trim();
            await db.CallAsync(new ProjectCreate(code, name, command.StartsOn, command.EndsOn, minutes), ct);
            return new ListProjects.Response(
                code,
                name,
                ProjectStatus.Planned,
                command.StartsOn,
                command.EndsOn,
                PlannedHours.FromMinutes(minutes),
                0,
                0
            );
        }
    }
}
