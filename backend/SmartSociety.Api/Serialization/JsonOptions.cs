using System.Text.Json;
using System.Text.Json.Serialization;
using SmartSociety.Domain.Dates;
using SmartSociety.Domain.Residents;

namespace SmartSociety.Api.Serialization;

public static class JsonOptions
{
    public static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        return options;
    }

    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Converters.Add(new CivilDateJsonConverter());
        options.Converters.Add(new JsonStringEnumConverter<ResidentStatus>());
    }
}
