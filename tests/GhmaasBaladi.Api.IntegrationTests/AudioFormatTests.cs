using GhmaasBaladi.Application.Tracks;

namespace GhmaasBaladi.Api.IntegrationTests;

/// <summary>Durations drive the broadcast timeline, so they must be exact, including for VBR files.</summary>
public sealed class AudioFormatTests
{
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Theory]
    [InlineData("tone.mp3", AudioFormat.Mp3, 6.0)]
    [InlineData("tone-vbr.mp3", AudioFormat.Mp3, 7.5)]
    [InlineData("tone.aac", AudioFormat.Aac, 5.5)]
    public void Detects_and_measures_audio(string file, string type, double seconds)
    {
        var bytes = Fixture(file);

        AudioFormat.Sniff(bytes).ShouldBe(type);
        var duration = type == AudioFormat.Mp3 ? AudioFormat.MeasureMp3(bytes) : AudioFormat.MeasureAdts(bytes);
        duration!.Value.TotalSeconds.ShouldBe(seconds, 0.1);
    }

    [Fact]
    public void Rejects_non_audio() => AudioFormat.Sniff("%PDF-1.7 not audio"u8).ShouldBeNull();
}
