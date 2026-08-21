namespace SermonCleanup.Core;

public static class VideoFileTypes
{
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".wmv", ".flv"
    };

    public static bool IsVideoFile(string path) => Extensions.Contains(Path.GetExtension(path));
}
