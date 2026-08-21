# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repo is

Two independent implementations of the same sermon-audio cleanup pipeline, kept in sync
conceptually but not sharing code:

- `powershell/` — a single-file PowerShell script (the original).
- `csharp/` — an interactive C# console rewrite (Spectre.Console front end).

Both shell out to `ffmpeg` and must be kept behaviorally equivalent: same filter chain, same
default loudness targets (`-16` LUFS / `-1.5` dBTP / `11` LRA). If you change the filter chain or
defaults in one, check whether the other needs the same change.

The C# variant also has a `transcribe` command (video/audio → `.srt` subtitles) that shells out to
`whisper-cli` (whisper.cpp) in addition to `ffmpeg`. This has no PowerShell equivalent — it's not
part of the cleanup pipeline the two variants keep in sync, so it doesn't need mirroring there.

## Commands

### PowerShell variant (run from `powershell/`)

No build step — edit and run directly:

```powershell
.\clean-sermon.ps1 -InputFile "sermon.wav" -OutputFile "out.mp3"
```

### C# variant (run from `csharp/`)

```
dotnet build SermonCleanup.sln -c Release
dotnet test SermonCleanup.sln -c Release --no-build
dotnet run --project SermonCleanup.Cli -- clean                    # full interactive flow
dotnet run --project SermonCleanup.Cli -- clean "sermon.wav"       # skip the file browser
dotnet run --project SermonCleanup.Cli -- transcribe "sermon.mp4"  # video/audio -> .srt subtitles
dotnet run --project SermonCleanup.Cli -- update                   # self-update
dotnet run --project SermonCleanup.Cli -- --help                   # lists commands (no default command is set)
```

Run a single test class/method with the standard xUnit filter, e.g.:

```
dotnet test SermonCleanup.sln --filter "FullyQualifiedName~AudioFileTypesTests"
```

**Warnings are treated as errors solution-wide** (`csharp/Directory.Build.props`), so a warning
fails `dotnet build`, not just the CI lint step. CI (`.github/workflows/csharp-build.yml`) runs
`dotnet restore` / `build -c Release` / `test -c Release` on `ubuntu-latest` for every push to
`main` and every PR touching `csharp/**`.

Both `ffmpeg` (in `PATH`) and the .NET 8 SDK are required to build/run/test the C# variant —
`SermonCleaner.IsFfmpegAvailable()` and the missing-input-file test only check the *absence*
path; nothing in CI actually invokes ffmpeg (it isn't installed on the runner). `transcribe`
additionally needs `whisper-cli` (whisper.cpp) in `PATH` and a local ggml model file at run time;
same story in CI/tests — only the absence path (`Transcriber.IsWhisperAvailable()`) is exercised.

### Cutting a release

Trigger the [`Release` workflow](.github/workflows/release.yml) manually (Actions → Release → Run
workflow) with a `bump` input (`patch`/`minor`/`major`, default `patch`) to auto-increment from the
latest release tag, or `bump: explicit` plus a `version` input (e.g. `1.2.0`) to set it directly.
**Setting `version` without also setting `bump: explicit` is a hard error** (not silently
ignored) — this bit us once already, where a filled-in `version` was quietly dropped because
`bump` was left on the default `patch`, releasing `0.0.1` instead. The "Determine version" step
computes/validates the final `X.Y.Z` and exposes it as
`steps.version.outputs.version` for the rest of the job. It then publishes a self-contained
single-file `win-x64` build of `SermonCleanup.Cli`, renames it to the stable asset name
`sermon-cleanup.exe`, and creates a GitHub release tagged `v<version>` with that exe attached and
auto-generated notes. There's no separate tag-push step — the tag is created by `gh release create`
as part of the workflow.

`install.ps1` (repo root) is the one-command installer end users run
(`irm .../install.ps1 | iex`): it looks up the latest release via the GitHub API, requires an
asset literally named `sermon-cleanup.exe` (matching what the workflow produces), downloads it to
`%LOCALAPPDATA%\SermonCleanup`, and adds that directory to the user `PATH`. If you rename the
published executable, update both the workflow and this script together.

## Git & PR workflow

- Never commit directly to `main`. Work on a `feature/<short-description>` branch and open a PR.
- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/):
  `<type>: <summary>` (`feat`, `fix`, `docs`, `build`, `refactor`, `test`, `chore`, ...). Keep each
  commit to one logical change rather than bundling unrelated work.
- PR descriptions use exactly three headings, in this order:
  - `## Intent` — why this change, in a sentence or two.
  - `## What Changed` — the changes, calling out specific files/lines a reviewer should look at
    closely (not just a restated file list).
  - `## Risk` — what could break and how it was verified (or wasn't).
- Before opening or updating a PR touching `csharp/`, run `dotnet build -c Release` and
  `dotnet test -c Release` from `csharp/` and confirm 0 warnings — this is what CI enforces, and
  warnings-as-errors means a warning is a build failure either way.
- Push the branch and open the PR with `gh pr create`; don't merge without the user's go-ahead.

## C# architecture

The C# solution is deliberately split so domain logic never depends on the console:

- **`SermonCleanup.Core`** — all ffmpeg orchestration. No reference to Spectre.Console or any
  console/UI type.
  - `SermonCleaner` builds the two-pass ffmpeg filter chain (highpass → asoftclip → acompressor →
    loudnorm pass 1 analyze → loudnorm pass 2 render with `measured_*`/`offset` from pass 1 →
    silenceremove) and runs it via `Process`. `AnalyzeAsync` regex-extracts the `loudnorm`
    JSON block from ffmpeg's stderr and parses it (loudnorm reports numeric fields as JSON
    *strings*, hence the `LoudnormAnalysis` DTO with string properties parsed via
    `double.Parse(..., CultureInfo.InvariantCulture)`).
  - Expected failures (missing input, missing ffmpeg, unparseable ffmpeg output, non-zero exit)
    are surfaced as `SermonCleanupException`, not raw exceptions — the CLI catches only that type.
  - `CleanupOptions` (input) → `CleanupResult` (output: path + `LoudnessStats`) is the entire
    public contract other code should depend on.
  - `AudioFileTypes.IsAudioFile` is the single source of truth for which extensions are
    "supported" — both the CLI file browser and any future variant should call into this rather
    than re-listing extensions. `VideoFileTypes.IsVideoFile` is the video equivalent;
    `TranscribableFileTypes.IsTranscribable` is the audio-or-video union `transcribe` filters on —
    add new categories there rather than growing `AudioFileTypes` to mean "any media file".
  - `Transcriber` extracts a 16kHz mono WAV from the input via `ffmpeg` (whisper.cpp's expected
    input format), then runs `whisper-cli -m <model> -f <wav> -l <lang> -osrt -of <output-without-extension>`
    and moves/renames the `.srt` whisper-cli produces to `TranscriptionOptions.OutputFile` if the
    caller asked for a different name. `IsWhisperAvailable()` probes `whisper-cli --help` the same
    way `SermonCleaner.IsFfmpegAvailable()` probes `ffmpeg -version`. Same `SermonCleanupException`
    contract as `SermonCleaner` (missing input/model/tool, non-zero exit → exception, not a raw
    throw).
  - `ProcessRunner` is the shared `Process`-launching helper (`RunAsync` for a full run capturing
    stdout/stderr, `IsAvailable` for the "is this CLI tool on PATH" probe) that both `SermonCleaner`
    and `Transcriber` sit on top of — add new external-tool orchestration here rather than
    reimplementing `Process` plumbing per class.

- **`SermonCleanup.Cli`** — Spectre.Console + Spectre.Console.Cli. `Program.cs` just builds a
  `CommandApp`, registers `CleanCommand`/`TranscribeCommand`/`UpdateCommand` via
  `config.AddCommand<T>(name)`, and sets `SetApplicationVersion(AppVersion.Current)`. **No default
  command is set on purpose** — that's what makes bare `sermon-cleanup`/`--help` print the
  generated command list instead of launching straight into `clean`. A new command is just another
  `AddCommand<T>` call. Note: `ExecuteAsync` on this Spectre.Console.Cli version takes a
  `CancellationToken` and is `protected override`, not `public override`.
  - `CleanCommand` holds the interactive flow (prompts/summary/progress/results) that used to live
    in `Program.cs` directly; `FileBrowser.SelectInputFile` is the interactive directory walker
    (default start dir: `FileBrowser.GetDefaultStartDirectory()`, the user's Downloads folder).
    It takes an optional `Func<string, bool>` file filter (defaulting to `AudioFileTypes.IsAudioFile`)
    so other commands can reuse the same browser with a different predicate.
  - `TranscribeCommand` mirrors `CleanCommand`'s shape (banner → tool-availability checks →
    `ResolveInputFile`/prompts → summary → confirm → spinner-wrapped run) but drives `Transcriber`
    instead of `SermonCleaner`, and passes `TranscribableFileTypes.IsTranscribable` into
    `FileBrowser.SelectInputFile` so the picker shows video files too, not just audio.
  - `UpdateCommand` calls `SelfUpdater` (Core) to check/apply an update, and refuses to run unless
    `SelfUpdater.TryGetCurrentExecutablePath` confirms the process is a published exe rather than
    `dotnet`-hosted (`dotnet run`) — there's nothing sensible to self-update in that case.
  - No command contains ffmpeg/whisper args or update-download logic — that belongs in Core.
    Interactive prompts require a real console (can't read piped stdin), so non-interactive repros
    should call `SermonCleaner`/`Transcriber`/`SelfUpdater` directly rather than driving a command.

- **`SermonCleanup.Tests`** — xUnit, references only `SermonCleanup.Core` (no UI to test).
  `SelfUpdater.IsUpdateAvailable`/`TryGetCurrentExecutablePath` are pure and tested directly;
  `GetLatestReleaseAsync`/`ApplyUpdateAsync` were instead verified manually against the real GitHub
  API/release during development rather than mocked.
