using SermonCleanup.Cli;
using Spectre.Console.Cli;

var app = new CommandApp();
app.Configure(config =>
{
    config.SetApplicationName("sermon-cleanup");
    config.SetApplicationVersion(AppVersion.Current);

    config.AddCommand<CleanCommand>("clean")
        .WithDescription("Clean up a sermon recording (highpass filter, compression, loudness normalization, silence trimming).");

    config.AddCommand<TranscribeCommand>("transcribe")
        .WithDescription("Transcribe a video or audio recording to an SRT subtitle file (ffmpeg + whisper.cpp).");

    config.AddCommand<UpdateCommand>("update")
        .WithDescription("Update sermon-cleanup to the latest release.");
});

return await app.RunAsync(args);
