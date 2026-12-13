using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GhmaasBaladi.Infrastructure.Persistence.Configurations;

/// <summary>Maps an immutable-by-convention value to a <c>jsonb</c> column through explicit DTOs.</summary>
internal static class JsonColumn
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static ValueConverter<TModel, string> Converter<TModel, TJson>(
        Func<TModel, TJson> toJson,
        Func<TJson, TModel> fromJson) =>
        new(
            model => JsonSerializer.Serialize(toJson(model), Options),
            json => fromJson(JsonSerializer.Deserialize<TJson>(json, Options)!));

    /// <summary>Compares by serialized content so EF detects changes to the value.</summary>
    public static ValueComparer<TModel> Comparer<TModel, TJson>(Func<TModel, TJson> toJson, Func<TJson, TModel> fromJson) =>
        new(
            (a, b) => Serialize(a, toJson) == Serialize(b, toJson),
            v => Serialize(v, toJson).GetHashCode(StringComparison.Ordinal),
            v => fromJson(JsonSerializer.Deserialize<TJson>(Serialize(v, toJson), Options)!));

    private static string Serialize<TModel, TJson>(TModel? value, Func<TModel, TJson> toJson) =>
        value is null ? "null" : JsonSerializer.Serialize(toJson(value), Options);
}
