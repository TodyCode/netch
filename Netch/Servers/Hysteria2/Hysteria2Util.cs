using System.Web;
using Netch.Interfaces;
using Netch.Models;
using Netch.Utils;

namespace Netch.Servers;

public class Hysteria2Util : IServerUtil
{
    public ushort Priority { get; } = 3;
    public string TypeName { get; } = "Hysteria2";
    public string FullName { get; } = "Hysteria 2";
    public string ShortName { get; } = "HY2";
    public string[] UriScheme { get; } = { "hy2", "hysteria2" };
    public Type ServerType { get; } = typeof(Hysteria2Server);

    public void Edit(Server s)
    {
        new Hysteria2Form((Hysteria2Server)s).ShowDialog();
    }

    public void Create()
    {
        new Hysteria2Form().ShowDialog();
    }

    public string GetShareLink(Server s)
    {
        var server = (Hysteria2Server)s;
        var query = new List<string>();
        if (!string.IsNullOrEmpty(server.Sni)) query.Add($"sni={HttpUtility.UrlEncode(server.Sni)}");
        if (server.Insecure) query.Add("insecure=1");
        if (!string.IsNullOrEmpty(server.Obfs)) query.Add($"obfs={HttpUtility.UrlEncode(server.Obfs)}");
        if (!string.IsNullOrEmpty(server.ObfsPassword)) query.Add($"obfs-password={HttpUtility.UrlEncode(server.ObfsPassword)}");

        // Netch-specific URI extension; standard HY2 links default to Auto.
        if (server.IPVersion != Hysteria2IPVersion.Auto)
            query.Add($"ip-version={server.IPVersion.ToString().ToLowerInvariant()}");

        var qs = string.Join("&", query);
        var auth = string.IsNullOrEmpty(server.Auth) ? "" : $"{HttpUtility.UrlEncode(server.Auth)}@";
        var remark = string.IsNullOrEmpty(server.Remark) ? "" : $"#{HttpUtility.UrlEncode(server.Remark)}";
        
        return $"hy2://{auth}{EndpointUtils.FormatEndpoint(server.Hostname, server.Port)}/?{qs}{remark}";
    }

    public IServerController GetController()
    {
        return new Hysteria2Controller();
    }

    public IEnumerable<Server> ParseUri(string text)
    {
        var parsed = new Hysteria2Server();
        if (text.StartsWith("hy2://"))
            text = text.Substring(6);
        else if (text.StartsWith("hysteria2://"))
            text = text.Substring(12);
        else
            throw new FormatException();

        if (text.Contains("#"))
        {
            parsed.Remark = HttpUtility.UrlDecode(text.Substring(text.IndexOf("#") + 1));
            text = text.Substring(0, text.IndexOf("#"));
        }

        string qs = "";
        if (text.Contains("?"))
        {
            qs = text.Substring(text.IndexOf("?") + 1);
            text = text.Substring(0, text.IndexOf("?"));
        }

        if (text.EndsWith("/")) text = text.Substring(0, text.Length - 1);

        if (text.Contains("@"))
        {
            parsed.Auth = HttpUtility.UrlDecode(text.Substring(0, text.IndexOf("@")));
            text = text.Substring(text.IndexOf("@") + 1);
        }

        (parsed.Hostname, parsed.Port) = EndpointUtils.ParseEndpoint(text);

        if (!string.IsNullOrEmpty(qs))
        {
            var query = HttpUtility.ParseQueryString(qs);
            parsed.Sni = query.Get("sni") ?? "";
            parsed.Insecure = query.Get("insecure") == "1" || query.Get("insecure") == "true";
            parsed.Obfs = query.Get("obfs") ?? "";
            parsed.ObfsPassword = query.Get("obfs-password") ?? "";
            parsed.IPVersion = query.Get("ip-version")?.ToLowerInvariant() switch
            {
                null or "" or "auto" => Hysteria2IPVersion.Auto,
                "ipv4" => Hysteria2IPVersion.IPv4,
                "ipv6" => Hysteria2IPVersion.IPv6,
                _ => throw new FormatException("Invalid HY2 IP version.")
            };
        }

        return new[] { parsed };
    }

    public bool CheckServer(Server s)
    {
        return s is Hysteria2Server server && server.Port != 0 && EndpointUtils.IsValidHost(server.Hostname);
    }
}
