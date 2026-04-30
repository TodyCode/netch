using Netch.Models;

namespace Netch.Servers;

public class Hysteria2Server : Server
{
    public override string Type { get; } = "Hysteria2";
    
    public override string MaskedData()
    {
        return Auth;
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
