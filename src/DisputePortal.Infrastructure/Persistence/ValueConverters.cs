using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DisputePortal.Infrastructure.Persistence;

/// <summary>
/// Stores instants as UTC ticks (INTEGER). Normalising to UTC makes ordering and range comparisons
/// correct in SQL regardless of the offset a value was created with.
/// </summary>
public sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
    value => value.UtcTicks,
    ticks => new DateTimeOffset(ticks, TimeSpan.Zero));

/// <summary>
/// Stores money in minor units (cents) as INTEGER: exact, sortable and summable in SQL,
/// with no floating-point or provider-specific decimal behaviour.
/// </summary>
public sealed class MinorUnitsConverter() : ValueConverter<decimal, long>(
    value => (long)decimal.Round(value * 100m, 0, MidpointRounding.AwayFromZero),
    cents => cents / 100m);
