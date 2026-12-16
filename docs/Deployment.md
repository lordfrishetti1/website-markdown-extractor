# Deployment and Running

WebsiteMarkdownExtractor is a .NET 10 console application. It reads an archived HTML website collection (the *source*) and writes Markdown, manifests and reports to a separate *output* directory. It never modifies the source.

## Requirements

- Windows (paths and tests assume Windows).
- To build: .NET 10 SDK.
- To run a self-contained publish: nothing else. To run a framework-dependent publish: .NET 10 runtime.

## Build and test

```powershell
dotnet build -c Release
dotnet test -c Release
```

## Publish (deployment)

Self-contained, no runtime needed on the target machine (matches `C:\Apps\WebsiteMarkdownExtractor`):

```powershell
dotnet publish src\WebsiteMarkdownExtractor\WebsiteMarkdownExtractor.csproj -c Release -r win-x64 --self-contained true -o C:\Apps\WebsiteMarkdownExtractor
```

Framework-dependent (smaller, requires the .NET 10 runtime):

```powershell
dotnet publish src\WebsiteMarkdownExtractor\WebsiteMarkdownExtractor.csproj -c Release -o C:\Apps\WebsiteMarkdownExtractor
```

Publishing overwrites the application files in the target folder. Keep your `extractor.yaml` there or elsewhere. Copy `examples\extractor.example.yaml` as a starting point; it needs `configVersion: 1`.

Optionally add the folder to `PATH` so `WebsiteMarkdownExtractor` can be run from anywhere.

## Commands

Arguments must be given in exactly this order.

| Command | Purpose |
| --- | --- |
| `validate-config --config <yaml>` | Check the configuration file. |
| `analyze --source <dir> --config <yaml> [--diagnostics-output <dir>]` | Read-only discovery and analysis. Writes nothing unless a diagnostics directory is given. |
| `dry-run --source <dir> --output <dir> --config <yaml>` | Evaluates extraction and writes reports only, no converted Markdown. |
| `extract --source <dir> --output <dir> --config <yaml>` | Converts pages to Markdown and writes manifests and reports. |
| `explain --source <dir> --config <yaml> --page <path>` | Explains how one page is selected and named. |

Also: `--help`, `--version`.

## Recommended workflow

```powershell
$app = "C:\Apps\WebsiteMarkdownExtractor\WebsiteMarkdownExtractor.exe"
$cfg = "C:\Apps\WebsiteMarkdownExtractor\extractor.yaml"
$src = "L:\999 - Websites\CoC\churchofchrist"
$out = "D:\Extracted Markdown\churchofchrist"

& $app validate-config --config $cfg
& $app analyze --source $src --config $cfg
& $app dry-run --source $src --output $out --config $cfg   # review reports first
& $app extract --source $src --output $out --config $cfg
```

Without a published build, from the repository: `dotnet run --project src\WebsiteMarkdownExtractor\WebsiteMarkdownExtractor.csproj -c Release -- <command> ...`.

Tip: try `dry-run` into a disposable output directory first.

## Human calibration review interface

Launch the local review interface from the repository:

```powershell
dotnet run --project src\WebsiteMarkdownExtractor\WebsiteMarkdownExtractor.csproj -c Release -- review
```

Then open `http://127.0.0.1:43120/`. The server binds only to
`127.0.0.1`; it does not listen on external network interfaces.

Optional arguments:

```powershell
dotnet run --project src\WebsiteMarkdownExtractor\WebsiteMarkdownExtractor.csproj -c Release -- review --manifest docs\Confidence-Calibration-Sample-v1.1.json --config examples\extractor.example.yaml --reviews D:\CalibrationReviews --port 43120
```

The default review view contains tuning samples only. Held-out samples
remain hidden until an explicit held-out evaluation is requested.

### Review workflow

1. Start at the first unreviewed tuning sample.
2. Compare the safely rendered HTML on the left with the disposable
   Markdown preview on the right.
3. Use **Raw HTML / Markdown** for source text and
   **Diagnostics** for extraction diagnostics.
4. Complete the six extraction judgments, page classification, extractor
   classification result, and overall verdict.
5. Use **Save** or **Save and Next**. **Skip** preserves a skipped record
   and advances.
6. Stop and restart at any time. Saved records are loaded automatically.

Review records are written atomically to
`%LOCALAPPDATA%\WebsiteMarkdownExtractor\calibration-reviews` by default.
The `--reviews` argument changes that location. Back up this directory
separately; each record is a versioned JSON file keyed by stable sample ID.

Source HTML is strictly read-only. The review interface verifies each
source SHA-256 fingerprint, blocks paths outside `L:\`, blocks
symlinks/reparse points, and creates Markdown previews only in memory.
It does not write to `L:\`, production Markdown, or calibration manifests.


## Source and output rules

- The source and output directories must not contain one another. Output is written only below the output directory.
- Reruns are safe: unchanged Markdown is not rewritten, established filenames stay stable, review-required pages are not converted unless configuration allows it (`lowConfidenceAction`), and hand-edited output is flagged (`modifiedOutputAction`).
- Pass a single website folder, or a collection folder containing several websites; websites are discovered automatically.
- Where website boundaries are ambiguous, the unambiguous websites are still processed. Ambiguous nested directories are excluded and reported, never converted under another identity.

## Output and reports

Under the output directory:

- Markdown files per website.
- `.extractor\` with manifests (including `collection-manifest.json`).
- Conversion and collection reports.
- `discovery-report.json`, written when discovery finds conflicts, ambiguity, exclusions or zero output. It lists candidates, conflicts, per-website disposition, excluded directories and a processing summary.

Exit codes: `0` success, `1` error or nothing processable (a "Zero-output" message explains why), `4` cancelled.

## Further reading

[configuration.md](configuration.md), [discovery.md](discovery.md), [extraction.md](extraction.md), [reruns.md](reruns.md).
