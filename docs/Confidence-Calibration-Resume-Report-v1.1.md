# Confidence Calibration Resume Report v1.1

**Workstream:** `CONFIDENCE-MODEL`
**Milestone:** 50 - Resume Human Calibration
**Status:** IN PROGRESS
**Validation mode:** Review preparation and human calibration

## 1. Repository baseline

- **Commit:** `2f6f76e0d149298b21e0394aea4b5f9b32b9e134`
- **Worktree:** only the readiness report and post-correction validation report are untracked; no tracked application files are changed
- **Calibration manifest:** `docs/Confidence-Calibration-Sample-v1.1.json`
- **Manifest version:** `confidence-calibration-v1`
- **Sampling seed:** `20261215`
- **Archived source root:** `L:\999 - Websites\CoC`

No extraction correction or confidence-model implementation was performed during this session.

## 2. Calibration manifest verification

- **Target rows:** 96
- **Actual rows:** 96
- **Tuning rows:** 64
- **Held-out rows:** 32
- **Tuning/held-out split:** preserved

All 96 source paths exist and all 96 source SHA-256 fingerprints match the manifest.

## 3. Existing review storage

**Default review storage location:**

`C:\Users\lordf\AppData\Local\WebsiteMarkdownExtractor\calibration-reviews`

The directory exists and contains 0 `review-*.json` files. The review interface is configured to use this existing default location; no second review database was created.

## 4. Saved human judgment counts

- **Tuning samples with saved judgments:** 0
- **Tuning samples without saved judgments:** 64
- **Held-out samples with saved judgments:** 0
- **Held-out samples without saved judgments:** 32
- **Total saved human judgments:** 0

Because no judgments exist, no previously saved tuning judgment requires reconfirmation.

Source fingerprint verification and preview generation are complete verification states, not saved human judgments. The interface can distinguish these states from actual human labels.

## 5. Review-interface readiness

The existing review interface is ready and is running on:

`http://127.0.0.1:43120/`

The interface opened successfully with HTTP 200 and returns the current calibration state. The `/api/state` response reports:

- Manifest: `confidence-calibration-v1`
- Tuning total: 64
- Reviewed: 0
- Remaining: 64
- Held-out separated: true

Verified capabilities:

- Loads the existing 96-row manifest.
- Defaults to tuning samples only.
- Preserves the tuning/held-out split.
- Loads original source HTML.
- Shows source fingerprint verification.
- Shows disposition and completeness diagnostics.
- Separates raw Markdown and rendered preview views.
- Labels diagnostic-only previews.
- Loads saved judgments and tracks stale records.
- Provides human verdict and notes controls.

The held-out view remains gated separately and was not opened or used for calibration.

## 6. Post-correction preview verification

The four special tuning samples were requested through the live review API. No judgment was saved and no preview was promoted to a production extraction.

| Sample | Website | Disposition | Completeness | Diagnostic-only | Source status | Result |
|---:|---|---|---|---|---|---|
| 7 | `gospelway_com` | Ready | Complete | No | Verified | Attribution/footer concern remains visible for human review |
| 10 | `electronicgospel.com` | Ready | Partial | No | Verified | 142 source words outside the selected article remain visible |
| 12 | `jimmcguiggan_com` | Ready | Partial | No | Verified | Partial article candidate remains visible |
| 30 | `livingletters_org` | NeedsReview | Uncertain | Yes | Verified | Questionnaire reconstruction is diagnostic-only; no accepted Markdown |

The live interface correctly distinguishes the diagnostic-only Sample 30 reconstruction from an accepted extraction.

## 7. Previously saved judgments requiring reconfirmation

None.

There are no existing saved human judgments to reconcile or mark stale. This does not create new human labels.

## 8. Remaining blockers

No technical blocker is active:

- The review storage location exists.
- The calibration manifest is valid.
- All source fingerprints match.
- The review server is responsive.
- The tuning queue contains 64 unreviewed samples.
- Held-out calibration remains separately gated.

Human calibration is not complete because no human judgments are saved.

## 9. Review-interface launch command

From the repository root:

```powershell
dotnet .\src\WebsiteMarkdownExtractor\bin\Release\net10.0\WebsiteMarkdownExtractor.dll review --manifest '.\docs\Confidence-Calibration-Sample-v1.1.json' --config '.\examples\extractor.example.yaml' --reviews "$env:LOCALAPPDATA\WebsiteMarkdownExtractor\calibration-reviews" --port 43120
```

The interface address is:

`http://127.0.0.1:43120/`

Stop the server with `Ctrl+C` in its terminal.

## 10. Recommendation

Continue with tuning-only human calibration through the existing interface.

- Preserve the 64 tuning / 32 held-out split.
- Record a separate judgment for each tuning sample.
- Do not use the confidence score as a substitute for human judgment.
- Do not change thresholds or weights.
- Keep Samples 7, 10, 12, and 30 review-sensitive.
- Do not open held-out calibration until independent tuning review is complete.
- Do not mark Milestone 50 COMPLETE until human labels and held-out false-positive/false-negative metrics are complete.
- Do not begin Milestone 51.

## 11. Safety verification

- No archived HTML was modified.
- No production Markdown was modified.
- No production manifests were modified.
- No existing human judgments were modified or overwritten.
- No human judgment was fabricated.
- No production extraction was performed.
- No confidence weights or thresholds were changed.
- No held-out sample was used for tuning or review.
