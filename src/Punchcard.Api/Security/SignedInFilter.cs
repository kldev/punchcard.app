using Punchcard.Api.Common;

namespace Punchcard.Api.Security;

/// <summary>401 before the handler when the request has no valid session.</summary>
internal sealed class SignedInFilter(ICurrentPerson person) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        person.UserId is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign in first.")
            : await next(context);
}

public static class SignedInEndpoints
{
    /// <summary>Every endpoint of the group needs a signed-in person.</summary>
    public static TBuilder RequireSignedIn<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter<TBuilder, SignedInFilter>();
        return builder;
    }
}
