using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Internal;

/// <summary>
/// Stores a message payload (<c>object</c>) as a JSON string, the same way for every provider. Reading gives back a
/// <see cref="JsonElement"/>.
/// </summary>
internal static class JsonObjectValueConverter
{
    private static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static readonly ValueConverter<object?, string> Converter = new(
        value => Serialize(value),
        json => Deserialize(json));

    public static readonly ValueComparer<object?> Comparer = new(
        (left, right) => Serialize(left) == Serialize(right),
        value => Serialize(value).GetHashCode(),
        value => Deserialize(Serialize(value)));

    private static string Serialize(object? value) => JsonSerializer.Serialize(value, Options);

    // the stored text is JSON written by Serialize, so it is never the literal null
    private static object? Deserialize(string json) => JsonSerializer.Deserialize<JsonElement>(json, Options);
}
