using Dapper;

namespace Punchcard.Api.Persistence;

/// <summary>
/// A write procedure as a type: its name, its parameters with their SQL types and lengths, and how its result is read.
/// One record per procedure, so every caller (a request, the seed, a test) builds the call the same way. @user_id and
/// @problems are not here: <see cref="DbSession"/> adds them, so no caller can act as somebody else.
/// </summary>
public interface IProcedure<out TResult>
{
    string Name { get; }

    DynamicParameters Parameters();

    /// <summary>The result from the OUTPUT parameters, after a successful call.</summary>
    TResult Result(DynamicParameters output);
}
