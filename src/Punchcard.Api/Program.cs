using Punchcard.Api.Seed;
using Punchcard.Api.Startup.Pipeline;
using Punchcard.Api.Startup.Services;


var seed = args.Contains("--seed");
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--seed").ToArray());
{
    builder.AddErrorHandling();
    builder.AddPersistence();
    builder.AddHealthChecks();
    builder.AddCurrentPerson();
    builder.AddSeed();
}

var app = builder.Build();

// One-shot: create the seeded accounts and exit (docker compose service "seed").
if (seed)
    return await app.Services.GetRequiredService<SeedAccounts>().RunAsync(CancellationToken.None);

{
    app.UseExceptionHandler();
    app.UseCurrentPerson();
    app.MapPunchcardEndpoints();
    app.UseHttpsRedirection();    
}

await app.RunAsync();
return 0;

public partial class Program;