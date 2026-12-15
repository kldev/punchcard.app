using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Hours;

/// <summary>Hours: every endpoint needs a session; everyone records and reads only their own.</summary>
public sealed class HoursEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Hours").RequireSignedIn();

        GetWeek.Map(group);
        SaveWeek.Map(group);
    }
}
