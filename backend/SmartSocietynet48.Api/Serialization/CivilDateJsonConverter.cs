using System;
using System.Globalization;
using Newtonsoft.Json;

namespace SmartSocietynet48.Api.Serialization
{
    public sealed class CivilDateJsonConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            var type = Nullable.GetUnderlyingType(objectType) ?? objectType;
            return type == typeof(CivilDate);
        }

        public override void WriteJson(
            JsonWriter writer, object value, JsonSerializer serializer)
        {
            writer.WriteValue(((CivilDate)value).ToString("yyyy-MM-dd"));
        }

        public override object ReadJson(
            JsonReader reader, Type objectType, object existingValue,
            JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
            {
                if (Nullable.GetUnderlyingType(objectType) != null)
                    return null;
                throw new JsonSerializationException(
                    "A non-null civil date is required.");
            }

            if (reader.TokenType != JsonToken.String)
                throw new JsonSerializationException(
                    "A civil date must use the YYYY-MM-DD string form.");
            CivilDate parsed;
            if (!CivilDate.TryParseExact(
                    Convert.ToString(reader.Value, CultureInfo.InvariantCulture),
                    "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed))
            {
                throw new JsonSerializationException(
                    "A civil date must use the YYYY-MM-DD string form.");
            }
            return parsed;
        }
    }
}
