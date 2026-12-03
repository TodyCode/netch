using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Netch.Utils;

public static class EndpointUtils
{
    public static bool TryParseLiteral(string host, [NotNullWhen(true)] out IPAddress? address)
    {
        host = host.Trim();
        if (host.Contains('[') || host.Contains(']'))
        {
            address = null;
            return host.StartsWith('[') && host.EndsWith(']') &&
                IPAddress.TryParse(host[1..^1], out address) &&
                address.AddressFamily == AddressFamily.InterNetworkV6;
        }

        return IPAddress.TryParse(host, out address);
    }

    public static string NormalizeHost(string host)
    {
        host = host.Trim();
        if (TryParseLiteral(host, out var address))
            return address.ToString();
        if (Uri.CheckHostName(host) != UriHostNameType.Dns)
            throw new FormatException("Invalid server host.");
        return host;
    }

    public static bool IsValidHost(string host)
    {
        try
        {
            NormalizeHost(host);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static string FormatEndpoint(string host, ushort port)
    {
        host = NormalizeHost(host);
        if (port == 0)
            throw new FormatException("Invalid server port.");
        return TryParseLiteral(host, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6
            ? $"[{host}]:{port}"
            : $"{host}:{port}";
    }

    public static (string Host, ushort Port) ParseEndpoint(string endpoint)
    {
        string host;
        string portText;
        if (endpoint.StartsWith('['))
        {
            var end = endpoint.IndexOf(']');
            if (end < 0 || end + 1 >= endpoint.Length || endpoint[end + 1] != ':')
                throw new FormatException("Invalid IPv6 endpoint.");
            host = endpoint[..(end + 1)];
            if (!TryParseLiteral(host, out _))
                throw new FormatException("Invalid IPv6 address.");
            portText = endpoint[(end + 2)..];
        }
        else
        {
            var separator = endpoint.IndexOf(':');
            if (separator <= 0 || separator != endpoint.LastIndexOf(':'))
                throw new FormatException("Invalid endpoint; IPv6 requires brackets.");
            host = endpoint[..separator];
            portText = endpoint[(separator + 1)..];
        }

        if (!ushort.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
            throw new FormatException("Invalid server port.");
        return (NormalizeHost(host), port);
    }
}
