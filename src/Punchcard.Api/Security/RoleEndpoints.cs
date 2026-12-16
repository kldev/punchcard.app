using Punchcard.Api.Common;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Security;

public static class RoleEndpoints
{
    /// <summary>A person's roles do not allow the action (docs/domain-library.md): 403.</summary>
    public const int NotAllowed = 51300;

    /// <summary>A project report is for those who see everybody's hours (docs/domain-library.md, Reports): 403.</summary>
    public const int NoProjectReports = 51301;

    /// <summary>
    /// The endpoint needs one of the roles (<see cref="AccountRole"/>). Without any: 403 before the handler, as refusal
    /// 51300 - the same ProblemDetails as a refusal from a procedure. A session is required by the group, so it is checked
    /// first.
    /// </summary>
    public static TBuilder RequireRole<TBuilder>(this TBuilder builder, params string[] roles)
        where TBuilder : IEndpointConventionBuilder =>
        builder.Refuse(new Problem(NotAllowed, null, "Your roles do not allow this."), roles);

    /// <summary>A project report: a manager or an owner, else 403 as refusal 51301.</summary>
    public static TBuilder RequireProjectReports<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.Refuse(
            new Problem(NoProjectReports, null, "Project reports are for a manager or an owner."),
            [AccountRole.Manager, AccountRole.Owner]
        );

    /// <summary>The endpoint needs one of the roles; without any, 403 with the refusal.</summary>
    private static TBuilder Refuse<TBuilder>(this TBuilder builder, Problem refusal, string[] roles)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(
            (context, next) =>
            {
                var person = context.HttpContext.RequestServices.GetRequiredService<ICurrentPerson>();
                return roles.Any(person.HasRole) ? next(context) : throw new RefusedException([refusal]);
            }
        );
}
