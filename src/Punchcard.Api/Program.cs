using Punchcard.Api.Startup.Pipeline;
using Punchcard.Api.Startup.Services;


var builder = WebApplication.CreateBuilder(args);
{
    builder.AddPersistence();
    builder.AddHealthChecks();
    builder.AddCurrentPerson();
}

var app = builder.Build();
{

    app.MapPunchcardEndpoints();
    app.UseHttpsRedirection();    
}

await app.RunAsync();
return 0;

public partial class Program;