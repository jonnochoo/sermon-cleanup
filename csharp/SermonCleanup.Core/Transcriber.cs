namespace SermonCleanup.Core;

/// <summary>
/// Extracts a mono 16kHz WAV from a video/audio file via ffmpeg, then transcribes it to an SRT
/// subtitle file via a local whisper.cpp model, run through the <c>whisper-cli</c> binary.
/// </summary>
public sealed class Transcriber
{
    public static bool IsWhisperAvailable() => ProcessRunner.IsAvailable("whisper-cli", "--help");

    public async Task<TranscriptionResult> TranscribeAsync(
        TranscriptionOptions options,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(options.InputFile))
            throw new SermonCleanupException($"Input file not found: {options.InputFile}");

        if (!File.Exists(options.ModelPath))
            throw new SermonCleanupException(
                $"Whisper model not found: {options.ModelPath}. Download a ggml model from " +
                "https://huggingface.co/ggerganov/whisper.cpp/tree/main.");

        if (!SermonCleaner.IsFfmpegAvailable())
            throw new SermonCleanupException("ffmpeg not found in PATH. Install it from https://ffmpeg.org/download.html");

        if (!IsWhisperAvailable())
            throw new SermonCleanupException(
                "whisper-cli not found in PATH. Install whisper.cpp and ensure whisper-cli is on PATH: " +
                "https://github.com/ggerganov/whisper.cpp");

        var outputDir = Path.GetDirectoryName(Path.GetFullPath(options.OutputFile));
        if (!string.IsNullOrEmpty(outputDir))
            Directory.CreateDirectory(outputDir);

        var tempWav = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav");
        try
        {
            progress?.Report("Extracting audio...");
            await ExtractAudioAsync(options.InputFile, tempWav, cancellationToken).ConfigureAwait(false);

            progress?.Report("Transcribing (this can take a while)...");
            await RunWhisperAsync(options, tempWav, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (File.Exists(tempWav))
                File.Delete(tempWav);
        }

        return new TranscriptionResult(options.OutputFile);
    }

    private static async Task ExtractAudioAsync(string inputFile, string tempWav, CancellationToken cancellationToken)
    {
        // whisper.cpp expects 16kHz mono PCM.
        var (exitCode, _, stdErr) = await ProcessRunner.RunAsync(
            "ffmpeg",
            ["-i", inputFile, "-ar", "16000", "-ac", "1", "-c:a", "pcm_s16le", "-y", tempWav],
            cancellationToken).ConfigureAwait(false);

        if (exitCode != 0)
            throw new SermonCleanupException("ffmpeg failed while extracting audio for transcription.", stdErr);
    }

    private static async Task RunWhisperAsync(TranscriptionOptions options, string tempWav, CancellationToken cancellationToken)
    {
        // whisper-cli appends the format extension itself, so -of takes the output path *without* an extension.
        var outputBase = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(options.OutputFile)) ?? ".",
            Path.GetFileNameWithoutExtension(options.OutputFile));

        var (exitCode, _, stdErr) = await ProcessRunner.RunAsync(
            "whisper-cli",
            ["-m", options.ModelPath, "-f", tempWav, "-l", options.Language, "-osrt", "-of", outputBase],
            cancellationToken).ConfigureAwait(false);

        var producedSrt = outputBase + ".srt";
        if (exitCode != 0 || !File.Exists(producedSrt))
            throw new SermonCleanupException("whisper-cli failed during transcription.", stdErr);

        if (!PathsEqual(producedSrt, options.OutputFile))
            File.Move(producedSrt, options.OutputFile, overwrite: true);
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
