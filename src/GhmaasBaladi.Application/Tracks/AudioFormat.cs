using System.Buffers.Binary;

namespace GhmaasBaladi.Application.Tracks;

/// <summary>
/// Identifies audio by its bytes (never by the client's file name or content type) and measures MP3 and ADTS-AAC
/// durations exactly by walking every frame. Exact durations matter: the broadcast timeline is built from them, so a
/// bitrate-based estimate on a VBR file would make every device switch tracks at the wrong moment.
/// </summary>
public static class AudioFormat
{
    public const string Mp3 = "audio/mpeg";
    public const string Aac = "audio/aac";
    public const string Mp4 = "audio/mp4";

    /// <summary>Frames in a row needed before a byte stream counts as real audio, not a lucky sync pattern.</summary>
    private const int MinFrames = 10;

    private static readonly int[] Mpeg1Layer3Kbps = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
    private static readonly int[] Mpeg2Layer3Kbps = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0];
    private static readonly int[] Mpeg1SampleRates = [44100, 48000, 32000, 0];
    private static readonly int[] AdtsSampleRates = [96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350, 0, 0, 0];

    public static string? Sniff(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 12 && data.Slice(4, 4).SequenceEqual("ftyp"u8))
        {
            return Mp4;
        }

        if (data.Length >= 3 && data[..3].SequenceEqual("ID3"u8))
        {
            return Mp3;
        }

        if (data.Length >= 2 && data[0] == 0xFF && (data[1] & 0xF0) == 0xF0 && (data[1] & 0x06) == 0)
        {
            return Aac; // ADTS: sync 0xFFF, layer bits 00
        }

        if (data.Length >= 2 && data[0] == 0xFF && (data[1] & 0xE0) == 0xE0 && ((data[1] >> 1) & 0x03) == 1)
        {
            return Mp3; // MPEG audio frame sync, layer III
        }

        return null;
    }

    /// <summary>Exact duration of an MP3 (MPEG-1/2/2.5 Layer III), or <c>null</c> if it is not valid MP3 audio.</summary>
    public static TimeSpan? MeasureMp3(ReadOnlySpan<byte> data)
    {
        var position = SkipId3v2(data);
        long samples = 0;
        var sampleRate = 0;
        var frames = 0;

        while (position + 4 <= data.Length)
        {
            if (!TryReadMp3Frame(data[position..], out var length, out var rate, out var frameSamples))
            {
                if (frames >= MinFrames)
                {
                    break; // trailing tags (ID3v1, APE) or junk after the audio
                }

                // Before the audio is established, tolerate leading junk by resyncing byte by byte.
                frames = 0;
                samples = 0;
                position++;
                continue;
            }

            if (sampleRate != 0 && rate != sampleRate)
            {
                break;
            }

            sampleRate = rate;
            samples += frameSamples;
            frames++;
            position += length;
        }

        return frames >= MinFrames ? TimeSpan.FromSeconds((double)samples / sampleRate) : null;
    }

    /// <summary>Exact duration of an ADTS AAC stream, or <c>null</c> if it is not valid ADTS audio.</summary>
    public static TimeSpan? MeasureAdts(ReadOnlySpan<byte> data)
    {
        var position = SkipId3v2(data);
        long samples = 0;
        var sampleRate = 0;
        var frames = 0;

        while (position + 7 <= data.Length)
        {
            var header = data[position..];
            if (header[0] != 0xFF || (header[1] & 0xF6) != 0xF0)
            {
                break;
            }

            var rate = AdtsSampleRates[(header[2] >> 2) & 0x0F];
            var length = ((header[3] & 0x03) << 11) | (header[4] << 3) | (header[5] >> 5);
            if (rate == 0 || length < 7 || (sampleRate != 0 && rate != sampleRate))
            {
                break;
            }

            sampleRate = rate;
            samples += 1024L * ((header[6] & 0x03) + 1);
            frames++;
            position += length;
        }

        return frames >= MinFrames ? TimeSpan.FromSeconds((double)samples / sampleRate) : null;
    }

    private static bool TryReadMp3Frame(ReadOnlySpan<byte> header, out int length, out int sampleRate, out int samples)
    {
        length = sampleRate = samples = 0;
        if (header[0] != 0xFF || (header[1] & 0xE0) != 0xE0)
        {
            return false;
        }

        var version = (header[1] >> 3) & 0x03; // 3 = MPEG-1, 2 = MPEG-2, 0 = MPEG-2.5, 1 = reserved
        var layer = (header[1] >> 1) & 0x03;   // 1 = Layer III
        var bitrateIndex = header[2] >> 4;
        var rateIndex = (header[2] >> 2) & 0x03;
        var padding = (header[2] >> 1) & 0x01;
        if (version == 1 || layer != 1 || bitrateIndex is 0 or 15 || rateIndex == 3)
        {
            return false;
        }

        var mpeg1 = version == 3;
        var kbps = (mpeg1 ? Mpeg1Layer3Kbps : Mpeg2Layer3Kbps)[bitrateIndex];
        sampleRate = Mpeg1SampleRates[rateIndex] >> (mpeg1 ? 0 : version == 2 ? 1 : 2);
        samples = mpeg1 ? 1152 : 576;
        length = ((mpeg1 ? 144 : 72) * kbps * 1000 / sampleRate) + padding;
        return length > 4;
    }

    private static int SkipId3v2(ReadOnlySpan<byte> data)
    {
        if (data.Length < 10 || !data[..3].SequenceEqual("ID3"u8))
        {
            return 0;
        }

        // The tag size is a 28-bit "syncsafe" integer (7 bits per byte).
        var raw = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(6, 4));
        var size = (int)(((raw >> 24) & 0x7F) << 21 | ((raw >> 16) & 0x7F) << 14 | ((raw >> 8) & 0x7F) << 7 | (raw & 0x7F));
        var hasFooter = (data[5] & 0x10) != 0;
        return Math.Min(data.Length, 10 + size + (hasFooter ? 10 : 0));
    }
}
