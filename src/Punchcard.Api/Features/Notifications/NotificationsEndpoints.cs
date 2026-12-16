using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Notifications;

/// <summary>The signed-in person's own notifications: anybody signed in, no capability.</summary>
public sealed class NotificationsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Notifications").RequireSignedIn();

        ListMyNotifications.Map(group);
        CountUnreadNotifications.Map(group);
        ReadNotifications.Map(group);
        DeleteNotifications.Map(group);
    }
}
