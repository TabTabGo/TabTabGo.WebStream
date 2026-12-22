using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TabTabGo.WebStream.EFCore.Shared;

/// <summary>
/// The value comparer of the <c>ExtraProperties</c> dictionary of every WebStream entity. Core's converter stores the dictionary
/// as JSON but gives EF no way to compare it, so without this an in-place change (<c>entity.ExtraProperties["k"] = v</c>) is not
/// seen as a change and is not saved. Core 8.0.1 has no comparer; Core 10 adds one, which this replaces so every line tracks changes
/// the same way. No column or snapshot changes: only change tracking.
/// </summary>
internal static class ExtraPropertiesComparer
{
    public const string PropertyName = "ExtraProperties";

    public static readonly ValueComparer<IDictionary<string, object>> Comparer = new(
        (left, right) => Same(left, right),
        value => Hash(value),
        value => Snapshot(value));

    /// <summary>Applies the comparer to the <c>ExtraProperties</c> property of the entity; call it after Core's entity mapping.</summary>
    public static EntityTypeBuilder<T> UseExtraPropertiesComparer<T>(this EntityTypeBuilder<T> builder)
        where T : class
    {
        builder.Property<IDictionary<string, object>>(PropertyName).Metadata.SetValueComparer(Comparer);
        return builder;
    }

    private static bool Same(IDictionary<string, object>? left, IDictionary<string, object>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach (var (key, value) in left)
        {
            if (!right.TryGetValue(key, out var other) || Json(value) != Json(other))
            {
                return false;
            }
        }

        return true;
    }

    // order independent, like the equality
    private static int Hash(IDictionary<string, object>? value)
    {
        var hash = 0;
        foreach (var (key, item) in value ?? new Dictionary<string, object>())
        {
            hash ^= HashCode.Combine(key, Json(item));
        }

        return hash;
    }

    // justified: EF's snapshot delegate is typed non-null, but a null column value must stay null in the snapshot
    private static IDictionary<string, object> Snapshot(IDictionary<string, object>? value) =>
        value is null ? null! : new Dictionary<string, object>(value);

    private static string Json(object? value) => JsonSerializer.Serialize(value);
}
