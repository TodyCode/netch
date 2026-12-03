using Netch.Models.Modes;
using Netch.Services;

namespace Netch.Models;

public class Profile
{
    public int Index { get; set; }

    public string ModeRemark { get; set; }

    public string ProfileName { get; set; }

    public string ServerRemark { get; set; }
    public string? ServerHostname { get; set; }
    public ushort ServerPort { get; set; }
    public string? ServerType { get; set; }
    public string? ModeFileName { get; set; }

    public Profile(Server server, Mode mode, string name, int index)
    {
        ServerRemark = server.Remark;
        ServerHostname = server.Hostname;
        ServerPort = server.Port;
        ServerType = server.Type;
        ModeFileName = string.IsNullOrEmpty(mode.FullName) ? null : Path.GetRelativePath(ModeService.Instance.ModeDirectoryFullName, mode.FullName);
        ModeRemark = mode.i18NRemark;
        ProfileName = name;
        Index = index;
    }

    public bool MatchesServer(Server server) =>
        ServerHostname == null
            ? server.Remark == ServerRemark
            : server.Hostname == ServerHostname && server.Port == ServerPort && server.Type == ServerType
                && server.Remark == ServerRemark;

    public bool MatchesMode(Mode mode) =>
        string.IsNullOrEmpty(ModeFileName)
            ? mode.Remark.Values.Contains(ModeRemark)
            : !string.IsNullOrEmpty(mode.FullName) &&
                string.Equals(Path.GetRelativePath(ModeService.Instance.ModeDirectoryFullName, mode.FullName),
                    ModeFileName, StringComparison.OrdinalIgnoreCase);

    public Profile()
    {
        ServerRemark = string.Empty;
        ModeRemark = string.Empty;
        ProfileName = string.Empty;
        Index = 0;
    }
}