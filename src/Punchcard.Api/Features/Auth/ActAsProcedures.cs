using System.Data;
using Dapper;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Auth;

/// <summary>app.session_act_as: the owner's session acts as the account from the next request on.</summary>
public sealed record SessionActAs(long? SessionId, long AccountId) : IProcedure<bool>
{
    public string Name => "app.session_act_as";

    public DynamicParameters Parameters() =>
        new DynamicParameters().Id("session_id", SessionId).Id("account_id", AccountId);

    public bool Result(DynamicParameters output) => true;
}

/// <summary>app.session_act_end: the session is the owner's again; false when it acted as nobody.</summary>
public sealed record SessionActEnd(long? SessionId) : IProcedure<bool>
{
    public string Name => "app.session_act_end";

    public DynamicParameters Parameters() =>
        new DynamicParameters().Id("session_id", SessionId).Output("ended", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("ended");
}
