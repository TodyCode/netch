using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netch.Models;
using Netch.Servers;
using Netch.Utils;

namespace Tests;

[TestClass]
public class Hysteria2IPv6Tests
{
    [DataTestMethod]
    [DataRow("203.0.113.10", "203.0.113.10:443")]
    [DataRow("2001:db8::1", "[2001:db8::1]:443")]
    [DataRow("example.com", "example.com:443")]
    public void EndpointRoundTrip(string host, string endpoint)
    {
        Assert.AreEqual(endpoint, EndpointUtils.FormatEndpoint(host, 443));
        Assert.AreEqual((host, (ushort)443), EndpointUtils.ParseEndpoint(endpoint));
    }

    [DataTestMethod]
    [DataRow("2001:db8::1:443")]
    [DataRow("[2001:db8::1:443")]
    [DataRow("[example.com]:443")]
    [DataRow("example.com:0")]
    [DataRow("example.com:65536")]
    [DataRow("example.com:abc")]
    [DataRow("example.com:")]
    public void InvalidEndpointRejected(string endpoint)
    {
        Assert.ThrowsException<FormatException>(() => EndpointUtils.ParseEndpoint(endpoint));
    }

    [DataTestMethod]
    [DataRow("hy2", "203.0.113.10")]
    [DataRow("hysteria2", "[2001:db8::1]")]
    [DataRow("hy2", "example.com")]
    public void ShareLinkRoundTrip(string scheme, string host)
    {
        var util = new Hysteria2Util();
        var uri = $"{scheme}://p%40ss%3A%2B@{host}:443/?sni=example.com&insecure=1&obfs=salamander&obfs-password=secret&ip-version=ipv6#Test";
        var node = (Hysteria2Server)util.ParseUri(uri).Single();
        Assert.AreEqual(EndpointUtils.NormalizeHost(host), node.Hostname);
        Assert.AreEqual((ushort)443, node.Port);
        Assert.AreEqual("p@ss:+", node.Auth);
        Assert.AreEqual("example.com", node.Sni);
        Assert.IsTrue(node.Insecure);
        Assert.AreEqual("salamander", node.Obfs);
        Assert.AreEqual("secret", node.ObfsPassword);
        Assert.AreEqual(Hysteria2IPVersion.IPv6, node.IPVersion);
        Assert.AreEqual("Test", node.Remark);
        var copy = (Hysteria2Server)util.ParseUri(util.GetShareLink(node)).Single();
        Assert.AreEqual(JsonSerializer.Serialize(node), JsonSerializer.Serialize(copy));
    }

    [DataTestMethod]
    [DataRow("[2001:db8::1]:443")]
    [DataRow("[203.0.113.10]")]
    [DataRow("[2001:db8::1")]
    [DataRow("example.com:443")]
    public void HostFieldRejectsEndpointAndMalformedBrackets(string host)
    {
        Assert.IsFalse(EndpointUtils.IsValidHost(host));
    }

    [TestMethod]
    public void LegacyNodeDefaultsToAuto()
    {
        var node = (Hysteria2Server)new Hysteria2Util().ParseUri("hy2://secret@example.com:443/").Single();
        Assert.AreEqual(Hysteria2IPVersion.Auto, node.IPVersion);
        Assert.AreEqual(AddressFamily.Unspecified, node.GetAddressFamily());
        Assert.AreEqual(Hysteria2IPVersion.Auto, JsonSerializer.Deserialize<Hysteria2Server>("{}")!.IPVersion);
        Assert.IsFalse(node.MaskedData().Contains("secret"));
    }

    [TestMethod]
    public async Task LiteralResolutionRespectsAddressFamilyAsync()
    {
        var node = new Hysteria2Server { Hostname = "[2001:db8::1]", IPVersion = Hysteria2IPVersion.IPv6 };
        Assert.AreEqual(IPAddress.Parse("2001:db8::1"), await node.ResolveAddressAsync());
        node.IPVersion = Hysteria2IPVersion.IPv4;
        Assert.IsNull(await node.ResolveAddressAsync());
        node.Hostname = "203.0.113.10";
        Assert.AreEqual(IPAddress.Parse(node.Hostname), await node.ResolveAddressAsync());
        node.IPVersion = Hysteria2IPVersion.IPv6;
        Assert.IsNull(await node.ResolveAddressAsync());
    }

    [DataTestMethod]
    [DataRow("2001:db8::1", "[2001:db8::1]:443")]
    [DataRow("203.0.113.10", "203.0.113.10:443")]
    public void CoreConfigUsesCorrectEndpointAndPreservesTls(string address, string endpoint)
    {
        var node = new Hysteria2Server { Hostname = "example.com", Port = 443, Auth = "secret", Sni = "tls.example.com" };
        var config = Hysteria2Controller.BuildConfig(node, IPAddress.Parse(address), "127.0.0.1", 1080);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(config));
        Assert.AreEqual(endpoint, json.RootElement.GetProperty("server").GetString());
        Assert.AreEqual("127.0.0.1:1080", json.RootElement.GetProperty("socks5").GetProperty("listen").GetString());
        Assert.AreEqual("tls.example.com", json.RootElement.GetProperty("tls").GetProperty("sni").GetString());
        node.Sni = "";
        config = Hysteria2Controller.BuildConfig(node, IPAddress.Parse(address), "127.0.0.1", 1080);
        using var fallback = JsonDocument.Parse(JsonSerializer.Serialize(config));
        Assert.AreEqual("example.com", fallback.RootElement.GetProperty("tls").GetProperty("sni").GetString());
    }
}
