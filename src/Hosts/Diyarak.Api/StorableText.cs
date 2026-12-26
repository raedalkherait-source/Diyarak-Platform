using System.Text.Json;
using System.Text.Json.Serialization;

namespace Diyarak.Api;

/// <summary>
/// Text that PostgreSQL cannot store, or .NET cannot read, is refused with 400 where requests come in
/// (ADR-0160). That is a NUL character, and half of a surrogate pair such as <c>"\ud800"</c>. No
/// keyboard produces either.
/// </summary>
internal static class StorableText
{
    internal static void Validate(string? text)
    {
        if (text is not null && text.Contains('\0', StringComparison.Ordinal))
            throw new JsonException("The text contains a NUL character.");
    }

    internal static void Validate(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                try
                {
                    Validate(element.GetString());
                }
                catch (InvalidOperationException exception)
                {
                    throw new JsonException("The text is not valid Unicode.", exception);
                }

                break;

            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                    Validate(item);
                break;

            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject())
                    Validate(property.Value);
                break;
        }
    }
}

/// <summary>For requests that are bound to a type with text in it.</summary>
internal sealed class StorableStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? text = reader.GetString();
        StorableText.Validate(text);
        return text;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

/// <summary>For requests that a parser of ours reads.</summary>
internal sealed class StorableElementConverter : JsonConverter<JsonElement>
{
    public override JsonElement Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        JsonElement element = JsonElement.ParseValue(ref reader);
        StorableText.Validate(element);
        return element;
    }

    public override void Write(Utf8JsonWriter writer, JsonElement value, JsonSerializerOptions options) =>
        value.WriteTo(writer);
}
