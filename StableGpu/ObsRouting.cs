using System.Diagnostics;
using System.Text.RegularExpressions;

namespace VoiceChange;

internal static class ObsRouting
{
    internal const string CableWebsite = "https://vb-audio.com/Cable/";
    internal const string ObsGuide = "https://obsproject.com/kb/application-audio-capture-guide";
    internal static bool IsCablePlayback(AudioDevice device) => device.Id >= 0 &&
        Regex.IsMatch(device.Name, @"\bCABLE(?:-[A-D])?\s+Input\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static bool IsCableCapture(AudioDevice device) => device.Id >= 0 &&
        Regex.IsMatch(device.Name, @"\bCABLE(?:-[A-D])?\s+Output\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static readonly string Instructions = "声线工坊 v1.3.1 · OBS 虚拟音频通道\r\n" +
        "1. 首次使用：从 https://vb-audio.com/Cable/ 下载 VB-CABLE，完整解压，以管理员运行官方安装器，按提示重启电脑。\r\n" +
        "2. 声线工坊输入选择真实麦克风，点击 OBS / 虚拟通道，输出选择 CABLE Input。\r\n" +
        "3. OBS → 来源 → + → 音频输入采集 → 设备选择 CABLE Output。多条 Cable 时，Input 和 Output 必须属于同一条 A/B/C/D 通道。\r\n" +
        "4. OBS 设置 → 音频，禁用原始 Mic/Aux，避免原声混入；不要重复添加同一通道。\r\n" +
        "5. 在声线工坊开始变声，观察 OBS 的输入音量表。若要回听，可在 OBS 高级音频属性开启监听，监听设备必须选真实耳机，不能选 CABLE Input。\r\n" +
        "6. 不装驱动也可：声线工坊输出到耳机；OBS 添加应用音频采集，选择 VoiceChange.RvcGpu.exe / 声线工坊窗口。禁用重复的桌面音频和原始麦克风采集。应用采集不兼容时改用虚拟通道。\r\n" +
        "说明：本版接入已安装的 VB-CABLE，不包含或自行安装第三方驱动，不会创建名为 XVoice 的独立系统麦克风。";
}

internal sealed class ObsRoutingForm : Form
{
    private readonly ComboBox devices = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label state = new() { Dock = DockStyle.Fill, AutoSize = false };
    private readonly Button useCable = new() { Text = "使用所选虚拟通道", Dock = DockStyle.Fill };
    internal AudioDevice? SelectedOutput { get; private set; }

    internal ObsRoutingForm()
    {
        Text = "声线工坊 v1.3.1 · OBS / 虚拟音频通道";
        Font = new Font("Microsoft YaHei UI", 10);
        ClientSize = new Size(740, 660);
        MinimumSize = new Size(650, 690);
        StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 7 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        foreach (var h in new[] { 66, 38, 42, 42, 42, 230, 42 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        Controls.Add(layout);
        AddWide(state, 0); AddWide(devices, 1);
        var refresh = new Button { Text = "刷新虚拟通道", Dock = DockStyle.Fill };
        var driver = new Button { Text = "打开 VB-CABLE 官方安装页", Dock = DockStyle.Fill };
        layout.Controls.Add(refresh, 0, 2); layout.Controls.Add(driver, 1, 2);
        AddWide(useCable, 3);
        var applicationCapture = new Button { Text = "不装驱动：查看 OBS 应用采集方法", Dock = DockStyle.Fill };
        AddWide(applicationCapture, 4);
        AddWide(new TextBox { Text = ObsRouting.Instructions, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill }, 5);
        var copy = new Button { Text = "复制 OBS 配置步骤", Dock = DockStyle.Fill };
        var close = new Button { Text = "关闭", Dock = DockStyle.Fill, DialogResult = DialogResult.Cancel };
        layout.Controls.Add(copy, 0, 6); layout.Controls.Add(close, 1, 6);
        CancelButton = close;
        refresh.Click += (_, _) => RefreshCables();
        driver.Click += (_, _) => Open(ObsRouting.CableWebsite);
        applicationCapture.Click += (_, _) => Open(ObsRouting.ObsGuide);
        copy.Click += (_, _) => Clipboard.SetText(ObsRouting.Instructions);
        useCable.Click += (_, _) =>
        {
            if (devices.SelectedItem is AudioDevice device) { SelectedOutput = device; DialogResult = DialogResult.OK; Close(); }
        };
        RefreshCables();
        void AddWide(Control control, int row) { layout.Controls.Add(control, 0, row); layout.SetColumnSpan(control, 2); }
        void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception error) { MessageBox.Show(this, error.Message); }
        }
    }
    private void RefreshCables()
    {
        try
        {
            var previous = devices.SelectedItem as AudioDevice;
            var cables = WaveAudio.Devices(false).Where(ObsRouting.IsCablePlayback).ToArray();
            var capture = WaveAudio.Devices(true).Where(ObsRouting.IsCableCapture).ToArray();
            devices.Items.Clear(); devices.Items.AddRange(cables);
            if (cables.Length > 0) devices.SelectedIndex = Math.Max(0, Array.FindIndex(cables, d => d.Name == previous?.Name));
            useCable.Enabled = cables.Length > 0;
            state.Text = cables.Length == 0 ? "未检测到 VB-CABLE 虚拟播放设备。\n先安装官方驱动并重启，再点击刷新；也可使用无需驱动的 OBS 应用音频采集。"
                : $"检测到 {cables.Length} 个虚拟播放通道、{capture.Length} 个虚拟录音端。\n软件输出选 Input；OBS 音频输入采集选同一通道的 Output。";
        }
        catch (Exception error) { state.Text = "无法读取音频设备：" + error.Message; useCable.Enabled = false; }
    }
}
