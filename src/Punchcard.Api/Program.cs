using Punchcard.Api.Seed;
using Punchcard.Api.Startup.Pipeline;
using Punchcard.Api.Startup.Services;

var seed = args.Contains("--seed");
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--seed").ToArray());
{
    builder.AddServiceDefaults();
    builder.AddErrorHandling();
    builder.AddPersistence();
    builder.AddHandlers();
    builder.AddHealthChecks();
    builder.AddCurrentPerson();
    builder.AddSeed();
    builder.AddApiDocs();
}

var app = builder.Build();

// One-shot: create the seeded accounts and exit (docker compose service "seed").
if (seed)
    return await app.Services.GetRequiredService<SeedAccounts>().RunAsync(CancellationToken.None);

{
    app.UseHttpsRedirection(); // first: an http request is redirected before its session is checked
    app.UseExceptionHandler();
    app.UseSpaFiles();
    app.UseCurrentPerson();
    app.MapPunchcardEndpoints();
    app.MapSpaFallback();
}

await app.RunAsync();
return 0;

public partial class Program;
