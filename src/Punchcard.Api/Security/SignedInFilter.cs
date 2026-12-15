using Punchcard.Api.Common;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Security;

/// <summary>
/// 401 before the handler when the request has no valid session; 403 (51306) when an owner gave the account a temporary
/// password and the endpoint is not one of those <see cref="SignedInEndpoints.AllowedBeforePasswordChange"/> marks.
/// </summary>
internal sealed class SignedInFilter(ICurrentPerson person) : IEndpointFilter
{
    public const int PasswordChangeFirst = 51306;

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (person.UserId is null)
            return SessionCookie.Unauthorized("Sign in first.");

        if (
            person.MustChangePassword
            && context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<AllowedBeforePasswordChangeMarker>() is null
        )
            throw new RefusedException([
                new Problem(PasswordChangeFirst, null, "Change the temporary password first."),
            ]);

        return await next(context);
    }
}

/// <summary>Endpoint metadata: the endpoint answers while the account must change its password.</summary>
internal sealed class AllowedBeforePasswordChangeMarker;

public static class SignedInEndpoints
{
    /// <summary>Every endpoint of the group needs a signed-in person.</summary>
    public static TBuilder RequireSignedIn<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter<TBuilder, SignedInFilter>();
        return builder;
    }

    /// <summary>
    /// The endpoint answers also before a temporary password is changed: who am I, and the change itself.
    /// </summary>
    public static TBuilder AllowedBeforePasswordChange<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder => builder.WithMetadata(new AllowedBeforePasswordChangeMarker());
}
