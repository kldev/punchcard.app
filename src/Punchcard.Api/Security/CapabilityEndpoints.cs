using Punchcard.Api.Common;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Security;

public static class CapabilityEndpoints
{
    /// <summary>A person's roles do not allow the action (docs/domain-library.md): 403.</summary>
    public const int NotAllowed = 51300;

    /// <summary>A project report is for those who see everybody's hours (docs/domain-library.md, Reports): 403.</summary>
    public const int NoProjectReports = 51301;

    /// <summary>
    /// The endpoint needs the capability (<see cref="Capability"/>), which comes from the roles. Without it: 403 before
    /// the handler, as refusal 51300 - the same ProblemDetails as a refusal from a procedure. A session is required by
    /// the group, so it is checked first.
    /// </summary>
    public static TBuilder RequireCapability<TBuilder>(this TBuilder builder, string capability)
        where TBuilder : IEndpointConventionBuilder =>
        builder.Refuse(capability, new Problem(NotAllowed, null, "Your roles do not allow this."));

    /// <summary>A project report: <see cref="Capability.OpenProjectReports"/>, else 403 as refusal 51301.</summary>
    public static TBuilder RequireProjectReports<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.Refuse(
            Capability.OpenProjectReports,
            new Problem(NoProjectReports, null, "Project reports are for a manager or an owner.")
        );

    private static TBuilder Refuse<TBuilder>(this TBuilder builder, string capability, Problem refusal)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(
            (context, next) =>
                context.HttpContext.RequestServices.GetRequiredService<ICurrentPerson>().Can(capability)
                    ? next(context)
                    : throw new RefusedException([refusal])
        );
}
