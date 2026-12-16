using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// Months: every endpoint needs a session. A person reads, sends and takes back their own months; the current
/// supervisor, or an owner for people without one, decides about the months of others.
/// </summary>
public sealed class MonthsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Months").RequireSignedIn();

        ListMyMonths.Map(group);
        GetMyMonth.Map(group);
        SendMonth.Map(group);
        TakeBackMonth.Map(group);
        ListMonths.Map(group);
        GetMonth.Map(group);
        ApproveMonth.Map(group);
        ApproveMonths.Map(group);
        ReturnMonth.Map(group);
        ReopenMonth.Map(group);
        CommentOnMonth.Map(group);
    }
}
