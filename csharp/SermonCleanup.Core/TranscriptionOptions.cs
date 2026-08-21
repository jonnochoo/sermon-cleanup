namespace SermonCleanup.Core;

public sealed record TranscriptionOptions
{
    public required string InputFile { get; init; }
    public required string OutputFile { get; init; }
    public required string ModelPath { get; init; }

    /// <summary>A whisper.cpp language code (e.g. "en"), or "auto" to detect it.</summary>
    public string Language { get; init; } = "auto";
}
