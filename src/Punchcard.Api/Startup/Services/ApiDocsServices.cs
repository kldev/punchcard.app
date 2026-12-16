using Microsoft.AspNetCore.OpenApi;

namespace Punchcard.Api.Startup.Services;

/// <summary>
/// The OpenAPI document and Scalar at /docs. Only in Development or with ScalarVisible=true: the document describes the
/// whole API, so hiding Scalar alone would not be enough.
/// </summary>
public static class ApiDocs
{
    public const string Route = "/docs";
    public const string Title = "Punchcard API";
    public const string VisibleSetting = "ScalarVisible";

    public static bool Visible(WebApplication app) =>
        app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>(VisibleSetting);

    /// <summary>
    /// Request and Response are nested in every slice: CreateAccountRequest, SignInResponse... A generic type is named by
    /// its arguments the same way, SliceResponseOfListMonthsResponse, so each list has its own schema (the default name,
    /// SliceResponseOfResponse, was one schema for every list). Null: the default name.
    /// </summary>
    private static string? SchemaName(Type type)
    {
        if (type.IsGenericType && !type.IsGenericTypeDefinition && type.GetGenericArguments().All(a => a.IsNested))
        {
            var name = type.Name[..type.Name.IndexOf('`')];
            return name + "Of" + string.Concat(type.GetGenericArguments().Select(a => SchemaName(a)));
        }
        return type.IsNested && type.DeclaringType is { } slice ? slice.Name + type.Name : null;
    }

    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddApiDocs()
        {
            builder.Services.AddOpenApi(o =>
            {
                o.CreateSchemaReferenceId = t => SchemaName(t.Type) ?? OpenApiOptions.CreateDefaultSchemaReferenceId(t);
                o.AddDocumentTransformer(
                    (document, _, _) =>
                    {
                        document.Info.Title = Title;
                        document.Info.Description = "Accounts and sign-in with a session cookie.";
                        return Task.CompletedTask;
                    }
                );
            });
            return builder;
        }
    }
}
