using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartSociety.Domain.Dates;

public sealed class CivilDateJsonConverter : JsonConverter<CivilDate>
{
    public override CivilDate Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Civil dates must be JSON strings in YYYY-MM-DD form.");
        }

        var value = reader.GetString();
        if (!CivilDate.TryParse(value, out var result))
        {
            throw new JsonException("Civil dates must use the YYYY-MM-DD form.");
        }

        return result;
    }

    public override void Write(Utf8JsonWriter writer, CivilDate value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
