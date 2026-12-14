using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace VoiceChange;

internal static class AudioSafety
{
    internal static bool IsLoopbackInput(AudioDevice device) => ObsRouting.IsCableCapture(device) ||
        Regex.IsMatch(device.Name, @"virtual\s+in|loopback|stereo\s*mix|立体声混音|what\s*u\s*hear|voicemeeter\s+(?:out|aux)|monitor\s+of", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static AudioDevice? PreferredMicrophone(IEnumerable<AudioDevice> devices)
    {
        var safe = devices.Where(d => d.Id >= 0 && !IsLoopbackInput(d)).ToArray();
        return safe.FirstOrDefault(d => Regex.IsMatch(d.Name, "mic|麦克风", RegexOptions.IgnoreCase)) ?? safe.FirstOrDefault();
    }
}

internal sealed class PcmDiagnostics
{
    private readonly Queue<ulong> hashes = new();
    internal int Peak { get; private set; }
    internal int RepeatedBlocks { get; private set; }
    internal void Observe(ReadOnlySpan<byte> pcm)
    {
        Peak = 0;
        ulong hash = 14695981039346656037UL;
        for (int i = 0; i < pcm.Length; i += 2)
        {
            Peak = Math.Max(Peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(pcm[i..])));
            hash = unchecked((hash ^ pcm[i]) * 1099511628211UL);
            hash = unchecked((hash ^ pcm[i + 1]) * 1099511628211UL);
        }
        RepeatedBlocks = Peak > 32 && hashes.Contains(hash) ? RepeatedBlocks + 1 : 0;
        hashes.Enqueue(hash);
        if (hashes.Count > 24) hashes.Dequeue();
    }
}
