using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GroundWerk.Infrastructure.Conversions;

/// <summary>
/// Marks a time read back from SQL as UTC. datetime2 keeps no kind, and every time is saved in UTC
/// from TimeProvider, so GroundWerkDbContext applies this to every DateTime property.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
