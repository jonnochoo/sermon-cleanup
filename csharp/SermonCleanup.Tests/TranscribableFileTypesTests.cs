using SermonCleanup.Core;

namespace SermonCleanup.Tests;

public class TranscribableFileTypesTests
{
    [Theory]
    [InlineData("sermon.wav")]
    [InlineData("sermon.mp4")]
    [InlineData("sermon.MOV")]
    [InlineData("sermon.M4A")]
    public void IsTranscribable_returns_true_for_audio_and_video_extensions(string path)
    {
        Assert.True(TranscribableFileTypes.IsTranscribable(path));
    }

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("noextension")]
    public void IsTranscribable_returns_false_for_unsupported_extensions(string path)
    {
        Assert.False(TranscribableFileTypes.IsTranscribable(path));
    }
}
