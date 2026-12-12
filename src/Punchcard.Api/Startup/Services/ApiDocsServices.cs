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

    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddApiDocs()
        {
            builder.Services.AddOpenApi(o =>
            {
                // Request and Response are nested in every slice: CreateAccountRequest, SignInResponse...
                o.CreateSchemaReferenceId = t =>
                    t.Type.IsNested && t.Type.DeclaringType is { } slice
                        ? slice.Name + t.Type.Name
                        : OpenApiOptions.CreateDefaultSchemaReferenceId(t);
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
