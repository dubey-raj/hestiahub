using System;
using System.Net.Http.Formatting;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace SmartSocietynet48.Api.Serialization
{
    public static class JsonConfiguration
    {
        public static void Configure(JsonMediaTypeFormatter formatter)
        {
            if (formatter == null)
                throw new ArgumentNullException(nameof(formatter));
            Configure(formatter.SerializerSettings);
        }

        public static void Configure(JsonSerializerSettings serializer)
        {
            if (serializer == null)
                throw new ArgumentNullException(nameof(serializer));
            serializer.ContractResolver = new CamelCasePropertyNamesContractResolver();
            serializer.NullValueHandling = NullValueHandling.Include;
            serializer.DateTimeZoneHandling = DateTimeZoneHandling.RoundtripKind;
            serializer.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
            serializer.Formatting = Formatting.None;
            serializer.Converters.Add(new CivilDateJsonConverter());
            serializer.Converters.Add(new StringEnumConverter());
        }

        public static JsonSerializerSettings Create()
        {
            var settings = new JsonSerializerSettings();
            Configure(settings);
            return settings;
        }
    }
}
