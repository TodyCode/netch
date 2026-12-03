#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netch.Models;
using Netch.Servers;
using Netch.Utils;

namespace Tests;

[TestClass]
public class ConfigurationPersistenceTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "netch-config-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, true);

    private ConfigurationStore NewStore() => new(_directory);

    private static Hysteria2Server Node(Hysteria2IPVersion version = Hysteria2IPVersion.Auto) => new()
    {
        Hostname = version == Hysteria2IPVersion.IPv4 ? "203.0.113.10" : "2001:db8::1",
        Port = 443, Remark = "HY2", Auth = "test-secret", Sni = "example.com",
        Obfs = "salamander", ObfsPassword = "test-obfs", IPVersion = version
    };

    private static Profile Preset(string name, int index) => new()
    {
        ProfileName = name, Index = index, ServerRemark = "HY2",
        ServerHostname = "2001:db8::1", ServerPort = 443,
        ServerType = "Hysteria2", ModeRemark = "Game", ModeFileName = @"Custom\Game.json"
    };

    [DataTestMethod]
    [DataRow(Hysteria2IPVersion.Auto)]
    [DataRow(Hysteria2IPVersion.IPv4)]
    [DataRow(Hysteria2IPVersion.IPv6)]
    public async Task CompleteSettingsRoundTripAsync(Hysteria2IPVersion version)
    {
        var store = NewStore();
        var settings = await store.LoadAsync();
        Assert.AreEqual(0, settings.Server.Count);
        Assert.AreEqual(0, settings.Profiles.Count);
        settings.Server.Add(Node(version));
        settings.Server.Add(new VMessServer { Hostname = "example.net", Port = 443, Remark = "VMess" });
        settings.Profiles.Add(Preset("Example", 0));
        settings.ServerComboBoxSelectedIndex = 1;
        await store.SaveAsync(settings);
        StringAssert.Contains(File.ReadAllText(store.FilePath), "\"IPVersion\": \"" + version + "\"");

        // A new store represents a fresh process without the previous in-memory state.
        var loaded = await NewStore().LoadAsync();
        Assert.AreEqual(2, loaded.Server.Count);
        Assert.IsInstanceOfType(loaded.Server[1], typeof(VMessServer));
        var node = (Hysteria2Server)loaded.Server[0];
        Assert.AreEqual(version, node.IPVersion);
        Assert.AreEqual(Node(version).Hostname, node.Hostname);
        Assert.AreEqual("test-secret", node.Auth);
        Assert.AreEqual("example.com", node.Sni);
        Assert.AreEqual("test-obfs", node.ObfsPassword);
        Assert.AreEqual(1, loaded.Profiles.Count);
        Assert.AreEqual("Example", loaded.Profiles[0].ProfileName);
        Assert.AreEqual(@"Custom\Game.json", loaded.Profiles[0].ModeFileName);
        Assert.AreEqual(1, loaded.ServerComboBoxSelectedIndex);
    }

    [DataTestMethod]
    [DataRow("", Hysteria2IPVersion.Auto)]
    [DataRow(",\"IPVersion\":2", Hysteria2IPVersion.IPv6)]
    public async Task LegacyConfigurationLoadsAsync(string property, Hysteria2IPVersion expected)
    {
        var store = NewStore();
        File.WriteAllText(store.FilePath,
            "{\"Server\":[{\"Type\":\"Hysteria2\",\"Hostname\":\"example.com\",\"Port\":443" + property +
            "}],\"Profiles\":[{\"ServerRemark\":\"HY2\",\"ModeRemark\":\"Game\",\"ProfileName\":\"Legacy\"}]}");
        var settings = await store.LoadAsync();
        Assert.AreEqual(expected, ((Hysteria2Server)settings.Server.Single()).IPVersion);
        Assert.AreEqual("Legacy", settings.Profiles.Single().ProfileName);
        await store.SaveAsync(settings);
        Assert.AreEqual(expected, ((Hysteria2Server)(await NewStore().LoadAsync()).Server.Single()).IPVersion);
    }

    [TestMethod]
    public async Task ProfileMutationsPersistAcrossLoadsAsync()
    {
        var store = NewStore();
        var settings = await store.LoadAsync();
        settings.Server.Add(Node());
        for (var i = 0; i < 10; i++)
            settings.Profiles.Add(Preset("Preset " + i, i));
        await store.SaveAsync(settings);
        store = NewStore();
        settings = await store.LoadAsync();
        Assert.AreEqual(10, settings.Profiles.Count);
        settings.Profiles[0].ProfileName = "Renamed";
        await store.SaveAsync(settings);
        store = NewStore();
        settings = await store.LoadAsync();
        Assert.AreEqual("Renamed", settings.Profiles[0].ProfileName);
        settings.Profiles.RemoveAt(1);
        await store.SaveAsync(settings);
        store = NewStore();
        settings = await store.LoadAsync();
        Assert.AreEqual(9, settings.Profiles.Count);
        Assert.IsFalse(settings.Profiles.Any(p => p.ProfileName == "Preset 1"));
        settings.Profiles.RemoveAll(p => p.Index == 2 || p.Index == 9);
        await store.SaveAsync(settings);
        settings = await NewStore().LoadAsync();
        Assert.AreEqual(7, settings.Profiles.Count);
        Assert.IsFalse(settings.Profiles.Any(p => p.Index == 2 || p.Index == 9));
        Assert.AreEqual("Renamed", settings.Profiles[0].ProfileName);
        Assert.AreEqual(1, settings.Server.Count);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ValidBackupSurvivesRecoveryAsync(bool missingPrimary)
    {
        var store = NewStore();
        var settings = await store.LoadAsync();
        settings.Server.Add(Node());
        settings.Profiles.Add(Preset("Backup", 0));
        await store.SaveAsync(settings);
        settings.Profiles[0].ProfileName = "New primary";
        await store.SaveAsync(settings);
        var backupBefore = File.ReadAllText(store.BackupPath);
        if (missingPrimary)
            File.Delete(store.FilePath);
        else
            File.WriteAllText(store.FilePath, "broken-primary");

        store = NewStore();
        settings = await store.LoadAsync();
        Assert.AreEqual("Backup", settings.Profiles.Single().ProfileName);
        settings.Profiles[0].ProfileName = "Recovered";
        await store.SaveAsync(settings);
        Assert.AreEqual(backupBefore, File.ReadAllText(store.BackupPath));
        Assert.AreEqual("Recovered", (await NewStore().LoadAsync()).Profiles.Single().ProfileName);
        if (!missingPrimary)
            Assert.AreEqual("broken-primary", File.ReadAllText(Directory.GetFiles(_directory, "settings.json.corrupt-*").Single()));
    }

    [DataTestMethod]
    [DataRow("broken-primary")]
    [DataRow("null")]
    [DataRow("{\"Server\":null}")]
    public async Task FailedLoadBlocksSaveAsync(string invalid)
    {
        var store = NewStore();
        File.WriteAllText(store.FilePath, invalid);
        File.WriteAllText(store.BackupPath, "broken-backup");
        await Assert.ThrowsExceptionAsync<IOException>(() => store.LoadAsync());
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => store.SaveAsync(new Setting()));
        Assert.AreEqual(invalid, File.ReadAllText(store.FilePath));
        Assert.AreEqual("broken-backup", File.ReadAllText(store.BackupPath));
    }

    [TestMethod]
    public async Task FailedWritePreservesExistingConfigurationAsync()
    {
        var store = NewStore();
        var settings = await store.LoadAsync();
        settings.Server.Add(Node());
        await store.SaveAsync(settings);
        var before = File.ReadAllText(store.FilePath);
        var backup = File.ReadAllText(store.BackupPath);
        settings.Profiles.Add(Preset("Unsaved", 0));
        // Windows denies replacement while a handle disallows delete sharing.
        using (var locked = new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsExceptionAsync<IOException>(() => store.SaveAsync(settings));
        Assert.AreEqual(before, File.ReadAllText(store.FilePath));
        Assert.AreEqual(backup, File.ReadAllText(store.BackupPath));
        Assert.AreEqual(0, Directory.GetFiles(_directory, "*.tmp").Length);
        await store.SaveAsync(settings);
        Assert.AreEqual("Unsaved", (await NewStore().LoadAsync()).Profiles.Single().ProfileName);
    }

    [TestMethod]
    public async Task InvalidWriteDoesNotReplacePrimaryAsync()
    {
        var store = NewStore();
        var settings = await store.LoadAsync();
        var before = File.ReadAllText(store.FilePath);
        settings.Server = null!;
        await Assert.ThrowsExceptionAsync<System.Text.Json.JsonException>(() => store.SaveAsync(settings));
        Assert.AreEqual(before, File.ReadAllText(store.FilePath));
        Assert.AreEqual(0, Directory.GetFiles(_directory, "*.tmp").Length);
    }
}
