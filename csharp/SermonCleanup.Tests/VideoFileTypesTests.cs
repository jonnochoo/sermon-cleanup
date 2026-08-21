using SermonCleanup.Core;

namespace SermonCleanup.Tests;

public class VideoFileTypesTests
{
    [Theory]
    [InlineData("sermon.mp4")]
    [InlineData("sermon.MOV")]
    [InlineData("/some/dir/sermon.mkv")]
    [InlineData(@"C:\some\dir\sermon.WEBM")]
    public void IsVideoFile_returns_true_for_supported_extensions(string path)
    {
        Assert.True(VideoFileTypes.IsVideoFile(path));
    }

    [Theory]
    [InlineData("sermon.wav")]
    [InlineData("readme.txt")]
    [InlineData("noextension")]
    public void IsVideoFile_returns_false_for_unsupported_extensions(string path)
    {
        Assert.False(VideoFileTypes.IsVideoFile(path));
    }
}
