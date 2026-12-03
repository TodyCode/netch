using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using Microsoft.VisualStudio.Threading;
using Microsoft.Win32;
using Netch.Controllers;
using Netch.Enums;
using Netch.Forms.ModeForms;
using Netch.Interfaces;
using Netch.Models;
using Netch.Models.Modes;
using Netch.Properties;
using Netch.Services;
using Netch.Utils;

namespace Netch.Forms;

[Fody.ConfigureAwait(true)]
public partial class MainForm : Form
{
    #region Start

    private readonly Dictionary<string, object> _mainFormText = new();
    private CancellationTokenSource? _mainCancellationTokenSource;

    private bool _textRecorded;

    public MainForm()
    {
        InitializeComponent();
        ServerComboBox.SelectedIndexChanged += (_, _) => RestoreRunningServer();
        ServerComboBox.DropDownClosed += (_, _) => RestoreRunningServer();
        ServerComboBox.DropDown += ServerComboBox_DropDown;
        NotifyIcon.Icon = Icon = Resources.icon;

        AddAddServerToolStripMenuItems();

        #region i18N Translations

        if (Flags.NoSupport)
            _mainFormText.Add(Name, new[] { "{0} ({1})", "Netch", "No Support" });

        _mainFormText.Add(UninstallServiceToolStripMenuItem.Name, new[] { "Uninstall {0}", "NF Service" });

        #endregion

        // 监听电源事件
        SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
    }

    private void AddAddServerToolStripMenuItems()
    {
        foreach (var serversUtil in ServerHelper.ServerUtilDictionary.Values.OrderBy(i => i.Priority).Where(i => !string.IsNullOrEmpty(i.FullName)))
        {
            var fullName = serversUtil.FullName;
            var control = new ToolStripMenuItem
            {
                Name = $"Add{fullName}ServerToolStripMenuItem",
                Size = new Size(259, 22),
                Text = i18N.TranslateFormat("Add [{0}] Server", fullName),
                Tag = serversUtil
            };

            _mainFormText.Add(control.Name, new[] { "Add [{0}] Server", fullName });
            control.Click += AddServerToolStripMenuItem_Click;
            ServerToolStripMenuItem.DropDownItems.Add(control);
        }
    }

    private void MainForm_Load(object sender, EventArgs e)
    {
        // 计算 ComboBox绘制 目标宽度
        RecordSize();

        LoadServers();
        SelectLastServer();
        DelayTestHelper.UpdateTick(true);

        ModeService.Instance.Load();

        // 加载翻译
        TranslateControls();

        // 隐藏 ConnectivityStatusLabel
        ConnectivityStatusVisible(false);

        // 加载快速配置
        LoadProfiles();

        // 检查更新


        // 检查订阅更新
        if (Global.Settings.UpdateServersWhenOpened)
            UpdateServersFromSubscriptionAsync().Forget();

        // 打开软件时启动加速，产生开始按钮点击事件
        if (Global.Settings.StartWhenOpened)
            ControlButton.PerformClick();

        Program.SingleInstance.StartListenServer();
    }

    private void RecordSize()
    {
        _numberBoxWidth = ServerComboBox.Width / 10;
        _numberBoxX = _numberBoxWidth * 9;
        _numberBoxWrap = _numberBoxWidth / 30;

        _profileTableHeight = ScaleProfilePixel(43);
        ProfileTable.AutoSize = false;
        ProfileTable.Dock = DockStyle.None;
        ProfileGroupBox.Controls.Remove(ProfileTable);
        ProfileGroupBox.Padding = ConfigurationGroupBox.Padding;

        _profileScrollPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        _profileScrollPanel.Controls.Add(ProfileTable);
        ProfileTable.Location = Point.Empty;

        // Keep the native GroupBox caption and border; place buttons inside to avoid clipping.
        var header = new FlowLayoutPanel
        {
            Name = "ProfileHeader", Dock = DockStyle.Fill, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty,
            FlowDirection = FlowDirection.LeftToRight
        };
        _addProfileButton = CreateProfileHeaderButton("AddProfileButton", "+");
        _batchDeleteButton = CreateProfileHeaderButton("BatchDeleteProfileButton", "\u00d7");
        _batchDeleteButton.ForeColor = Color.Red;
        _profileToolbarTips = new ToolTip(components);
        _selectAllProfilesButton = CreateProfileHeaderButton("SelectAllProfilesButton", "Select all");
        _cancelBatchButton = CreateProfileHeaderButton("CancelBatchProfileButton", "Cancel");
        _addProfileButton.Click += (_, _) => RunProfileActionAsync(AddProfileAsync).Forget();
        _batchDeleteButton.Click += (_, _) => RunProfileActionAsync(BatchDeleteProfilesAsync).Forget();
        _selectAllProfilesButton.Click += (_, _) => ToggleAllProfileSelection();
        _cancelBatchButton.Click += (_, _) => SetProfileBatchMode(false);
        header.Controls.AddRange(new Control[] { _addProfileButton, _batchDeleteButton,
            _selectAllProfilesButton, _cancelBatchButton });
        var headerHeight = Math.Max(ScaleProfilePixel(30), _addProfileButton.GetPreferredSize(Size.Empty).Height + ScaleProfilePixel(4));
        var layout = new TableLayoutPanel
        {
            Name = "ProfileSectionLayout", Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, headerHeight));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(_profileScrollPanel, 0, 1);
        ProfileGroupBox.Controls.Add(layout);
        _profileGroupBoxPaddingHeight = ProfileGroupBox.Height - ProfileGroupBox.DisplayRectangle.Height + headerHeight;
        UpdateProfileToolbar();
        flowLayoutPanel1.WrapContents = false;
    }

    private void TranslateControls()
    {
        #region Record English

        if (!_textRecorded)
        {
            void RecordText(Component component)
            {
                try
                {
                    switch (component)
                    {
                        case TextBoxBase:
                        case ListControl:
                            break;
                        case Control c:
                            _mainFormText.Add(c.Name, c.Text);
                            break;
                        case ToolStripItem c:
                            _mainFormText.Add(c.Name, c.Text);
                            break;
                    }
                }
                catch (ArgumentException)
                {
                    // ignored
                }
            }

            Utils.Utils.ComponentIterator(this, RecordText);
            Utils.Utils.ComponentIterator(NotifyMenu, RecordText);
            _textRecorded = true;
        }

        #endregion

        #region Translate

        void TranslateText(Component component)
        {
            switch (component)
            {
                case TextBoxBase:
                case ListControl:
                    break;
                case Control c:
                    if (_mainFormText.ContainsKey(c.Name))
                        c.Text = ControlText(c.Name);

                    break;
                case ToolStripItem c:
                    if (_mainFormText.ContainsKey(c.Name))
                        c.Text = ControlText(c.Name);

                    break;
            }

            string ControlText(string name)
            {
                var value = _mainFormText[name];
                if (value.Equals(string.Empty))
                    return string.Empty;

                if (value is object[] values)
                    return i18N.TranslateFormat((string)values.First(), values.Skip(1).ToArray());

                return i18N.Translate(value);
            }
        }

        Utils.Utils.ComponentIterator(this, TranslateText);
        Utils.Utils.ComponentIterator(NotifyMenu, TranslateText);

        #endregion

        UsedBandwidthLabel.Text = $@"{i18N.Translate("Used", ": ")}0 KB";
        State = State;
        UpdateProfileToolbar();

    }

    #endregion

    #region Controls

    #region MenuStrip

    #region Server

    private async void ImportServersFromClipboardToolStripMenuItem_Click(object sender, EventArgs e)
    {
        var texts = Clipboard.GetText();
        if (string.IsNullOrWhiteSpace(texts))
            return;

        var servers = ShareLink.ParseText(texts);
        foreach (var server in servers)
            server.Group = Constants.DefaultGroup;

        Global.Settings.Server.AddRange(servers);
        LoadServers();
        if (await Configuration.SaveAsync())
            NotifyTip(i18N.TranslateFormat("Import {0} server(s) form Clipboard", servers.Count));
    }

    private async void AddServerToolStripMenuItem_Click([NotNull] object? sender, EventArgs? e)
    {
        if (sender == null)
            throw new ArgumentNullException(nameof(sender));

        var util = (IServerUtil)((ToolStripMenuItem)sender).Tag;

        Hide();
        util.Create();

        LoadServers();
        await Configuration.SaveAsync();
        Show();
    }

    #endregion

    #region Mode

    private void CreateProcessModeToolStripButton_Click(object sender, EventArgs e)
    {
        Hide();
        new ProcessForm().ShowDialog();
        Show();
    }

    private void createRouteTableModeToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Hide();
        new RouteForm().ShowDialog();
        Show();
    }

    private void ReloadModesToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Enabled = false;
        try
        {
            ModeService.Instance.Load();
        }
        finally
        {
            Enabled = true;
        }
    }

    #endregion

    #region Subscription

    private void ManageSubscriptionLinksToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Hide();
        new SubscriptionForm().ShowDialog();
        LoadServers();
        Show();
    }

    private async void UpdateServersFromSubscriptionLinksToolStripMenuItem_Click(object sender, EventArgs e)
    {
        await UpdateServersFromSubscriptionAsync();
    }

    private async Task UpdateServersFromSubscriptionAsync()
    {
        void DisableItems(bool v)
        {
            MenuStrip.Enabled = ConfigurationGroupBox.Enabled = ProfileGroupBox.Enabled = ControlButton.Enabled = v;
        }

        if (Global.Settings.Subscription.Count <= 0)
        {
            MessageBoxX.Show(i18N.Translate("No subscription link"));
            return;
        }

        StatusText(i18N.Translate("Updating servers"));
        DisableItems(false);

        try
        {
            await SubscriptionUtil.UpdateServersAsync();

            LoadServers();
            if (await Configuration.SaveAsync())
                StatusText(i18N.Translate("Servers updated"));
            else
                StatusText();
        }
        catch (Exception e)
        {
            NotifyTip(i18N.Translate("Unhandled update servers error") + "\n" + e.Message, info: false);
            Log.Error(e, "Unhandled Update servers error");
        }
        finally
        {
            DisableItems(true);
        }
    }

    #endregion

    #region Options

    private void OpenDirectoryToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Utils.Utils.Open(".\\");
    }

    private async void CleanDNSCacheToolStripMenuItem_Click(object sender, EventArgs e)
    {
        try
        {
            await Task.Run(() =>
            {
                NativeMethods.RefreshDNSCache();
                DnsUtils.ClearCache();
            });

            NotifyTip(i18N.Translate("DNS cache cleanup succeeded"));
        }
        catch (Exception)
        {
            // ignored
        }
        finally
        {
            StatusText();
        }
    }

    private async void UninstallServiceToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Enabled = false;
        StatusText(i18N.TranslateFormat("Uninstalling {0}", "NF Service"));
        try
        {
            var task = Task.Run(NFController.UninstallDriver);

            if (await task)
                NotifyTip(i18N.TranslateFormat("{0} has been uninstalled", "NF Service"));
        }
        finally
        {
            StatusText();
            Enabled = true;
        }
    }

    private void RemoveNetchFirewallRulesToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Firewall.RemoveNetchFwRules();
    }

    private void ShowHideConsoleToolStripMenuItem_Click(object sender, EventArgs e)
    {
        var windowStyles = (WINDOW_STYLE)PInvoke.GetWindowLong(new HWND(Program.ConsoleHwnd), WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        var visible = windowStyles.HasFlag(WINDOW_STYLE.WS_VISIBLE);
        PInvoke.ShowWindow(Program.ConsoleHwnd, visible ? SHOW_WINDOW_CMD.SW_HIDE : SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
    }

    #endregion

    /// <summary>
    ///     菜单栏强制退出
    /// </summary>
    private void ForceExitToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Exit(true);
    }

    private void AboutToolStripButton_Click(object sender, EventArgs e)
    {
        Hide();
        new AboutForm().ShowDialog();
        Show();
    }

    private void fAQToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Utils.Utils.Open("https://docs.netch.org");
    }

    #endregion

    #region ControlButton

    private async void ControlButton_Click(object? sender, EventArgs? e)
{
    if (!IsWaiting())
    {
        await StopCoreAsync();
        return;
    }

    Configuration.SaveAsync().Forget();

    // 服务器、模式 需选择
    if (ServerComboBox.SelectedItem is not Server server)
    {
        MessageBoxX.Show(i18N.Translate("Please select a server first"));
        return;
    }

    if (ModeComboBox.SelectedItem is not Mode mode)
    {
        MessageBoxX.Show(i18N.Translate("Please select a mode first"));
        return;
    }

    State = State.Starting;
    
    // Create new cancellation token for this session
    _mainCancellationTokenSource = new CancellationTokenSource();
    var cancellationToken = _mainCancellationTokenSource.Token;

    try
    {
        await MainController.StartAsync(server, mode);
    }
    catch (Exception exception)
    {
        State = State.Stopped;
        StatusText(i18N.Translate("Start failed"));
        MessageBoxX.Show(exception.Message, LogLevel.ERROR);
        return;
    }

    State = State.Started;

    Task.Run(() => Bandwidth.NetTraffic(cancellationToken), cancellationToken).Forget();
    DiscoveryNatTypeAsync().Forget();
    HttpConnectAsync().Forget();

    if (Global.Settings.MinimizeWhenStarted)
        Minimize();

    // 自动检测延迟 - NOW WITH PROPER CANCELLATION
    async Task StartedPingAsync()
    {
        try
        {
            while (State == State.Started && !cancellationToken.IsCancellationRequested)
            {
                if (Global.Settings.StartedPingInterval >= 0)
                {
                    await server.PingAsync();
                    ServerComboBox.Refresh();

                    await Task.Delay(Global.Settings.StartedPingInterval * 1000, cancellationToken);
                }
                else
                {
                    await Task.Delay(5000, cancellationToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when shutting down
        }
    }

    StartedPingAsync().Forget();
}

    #endregion

    #region SettingsButton

    private void SettingsButton_Click(object sender, EventArgs e)
    {
        var oldSettings = Global.Settings.ShallowCopy();

        Hide();
        new SettingForm().ShowDialog();

        if (oldSettings.Language != Global.Settings.Language)
        {
            i18N.Load(Global.Settings.Language);
            TranslateControls();
            LoadModes();
            LoadProfiles();
        }

        if (oldSettings.DetectionTick != Global.Settings.DetectionTick)
            DelayTestHelper.UpdateTick(true);



        Show();
    }

    #endregion

    #region Server

    private void LoadServers()
    {
        ServerComboBox.Items.Clear();
        ServerComboBox.Items.AddRange(Global.Settings.Server.Cast<object>().ToArray());
        SelectLastServer();
    }

    private void SelectLastServer()
    {
        // 如果值合法，选中该位置
        if (Global.Settings.ServerComboBoxSelectedIndex > 0 && Global.Settings.ServerComboBoxSelectedIndex < ServerComboBox.Items.Count)
            ServerComboBox.SelectedIndex = Global.Settings.ServerComboBoxSelectedIndex;
        // 如果值非法，且当前 ServerComboBox 中有元素，选择第一个位置
        else if (ServerComboBox.Items.Count > 0)
            ServerComboBox.SelectedIndex = 0;

        // 如果当前 ServerComboBox 中没元素，不做处理
    }

    private void ServerComboBox_SelectionChangeCommitted(object sender, EventArgs o)
    {
        if (!IsWaiting())
        {
            RestoreRunningServer();
            return;
        }
        Global.Settings.ServerComboBoxSelectedIndex = ServerComboBox.SelectedIndex;
    }

    private Server? _runningServer;
    private bool _restoringServer;

    private void RestoreRunningServer()
    {
        if (_restoringServer || IsWaiting() || _runningServer == null ||
            ReferenceEquals(ServerComboBox.SelectedItem, _runningServer))
            return;
        _restoringServer = true;
        try { ServerComboBox.SelectedItem = _runningServer; }
        finally { _restoringServer = false; }
    }

    private async void ServerComboBox_DropDown(object? sender, EventArgs e)
    {
        if (State != State.Started)
            return;
        await DelayTestHelper.PerformTestAsync(true);
        if (!IsDisposed)
        {
            ServerComboBox.Refresh();
            ServerComboBox.InvalidateDropDown();
        }
    }

    private async void EditServerPictureBox_Click(object sender, EventArgs e)
    {
        // 当前ServerComboBox中至少有一项
        if (!(ServerComboBox.SelectedItem is Server server))
        {
            MessageBoxX.Show(i18N.Translate("Please select a server first"));
            return;
        }

        Hide();
        ServerHelper.GetUtilByTypeName(server.Type).Edit(server);
        LoadServers();
        await Configuration.SaveAsync();
        Show();
    }

    private async void SpeedPictureBox_Click(object sender, EventArgs e)
    {
        void Enable()
        {
            ServerComboBox.Refresh();
            Enabled = true;
            StatusText();
        }

        Enabled = false;
        StatusText(i18N.Translate("Testing"));

        if (!IsWaiting() || ModifierKeys == Keys.Control)
        {
            (ServerComboBox.SelectedItem as Server)?.PingAsync();
            Enable();
        }
        else
        {
            await DelayTestHelper.PerformTestAsync(true);
            Enable();
        }
    }

    private void CopyLinkPictureBox_Click(object sender, EventArgs e)
    {
        // 当前ServerComboBox中至少有一项
        if (!(ServerComboBox.SelectedItem is Server server))
        {
            MessageBoxX.Show(i18N.Translate("Please select a server first"));
            return;
        }

        try
        {
            //听说巨硬BUG经常会炸，所以Catch一下 :D
            string text;
            if (ModifierKeys == Keys.Control)
                text = ShareLink.GetNetchLink(server);
            else
                text = ShareLink.GetShareLink(server);

            Clipboard.SetText(text);
        }
        catch (Exception)
        {
            // ignored
        }
    }

    private void DeleteServerPictureBox_Click(object sender, EventArgs e)
    {
        // 当前 ServerComboBox 中至少有一项
        if (!(ServerComboBox.SelectedItem is Server server))
        {
            MessageBoxX.Show(i18N.Translate("Please select a server first"));
            return;
        }

        Global.Settings.Server.Remove(server);
        LoadServers();
    }

    #endregion

    #region Mode

    public void LoadModes()
    {
        if (InvokeRequired)
        {
            Invoke(LoadModes);
            return;
        }

        ModeComboBox.Items.Clear();
        ModeComboBox.Items.AddRange(Global.Modes.Cast<object>().ToArray());
        ModeComboBox.Tag = null;
        SelectLastMode();
    }

    private void SelectLastMode()
    {
        // 如果值合法，选中该位置
        if (Global.Settings.ModeComboBoxSelectedIndex > 0 && Global.Settings.ModeComboBoxSelectedIndex < ModeComboBox.Items.Count)
            ModeComboBox.SelectedIndex = Global.Settings.ModeComboBoxSelectedIndex;
        // 如果值非法，且当前 ModeComboBox 中有元素，选择第一个位置
        else if (ModeComboBox.Items.Count > 0)
            ModeComboBox.SelectedIndex = 0;

        // 如果当前 ModeComboBox 中没元素，不做处理
    }

    private void ModeComboBox_SelectionChangeCommitted(object sender, EventArgs o)
    {
        try
        {
            Global.Settings.ModeComboBoxSelectedIndex = Global.Modes.IndexOf((Mode)ModeComboBox.SelectedItem);
        }
        catch
        {
            Global.Settings.ModeComboBoxSelectedIndex = 0;
        }
    }

    private void EditModePictureBox_Click(object sender, EventArgs e)
    {
        // 当前ModeComboBox中至少有一项
        if (ModeComboBox.SelectedIndex == -1)
        {
            MessageBoxX.Show(i18N.Translate("Please select a mode first"));
            return;
        }

        var mode = (Mode)ModeComboBox.SelectedItem;
        if (ModifierKeys == Keys.Control)
        {
            Utils.Utils.Open(mode.FullName);
            return;
        }

        switch (mode.Type)
        {
            case ModeType.ProcessMode:
                Hide();
                new ProcessForm(mode).ShowDialog();
                Show();
                break;
            case ModeType.TunMode:
                Hide();
                new RouteForm(mode).ShowDialog();
                Show();
                break;
            case ModeType.ShareMode:
            // throw new NotImplementedException();
            default:
                Utils.Utils.Open(mode.FullName);
                break;
        }
    }

    private void DeleteModePictureBox_Click(object sender, EventArgs e)
    {
        // 当前ModeComboBox中至少有一项
        if (ModeComboBox.Items.Count <= 0 || ModeComboBox.SelectedIndex == -1)
        {
            MessageBoxX.Show(i18N.Translate("Please select a mode first"));
            return;
        }

        ModeService.Delete((Mode)ModeComboBox.SelectedItem);
        SelectLastMode();
    }

    #endregion

    #region Profile

    private const int ProfileColumns = 4;
    private int _profileGroupBoxPaddingHeight;
    private int _profileTableHeight;
    private Panel _profileScrollPanel = null!;
    private bool _profileActivating;
    private bool _profileBatchMode;
    private readonly HashSet<Profile> _selectedProfiles = new();
    private Button _addProfileButton = null!;
    private Button _batchDeleteButton = null!;
    private Button _selectAllProfilesButton = null!;
    private Button _cancelBatchButton = null!;
    private ToolTip _profileToolbarTips = null!;

    private int ScaleProfilePixel(int value) => Math.Max(1, (int)Math.Round(value * DeviceDpi / 96d));

    private Button CreateProfileHeaderButton(string name, string text) => new()
    {
        Name = name, Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        MinimumSize = new Size(ScaleProfilePixel(28), ScaleProfilePixel(26)),
        Margin = new Padding(0, ScaleProfilePixel(2), ScaleProfilePixel(4), ScaleProfilePixel(2)),
        Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleCenter,
        UseVisualStyleBackColor = true
    };

    private void UpdateProfileToolbar()
    {
        if (_addProfileButton == null)
            return;
        var count = Global.Settings.Profiles.Count;
        _addProfileButton.AccessibleName = i18N.Translate("Add profile");
        _profileToolbarTips.SetToolTip(_addProfileButton, _addProfileButton.AccessibleName);
        _addProfileButton.Enabled = !_profileBatchMode;
        _batchDeleteButton.Text = _profileBatchMode ? $"\u00d7 ({_selectedProfiles.Count})" : "\u00d7";
        _batchDeleteButton.AccessibleName = _profileBatchMode
            ? string.Format(i18N.Translate("Delete selected ({0})"), _selectedProfiles.Count)
            : i18N.Translate("Batch delete");
        _profileToolbarTips.SetToolTip(_batchDeleteButton, _batchDeleteButton.AccessibleName);
        _batchDeleteButton.Enabled = _profileBatchMode ? _selectedProfiles.Count > 0 : count > 0;
        _selectAllProfilesButton.Text = i18N.Translate(_selectedProfiles.Count == count && count > 0 ? "Deselect all" : "Select all");
        _selectAllProfilesButton.Visible = _profileBatchMode;
        _cancelBatchButton.Text = i18N.Translate("Cancel");
        _cancelBatchButton.Visible = _profileBatchMode;
    }

    private void SetProfileBatchMode(bool enabled)
    {
        if (enabled && (!CanEditProfiles || Global.Settings.Profiles.Count == 0))
            return;
        _profileBatchMode = enabled;
        _selectedProfiles.Clear();
        LoadProfiles();
    }

    private void ToggleAllProfileSelection()
    {
        if (!CanEditProfiles || !_profileBatchMode)
            return;
        var selectAll = _selectedProfiles.Count != Global.Settings.Profiles.Count;
        _selectedProfiles.Clear();
        if (selectAll)
            _selectedProfiles.UnionWith(Global.Settings.Profiles);
        foreach (var tile in ProfileTable.Controls.OfType<ProfileTile>())
            tile.SetBatchSelection(true, tile.Tag is Profile profile && _selectedProfiles.Contains(profile));
        UpdateProfileToolbar();
    }

    private void UpdateProfileSelection(Profile profile, bool selected)
    {
        if (!_profileBatchMode || !Global.Settings.Profiles.Contains(profile))
            return;
        if (selected)
            _selectedProfiles.Add(profile);
        else
            _selectedProfiles.Remove(profile);
        UpdateProfileToolbar();
    }

    private async Task BatchDeleteProfilesAsync()
    {
        if (!CanEditProfiles)
            return;
        if (!_profileBatchMode)
        {
            SetProfileBatchMode(true);
            return;
        }
        var selected = Global.Settings.Profiles.Where(_selectedProfiles.Contains).ToArray();
        if (selected.Length == 0)
            return;
        if (MessageBoxX.Show(string.Format(i18N.Translate("Delete {0} selected profiles?"), selected.Length),
            confirm: true, owner: this) != DialogResult.OK)
            return;
        RemoveSelectedProfiles(selected);
        await Configuration.SaveAsync();
    }

    private void RemoveSelectedProfiles(Profile[] selected)
    {
        var toRemove = selected.ToHashSet();
        Global.Settings.Profiles.RemoveAll(toRemove.Contains);
        SetProfileBatchMode(false);
    }

    private bool CanEditProfiles => !_profileActivating && (State is State.Waiting or State.Stopped or State.Started);

    private void LoadProfiles(bool revealNew = false)
    {
        var scrollY = -_profileScrollPanel.AutoScrollPosition.Y;
        _profileScrollPanel.SuspendLayout();
        ProfileTable.SuspendLayout();
        try
        {
            foreach (Control control in ProfileTable.Controls.Cast<Control>().ToArray())
                control.Dispose();
            ProfileTable.Controls.Clear();
            ProfileTable.ColumnStyles.Clear();
            ProfileTable.RowStyles.Clear();

            var profiles = Global.Settings.Profiles.OrderBy(p => p.Index).ToList();
            _selectedProfiles.IntersectWith(profiles);
            if (profiles.Count == 0)
                _profileBatchMode = false;
            for (var i = 0; i < profiles.Count; i++)
                profiles[i].Index = i;

            var rows = Math.Max(1, (profiles.Count + ProfileColumns - 1) / ProfileColumns);
            ProfileTable.ColumnCount = ProfileColumns;
            ProfileTable.RowCount = rows;
            for (var i = 0; i < ProfileColumns; i++)
                ProfileTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / ProfileColumns));
            for (var i = 0; i < rows; i++)
                ProfileTable.RowStyles.Add(new RowStyle(SizeType.Absolute, _profileTableHeight));

            for (var i = 0; i < profiles.Count; i++)
            {
                var profile = profiles[i];
                var tile = new ProfileTile(profile.ProfileName) { Tag = profile };
                tile.SetBatchSelection(_profileBatchMode, _selectedProfiles.Contains(profile));
                tile.SelectionChanged += (_, _) => UpdateProfileSelection(profile, tile.IsSelected);
                tile.ActivateRequested += (_, _) => RunProfileActionAsync(() => ActivateProfileAsync(profile)).Forget();
                tile.DeleteRequested += (_, _) => RunProfileActionAsync(() => DeleteProfileAsync(profile)).Forget();
                tile.RenameRequested += (_, _) => RunProfileActionAsync(() => RenameProfileAsync(profile)).Forget();
                ProfileTable.Controls.Add(tile, i % ProfileColumns, i / ProfileColumns);
            }

            var contentHeight = profiles.Count == 0 ? ScaleProfilePixel(8) : rows * _profileTableHeight;
            var viewportHeight = profiles.Count == 0 ? ScaleProfilePixel(8) : Math.Min(rows, 2) * _profileTableHeight;
            ProfileGroupBox.Height = viewportHeight + _profileGroupBoxPaddingHeight;
            _profileScrollPanel.AutoScrollPosition = Point.Empty;
            ProfileTable.Location = Point.Empty;
            ProfileTable.Size = new Size(Math.Max(1, ProfileGroupBox.DisplayRectangle.Width -
                SystemInformation.VerticalScrollBarWidth - 2), contentHeight);
            _profileScrollPanel.AutoScrollMinSize = new Size(0, ProfileTable.Height);
        }
        finally
        {
            ProfileTable.ResumeLayout(true);
            _profileScrollPanel.ResumeLayout(true);
            flowLayoutPanel1.PerformLayout();
            PerformLayout();
        }
        _profileScrollPanel.AutoScrollPosition = new Point(0, revealNew ? ProfileTable.Height : scrollY);
        UpdateProfileToolbar();
    }

    private async Task RunProfileActionAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Profile operation failed");
            MessageBoxX.Show(exception.Message, LogLevel.ERROR);
        }
    }

    private async Task AddProfileAsync()
    {
        if (!CanEditProfiles || _profileBatchMode)
            return;
        if (ServerComboBox.SelectedItem is not Server server)
        {
            MessageBoxX.Show(i18N.Translate("Please select a server first"));
            return;
        }
        if (ModeComboBox.SelectedItem is not Mode mode)
        {
            MessageBoxX.Show(i18N.Translate("Please select a mode first"));
            return;
        }

        var name = ProfileNameText.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
            name = string.IsNullOrWhiteSpace(server.Remark) ? server.Hostname : server.Remark;
        Global.Settings.Profiles.Add(new Profile(server, mode, name, Global.Settings.Profiles.Count));
        ProfileNameText.Clear();
        LoadProfiles(revealNew: true);
        await Configuration.SaveAsync();
    }

    private async Task DeleteProfileAsync(Profile profile)
    {
        if (!CanEditProfiles || _profileBatchMode)
            return;
        if (MessageBoxX.Show(string.Format(i18N.Translate("Delete profile {0}?"), profile.ProfileName),
            confirm: true, owner: this) != DialogResult.OK)
            return;
        Global.Settings.Profiles.Remove(profile);
        LoadProfiles();
        await Configuration.SaveAsync();
    }

    private async Task RenameProfileAsync(Profile profile)
    {
        if (!CanEditProfiles || _profileBatchMode)
            return;
        using var dialog = new Form
        {
            Text = i18N.Translate("Rename profile"), FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false,
            ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font
        };
        var layout = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 2 };
        var name = new TextBox { Text = profile.ProfileName, Width = 300 };
        var ok = new Button { Text = i18N.Translate("OK"), DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = i18N.Translate("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        layout.Controls.Add(name, 0, 0);
        layout.SetColumnSpan(name, 2);
        layout.Controls.Add(ok, 0, 1);
        layout.Controls.Add(cancel, 1, 1);
        dialog.Controls.Add(layout);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        dialog.Shown += (_, _) => { name.Focus(); name.SelectAll(); };
        if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(name.Text))
            return;
        profile.ProfileName = name.Text.Trim();
        LoadProfiles();
        await Configuration.SaveAsync();
    }

    private async Task ActivateProfileAsync(Profile profile)
    {
        if (!CanEditProfiles || _profileBatchMode)
            return;
        _profileActivating = true;
        try
        {
            var server = ServerComboBox.Items.Cast<Server>().FirstOrDefault(profile.MatchesServer);
            var mode = ModeComboBox.Items.Cast<Mode>().FirstOrDefault(profile.MatchesMode);
            if (server == null)
                throw new MessageException("Server not found.");
            if (mode == null)
                throw new MessageException("Mode not found.");

            await StopAsync();
            ProfileNameText.Text = profile.ProfileName;
            ServerComboBox.SelectedItem = server;
            ModeComboBox.SelectedItem = mode;
            Global.Settings.ServerComboBoxSelectedIndex = ServerComboBox.SelectedIndex;
            Global.Settings.ModeComboBoxSelectedIndex = Global.Modes.IndexOf(mode);
            ControlButton.PerformClick();
        }
        catch (MessageException exception)
        {
            MessageBoxX.Show(exception.Message, LogLevel.ERROR);
        }
        finally { _profileActivating = false; }
    }

    #endregion

    #region State

    private State _state = State.Waiting;

    /// <summary>
    ///     当前状态
    /// </summary>
    public State State
    {
        get => _state;
        private set
        {
            void StartDisableItems(bool enabled)
            {
                ServerComboBox.Enabled = ModeComboBox.Enabled = EditModePictureBox.Enabled =
                    EditServerPictureBox.Enabled = DeleteModePictureBox.Enabled = DeleteServerPictureBox.Enabled = enabled;

                // 启动需要禁用的控件
                ServerToolStripMenuItem.Enabled = ModeToolStripMenuItem.Enabled =
                    SubscriptionToolStripMenuItem.Enabled = UninstallServiceToolStripMenuItem.Enabled = enabled;
            }

            if (value == State.Starting && ServerComboBox.SelectedItem is Server selected)
                _runningServer = selected;
            else if (IsWaiting(value))
                _runningServer = null;
            _state = value;

            DelayTestHelper.Enabled = IsWaiting(_state);

            StatusText();
            switch (value)
            {
                case State.Waiting:
                    ControlButton.Enabled = true;
                    ControlButton.Text = i18N.Translate("Start");

                    break;
                case State.Starting:
                    ControlButton.Enabled = false;
                    ControlButton.Text = "...";

                    ProfileGroupBox.Enabled = false;
                    StartDisableItems(false);
                    break;
                case State.Started:
                    ControlButton.Enabled = true;
                    ControlButton.Text = i18N.Translate("Stop");
                    ServerComboBox.Enabled = true;

                    ProfileGroupBox.Enabled = true;

                    break;
                case State.Stopping:
                    ControlButton.Enabled = false;
                    ControlButton.Text = "...";

                    ProfileGroupBox.Enabled = false;
                    ServerComboBox.Enabled = false;
                    BandwidthState(false);
                    ConnectivityStatusVisible(false);
                    break;
                case State.Stopped:
                    ControlButton.Enabled = true;
                    ControlButton.Text = i18N.Translate("Start");

                    LastUploadBandwidth = 0;
                    LastDownloadBandwidth = 0;
                    Bandwidth.Stop();

                    ProfileGroupBox.Enabled = true;
                    StartDisableItems(true);
                    break;
            }
        }
    }

    public async Task StopAsync()
    {
        if (IsWaiting())
            return;

        await StopCoreAsync();
    }

    private async Task StopCoreAsync()
{
    State = State.Stopping;
    
    // Cancel all background operations
    _mainCancellationTokenSource?.Cancel();
    _discoveryNatCts?.Cancel();
    _httpConnectCts?.Cancel();
    
    try
    {
        // Add timeout to prevent infinite hang
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await MainController.StopAsync().WaitAsync(timeoutCts.Token);
    }
    catch (OperationCanceledException)
    {
        // Force stop if timeout reached
        Log.Warning("MainController.StopAsync() timed out, forcing termination");
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Error during MainController.StopAsync()");
    }
    finally
    {
        _mainCancellationTokenSource?.Dispose();
        _mainCancellationTokenSource = null;
        State = State.Stopped;
    }
}

    private bool IsWaiting() => IsWaiting(_state);

    private static bool IsWaiting(State state)
    {
        return state is State.Waiting or State.Stopped;
    }

    /// <summary>
    ///     更新状态栏文本
    /// </summary>
    /// <param name="text"></param>
    public void StatusText(string? text = null)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => StatusText(text));
            return;
        }

        text ??= i18N.Translate(StateExtension.GetStatusString(State));
        if (_state == State.Started)
            text += StatusPortInfoText.Value;

        StatusLabel.Text = i18N.Translate("Status", ": ") + text;
    }

    public void BandwidthState(bool state)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => BandwidthState(state));
            return;
        }

        if (IsWaiting())
            return;

        UsedBandwidthLabel.Visible /*= UploadSpeedLabel.Visible*/ = DownloadSpeedLabel.Visible = state;
    }

    private void UpdateNatTypeStatusLabelText(string? text, string? country = null)
    {
        if (!string.IsNullOrEmpty(text))
        {
            if (country == null)
                NatTypeStatusLabel.Text = $"NAT{i18N.Translate(": ")}{text} ";
            else
                NatTypeStatusLabel.Text = $"NAT{i18N.Translate(": ")}{text} [{country}]";

            UpdateNatTypeLight(int.TryParse(text, out var natType) ? natType : -1);
        }
        else
        {
            NatTypeStatusLabel.Text = $@"NAT{i18N.Translate(": ", "Test failed")}";
        }

        NatTypeStatusLabel.Visible = true;
    }

    private void ConnectivityStatusVisible(bool visible)
    {
        if (!visible)
            HttpStatusLabel.Text = NatTypeStatusLabel.Text = "";

        HttpStatusLabel.Visible = NatTypeStatusLabel.Visible = NatTypeStatusLightLabel.Visible = visible;
    }

    /// <summary>
    ///     更新 NAT指示灯颜色
    /// </summary>
    /// <param name="natType">NAT Type. keep default(-1) to Hide Light</param>
    private void UpdateNatTypeLight(int natType = -1)
    {
        if (natType > 0 && natType < 5)
        {
            NatTypeStatusLightLabel.Visible = Flags.IsWindows10Upper;
            var c = natType switch
            {
                1 => Color.LimeGreen,
                2 => Color.Yellow,
                3 => Color.Red,
                4 => Color.Black,
                _ => throw new ArgumentOutOfRangeException(nameof(natType), natType, null)
            };

            NatTypeStatusLightLabel.ForeColor = c;
        }
        else
        {
            NatTypeStatusLightLabel.Visible = false;
        }
    }

    private async void TcpStatusLabel_Click(object sender, EventArgs e)
    {
        await HttpConnectAsync();
    }

    private async void NatTypeStatusLabel_Click(object sender, EventArgs e)
    {
        await DiscoveryNatTypeAsync();
    }

    private CancellationTokenSource? _discoveryNatCts;

    private async Task DiscoveryNatTypeAsync()
    {
        NatTypeStatusLabel.Enabled = false;
        UpdateNatTypeStatusLabelText(i18N.Translate("Testing NAT Type"));

        _discoveryNatCts = new CancellationTokenSource();

        try
        {
            var res = await MainController.DiscoveryNatTypeAsync(_discoveryNatCts.Token);
            if (_discoveryNatCts.IsCancellationRequested)
                return;

            if (!string.IsNullOrEmpty(res.PublicEnd))
            {
                var country = await Utils.Utils.GetCityCodeAsync(res.PublicEnd);

                UpdateNatTypeStatusLabelText(res.Result, country);
                if (int.TryParse(res.Result, out var natType))
                    UpdateNatTypeLight(natType);
                else
                    UpdateNatTypeLight();
            }
            else
            {
                UpdateNatTypeStatusLabelText(res.Result ?? "Error");
                NatTypeStatusLightLabel.Visible = false;
            }
        }
        finally
        {
            _discoveryNatCts.Dispose();
            _discoveryNatCts = null;
            NatTypeStatusLabel.Enabled = true;
        }
    }

    private CancellationTokenSource? _httpConnectCts;

    private async Task HttpConnectAsync()
    {
        HttpStatusLabel.Enabled = false;

        _httpConnectCts = new CancellationTokenSource();

        try
        {
            var res = await MainController.HttpConnectAsync(_httpConnectCts.Token);
            if (_httpConnectCts.IsCancellationRequested)
                return;

            if (res != null)
                HttpStatusLabel.Text = $"HTTP{i18N.Translate(": ")}{res}ms";
            else
                HttpStatusLabel.Text = $"HTTP{i18N.Translate(": ", "Timeout")}";

            HttpStatusLabel.Visible = true;
        }
        finally
        {
            _httpConnectCts.Dispose();
            _httpConnectCts = null;
            HttpStatusLabel.Enabled = true;
        }
    }

    #endregion

    #endregion

    #region Misc

    #region PowerEvent

    private bool _resumeFlag;

    private async void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        switch (e.Mode)
        {
            case PowerModes.Suspend: //操作系统即将挂起
                if (!IsWaiting())
                {
                    _resumeFlag = true;
                    Log.Information("OS Suspend, Stop");
                    await StopAsync();
                }

                break;
            case PowerModes.Resume: //操作系统即将从挂起状态继续
                if (_resumeFlag)
                {
                    _resumeFlag = false;
                    Log.Information("OS Resume, Restart");
                    ControlButton.PerformClick();
                }

                break;
        }
    }

    #endregion

    private void Minimize()
    {
        // 使关闭时窗口向右下角缩小的效果
        WindowState = FormWindowState.Minimized;

        if (_isFirstCloseWindow)
        {
            // 显示提示语
            NotifyTip(i18N.Translate("Netch is now minimized to the notification bar, double click this icon to restore."));
            _isFirstCloseWindow = false;
        }

        Hide();
    }

    public async void Exit(bool forceExit = false, bool saveConfiguration = true)
{
    if (!IsWaiting() && !Global.Settings.StopWhenExited && !forceExit)
    {
        MessageBoxX.Show(i18N.Translate("Please press Stop button first"));
        ShowMainFormToolStripButton.PerformClick();
        return;
    }

    // A failed save must not silently discard the in-memory configuration on exit.
    if (saveConfiguration && !await Configuration.SaveAsync())
    {
        ShowMainFormToolStripButton.PerformClick();
        return;
    }

    // State = State.Terminating;
    NotifyIcon.Visible = false;
    Hide();

    foreach (var file in new[] { Constants.TempConfig, Constants.TempRouteFile })
        if (File.Exists(file))
            File.Delete(file);

    // ADD TIMEOUT HERE TOO
    try
    {
        using var exitTimeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await StopAsync().WaitAsync(exitTimeoutCts.Token);
    }
    catch (OperationCanceledException)
    {
        Log.Warning("StopAsync() timed out during exit, forcing termination");
    }

    Dispose();
    Environment.Exit(Environment.ExitCode);
}

    #region FormClosingButton

    private bool _isFirstCloseWindow = true;

    private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && State != State.Terminating)
        {
            // 取消"关闭窗口"事件
            e.Cancel = true; // 取消关闭窗体 

            // 如果未勾选关闭窗口时退出，隐藏至右下角托盘图标
            if (!Global.Settings.ExitWhenClosed)
                Minimize();
            // 如果勾选了关闭时退出，自动点击退出按钮
            else
                Exit();
        }
    }

    #endregion

    #region NetTraffic

    /// <summary>
    ///     上一次下载的流量
    /// </summary>
    public ulong LastDownloadBandwidth;

    /// <summary>
    ///     上一次上传的流量
    /// </summary>
    public ulong LastUploadBandwidth;

    public void OnBandwidthUpdated(ulong download)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => OnBandwidthUpdated(download));
            return;
        }

        try
        {
            UsedBandwidthLabel.Text = $"{i18N.Translate("Used", ": ")}{Bandwidth.Compute(download)}";
            //UploadSpeedLabel.Text = $"↑: {Utils.Bandwidth.Compute(upload - LastUploadBandwidth)}/s";
            DownloadSpeedLabel.Text = $"↑↓: {Bandwidth.Compute(download - LastDownloadBandwidth)}/s";

            //LastUploadBandwidth = upload;
            LastDownloadBandwidth = download;
            Refresh();
        }
        catch
        {
            // ignored
        }
    }

    #endregion

    #region NotifyIcon

    private void ShowMainFormToolStripButton_Click(object sender, EventArgs e)
    {
        Utils.Utils.ActivateVisibleWindows();
    }

    /// <summary>
    ///     通知图标右键菜单退出
    /// </summary>
    private void ExitToolStripButton_Click(object sender, EventArgs e)
    {
        Exit();
    }

    private void NotifyIcon_MouseDoubleClick(object? sender, MouseEventArgs? e)
    {
        ShowMainFormToolStripButton.PerformClick();
    }

    public void NotifyTip(string text, int timeout = 0, bool info = true)
    {
        // 会阻塞线程 timeout 秒(?)
        NotifyIcon.ShowBalloonTip(timeout, UpdateChecker.Name, text, info ? ToolTipIcon.Info : ToolTipIcon.Error);
    }

    #endregion

    #region ComboBox_DrawItem

    private readonly SolidBrush _greenBrush = new(Color.FromArgb(50, 255, 56));
    private int _numberBoxWidth;
    private int _numberBoxX;
    private int _numberBoxWrap;

    private void ComboBox_DrawItem(object sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox cbx)
            return;

        // 绘制背景颜色
        e.Graphics.FillRectangle(Brushes.White, e.Bounds);

        if (e.Index < 0)
            return;

        // 绘制 备注/名称 字符串
        TextRenderer.DrawText(e.Graphics, cbx.Items[e.Index].ToString(), cbx.Font, e.Bounds, Color.Black, TextFormatFlags.Left);

        switch (cbx.Items[e.Index])
        {
            case Server item:
            {
                // 计算延迟底色
                var numBoxBackBrush = item.Delay switch { > 200 => Brushes.Red, > 80 => Brushes.Yellow, >= 0 => _greenBrush, _ => Brushes.Gray };

                // 绘制延迟底色
                e.Graphics.FillRectangle(numBoxBackBrush, _numberBoxX, e.Bounds.Y, _numberBoxWidth, e.Bounds.Height);

                // 绘制延迟字符串
                TextRenderer.DrawText(e.Graphics,
                    item.Delay.ToString(),
                    cbx.Font,
                    new Point(_numberBoxX + _numberBoxWrap, e.Bounds.Y),
                    Color.Black,
                    TextFormatFlags.Left);

                break;
            }
            case Mode item:
            {
                /*
                // 绘制 模式Box 底色
                e.Graphics.FillRectangle(Brushes.Gray, _numberBoxX, e.Bounds.Y, _numberBoxWidth, e.Bounds.Height);

                // 绘制 模式行数 字符串
                TextRenderer.DrawText(e.Graphics,
                    item.Content.Count.ToString(),
                    cbx.Font,
                    new Point(_numberBoxX + _numberBoxWrap, e.Bounds.Y),
                    Color.Black,
                    TextFormatFlags.Left);
                    */

                break;
            }
        }
    }

    #endregion

    #endregion
}