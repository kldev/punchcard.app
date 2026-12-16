using Dapper;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// app.month_send: the signed-in person sends their month; the result is its new row version. The version is the one
/// the person saw, null for a month without hours.
/// </summary>
public sealed record MonthSend(DateOnly Month, byte[]? RowVersion, string? Comment) : IProcedure<byte[]>
{
    public string Name => "app.month_send";

    public DynamicParameters Parameters() =>
        new DynamicParameters().Date("month", Month).RowVersion("row_version", RowVersion).Text("comment", Comment, -1);

    public byte[] Result(DynamicParameters output) => output.Get<byte[]>("row_version");
}

/// <summary>app.month_take_back: the signed-in person takes back their sent month; the result is its new row version.</summary>
public sealed record MonthTakeBack(DateOnly Month, byte[]? RowVersion, string? Comment) : IProcedure<byte[]>
{
    public string Name => "app.month_take_back";

    public DynamicParameters Parameters() =>
        new DynamicParameters().Date("month", Month).RowVersion("row_version", RowVersion).Text("comment", Comment, -1);

    public byte[] Result(DynamicParameters output) => output.Get<byte[]>("row_version");
}

/// <summary>app.month_approve: the one who decides approves a sent month of a person; the result is its new row version.</summary>
public sealed record MonthApprove(long EmployeeId, DateOnly Month, byte[]? RowVersion, string? Comment)
    : IProcedure<byte[]>
{
    public string Name => "app.month_approve";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Date("month", Month)
            .RowVersion("row_version", RowVersion)
            .Text("comment", Comment, -1);

    public byte[] Result(DynamicParameters output) => output.Get<byte[]>("row_version");
}

/// <summary>app.month_return: the one who decides returns a sent month of a person; the result is its new row version.</summary>
public sealed record MonthReturn(long EmployeeId, DateOnly Month, byte[]? RowVersion, string? Comment)
    : IProcedure<byte[]>
{
    public string Name => "app.month_return";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Date("month", Month)
            .RowVersion("row_version", RowVersion)
            .Text("comment", Comment, -1);

    public byte[] Result(DynamicParameters output) => output.Get<byte[]>("row_version");
}

/// <summary>app.month_reopen: an owner reopens an approved month of a person; the result is its new row version.</summary>
public sealed record MonthReopen(long EmployeeId, DateOnly Month, byte[]? RowVersion, string? Comment)
    : IProcedure<byte[]>
{
    public string Name => "app.month_reopen";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Date("month", Month)
            .RowVersion("row_version", RowVersion)
            .Text("comment", Comment, -1);

    public byte[] Result(DynamicParameters output) => output.Get<byte[]>("row_version");
}

/// <summary>
/// app.month_comment_add: a comment on a month without an action; a person's month, or one's own (EmployeeId null). The
/// result is the new comment's id.
/// </summary>
public sealed record MonthCommentAdd(long? EmployeeId, DateOnly Month, string? Comment) : IProcedure<long>
{
    public string Name => "app.month_comment_add";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Date("month", Month)
            .Text("comment", Comment, -1)
            .Output("comment_id", System.Data.DbType.Int64);

    public long Result(DynamicParameters output) => output.Get<long>("comment_id");
}
