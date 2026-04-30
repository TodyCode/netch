using System.Net;
using System.Text.Json;
using Netch.Controllers;
using Netch.Interfaces;
using Netch.Models;
using Netch.Utils;

namespace Netch.Servers;

public class Hysteria2Controller : IServerController
{
    private class Hysteria2Guard : Guard
    {
        public Hysteria2Guard() : base("hysteria.exe") { }

        public override string Name => "Hysteria 2";

        protected override IEnumerable<string> StartedKeywords => new[] { "listening", "started", "client mode" };

        protected override IEnumerable<string> FailedKeywords => new[] { "error", "failed", "fatal" };

        public Task Start(string configPath)
        {
            return StartGuardAsync($"client -c \"{configPath}\"");
        }
    }

    private Hysteria2Guard? _guard;

    public string Name => "Hysteria 2";
    public ushort? Socks5LocalPort { get; set; }
    public string? LocalAddress { get; set; }

    public async Task<Socks5Server> StartAsync(Server s)
    {
        var binPath = Path.Combine(Global.NetchDir, "bin", "hysteria.exe");
        if (!File.Exists(binPath))
        {
            var binDir = Path.Combine(Global.NetchDir, "bin");
            if (!Directory.Exists(binDir)) Directory.CreateDirectory(binDir);
            var url = "https://github.com/apernet/hysteria/releases/latest/download/hysteria-windows-amd64.exe";
            await WebUtil.DownloadFileAsync(url, binPath);
        }

        _guard = new Hysteria2Guard();
        var server = (Hysteria2Server)s;
        var config = new Dictionary<string, object>
        {
            { "server", $"{await server.AutoResolveHostnameAsync()}:{server.Port}" },
            { "socks5", new { listen = $"{this.LocalAddress()}:{this.Socks5LocalPort()}" } }
        };

        if (!string.IsNullOrWhiteSpace(server.Auth))
            config.Add("auth", server.Auth);

        var tls = new Dictionary<string, object>();
        if (!string.IsNullOrWhiteSpace(server.Sni)) tls.Add("sni", server.Sni);
        if (server.Insecure) tls.Add("insecure", true);
        if (tls.Count > 0) config.Add("tls", tls);

        var obfs = new Dictionary<string, object>();
        if (!string.IsNullOrWhiteSpace(server.Obfs))
        {
            obfs.Add("type", server.Obfs);
            obfs.Add(server.Obfs, new { password = server.ObfsPassword });
            config.Add("obfs", obfs);
        }

        var bw = new Dictionary<string, object>();
        if (!string.IsNullOrWhiteSpace(server.Up)) bw.Add("up", server.Up);
        if (!string.IsNullOrWhiteSpace(server.Down)) bw.Add("down", server.Down);
        if (bw.Count > 0) config.Add("bandwidth", bw);

        await File.WriteAllTextAsync(Constants.TempConfig, JsonSerializer.Serialize(config, Global.NewCustomJsonSerializerOptions()));

        await _guard.Start(Path.GetFullPath(Constants.TempConfig));

        return new Socks5Server(IPAddress.Loopback.ToString(), this.Socks5LocalPort(), server.Hostname);
    }

    public Task StopAsync()
    {
        return _guard?.StopAsync() ?? Task.CompletedTask;
    }
}
