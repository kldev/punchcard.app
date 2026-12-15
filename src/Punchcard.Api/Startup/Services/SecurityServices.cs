using Punchcard.Api.Common;
using Punchcard.Api.Security;

namespace Punchcard.Api.Startup.Services;

public static class SecurityServices
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddCurrentPerson()
        {
            // One object per request: the middleware fills it as CurrentPerson, everybody else sees it as ICurrentPerson.
            builder.Services.AddScoped<CurrentPerson>();
            builder.Services.AddScoped<ICurrentPerson>(sp => sp.GetRequiredService<CurrentPerson>());
            builder
                .Services.AddOptions<SessionLifetimeOptions>()
                .BindConfiguration("Session")
                .ValidateDataAnnotations()
                .ValidateOnStart();
            builder
                .Services.AddOptions<SignInLockOptions>()
                .BindConfiguration("SignIn")
                .ValidateDataAnnotations()
                .ValidateOnStart();
            builder
                .Services.AddOptions<PasswordOptions>()
                .BindConfiguration("Passwords")
                .ValidateDataAnnotations()
                .ValidateOnStart();
            builder.Services.AddSingleton<ISessionStore, SessionStore>();
            return builder;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>Before the endpoints, so every handler sees the person of the session.</summary>
        public WebApplication UseCurrentPerson()
        {
            app.UseMiddleware<SessionMiddleware>();
            return app;
        }
    }
}
