using Netch.Forms;
using Netch.Utils;

namespace Netch.Servers;

[Fody.ConfigureAwait(true)]
public class Hysteria2Form : ServerForm
{
    public Hysteria2Form(Hysteria2Server? server = default)
    {
        server ??= new Hysteria2Server();
        Server = server;
        CreateComboBox("IPVersion", "IP Version", Enum.GetNames<Hysteria2IPVersion>().ToList(),
            s => server.IPVersion = Enum.Parse<Hysteria2IPVersion>(s), server.IPVersion.ToString());
        CreateTextBox("Auth", "Auth Password", s => true, s => server.Auth = s, server.Auth);
        CreateTextBox("Sni", "SNI", s => true, s => server.Sni = s, server.Sni);
        CreateCheckBox("Insecure", "Insecure (Skip Cert Verify)", s => server.Insecure = s, server.Insecure);
        CreateTextBox("Obfs", "Obfs Type (e.g. salamander)", s => true, s => server.Obfs = s, server.Obfs);
        CreateTextBox("ObfsPassword", "Obfs Password", s => true, s => server.ObfsPassword = s, server.ObfsPassword);
        CreateTextBox("Up", "Up Bandwidth (e.g. 100 mbps)", s => true, s => server.Up = s, server.Up);
        CreateTextBox("Down", "Down Bandwidth (e.g. 100 mbps)", s => true, s => server.Down = s, server.Down);
    }

    protected override bool IsValidAddress(string address) => EndpointUtils.IsValidHost(address);

    protected override string NormalizeAddress(string address) => EndpointUtils.NormalizeHost(address);

    protected override string TypeName { get; } = "Hysteria 2";
}
