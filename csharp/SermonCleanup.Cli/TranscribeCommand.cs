using System.ComponentModel;
using SermonCleanup.Core;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SermonCleanup.Cli;

internal sealed class TranscribeCommand : AsyncCommand<TranscribeCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "[INPUT]")]
        [Description("Path to the video or audio file to transcribe. If omitted, an interactive file browser opens.")]
        public string? InputFile { get; init; }

        [CommandOption("-m|--model <PATH>")]
        [Description("Path to a whisper.cpp ggml model file (e.g. ggml-base.en.bin). Prompted for if omitted.")]
        public string? ModelPath { get; init; }

        [CommandOption("-l|--language <LANG>")]
        [Description("Spoken language code, or 'auto' to detect it. Defaults to 'auto'.")]
        public string? Language { get; init; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        PrintBanner();

        if (!SermonCleaner.IsFfmpegAvailable())
            return ReportMissingTool("ffmpeg", "https://ffmpeg.org/download.html");

        if (!Transcriber.IsWhisperAvailable())
            return ReportMissingTool("whisper-cli", "https://github.com/ggerganov/whisper.cpp");

        var inputFile = ResolveInputFile(settings);
        var options = PromptForOptions(inputFile, settings);

        PrintSummary(options);
        if (!AnsiConsole.Confirm("Proceed with transcription?"))
        {
            AnsiConsole.MarkupLine("[yellow]Cancelled.[/]");
            return (int)ExitCode.Success;
        }

        return await RunTranscriptionAsync(options, cancellationToken);
    }

    private static void PrintBanner()
    {
        AnsiConsole.Write(new FigletText("Transcribe").Color(Color.SteelBlue1));
        AnsiConsole.MarkupLine($"[grey]v{AppVersion.Current}[/]");
        AnsiConsole.MarkupLine("[grey]Extracts audio with ffmpeg and transcribes it to an SRT subtitle file with whisper.cpp.[/]");
        AnsiConsole.WriteLine();
    }

    private static int ReportMissingTool(string tool, string url)
    {
        AnsiConsole.MarkupLine($"[red]{tool} was not found in PATH.[/] Install it from {url} and try again.");
        return (int)ExitCode.Error;
    }

    private static string ResolveInputFile(Settings settings)
    {
        if (settings.InputFile is not null && File.Exists(settings.InputFile))
        {
            var inputFile = Path.GetFullPath(settings.InputFile);
            AnsiConsole.MarkupLine($"Input file: [green]{Markup.Escape(inputFile)}[/]");
            return inputFile;
        }

        return FileBrowser.SelectInputFile(FileBrowser.GetDefaultStartDirectory(), TranscribableFileTypes.IsTranscribable);
    }

    private static TranscriptionOptions PromptForOptions(string inputFile, Settings settings)
    {
        var defaultOutput = Path.Combine(
            Path.GetDirectoryName(inputFile) ?? ".",
            $"{Path.GetFileNameWithoutExtension(inputFile)}.srt");

        var outputFile = AnsiConsole.Prompt(
            new TextPrompt<string>("Output SRT file:").DefaultValue(defaultOutput));

        var modelPath = settings.ModelPath ?? AnsiConsole.Prompt(
            new TextPrompt<string>("Path to whisper.cpp model [grey](e.g. ggml-base.en.bin)[/]:")
                .Validate(path => File.Exists(path) ? ValidationResult.Success() : ValidationResult.Error("Model file not found.")));

        var language = settings.Language ?? AnsiConsole.Prompt(
            new TextPrompt<string>("Spoken language [grey](or 'auto' to detect)[/]:").DefaultValue("auto"));

        return new TranscriptionOptions
        {
            InputFile = inputFile,
            OutputFile = outputFile,
            ModelPath = modelPath,
            Language = language
        };
    }

    private static void PrintSummary(TranscriptionOptions options)
    {
        var summary = new Table().Border(TableBorder.Rounded).AddColumn("Setting").AddColumn("Value");
        summary.AddRow("Input", Markup.Escape(options.InputFile));
        summary.AddRow("Output", Markup.Escape(options.OutputFile));
        summary.AddRow("Model", Markup.Escape(options.ModelPath));
        summary.AddRow("Language", Markup.Escape(options.Language));
        AnsiConsole.Write(summary);
    }

    private static async Task<int> RunTranscriptionAsync(TranscriptionOptions options, CancellationToken cancellationToken)
    {
        var transcriber = new Transcriber();

        try
        {
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Starting...", async ctx =>
                {
                    var progress = new Progress<string>(message => ctx.Status(message));
                    await transcriber.TranscribeAsync(options, progress, cancellationToken);
                });
        }
        catch (SermonCleanupException ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {Markup.Escape(ex.Message)}");
            if (!string.IsNullOrWhiteSpace(ex.Details))
            {
                AnsiConsole.WriteLine();
                AnsiConsole.MarkupLine("[grey]Details:[/]");
                AnsiConsole.WriteLine(ex.Details);
            }
            return (int)ExitCode.Error;
        }

        AnsiConsole.MarkupLine($"[green]Done![/] Subtitles saved to [bold]{Markup.Escape(options.OutputFile)}[/]");
        return (int)ExitCode.Success;
    }
}
