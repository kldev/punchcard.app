using Dapper;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Notifications;

/// <summary>app.notification_read: marks one notification of @user_id read, or all (null).</summary>
public sealed record NotificationRead(long? NotificationId) : IProcedure<bool>
{
    public string Name => "app.notification_read";

    public DynamicParameters Parameters() => new DynamicParameters().Id("notification_id", NotificationId);

    public bool Result(DynamicParameters output) => true;
}

/// <summary>app.notification_delete: deletes one notification of @user_id, or all (null).</summary>
public sealed record NotificationDelete(long? NotificationId) : IProcedure<bool>
{
    public string Name => "app.notification_delete";

    public DynamicParameters Parameters() => new DynamicParameters().Id("notification_id", NotificationId);

    public bool Result(DynamicParameters output) => true;
}

internal static class NotificationRules
{
    /// <summary>An owner acting as somebody reads their notifications but changes none (51310).</summary>
    public static void NotActingAs(Common.ICurrentPerson person)
    {
        if (person.ActedBy is not null)
            throw new RefusedException([
                new Problem(51310, null, "Acting as somebody, nobody changes their notifications."),
            ]);
    }
}
