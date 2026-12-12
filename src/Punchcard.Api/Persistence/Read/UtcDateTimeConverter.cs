using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Punchcard.Api.Persistence.Read;

/// <summary>datetime2 columns hold UTC; EF would read them as DateTimeKind.Unspecified.</summary>
public sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, DateTime>(v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
