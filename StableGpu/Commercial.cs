using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VoiceChange;

internal sealed class CommercialConfig
{
    public string ApiBaseUrl { get; set; } = "";
    public string LicensePublicKeyPem { get; set; } = "";
    public string[] FreeVoices { get; set; } = ["guanguanV1", "kikiV1"];
}

internal sealed class LicenseClaims
{
    public string DeviceId { get; set; } = "";
    public string Product { get; set; } = "";
    public string Plan { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}
internal sealed record SignedLicense(string Payload, string Signature);
internal sealed record OrderResponse(string OrderId, string CheckoutUrl);
internal sealed class UsageState
{
    public string Day { get; set; } = "";
    public double Seconds { get; set; }
    public SignedLicense? License { get; set; }
}

internal sealed class CommercialAccess
{
    internal const int DailySeconds = 900;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    private readonly string stateFile;
    private UsageState state = new();
    internal CommercialConfig Config { get; }
    internal string DeviceId { get; }
    internal CommercialAccess(string? stateFolder = null)
    {
        var folder = stateFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XVoice", "Commercial");
        Directory.CreateDirectory(folder);
        stateFile = Path.Combine(folder, "usage.dat");
        Config = File.Exists(Path.Combine(AppContext.BaseDirectory, "commercial.json"))
            ? JsonSerializer.Deserialize<CommercialConfig>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "commercial.json")), Json) ?? new() : new();
        var machine = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null)?.ToString()
            ?? throw new IOException("无法读取设备标识。");
        DeviceId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("XVoice/" + machine)));
        if (File.Exists(stateFile))
        {
            try { state = JsonSerializer.Deserialize<UsageState>(ProtectedData.Unprotect(File.ReadAllBytes(stateFile), null, DataProtectionScope.CurrentUser), Json) ?? throw new IOException(); }
            catch { throw new IOException("本地额度记录损坏，无法启动免费体验。请联系支持。"); }
        }
        ResetDay();
    }
    private void ResetDay()
    {
        // China/Singapore UTC+8 calendar day, independent of the Windows timezone setting.
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd");
        if (string.CompareOrdinal(today, state.Day) > 0) { state.Day = today; state.Seconds = 0; Save(); }
    }
    internal bool Paid => Verify(state.License);
    internal int Remaining { get { ResetDay(); return Math.Max(0, (int)Math.Floor(DailySeconds - state.Seconds)); } }
    internal bool AllowedVoice(string voice) => Paid || Config.FreeVoices.Contains(voice, StringComparer.OrdinalIgnoreCase);
    internal bool Charge(double seconds)
    {
        ResetDay();
        if (Paid) return true;
        state.Seconds += Math.Max(0, seconds);
        Save();
        return Remaining > 0;
    }
    private void Save()
    {
        var encrypted = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(state, Json), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(stateFile + ".tmp", encrypted);
        File.Move(stateFile + ".tmp", stateFile, true);
    }
    internal bool Verify(SignedLicense? license)
    {
        if (license is null || string.IsNullOrWhiteSpace(Config.LicensePublicKeyPem)) return false;
        try
        {
            using var rsa = RSA.Create(); rsa.ImportFromPem(Config.LicensePublicKeyPem);
            var bytes = Convert.FromBase64String(license.Payload);
            if (!rsa.VerifyData(bytes, Convert.FromBase64String(license.Signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return false;
            var claims = JsonSerializer.Deserialize<LicenseClaims>(bytes, Json);
            return claims is not null && claims.DeviceId == DeviceId && claims.Product == "xvoice-windows" && claims.Plan == "pro" && claims.ExpiresAt > DateTimeOffset.UtcNow;
        }
        catch { return false; }
    }
    private Uri Api(string path)
    {
        if (!Uri.TryCreate(Config.ApiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var root) || root.Scheme != "https")
            throw new InvalidOperationException("付费后台尚未接入。请联系团队开通；当前可继续免费试听。");
        return new Uri(root, path);
    }
    internal async Task BuyAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await client.PostAsJsonAsync(Api("v1/orders"), new { deviceId = DeviceId, product = "xvoice-windows", plan = "pro", clientVersion = "1.3.1" });
        response.EnsureSuccessStatusCode();
        var order = await response.Content.ReadFromJsonAsync<OrderResponse>() ?? throw new IOException("订单响应为空。");
        if (!Uri.TryCreate(order.CheckoutUrl, UriKind.Absolute, out var checkout) || checkout.Scheme != "https") throw new IOException("支付地址必须为 HTTPS。");
        Process.Start(new ProcessStartInfo(checkout.AbsoluteUri) { UseShellExecute = true });
    }
    internal async Task RefreshAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await client.PostAsJsonAsync(Api("v1/licenses/refresh"), new { deviceId = DeviceId, product = "xvoice-windows", clientVersion = "1.3.1" });
        response.EnsureSuccessStatusCode();
        var license = await response.Content.ReadFromJsonAsync<SignedLicense>();
        if (!Verify(license)) throw new IOException("未找到有效付费授权，或签名校验失败。");
        state.License = license; Save();
    }
}

internal sealed record BenchmarkResult(double AverageMs, double P95Ms, int Blocks)
{
    internal string Grade => P95Ms <= CpuConverter.BlockMs * .7 ? "绿灯 · 流畅" : P95Ms <= CpuConverter.BlockMs ? "黄灯 · 可能卡顿" : "红灯 · 不适合实时变声";
}
internal static class GpuBenchmark
{
    // DXGI may report slightly less than a card's nominal 4 GiB due to reservations.
    internal static bool Supported(GraphicsAdapter? device) => device is { Vendor: 0x10de, VideoMemory: >= 4_000_000_000UL };
    internal static BenchmarkResult Run(string models, string voice, int adapter)
    {
        using var converter = new CpuConverter(models, voice + ".onnx", adapter);
        var input = new byte[CpuConverter.InputSamples * 2];
        // Non-silent test signal exercises pitch extraction and the synthesis path.
        for (int i = 0; i < CpuConverter.InputSamples; i++)
        {
            short value = (short)(6000 * Math.Sin(2 * Math.PI * 180 * i / 16000));
            input[i * 2] = (byte)value; input[i * 2 + 1] = (byte)(value >> 8);
        }
        converter.Convert(input, 13, 1);
        var elapsed = Stopwatch.StartNew(); var samples = new List<double>();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(3))
        {
            var start = Stopwatch.GetTimestamp(); converter.Convert(input, 13, 1);
            samples.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        samples.Sort();
        return new(samples.Average(), samples[Math.Max(0, (int)Math.Ceiling(samples.Count * .95) - 1)], samples.Count);
    }
}
