using System.Runtime.InteropServices;
namespace VoiceChange;

internal sealed record GraphicsAdapter(int Id, string Name, ulong VideoMemory, uint Vendor)
{
    public override string ToString() => $"GPU {Id} · {Name} · {VideoMemory / 1073741824.0:F1} GB";
}

internal static class GraphicsDevices
{
    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid iid, out nint factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Enumerate(nint factory, uint id, out nint adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Describe(nint adapter, out Description description);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Description
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
        public uint Vendor, Device, Subsystem, Revision;
        public nuint VideoMemory, SystemMemory, SharedMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    internal static List<GraphicsAdapter> List()
    {
        var result = new List<GraphicsAdapter>();
        var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if (CreateDXGIFactory1(ref iid, out var factory) < 0) return result;
        try
        {
            var enumerate = Marshal.GetDelegateForFunctionPointer<Enumerate>(
                Marshal.ReadIntPtr(Marshal.ReadIntPtr(factory), 12 * IntPtr.Size));
            for (uint id = 0; enumerate(factory, id, out var adapter) >= 0; id++)
            {
                try
                {
                    var describe = Marshal.GetDelegateForFunctionPointer<Describe>(
                        Marshal.ReadIntPtr(Marshal.ReadIntPtr(adapter), 10 * IntPtr.Size));
                    if (describe(adapter, out var data) >= 0 && (data.Flags & 2) == 0)
                        result.Add(new((int)id, data.Name, (ulong)data.VideoMemory, data.Vendor));
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
        return result;
    }
}
