using System.Data;
using System.Text.Json;
using Dapper;

namespace Punchcard.Api.Persistence;

public static class ProcedureParameters
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>bigint: an id, such as @user_id.</summary>
    public static DynamicParameters Id(this DynamicParameters p, string name, long? value)
    {
        p.Add(name, value, DbType.Int64);
        return p;
    }

    /// <summary>bit: a yes or no.</summary>
    public static DynamicParameters Bit(this DynamicParameters p, string name, bool? value)
    {
        p.Add(name, value, DbType.Boolean);
        return p;
    }

    /// <summary>binary(size): hashes and keys, never row versions (see RowVersion)</summary>
    public static DynamicParameters Bytes(this DynamicParameters p, string name, byte[]? value, int size)
    {
        p.Add(name, value, DbType.Binary, size: size);
        return p;
    }

    /// <summary>date</summary>
    public static DynamicParameters Date(this DynamicParameters p, string name, DateOnly? value)
    {
        p.Add(name, value?.ToDateTime(TimeOnly.MinValue), DbType.Date);
        return p;
    }

    /// <summary>int</summary>
    public static DynamicParameters Int(this DynamicParameters p, string name, int? value)
    {
        p.Add(name, value, DbType.Int32);
        return p;
    }

    /// <summary>nvarchar(size): text people type.</summary>
    public static DynamicParameters Text(this DynamicParameters p, string name, string? value, int size)
    {
        p.Add(name, value, DbType.String, size: size);
        return p;
    }

    /// <summary>varchar(size): codes and keys, such as a status code or a project code.</summary>
    public static DynamicParameters Code(this DynamicParameters p, string name, string? value, int size = 30)
    {
        p.Add(name, value, DbType.AnsiString, size: size);
        return p;
    }

    /// <summary>nvarchar(max) with the value as JSON: a list for OPENJSON, such as the changed cells of a week.</summary>
    public static DynamicParameters Json<T>(this DynamicParameters p, string name, T value)
    {
        p.Add(name, JsonSerializer.Serialize(value, JsonOptions), DbType.String, size: -1);
        return p;
    }

    /// <summary>binary(8) in and out: the row version the person saw (null: none yet); after the call, the new one.</summary>
    public static DynamicParameters RowVersion(this DynamicParameters p, string name, byte[]? value)
    {
        p.Add(name, value, DbType.Binary, ParameterDirection.InputOutput, size: 8);
        return p;
    }

    /// <summary>An output parameter with no input, such as the id of a new row: @id ... = NULL OUTPUT.</summary>
    public static DynamicParameters Output(this DynamicParameters p, string name, DbType type, int? size = null)
    {
        p.Add(name, dbType: type, direction: ParameterDirection.Output, size: size);
        return p;
    }
}
