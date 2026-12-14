using System.Security.Cryptography;
using System.Text.Json;
using VoiceChange;
internal static class CommercialCheck {
 static void Check(bool value, string label) { if (!value) throw new Exception(label); Console.WriteLine("PASS " + label); }
 [STAThread] static void Main(string[] args) {
 if (args.Length > 0 && args[0] == "--repeat-regression") {
 var inputs = new[]{new AudioDevice(-1,"Windows 默认设备"),new AudioDevice(0,"Virtual In 1-2 (IXI MEGA)"),new AudioDevice(1,"Mic In 1-2 (IXI MEGA)")};
 Check(AudioSafety.PreferredMicrophone(inputs)?.Id==1,"prefer microphone over soundcard loopback");
 foreach(var name in new[]{"CABLE Output", "Virtual In 3-4", "Stereo Mix", "立体声混音", "Loopback", "Voicemeeter Output"})
  Check(AudioSafety.IsLoopbackInput(new(0,name)),"reject feedback input " + name);
 var tracker=new PcmDiagnostics();
 var silence=new byte[CpuConverter.InputSamples*2];
 for(int i=0;i<30;i++)tracker.Observe(silence);
 Check(tracker.RepeatedBlocks==0,"silence not flagged as repeating speech");
 var tone=new byte[silence.Length];
 for(int i=0;i<CpuConverter.InputSamples;i++)System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(tone.AsSpan(i*2),(short)(6000*Math.Sin(i*2*Math.PI*150/16000)));
 for(int i=0;i<20;i++)tracker.Observe(tone);
 Check(tracker.RepeatedBlocks>=12,"repeating non-silent blocks detected");
 var regressionGpu=GraphicsDevices.List().First(d=>GpuBenchmark.Supported(d));
 using var converter=new CpuConverter(args[1],"guanguanV1.onnx",regressionGpu.Id);
 var signatures=new HashSet<string>();
 for(int block=0;block<24;block++) {
 for(int i=0;i<CpuConverter.InputSamples;i++)System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(tone.AsSpan(i*2),(short)(6000*Math.Sin((block*4160+i)*2*Math.PI*(130+block*5)/16000)));
 var output=converter.Convert(tone,13,1);
 signatures.Add(Convert.ToHexString(SHA256.HashData(output)));
 }
 Check(signatures.Count>=20,"changing input produces changing output");
 for(int block=0;block<12;block++) {
 var output=converter.Convert(silence,13,1);
 if(block>=2)Check(output.All(b=>b==0),"speech then silence flush block " + block);
 }
 var resumed=converter.Convert(tone,13,1);
 Check(resumed.Any(b=>b!=0),"speech resumes after clearing history");
 Console.WriteLine("Repeat regression passed; does not reproduce user's physical audio/OBS route.");
 return;
 }
 if (args.Contains("--obs-only")) {
  Check(ObsRouting.IsCablePlayback(new(0,"CABLE Input (VB-Audio Virtual C")),"VB-CABLE playback recognition");
  Check(ObsRouting.IsCableCapture(new(0,"CABLE Output (VB-Audio Virtual")),"VB-CABLE recording recognition");
  Check(ObsRouting.IsCablePlayback(new(2,"CABLE-A Input (VB-Audio Cable A)")) && ObsRouting.IsCableCapture(new(3,"CABLE-D Output")),"multiple virtual cables");
  Check(!ObsRouting.IsCablePlayback(new(0,"CABLE Output")) && !ObsRouting.IsCableCapture(new(0,"CABLE Input")),"playback and recording not reversed");
  Check(!ObsRouting.IsCablePlayback(new(-1,"CABLE Input")) && !ObsRouting.IsCablePlayback(new(0,"Speakers")),"no default or physical endpoint auto-routing");
  using var dialog = new ObsRoutingForm(); Check(dialog.Text.Contains("v1.3"),"OBS configuration dialog initializes");
  Console.WriteLine("Playback endpoints: " + string.Join("; ", WaveAudio.Devices(false)));
  Console.WriteLine("Recording endpoints: " + string.Join("; ", WaveAudio.Devices(true)));
  return;
 }

 var folder = Path.Combine(Path.GetTempPath(), "XVoice-check-"+Guid.NewGuid().ToString("N"));
 Directory.CreateDirectory(folder);
 var unicodeExe = Path.Combine(folder, "中文安装目录", "VoiceChange.RvcGpu.exe");
 Directory.CreateDirectory(Path.GetDirectoryName(unicodeExe)!);
 File.WriteAllBytes(unicodeExe, [0]);
 foreach (var name in new[] { "XVoice.lnk", "声线工坊 v1.2.1.lnk" }) {
 var shortcutPath = Path.Combine(folder, "中文桌面", name);
 WindowsShortcut.Create(shortcutPath, unicodeExe);
 var comType=Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"),true)!;
 var loaded=Activator.CreateInstance(comType)!;
 try {
 ((System.Runtime.InteropServices.ComTypes.IPersistFile)loaded).Load(shortcutPath,0);
 var iface=typeof(WindowsShortcut).GetNestedType("IShellLinkW", System.Reflection.BindingFlags.NonPublic)!;
 var builder=new System.Text.StringBuilder(1024);
 iface.GetMethod("GetPath")!.Invoke(loaded, [builder,1024,nint.Zero,(uint)0]);
 Console.WriteLine("Link target="+builder.ToString()+" expected="+unicodeExe);
 Check(string.Equals(builder.ToString(),unicodeExe,StringComparison.OrdinalIgnoreCase),"Unicode shortcut save/load " + name);
 } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(loaded); }
 }
 var a = new CommercialAccess(folder);
 Check(a.Remaining == 900 && !a.Paid, "initial free quota");
 Check(a.AllowedVoice("kikiV1") && !a.AllowedVoice("lixian"), "voice restrictions");
 Check(a.Charge(30) && new CommercialAccess(folder).Remaining == 870, "DPAPI persistence");
 Check(!a.Charge(870) && new CommercialAccess(folder).Remaining == 0, "quota survives restart");
 using var rsa = RSA.Create(2048); a.Config.LicensePublicKeyPem = rsa.ExportSubjectPublicKeyInfoPem();
 SignedLicense Sign(LicenseClaims c) { var bytes=JsonSerializer.SerializeToUtf8Bytes(c); return new(Convert.ToBase64String(bytes), Convert.ToBase64String(rsa.SignData(bytes,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))); }
 var claims=new LicenseClaims { DeviceId=a.DeviceId, Product="xvoice-windows",Plan="pro",ExpiresAt=DateTimeOffset.UtcNow.AddDays(1) };
 var signed=Sign(claims); Check(a.Verify(signed),"RSA authorization");
 var stateField=typeof(CommercialAccess).GetField("state",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
 var state=(UsageState)stateField.GetValue(a)!;
 state.License=signed;
 Check(a.Paid && a.AllowedVoice("lixian") && a.Charge(3600),"paid unlocks voices and unlimited usage");
 state.License=null;
 state.Day=DateTimeOffset.UtcNow.AddDays(-1).ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd");
 Check(a.Remaining==900,"new day resets free quota");
 Check(!a.Verify(signed with { Payload=Convert.ToBase64String("{}"u8.ToArray()) }),"reject tamper");
 claims.DeviceId="other"; Check(!a.Verify(Sign(claims)),"reject other device");
 claims.DeviceId=a.DeviceId; claims.ExpiresAt=DateTimeOffset.UtcNow.AddDays(-1); Check(!a.Verify(Sign(claims)),"reject expiry");
 Check(!GpuBenchmark.Supported(new(0,"NVIDIA",3UL<<30,0x10de)),"reject NVIDIA 3GB");
 Check(GpuBenchmark.Supported(new(0,"NVIDIA",4UL<<30,0x10de)),"accept NVIDIA 4GB");
 Check(!GpuBenchmark.Supported(new(0,"AMD",8UL<<30,0x1002)) && !GpuBenchmark.Supported(null),"reject AMD and CPU");
 Check(new BenchmarkResult(100,180,1).Grade.StartsWith("绿") && new BenchmarkResult(200,250,1).Grade.StartsWith("黄") && new BenchmarkResult(300,300,1).Grade.StartsWith("红"),"grade thresholds");
 var gpu=GraphicsDevices.List().First(d=>GpuBenchmark.Supported(d));
 var result=GpuBenchmark.Run(args[0],"guanguanV1",gpu.Id);
 Check(result.Blocks>0 && double.IsFinite(result.P95Ms),"real GPU benchmark");
 Console.WriteLine($"{gpu}: {result.Grade}, mean={result.AverageMs:F1} P95={result.P95Ms:F1} blocks={result.Blocks}");
 }
}
