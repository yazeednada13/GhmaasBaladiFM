using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Application.Tracks;

namespace GhmaasBaladi.Infrastructure.Audio;

/// <summary>
/// Duration comes from an exact frame count for MP3 and ADTS-AAC (see <see cref="AudioFormat"/>) and from the
/// container header for MP4; TagLib# supplies the title and artist tags and validates MP4 files.
/// </summary>
internal sealed class AudioMetadataReader : IAudioMetadataReader
{
    public AudioMetadata? Read(Stream content, string contentType)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = ReadAll(content);

        var tags = ReadTags(bytes, contentType);
        var duration = contentType switch
        {
            AudioFormat.Mp3 => AudioFormat.MeasureMp3(bytes),
            AudioFormat.Aac => AudioFormat.MeasureAdts(bytes),
            AudioFormat.Mp4 => tags is { HasAudio: true, HasVideo: false } && tags.Duration > TimeSpan.Zero ? tags.Duration : null,
            _ => null,
        };

        return duration is null ? null : new AudioMetadata(duration.Value, tags?.Title, tags?.Artist, tags?.BitrateKbps);
    }

    private static Tags? ReadTags(byte[] bytes, string contentType)
    {
        var mime = contentType switch
        {
            AudioFormat.Mp3 => "taglib/mp3",
            AudioFormat.Aac => "taglib/aac",
            _ => "taglib/m4a",
        };

        try
        {
            using var file = TagLib.File.Create(new MemoryFile(bytes), mime, TagLib.ReadStyle.Average);
            var types = file.Properties?.MediaTypes ?? TagLib.MediaTypes.None;
            return new Tags(
                Blank(file.Tag.Title),
                Blank(file.Tag.FirstPerformer),
                file.Properties?.Duration ?? TimeSpan.Zero,
                file.Properties?.AudioBitrate,
                types.HasFlag(TagLib.MediaTypes.Audio),
                types.HasFlag(TagLib.MediaTypes.Video));
        }
#pragma warning disable CA1031 // Tags are optional; any parse failure just means "no tags".
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static byte[] ReadAll(Stream content)
    {
        if (content is MemoryStream memory && memory.TryGetBuffer(out var segment) && segment.Offset == 0 && segment.Count == memory.Length)
        {
            return segment.Array!.Length == segment.Count ? segment.Array : segment.ToArray();
        }

        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }

    private sealed record Tags(string? Title, string? Artist, TimeSpan Duration, int? BitrateKbps, bool HasAudio, bool HasVideo);

    private sealed class MemoryFile(byte[] bytes) : TagLib.File.IFileAbstraction
    {
        public string Name => "upload";

        public Stream ReadStream { get; } = new MemoryStream(bytes, writable: false);

        public Stream WriteStream => throw new NotSupportedException();

        public void CloseStream(Stream stream) => stream?.Dispose();
    }
}
