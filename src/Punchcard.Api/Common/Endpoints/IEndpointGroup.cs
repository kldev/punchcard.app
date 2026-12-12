using System.Reflection;

namespace Punchcard.Api.Common.Endpoints;

/// <summary>One area's endpoints: tags and what they share (a session, a transaction). A new area is a new class.</summary>
public interface IEndpointGroup
{
    void Map(IEndpointRouteBuilder app);
}

public static class EndpointGroups
{
    /// <summary>Maps every <see cref="IEndpointGroup"/> of the assemblies (the API by default); Program.cs does not change.</summary>
    public static IEndpointRouteBuilder MapEndpointGroups(this IEndpointRouteBuilder app, params Assembly[] assemblies)
    {
        if (assemblies.Length == 0)
            assemblies = [typeof(Program).Assembly];

        var groups = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type =>
                type.IsAssignableTo(typeof(IEndpointGroup)) && type is { IsInterface: false, IsAbstract: false }
            )
            // Stable order: it decides the order of operations and tags in the OpenAPI document.
            .OrderBy(type => type.FullName, StringComparer.Ordinal);

        foreach (var group in groups)
            ((IEndpointGroup)Activator.CreateInstance(group)!).Map(app);

        return app;
    }
}
