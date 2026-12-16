# Real-World QA Correction Status v1.1

**Workstream:** `REAL-WORLD-QA-CORRECTIONS`  
**Plan:** [Real-World-QA-Correction-Plan-v1.1.md](./Real-World-QA-Correction-Plan-v1.1.md)  
**Status:** WME-QA-01 is **COMPLETE**; WME-QA-02 through WME-QA-09 are **NOT STARTED**.

This document tracks the proposed QA-correction workstream only. It does not replace or modify the main v1.1 implementation status or the confidence-model status. Existing implementation milestones 32–44 and confidence-model milestones 45–49 remain **COMPLETE**. Confidence-model Milestone 50 remains **IN PROGRESS**; Milestone 51 remains **NOT STARTED/BLOCKED** pending Milestone 50's independent human-label and held-out metric gates.

The supplied findings identify 17 reported sample numbers. Sixteen source paths match manifest rows exactly; Sample 43's `noeo_net/centerWindow/htm` path has a possible tuning-row counterpart, `noeo_net/centerWindow(.htm`, whose identity must be confirmed before inspection. Their review observations are not, by themselves, proof that structured calibration `ReviewRecord` labels have been saved or that calibration metrics are complete. Do not fabricate labels or expose these tuning findings as held-out results.

## Milestone overview

| ID | Title | Priority | Dependencies | QA samples | Status |
|---|---|---|---|---|---|
| WME-QA-01 | Establish correct decoding and preview encoding parity | P0 prerequisite | None | 1, 4, 64 | COMPLETE |
| WME-QA-02 | Preserve complete content and make review preview faithful | P0 — highest severity | WME-QA-01 | 4, 5, 10, 12, 22, 30, 64 | NOT STARTED |
| WME-QA-03 | Enforce error rejection and preview-only classification | P0 safety gate | WME-QA-01, WME-QA-02 | 43, 46 | NOT STARTED |
| WME-QA-04 | Separate article content, website furniture, and meaningful indexes | P1 | WME-QA-02, WME-QA-03 | 5, 7, 9, 10, 11, 12, 16, 22, 49 | NOT STARTED |
| WME-QA-05 | Preserve meaningful tables and flatten only verified layout | P1 | WME-QA-02, WME-QA-04 | 5, 9, 30 | NOT STARTED |
| WME-QA-06 | Resolve image purpose and missing-asset evidence | P1 | WME-QA-04; table interaction with WME-QA-05 | 5, 11, 16, 49 | NOT STARTED |
| WME-QA-07 | Reconstruct historical headings, outlines, quotations, and Markdown | P1 | WME-QA-01, WME-QA-04, WME-QA-05 | 4, 7, 16, 22, 37, 49, 51 | NOT STARTED |
| WME-QA-08 | Separate title, author/date/category, and article body | P2 | WME-QA-01, WME-QA-02, WME-QA-07 | 51 | NOT STARTED |
| WME-QA-09 | Reconstruct educational questionnaires safely | P2 | WME-QA-02, WME-QA-04, WME-QA-05 | 30 | NOT STARTED |

## Per-milestone status

### WME-QA-01 — Establish correct decoding and preview encoding parity

- **Status:** COMPLETE
- **Completion evidence:**
  - Review previews now pass the same verified source bytes through `HtmlDocumentLoader` as extraction, rather than decoding with forced UTF-8. Preview diagnostics expose the selected encoding, evidence source, declared charset, fallback use, replacement count, and review requirement.
  - The review command now loads and validates an optional extraction configuration and passes it to preview decoding, including attributable website/global encoding fallbacks.
  - Unsupported declared encodings and any decoded U+FFFD replacement characters now produce explicit review-required diagnostics. The original declared charset remains recorded when a configured fallback is used.
  - Synthetic regressions cover BOM precedence, UTF-16 BOMs, declared and HTTP-equiv charsets, configured website/global fallbacks, parser detection, unsupported declarations/fallbacks, replacement characters, exact quote/apostrophe/non-ASCII preservation, and unchanged source bytes.
  - Focused decoder tests passed: **14/14**. Release solution build succeeded with **7 warnings and 0 errors**; the warnings are in untouched command/test files. Complete Release test suite passed: **605/605**.
  - Read-only review-preview validation used only the three assigned tuning files. Sample 1 (`geocities_com/gen1.htm`) resolved `windows-1252` from HTTP-equiv metadata; Sample 4 (`gj_net/~samatm/Sermon43Contend.htm`) resolved the declared `iso-8859-1` label as `windows-1252`; Sample 64 (`marshall_edu/~cole8/sermons/Rearing.htm`) was parser-detected as UTF-8. All returned zero replacement characters and verified source status.
  - SHA-256 fingerprints for all three real samples matched the calibration manifest before and after preview. In each case, the preview's decoded source text exactly matched direct decoding with the evidence-selected encoding, with zero replacement characters.
- **Blockers:** None. Encoding must be verified before content-fidelity comparisons.
- **Stop conditions:** Met. No legacy encoding was guessed, and uncertain decoding is surfaced for review.

### WME-QA-02 — Preserve complete content and make review preview faithful

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** None; WME-QA-01 is complete. This milestone remains unstarted and requires separate selection.
- **Stop conditions:** Do not treat preview output as production output; do not allow preview code to write Markdown, manifests, or source files.

### WME-QA-03 — Enforce error rejection and preview-only classification

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-01 and WME-QA-02.
- **Stop conditions:** Do not change disposition thresholds or weaken false-positive protection.

### WME-QA-04 — Separate article content, website furniture, and meaningful indexes

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-02 and WME-QA-03.
- **Stop conditions:** Do not remove pages or links solely because link density is high or content repeats.

### WME-QA-05 — Preserve meaningful tables and flatten only verified layout

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-02 and WME-QA-04.
- **Stop conditions:** Do not flatten complex data or discard table cell content without an explicit expected-output test.

### WME-QA-06 — Resolve image purpose and missing-asset evidence

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-04; validate table-layout interaction with WME-QA-05.
- **Stop conditions:** Do not download remote assets or modify source assets.

### WME-QA-07 — Reconstruct historical headings, outlines, quotations, and Markdown

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-01, WME-QA-04, and WME-QA-05.
- **Stop conditions:** Do not rewrite wording, infer headings without evidence, or remove genuine quotations to correct false quote markers.

### WME-QA-08 — Separate title, author/date/category, and article body

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-01, WME-QA-02, and WME-QA-07.
- **Stop conditions:** Do not infer missing metadata or replace existing frontmatter/manifest fields incompatibly.

### WME-QA-09 — Reconstruct educational questionnaires safely

- **Status:** NOT STARTED
- **Completion evidence:** None.
- **Blockers:** WME-QA-02, WME-QA-04, and WME-QA-05.
- **Stop conditions:** Do not invent correct answers or allow form submission, controls, scripts, or event handlers to execute.

## Workstream-wide validation and safety state

- WME-QA-01 changed only the decoding/review-preview implementation, its focused tests, and this status document.
- Only the three assigned tuning HTML files were read; all source fingerprints matched the calibration manifest before and after preview. No archived HTML was modified.
- No production Markdown or calibration manifest was modified.
- No production extraction was performed.
- No confidence weights, thresholds, or page-disposition logic were changed.
- Decoding diagnostics now require review for unsupported charset declarations and replacement characters; no classifier thresholds or disposition rules were changed.
- All 16 exact QA-path matches are in the manifest's tuning split; Sample 43's possible counterpart is also in the tuning split but must be identity-checked. Held-out samples remain isolated.
- Read-only real-world validation and source-hash recording are required during implementation milestones; synthetic/minimized fixtures are required for permanent automated regressions.
- **Next QA milestone:** WME-QA-02 — Preserve complete content and make review preview faithful. It has not been started.

