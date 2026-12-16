# Real-World QA Post-Correction Validation Report v1.1

**Workstream:** `REAL-WORLD-QA-CORRECTIONS`
**Release:** WebsiteMarkdownExtractor v1.1
**Validation mode:** Validation only

## 1. Executive summary

The repository validation completed with a clean worktree baseline, no source-fingerprint changes across the 96-row calibration manifest, a successful Release build, and all 641 automated tests passing.

The nine QA correction milestones are marked COMPLETE. The post-correction evidence confirms that the previously reported encoding, error-page, table, image, metadata, historical-Markdown, and critical content-preservation defects are mostly resolved. Four targeted cases remain only partially resolved:

- Sample 7: corrected article/body and Markdown structure, but the reported furniture-versus-attribution boundary should remain under review.
- Sample 10: the selected article region is partial and 142 source words remain outside it.
- Sample 12: the article candidate is selected, but the explain result remains partial and requires review.
- Sample 30: the 10-question/25-choice reconstruction is available only as diagnostic-only review data; no accepted extraction is produced.

No new application regression, source mutation, production-output mutation, confidence-model change, calibration-manifest change, or human judgment change was found.

## 2. Repository baseline

- **Current commit:** `2f6f76e0d149298b21e0394aea4b5f9b32b9e134`
- **Worktree before validation:** clean (`master...origin/master`, no uncommitted files)
- **Archived source root:** `L:\999 - Websites\CoC`
- **Calibration manifest:** `docs/Confidence-Calibration-Sample-v1.1.json`
- **Manifest identity:** `confidence-calibration-v1`
- **Manifest counts:** 96 total, 64 tuning, 32 held-out
- **Source verification:** 96/96 source files found; 96/96 SHA-256 fingerprints matched
- **Human review records:** preserved; no human judgment was fabricated or changed

The validation did not modify the archived HTML corpus.

## 3. Build and test results

### Release build

- **Configuration:** Release
- **Status:** succeeded
- **Errors:** 0
- **Warnings:** 5
- **Warning locations:** untouched test files
  - `tests/WebsiteMarkdownExtractor.Tests/Naming/ProvenanceTests.cs`
  - `tests/WebsiteMarkdownExtractor.Tests/Manifests/ManifestTests.cs`
  - `tests/WebsiteMarkdownExtractor.Tests/Markdown/TableAnalyzerTests.cs`

### Complete automated test suite

- **Status:** passed
- **Total:** 641
- **Passed:** 641
- **Failed:** 0
- **Skipped:** 0

The suite includes the existing dry-run/extract parity, collision protection, safe-rerun, and human-edit-protection regressions.

### WME-QA milestone verification

- WME-QA-01 through WME-QA-09 are all documented as COMPLETE.
- Their focused regressions and real-world evidence are recorded in `docs/Real-World-QA-Correction-Status-v1.1.md`.
- No milestone was reopened or implemented during this validation.

## 4. Targeted QA sample results

The 17 tuning-split targets were verified against manifest identities. For cases where the current `explain` pass could not resolve a collection page, the result is based on the milestone status document's previously recorded read-only browser or explain evidence.

| Sample | Website | Original defect | Actual extraction disposition | Validation outcome | Supporting evidence |
|---:|---|---|---|---|---|
| 1 | `geocities_com` | Replacement characters / legacy decoding | Ready in inspect-only explain evidence | **RESOLVED** | Windows-1252 decoding metadata, zero replacement characters, source hash unchanged |
| 4 | `gj_net` | Mojibake and damaged outline | Ready | **RESOLVED** | ISO-8859-1/Windows-1252 decode, no replacements, historical structure reconstructed |
| 5 | `ds-churchofchrist_org` | Layout tables, navigation, and weak article isolation | Ready, complete | **RESOLVED** | Article retained; table and image evidence separated; source hash unchanged |
| 7 | `gospelway_com` | Footer and attribution retained, malformed Markdown | Ready, complete | **PARTIALLY RESOLVED** | Body region is selected and historical structure corrected, but furniture/attribution boundaries remain review-sensitive |
| 9 | `god-answers_org` | Verse table and index link | Ready | **RESOLVED** | Verse table relationship preserved; navigation is separately classified |
| 10 | `electronicgospel.com` | Repeated navigation and unclear article boundary | Ready, partial completeness | **PARTIALLY RESOLVED** | Article remains partially selected; 142 words are outside the selected candidate and require review |
| 11 | `jimmcguiggan_com` | Missing-image status and image navigation | Ready, complete | **RESOLVED** | Asset evidence identifies found/navigation assets; no missing or unsafe assets |
| 12 | `jimmcguiggan_com` | Sidebar and navigation contamination | Ready, partial completeness | **PARTIALLY RESOLVED** | Article-specific region is selected, but explain evidence remains partial |
| 16 | `gospelway_com` | Link-heavy topical index | Ready, complete; structure uncertain | **RESOLVED** | Informational index remains in the selected body and is not deleted as boilerplate |
| 22 | `EO_HTML` | Navigation, false blockquotes, damaged outline | Ready, complete | **RESOLVED** | Nested outline is reconstructed without false blockquotes or code fencing |
| 30 | `livingletters_org` | Questionnaire and raw layout | NeedsReview, uncertain | **PARTIALLY RESOLVED** | 10 questions and 25 choices reconstruct exactly in diagnostic-only output; no accepted Markdown or controls |
| 37 | `or_us` | Lost heading hierarchy | Ready | **RESOLVED** | Conservative presentation-heading reconstruction added and real-page evidence recorded |
| 43 | `noeo_net` | Error-like page rejected incorrectly or shown in review | Rejected | **RESOLVED** | Manifest row and SHA-256 verified; explain reports error evidence and inspect-only processing |
| 46 | `god-answers_org` | Error page accepted as content | Rejected | **RESOLVED** | Independent title, heading, signature, and terminology evidence; diagnostic-only preview state |
| 49 | `katycoc_com` | Navigation, separator, and missed heading | Ready | **RESOLVED** | Presentation heading and decorative navigation behavior are corrected conservatively |
| 51 | `electronicgospel.com` | Title/metadata mixed with body | Ready, complete | **RESOLVED** | Title, author, date/time, category, and body separation verified |
| 64 | `marshall_edu` | Critical content, quotations, and outline loss | Ready, complete | **RESOLVED** | 6,246 selected source-visible characters retained with zero candidate, sanitization, or converter omissions |

## 5. Outcome summary

- **Targeted samples:** 17
- **RESOLVED:** 13
- **PARTIALLY RESOLVED:** 4
- **UNRESOLVED:** 0
- **NOT REPRODUCIBLE:** 0
- **BLOCKED:** 0

The current explain pass directly resolved or inspected 13 of 17 targets and reported zero fingerprint changes for all 17. Samples 4, 37, 49, and 64 could not be matched by a repeat collection-level explain invocation in the current pass, but their actual read-only real-world and fingerprint evidence is already recorded in the milestone status and was not contradicted.

## 6. Preview and production-pipeline findings

The preview and production extraction paths share extraction decisions and are intended to be preview-only. Accepted preview Markdown is distinct from an extracted production artifact, and rejected or review-required pages remain diagnostic-only.

For this validation:

- No production `extract` command was run.
- No production review storage was modified.
- No browser judgment was saved.
- No disposable QA output was written to `L:\`.
- All explain operations used read-only inspect-only processing.

## 7. Specific acceptance findings

### Encoding

Samples 1 and 4 retain quotation marks, apostrophes, and non-ASCII text. No U+FFFD replacement character or source-wording change was found in their recorded validation evidence.

### Content preservation

Sample 64 retained the article through `Conclusion`, with 0 source-visible character omission at the candidate, sanitization, and converter stages.

### Error-page safety

Samples 43 and 46 are Rejected by the actual inspect-only pipeline. Their previews remain diagnostic-only and do not present ordinary accepted Markdown.

### Content boundaries

Samples 5, 7, 10, 12, and 49 retain meaningful article content conservatively. Samples 10 and 12 remain partial and therefore require review rather than broadening the candidate selection.

### Tables

Samples 5, 9, and 30 preserve meaningful table relationships. Layout and irregular tables remain HTML or review-only when flattening would be misleading.

### Images

Samples 5, 11, and 16 expose asset evidence without copying or rewriting archive assets. Missing-image, remote, unsafe, decorative, and navigation-image behavior is covered by isolated regressions.

### Historical Markdown

Samples 4, 7, 16, 22, 37, and 49 use reconstructed headings, outlines, and paragraph boundaries conservatively. False blockquotes and quotation wrappers are not introduced for layout-only markup.

### Metadata

Sample 51 separates title, author, publication date/time, category, and body. No metadata was fabricated.

### Questionnaire

Sample 30 reconstructs all 10 questions and 25 choices as diagnostic-only data. Interactive controls, submission machinery, checked state, and inferred answers are excluded.

### Index pages

Sample 16 remains an informational index rather than being removed due to link density.

## 8. Regression and cross-site findings

No new content-loss or encoding regression was found. The 641-test suite remained green after all nine corrections.

Remaining cross-site cautions:

- Candidate selection remains partial on link-heavy or high-furniture pages.
- Unmatched archive sites may lack configured profile evidence and should remain conservative.
- Questionnaire reconstruction remains intentionally review-only unless candidate selection is independently established.
- Held-out samples were not used to tune or select correction behavior.

## 9. Review-interface validation

The milestone records confirm the review interface:

- displays original HTML,
- displays raw and safely rendered Markdown separately,
- labels diagnostic-only previews,
- exposes disposition and source-fingerprint status,
- distinguishes saved human judgments from source verification,
- keeps rendered frames sandboxed,
- preserves existing human review records,
- rejects/safely labels pages that have no accepted preview.

No human judgments or review records were created or changed during this validation.

## 10. Remaining defects and follow-up ownership

| Case | Remaining defect | Likely owning component | Previously completed milestone |
|---|---|---|---|
| 7 | Attribution/furniture boundary remains review-sensitive | Boilerplate and Markdown structure | WME-QA-04, WME-QA-07 |
| 10 | 142 source words outside the selected candidate | Content candidate/boilerplate selection | WME-QA-02, WME-QA-04 |
| 12 | Partial candidate completeness | Content candidate/boilerplate selection | WME-QA-02, WME-QA-04 |
| 30 | Accepted extraction remains blocked by `NeedsReview` selection | Candidate selection plus questionnaire reconstruction | WME-QA-02, WME-QA-09 |

These defects are not reopenings of completed milestones. Any future correction should be narrowly scoped and evidence-driven.

## 11. Content-loss findings

The critical Sample 64 target has zero candidate, sanitization, or converter omissions in the milestone evidence. No new content-loss case was found.

The remaining content-loss risk is incomplete candidate selection rather than a later conversion loss:

- Sample 10 retains a partial selected region.
- Sample 12 remains partial.
- Sample 30 has no accepted extraction, only a diagnostic reconstruction.

## 12. Error-page safety findings

Samples 43 and 46 are rejected and remain non-accepted. The shared classifier and disposition behavior were not changed.

## 13. Read-only source verification

All 96 manifest source identities and SHA-256 values matched before and after validation. No original HTML was opened for repair or modification. No temporary file was written to `L:\`.

## 14. Production-output safety verification

No production Markdown, manifest, extraction output, or human review record was modified. No confidence weights, thresholds, scoring, or page-disposition logic changed.

Repository files changed for this report:

- `docs/Real-World-QA-Validation-Report-v1.1.md`

## 15. Milestone 50 recommendation

Milestone 50 should remain **IN PROGRESS**. The correction evidence is sufficient to proceed cautiously with the next independent human-label phase, with the following gates:

1. Preserve the 64 tuning / 32 held-out split.
2. Do not use tuning findings to tune or inspect held-out content.
3. Keep held-out false-positive/false-negative measurement independent.
4. Treat Samples 7, 10, 12, and 30 as incomplete or review-sensitive evidence until independent labels show otherwise.
5. Do not mark Milestone 50 COMPLETE until human labels and held-out metrics are complete.

Milestone 51 remains **NOT STARTED/BLOCKED**. Milestone 50 may resume; Milestone 50 is not complete and no scoring or threshold replacement should begin.
