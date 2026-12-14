namespace VoiceChange;

internal sealed class InstallerForm : Form
{
    private readonly Label status = new() { Dock = DockStyle.Fill, Text = "正在检测显卡…" };
    private readonly Button install = new() { Dock = DockStyle.Bottom, Height = 44, Text = "安装声线工坊", Enabled = false };
    private readonly ProgressBar progress = new() { Dock = DockStyle.Bottom, Height = 24 };
    private bool busy;
    private readonly Button openFolder = new() { Dock = DockStyle.Bottom, Height = 36, Text = "打开安装目录", Visible = false };

    internal InstallerForm()
    {
        Text = "声线工坊 v1.3.1 · 安装与显卡测速";
        ClientSize = new Size(620, 230);
        Padding = new Padding(20);
        Font = new Font("Microsoft YaHei UI", 11);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(status); Controls.Add(progress); Controls.Add(install); Controls.Add(openFolder);
        Shown += async (_, _) => await TestAsync();
        install.Click += async (_, _) => await InstallAsync();
        FormClosing += (_, e) => { if (busy) e.Cancel = true; };
    }

    private async Task TestAsync()
    {
        busy = true;
        try
        {
            var gpu = GraphicsDevices.List().FirstOrDefault(GpuBenchmark.Supported);
            if (gpu is null) { status.Text = "配置太低不支持。\n需要 NVIDIA 独立显卡，独立显存至少 4GB。"; return; }
            status.Text = $"{gpu}\n加载模型、预热后执行 3 秒本地推理测试，请稍候…";
            progress.Style = ProgressBarStyle.Marquee;
            var result = await Task.Run(() => GpuBenchmark.Run(Path.Combine(AppContext.BaseDirectory, "models"), "guanguanV1", gpu.Id));
            status.Text = $"{gpu}\n{result.Grade}\n平均 {result.AverageMs:F0} ms · P95 {result.P95Ms:F0} ms / 260 ms\n评级为单块推理耗时；实际声音输出另有预缓冲延迟。";
            status.ForeColor = result.P95Ms <= 182 ? Color.Green : result.P95Ms <= 260 ? Color.DarkGoldenrod : Color.Firebrick;
            install.Enabled = true;
        }
        catch (Exception error) { status.Text = "检测失败，无法安装：" + error.GetBaseException().Message; }
        finally { progress.Style = ProgressBarStyle.Continuous; busy = false; }
    }

    private async Task InstallAsync()
    {
        install.Enabled = false; busy = true;
        try
        {
            string source = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
            string target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "XVoice-v1.3.1");
            if (!string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            {
                var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
                progress.Maximum = files.Length;
                var report = new Progress<int>(n => { progress.Value = n; status.Text = $"正在安装 {n}/{files.Length} 个文件…"; });
                await Task.Run(() =>
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        string destination = Path.Combine(target, Path.GetRelativePath(source, files[i]));
                        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                        File.Copy(files[i], destination, true);
                        ((IProgress<int>)report).Report(i + 1);
                    }
                });
            }
            string? shortcutWarning = null;
            try
            {
                WindowsShortcut.Create(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "声线工坊 v1.3.1.lnk"),
                    Path.Combine(target, "VoiceChange.RvcGpu.exe"));
            }
            catch (Exception error)
            {
                shortcutWarning = error.GetBaseException().Message;
                try { File.WriteAllText(Path.Combine(target, "shortcut-error.log"), error.ToString()); } catch { }
            }
            // The installer owns the single-instance mutex until exit: launch after it closes.
            status.ForeColor = Color.DarkGreen;
            status.Text = shortcutWarning is null
                ? "安装完成。请关闭此窗口，然后从桌面打开“声线工坊 v1.3.1”。"
                : "软件已安装完成，但桌面快捷方式未创建。\n请点击“打开安装目录”，关闭本窗口后运行 VoiceChange.RvcGpu.exe。\n原因：" + shortcutWarning;
            openFolder.Visible = true;
            openFolder.Click += (_, _) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
            install.Text = "安装完成";
        }
        catch (Exception error) { status.ForeColor = Color.Firebrick; status.Text = "安装失败：" + error.GetBaseException().Message; install.Enabled = true; }
        finally { busy = false; }
    }
}
