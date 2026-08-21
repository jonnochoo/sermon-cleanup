using SermonCleanup.Core;

namespace SermonCleanup.Tests;

public class TranscriberTests
{
    [Fact]
    public void IsWhisperAvailable_does_not_throw()
    {
        // Whether whisper-cli is installed varies by machine; this just guards the
        // Win32Exception-swallowing path so a missing whisper-cli fails gracefully.
        var exception = Record.Exception(() => Transcriber.IsWhisperAvailable());
        Assert.Null(exception);
    }

    [Fact]
    public async Task TranscribeAsync_throws_when_input_file_is_missing()
    {
        var transcriber = new Transcriber();
        var options = new TranscriptionOptions
        {
            InputFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav"),
            OutputFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".srt"),
            ModelPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".bin")
        };

        var ex = await Assert.ThrowsAsync<SermonCleanupException>(() => transcriber.TranscribeAsync(options));
        Assert.Contains("Input file not found", ex.Message);
    }

    [Fact]
    public async Task TranscribeAsync_throws_when_model_file_is_missing()
    {
        var inputFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
        await File.WriteAllBytesAsync(inputFile, []);
        try
        {
            var transcriber = new Transcriber();
            var options = new TranscriptionOptions
            {
                InputFile = inputFile,
                OutputFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".srt"),
                ModelPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".bin")
            };

            var ex = await Assert.ThrowsAsync<SermonCleanupException>(() => transcriber.TranscribeAsync(options));
            Assert.Contains("Whisper model not found", ex.Message);
        }
        finally
        {
            File.Delete(inputFile);
        }
    }
}
