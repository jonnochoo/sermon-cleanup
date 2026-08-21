namespace SermonCleanup.Core;

/// <summary>Audio or video files that <see cref="Transcriber"/> can produce subtitles from.</summary>
public static class TranscribableFileTypes
{
    public static bool IsTranscribable(string path) => AudioFileTypes.IsAudioFile(path) || VideoFileTypes.IsVideoFile(path);
}
