using System;
using System.IO;
using System.Text;

namespace TTSAPI.Tts;

/// <summary>Wraps raw 16-bit PCM in a RIFF/WAVE container so every provider returns WAV bytes.</summary>
public static class WavWriter
{
    public const int HeaderSize = 44;

    public static byte[] WrapPcm16(byte[] pcm, int sampleRate, int channels)
    {
        int safeChannels = Math.Max(1, channels);
        int safeRate = Math.Max(1, sampleRate);
        int frameBytes = 2 * safeChannels;
        int dataLength = pcm == null ? 0 : pcm.Length - (pcm.Length % frameBytes);

        var output = new byte[HeaderSize + dataLength];
        using (var stream = new MemoryStream(output))
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataLength);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)safeChannels);
            writer.Write(safeRate);
            writer.Write(safeRate * safeChannels * 2);
            writer.Write((short)(safeChannels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataLength);
            if (dataLength > 0)
                writer.Write(pcm, 0, dataLength);
        }

        return output;
    }
}
