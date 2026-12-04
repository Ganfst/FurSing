namespace FurSing.Media.Tests;

public sealed class AudioDurationTests
{
    [Fact]
    public void Reads_the_length_of_a_wav_without_the_player()
    {
        using var folder = new TempFolder("duration");
        var path = folder.Combine("tono.wav");
        WavFile.Write(path, 16000, 1, 2.5);

        var milliseconds = AudioDuration.TryRead(path);

        Assert.InRange(milliseconds!.Value, 2490, 2510);
    }

    [Fact]
    public void A_missing_or_unreadable_file_has_no_duration()
    {
        using var folder = new TempFolder("duration");
        var broken = folder.Combine("roto.wav");
        File.WriteAllText(broken, "no es audio");

        Assert.Null(AudioDuration.TryRead(folder.Combine("no-existe.wav")));
        Assert.Null(AudioDuration.TryRead(broken));
    }
}
