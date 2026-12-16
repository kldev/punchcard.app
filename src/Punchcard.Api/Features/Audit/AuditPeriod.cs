using System.ComponentModel.DataAnnotations;
using Punchcard.Api.Common;

namespace Punchcard.Api.Features.Audit;

/// <summary>
/// The days of the company (Poland) an audit list covers, both counted; either may be left out. Checked by the built-in
/// validation (400 with errors by field).
/// </summary>
public abstract class AuditPeriod : IValidatableObject
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    [Range(1, int.MaxValue)]
    public int? Page { get; init; }

    [Range(1, Slices.MaxPageSize)]
    public int? PageSize { get; init; }

    /// <summary>From the start of From, in UTC; null: from the beginning.</summary>
    internal DateTime? StartUtc => From is { } from ? CompanyCalendar.StartUtc(from) : null;

    /// <summary>Before the start of the day after To, in UTC; null: until now.</summary>
    internal DateTime? EndUtc => To is { } to ? CompanyCalendar.StartUtc(to.AddDays(1)) : null;

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From > To)
            yield return new ValidationResult("The period starts after it ends.", [nameof(From), nameof(To)]);
    }
}
