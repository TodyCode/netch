using Netch.Models;
using System.Net.Sockets;

namespace Netch.Servers;

public enum Hysteria2IPVersion
{
    Auto,
    IPv4,
    IPv6
}

public class Hysteria2Server : Server
{
    public override string Type { get; } = "Hysteria2";

    public Hysteria2IPVersion IPVersion { get; set; } = Hysteria2IPVersion.Auto;

    public override AddressFamily GetAddressFamily() => IPVersion switch
    {
        Hysteria2IPVersion.IPv4 => AddressFamily.InterNetwork,
        Hysteria2IPVersion.IPv6 => AddressFamily.InterNetworkV6,
        _ => AddressFamily.Unspecified
    };
    
    public override string MaskedData()
    {
        return $"Auth configured: {!string.IsNullOrEmpty(Auth)}, IP version: {IPVersion}, Insecure: {Insecure}";
    }

    /// <summary>
    ///     认证密码
    /// </summary>
    public string Auth { get; set; } = string.Empty;

    /// <summary>
    ///     SNI
    /// </summary>
    public string Sni { get; set; } = string.Empty;

    /// <summary>
    ///     是否跳过证书验证
    /// </summary>
    public bool Insecure { get; set; } = false;

    /// <summary>
    ///     混淆类型 (salamander 等)
    /// </summary>
    public string Obfs { get; set; } = string.Empty;

    /// <summary>
    ///     混淆密码
    /// </summary>
    public string ObfsPassword { get; set; } = string.Empty;

    /// <summary>
    ///     上传带宽限制 (例如: 100 mbps)
    /// </summary>
    public string Up { get; set; } = string.Empty;

    /// <summary>
    ///     下载带宽限制 (例如: 100 mbps)
    /// </summary>
    public string Down { get; set; } = string.Empty;
}
