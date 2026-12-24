namespace SmartSociety.Application.Infrastructure;

public static class SqlServerHost
{
    public static bool IsLocal(string dataSource)
    {
        if (string.IsNullOrWhiteSpace(dataSource))
            return false;

        var host = dataSource.Trim();
        if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
            host = host.Substring(4);
        var separator = host.IndexOfAny(new[] { '\\', ',' });
        if (separator >= 0)
            host = host.Substring(0, separator);
        host = host.Trim().Trim('[', ']');

        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "(local)", StringComparison.OrdinalIgnoreCase) ||
               host == "." || host == "127.0.0.1" || host == "::1";
    }
}
