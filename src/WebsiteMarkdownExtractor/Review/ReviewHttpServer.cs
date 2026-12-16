using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebsiteMarkdownExtractor.Review;

public sealed class ReviewHttpServer
{
    private readonly HttpListener _listener = new();
    private readonly ReviewManifest _manifest;
    private readonly ReviewStorage _storage;
    private readonly ReviewPreviewService _preview;
    private readonly string _configFingerprint;
    private readonly string _extractorVersion;
    private CancellationTokenSource? _runCancellation;

    public ReviewHttpServer(
        ReviewManifest manifest,
        ReviewStorage storage,
        ReviewPreviewService preview,
        string configFingerprint,
        string extractorVersion)
    {
        _manifest = manifest;
        _storage = storage;
        _preview = preview;
        _configFingerprint = configFingerprint;
        _extractorVersion = extractorVersion;
    }

    public async Task StartAsync(int port, CancellationToken cancellationToken)
    {
        _runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
        _ = Task.Run(() => ListenAsync(_runCancellation.Token), _runCancellation.Token);
    }

    public void Stop()
    {
        _runCancellation?.Cancel();
        if (_listener.IsListening)
            _listener.Stop();
        _listener.Close();
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception exception) when (
                exception is HttpListenerException or ObjectDisposedException)
            {
                break;
            }

            _ = Task.Run(() => HandleAsync(context), cancellationToken);
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'none'; frame-src 'none'; connect-src 'self'; base-uri 'none'; form-action 'none'";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["Cache-Control"] = "no-store";

        try
        {
            var path = context.Request.Url?.AbsolutePath ?? "/";
            if (path == "/" && context.Request.HttpMethod == "GET")
            {
                await WriteTextAsync(context, ReviewUi, "text/html; charset=utf-8");
            }
            else if (path == "/review.js" && context.Request.HttpMethod == "GET")
            {
                var scriptPath = Path.Combine(AppContext.BaseDirectory, "Review", "review.js");
                if (!File.Exists(scriptPath))
                {
                    await WriteErrorAsync(context, 404, "Review application script is unavailable.");
                    return;
                }

                var script = await File.ReadAllTextAsync(scriptPath);
                await WriteTextAsync(context, script, "text/javascript; charset=utf-8");
            }
            else if (path == "/api/state" && context.Request.HttpMethod == "GET")
            {
                await WriteJsonAsync(context, BuildState(context.Request.QueryString));
            }
            else if (path.StartsWith("/api/sample/", StringComparison.Ordinal) &&
                     context.Request.HttpMethod == "GET")
            {
                var id = Uri.UnescapeDataString(path["/api/sample/".Length..]);
                var row = _manifest.Rows.FirstOrDefault(item =>
                    string.Equals(ReviewStorage.StableId(item), id, StringComparison.OrdinalIgnoreCase));
                if (row is null)
                {
                    await WriteErrorAsync(context, 404, "Sample not found.");
                    return;
                }

                var preview = await _preview.GenerateAsync(row);
                var record = _storage.Get(id);
                await WriteJsonAsync(context, new
                {
                    stableSampleId = id,
                    row,
                    preview,
                    review = record,
                    sourceStatus = preview.SourceStatus
                });
            }
            else if (path.StartsWith("/api/reviews/", StringComparison.Ordinal) &&
                     context.Request.HttpMethod == "POST")
            {
                await SaveReviewAsync(context, path);
            }
            else
            {
                await WriteErrorAsync(context, 404, "Not found.");
            }
        }
        catch (Exception exception)
        {
            await WriteErrorAsync(context, 500, exception.Message);
        }
    }

    private async Task SaveReviewAsync(HttpListenerContext context, string path)
    {
        var id = Uri.UnescapeDataString(path["/api/reviews/".Length..]);
        var row = _manifest.Rows.FirstOrDefault(item =>
            string.Equals(ReviewStorage.StableId(item), id, StringComparison.OrdinalIgnoreCase));
        if (row is null)
        {
            await WriteErrorAsync(context, 404, "Sample not found.");
            return;
        }

        using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding);
        var json = await reader.ReadToEndAsync();
        var record = JsonSerializer.Deserialize<ReviewRecord>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (record is null)
        {
            await WriteErrorAsync(context, 400, "Invalid review record.");
            return;
        }

        if (!record.Skipped &&
            (!ValidJudgment(record.ContentSelection) ||
            !ValidJudgment(record.ContentCompleteness) ||
            !ValidJudgment(record.BoilerplateRemoval) ||
            !ValidJudgment(record.StructuralFidelity) ||
            !ValidTableJudgment(record.TableImageFidelity) ||
            !ValidTableJudgment(record.MetadataAccuracy) ||
            !ValidPageType(record.PageClassification) ||
            !ValidVerdict(record.OverallVerdict)))
        {
            await WriteErrorAsync(context, 400, "Required review judgments are invalid or incomplete.");
            return;
        }

        var fingerprint = await GetFingerprintAsync(row.SourcePath);
        record.StableSampleId = id;
        record.SourcePath = row.SourcePath;
        record.SourceFingerprint = fingerprint;
        record.ExtractorVersion = _extractorVersion;
        record.ConfigurationFingerprint = _configFingerprint;
        record.ExtractionConfidence = row.ExistingConfidence;
        record.ExtractionDisposition = row.ExistingDisposition;
        _storage.Save(record);
        await WriteJsonAsync(context, record);
    }

    private async Task<string> GetFingerprintAsync(string sourcePath)
    {
        if (!ReviewPreviewService.IsApprovedArchivePath(sourcePath) ||
            !File.Exists(sourcePath))
            return "";
        var bytes = await File.ReadAllBytesAsync(sourcePath);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))
            .ToLowerInvariant();
    }

    private object BuildState(System.Collections.Specialized.NameValueCollection query)
    {
        var explicitHeldOut = string.Equals(
            query["heldOut"], "true", StringComparison.OrdinalIgnoreCase);
        var includeHeldOut = explicitHeldOut &&
            string.Equals(query["confirmHeldOut"], "true", StringComparison.OrdinalIgnoreCase);
        var split = includeHeldOut ? null : "tuning";
        var filter = query["filter"];
        var website = query["website"];
        var stratum = query["stratum"];

        var rows = _manifest.Rows.AsEnumerable();
        if (split is not null)
            rows = rows.Where(row => row.Split == split);
        if (!string.IsNullOrWhiteSpace(website))
            rows = rows.Where(row => row.Website.Equals(website, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(stratum))
            rows = rows.Where(row => row.Stratum.Equals(stratum, StringComparison.OrdinalIgnoreCase));

        var items = rows.Select(row =>
        {
            var id = ReviewStorage.StableId(row);
            var record = _storage.Get(id);
            var stale = record is not null &&
                        (!string.Equals(record.SourceFingerprint, row.SourceHash, StringComparison.OrdinalIgnoreCase) ||
                         record.ExtractorVersion != _extractorVersion ||
                         record.ConfigurationFingerprint != _configFingerprint);
            var status = record is null
                ? "Unreviewed"
                : stale
                    ? "Stale"
                    : record.Skipped
                        ? "Skipped"
                        : record.OverallVerdict ?? "Reviewed";
            return new
            {
                stableSampleId = id,
                row,
                status,
                stale,
                record
            };
        }).ToArray();

        if (!string.IsNullOrWhiteSpace(filter))
        {
            items = filter.ToLowerInvariant() switch
            {
                "reviewed" => items.Where(item => item.status is "Acceptable" or "Unacceptable" or "Unsure").ToArray(),
                "failed" => items.Where(item => item.status == "Unacceptable").ToArray(),
                "unsure" => items.Where(item => item.status == "Unsure").ToArray(),
                "unreviewed" => items.Where(item => item.status is "Unreviewed" or "Skipped").ToArray(),
                _ => items
            };
        }

        var routineRows = _manifest.Rows.Where(row =>
            row.Split.Equals("tuning", StringComparison.OrdinalIgnoreCase)).ToList();
        var reviewed = _manifest.Rows
            .Where(row => row.Split.Equals("tuning", StringComparison.OrdinalIgnoreCase))
            .Count(row =>
            {
                var record = _storage.Get(ReviewStorage.StableId(row));
                return record is not null &&
                       record.ExtractorVersion == _extractorVersion &&
                       record.ConfigurationFingerprint == _configFingerprint;
            });
        var usable = includeHeldOut ? items : items.Where(item =>
            item.row.Split.Equals("tuning", StringComparison.OrdinalIgnoreCase)).ToArray();

        return new
        {
            manifestVersion = _manifest.ManifestVersion,
            samplingSeed = _manifest.SamplingSeed,
            heldOutSeparated = true,
            includeHeldOut,
            items,
            progress = new
            {
                tuningTotal = routineRows.Count,
                reviewed,
                remaining = routineRows.Count - reviewed,
                accepted = items.Count(item => item.record?.OverallVerdict == "Acceptable"),
                unacceptable = items.Count(item => item.record?.OverallVerdict == "Unacceptable"),
                unsure = items.Count(item => item.record?.OverallVerdict == "Unsure")
            },
            metrics = new
            {
                usableLabeledCount = usable.Count(item =>
                    item.record?.OverallVerdict is "Acceptable" or "Unacceptable"),
                unsureCount = usable.Count(item =>
                    item.record?.OverallVerdict == "Unsure"),
                notApplicableIsNotPass = true,
                uncalibratedConfidenceLabel = "Heuristic confidence"
            }
        };
    }

    private object BuildMetrics(System.Collections.IEnumerable rows)
    {
        var list = rows.Cast<object>().ToList();
        return new
        {
            usableLabeledCount = list.Count(),
            unsureCount = 0,
            notApplicableIsNotPass = true,
            uncalibratedConfidenceLabel = "Heuristic confidence"
        };
    }

    private static bool ValidJudgment(string? value) =>
        value is "Pass" or "Fail" or "Unsure";

    private static bool ValidTableJudgment(string? value) =>
        value is "Pass" or "Fail" or "Unsure" or "Not Applicable";

    private static bool ValidPageType(string? value) =>
        value is "Content" or "Navigation/non-content" or "Error" or "Redirect" or "Uncertain";

    private static bool ValidVerdict(string? value) =>
        value is "Acceptable" or "Unacceptable" or "Unsure";

    private static async Task WriteTextAsync(HttpListenerContext context, string text, string contentType)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        context.Response.StatusCode = 200;
        context.Response.ContentType = contentType;
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes);
        context.Response.Close();
    }

    private static async Task WriteJsonAsync(HttpListenerContext context, object value)
    {
        var json = JsonSerializer.Serialize(value, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });
        await WriteTextAsync(context, json, "application/json; charset=utf-8");
    }

    private static async Task WriteErrorAsync(HttpListenerContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        await WriteTextAsync(context, JsonSerializer.Serialize(new { error = message }),
            "application/json; charset=utf-8");
    }

    private const string ReviewUi = @"<!doctype html>
<html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>
<title>Human Calibration Review</title>
<style>
:root{color-scheme:light;--bg:#f5f7fb;--panel:#fff;--text:#1e293b;--muted:#64748b;--line:#dbe2ea;--accent:#2563eb}
[data-theme=dark]{color-scheme:dark;--bg:#0f172a;--panel:#172033;--text:#e5edf7;--muted:#a5b4c8;--line:#334155;--accent:#60a5fa}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:16px/1.45 system-ui,sans-serif}header{height:64px;display:flex;align-items:center;gap:16px;padding:10px 16px;border-bottom:1px solid var(--line);background:var(--panel)}main{padding:14px}.meta{display:flex;flex-wrap:wrap;gap:8px 18px;font-size:13px}.meta b{color:var(--muted)}.actions{margin-left:auto;display:flex;gap:8px}.review-layout{display:grid;grid-template-columns:minmax(280px,1fr) minmax(280px,1fr);gap:12px;height:calc(100vh - 260px);min-height:350px}.panel{background:var(--panel);border:1px solid var(--line);border-radius:8px;overflow:auto}.panel iframe{width:100%;height:100%;border:0;background:#fff}.panel pre{margin:0;padding:16px;white-space:pre-wrap;overflow-wrap:anywhere}.form{margin-top:12px;background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:12px}.grid{display:grid;grid-template-columns:repeat(3,minmax(180px,1fr));gap:10px}.field{border-right:1px solid var(--line);padding:4px 10px}.field label:first-child{display:block;font-weight:650;margin-bottom:5px}.field label{margin-right:8px;font-size:14px}textarea{width:100%;min-height:72px;margin-top:8px;color:var(--text);background:var(--bg);border:1px solid var(--line);border-radius:6px;padding:8px}button,select{border:1px solid var(--line);border-radius:6px;background:var(--panel);color:var(--text);padding:7px 10px}button.primary{background:var(--accent);border-color:var(--accent);color:white}.queue{margin-top:8px}.queue select{max-width:220px}.tabs button{margin-right:4px}.tabs button.active{border-color:var(--accent)}.status{font-size:13px;color:var(--muted)}@media(max-width:900px){.review-layout{grid-template-columns:1fr;height:auto}.panel{height:420px}.grid{grid-template-columns:1fr 1fr}.actions{flex-wrap:wrap}.meta{max-width:60%}}@media(max-width:600px){header{height:auto;align-items:flex-start}.grid{grid-template-columns:1fr}.review-layout{min-height:0}.actions{margin-left:0}}
</style></head><body><header><div class='meta' id='meta'></div><div class='actions'>
<button id='prev'>Previous</button><button id='next'>Next</button><button id='save'>Save</button><button id='saveNext' class='primary'>Save and Next</button><button id='skip'>Skip</button>
<button id='theme'>Theme</button></div></header>
<main><div class='tabs'><button class='active' data-view='rendered'>Rendered</button><button data-view='raw'>Raw HTML / Markdown</button><button data-view='diagnostics'>Diagnostics</button><button data-view='metadata'>Title &amp; metadata</button></div>
<div class='review-layout'><section class='panel' id='left'></section><section class='panel' id='right'></section></div>
<div class='form'><div class='grid' id='judgments'></div><label><b>Overall verdict</b></label><div id='verdict'></div>
<label><b>Review notes</b><textarea id='notes'></textarea></label><div class='queue'><span id='progress'></span> &nbsp; Filter <select id='filter'><option>Unreviewed</option><option>Reviewed</option><option>Failed</option><option>Unsure</option></select> <span id='stale'></span></div></div></main>
<script src='/review.js' defer></script></body></html>";
}
