#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netch.Enums;
using Netch.Forms;
using Netch.Models;
using Netch.Models.Modes.ProcessMode;
using Netch.Servers;
using Netch.Services;

namespace Tests;

[TestClass]
public class ProfileTests
{
    [TestMethod]
    public void NewSettingsStartWithoutProfiles()
    {
        var setting = new Setting();
        Assert.AreEqual(0, setting.Profiles.Count);
        Assert.AreEqual(0, setting.ProfileCount);
        Assert.IsFalse(setting.CheckUpdateWhenOpened);
    }

    [TestMethod]
    public void ProfileKeepsServerIdentityAndSupportsLegacyData()
    {
        var first = new Hysteria2Server { Hostname = "2001:db8::1", Port = 443, Remark = "" };
        var second = new Hysteria2Server { Hostname = "2001:db8::2", Port = 443, Remark = "" };
        var mode = new Redirector { FullName = Path.Combine(ModeService.Instance.ModeDirectoryFullName, "Game", "test.json") };
        mode.Remark["en"] = "Test";
        var otherMode = new Redirector { FullName = Path.Combine(ModeService.Instance.ModeDirectoryFullName, "Other", "test.json") };
        otherMode.Remark["en"] = "Test";
        var profile = new Profile(first, mode, "Example", 0);
        var saved = JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(profile))!;
        Assert.IsTrue(saved.MatchesServer(first));
        Assert.IsFalse(saved.MatchesServer(second));
        Assert.IsTrue(saved.MatchesMode(mode));
        Assert.IsFalse(saved.MatchesMode(otherMode));
        var legacy = JsonSerializer.Deserialize<Profile>("{\"ServerRemark\":\"legacy\",\"ModeRemark\":\"Test\",\"Index\":3}")!;
        first.Remark = "legacy";
        Assert.IsTrue(legacy.MatchesServer(first));
        Assert.IsTrue(legacy.MatchesMode(mode));
    }

    [TestMethod]
    public void ProfilesLayoutAndLockedServerSelection()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var original = Netch.Global.Settings;
            try
            {
                Netch.Global.Settings = new Setting { DetectionTick = 0 };
                using var form = new MainForm();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var recordSize = typeof(MainForm).GetMethod("RecordSize", flags)!;
                var loadProfiles = typeof(MainForm).GetMethod("LoadProfiles", flags)!;
                recordSize.Invoke(form, null);
                var table = (TableLayoutPanel)typeof(MainForm).GetField("ProfileTable", flags)!.GetValue(form)!;
                var group = (GroupBox)typeof(MainForm).GetField("ProfileGroupBox", flags)!.GetValue(form)!;
                Assert.AreEqual("Profiles", group.Text);
                var scroll = (Panel)typeof(MainForm).GetField("_profileScrollPanel", flags)!.GetValue(form)!;
                var rowHeight = (int)typeof(MainForm).GetField("_profileTableHeight", flags)!.GetValue(form)!;
                var padding = (int)typeof(MainForm).GetField("_profileGroupBoxPaddingHeight", flags)!.GetValue(form)!;
                foreach (var count in new[] { 0, 1, 4, 5, 8, 9, 20, 1, 0 })
                {
                    Netch.Global.Settings.Profiles.Clear();
                    for (var i = 0; i < count; i++)
                        Netch.Global.Settings.Profiles.Add(new Profile { Index = i, ProfileName = $"P{i}" });
                    loadProfiles.Invoke(form, new object[] { false });
                    Assert.AreEqual(count, table.Controls.Count);
                    Assert.AreEqual(4, table.ColumnCount);
                    Assert.AreEqual(Math.Max(1, (count + 3) / 4), table.RowCount);
                    Assert.AreEqual(padding + (count == 0 ? (int)Math.Round(8 * form.DeviceDpi / 96d) : Math.Min(2, (count + 3) / 4) * rowHeight), group.Height);
                    Assert.AreEqual(table.Height, scroll.AutoScrollMinSize.Height);
                    var add = (Button)group.Controls.Find("AddProfileButton", true).Single();
                    var delete = (Button)group.Controls.Find("BatchDeleteProfileButton", true).Single();
                    Assert.AreEqual("+", add.Text);
                    Assert.AreEqual("\u00d7", delete.Text);
                    Assert.AreEqual(System.Drawing.Color.Red, delete.ForeColor);
                    Assert.IsTrue(add.Height >= add.GetPreferredSize(System.Drawing.Size.Empty).Height);
                    Assert.IsTrue(delete.Left >= add.Right);
                    Assert.IsTrue(add.Bottom <= add.Parent!.ClientSize.Height);
                    Assert.IsTrue(delete.Bottom <= delete.Parent!.ClientSize.Height);
                    var section = add.Parent.Parent!;
                    Assert.IsTrue(section.Top >= group.DisplayRectangle.Top);
                    Assert.IsTrue(section.Bottom <= group.DisplayRectangle.Bottom);
                }

                // Verify multi-select across a scrolled list, cancellation, and exact-instance removal.
                var profiles = Netch.Global.Settings.Profiles;
                for (var i = 0; i < 10; i++)
                    profiles.Add(new Profile { Index = i, ProfileName = "Same name" });
                loadProfiles.Invoke(form, new object[] { false });
                var setBatch = typeof(MainForm).GetMethod("SetProfileBatchMode", flags)!;
                var toggleAll = typeof(MainForm).GetMethod("ToggleAllProfileSelection", flags)!;
                var remove = typeof(MainForm).GetMethod("RemoveSelectedProfiles", flags)!;
                var batch = (Button)group.Controls.Find("BatchDeleteProfileButton", true).Single();
                setBatch.Invoke(form, new object[] { true });
                Assert.IsFalse(batch.Enabled);
                var first = (CheckBox)table.Controls[0].Controls.OfType<CheckBox>().Single();
                var last = (CheckBox)table.Controls[9].Controls.OfType<CheckBox>().Single();
                first.Checked = true;
                last.Checked = true;
                Assert.IsTrue(batch.Enabled);
                Assert.AreEqual("\u00d7 (2)", batch.Text);
                Assert.AreEqual(10, profiles.Count);
                toggleAll.Invoke(form, null);
                Assert.IsTrue(table.Controls.Cast<Control>().All(c => c.Controls.OfType<CheckBox>().Single().Checked));
                toggleAll.Invoke(form, null);
                Assert.IsFalse(table.Controls.Cast<Control>().Any(c => c.Controls.OfType<CheckBox>().Single().Checked));
                setBatch.Invoke(form, new object[] { false });
                Assert.AreEqual(10, profiles.Count);
                setBatch.Invoke(form, new object[] { true });
                var keep = profiles[1];
                var removed = new[] { profiles[0], profiles[9] };
                remove.Invoke(form, new object[] { removed });
                Assert.AreEqual(8, profiles.Count);
                Assert.IsTrue(profiles.Contains(keep));
                Assert.IsFalse(removed.Any(profiles.Contains));
                Assert.AreEqual(8, table.Controls.Count);
                Assert.AreEqual(padding + 2 * rowHeight, group.Height);

                var combo = (ComboBox)typeof(MainForm).GetField("ServerComboBox", flags)!.GetValue(form)!;
                var a = new Hysteria2Server { Hostname = "2001:db8::1", Port = 443 };
                var b = new Hysteria2Server { Hostname = "2001:db8::2", Port = 443 };
                combo.Items.AddRange(new object[] { a, b });
                combo.SelectedIndex = 0;
                // Exercise the selection lock directly without starting the VPN.
                typeof(MainForm).GetField("_runningServer", flags)!.SetValue(form, a);
                typeof(MainForm).GetField("_state", flags)!.SetValue(form, State.Started);
                combo.SelectedIndex = 1;
                Assert.AreSame(a, combo.SelectedItem);
                typeof(MainForm).GetField("_state", flags)!.SetValue(form, State.Stopped);
                combo.SelectedIndex = 1;
                Assert.AreSame(b, combo.SelectedItem);
            }
            catch (Exception ex) { failure = ex; }
            finally { Netch.Global.Settings = original; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(15)), "WinForms test timed out");
        if (failure != null)
            Assert.Fail(failure.ToString());
    }
}
