using Punchcard.Api.Common;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Security;

public static class RoleEndpoints
{
    /// <summary>A person's roles do not allow the action (docs/domain-library.md): 403.</summary>
    public const int NotAllowed = 51300;

    /// <summary>
    /// The endpoint needs one of the roles (<see cref="AccountRole"/>). Without any: 403 before the handler, as refusal
    /// 51300 - the same ProblemDetails as a refusal from a procedure. A session is required by the group, so it is checked
    /// first.
    /// </summary>
    public static TBuilder RequireRole<TBuilder>(this TBuilder builder, params string[] roles)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(
            (context, next) =>
            {
                var person = context.HttpContext.RequestServices.GetRequiredService<ICurrentPerson>();
                return roles.Any(person.HasRole)
                    ? next(context)
                    : throw new RefusedException([new Problem(NotAllowed, null, "Your roles do not allow this.")]);
            }
        );
}
