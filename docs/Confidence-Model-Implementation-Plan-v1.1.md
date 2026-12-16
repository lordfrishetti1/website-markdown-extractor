# Confidence-Model Implementation Plan v1.1

## 1. Release-completion overview

This plan converts the confirmed confidence-model gaps into small, dependency-ordered implementation milestones. It starts after the completed v1.1 milestones 32–44 and does not reopen or replace them.

The original audit and gap analysis remain authoritative historical records:

- [Confidence-Model-Audit-v1.1.md](./Confidence-Model-Audit-v1.1.md)
- [Confidence-Model-Gap-Analysis-v1.1.md](./Confidence-Model-Gap-Analysis-v1.1.md)

This plan deliberately separates:

- processing state;
- extraction readiness;
- content-selection confidence;
- boilerplate-removal confidence;
- completeness confidence;
- structural-fidelity confidence;
- metadata confidence;
- language confidence;
- output-validity confidence;
- human-review requirements.

No overall probability will be introduced until empirical calibration is performed.

## 2. Confirmed gaps being addressed

The gap-analysis findings to address are:

1. The public extraction-confidence field is not an overall quality score or calibrated probability.
2. Fixed candidate-scoring bonuses and penalties remain dominant.
3. Generic fallback is not modeled as an independent uncertainty dimension.
4. Template evidence is fixed-weight corroboration, not calibrated evidence.
5. Boilerplate confidence exists only at element level and is not summarized at page level.
6. Content-completeness confidence does not exist.
7. Structural-fidelity confidence does not exist as an independent dimension.
8. Metadata availability can affect candidate evidence.
9. Normal reporting and `explain` do not expose a compact dimension model.
10. Output validity is independent but not fully unified across explain/dry-run reporting.
11. Real-world calibration and held-out ground truth do not exist.
12. Confidence schema migration and warning semantics need explicit compatibility behavior.

## 3. Proposed architecture

Preserve the existing candidate score as a legacy ranking field named `extraction_confidence`.

Add a separate confidence-result model with additive component fields:

- `selection`
- `boilerplate`
- `completeness`
- `structure`
- `metadata`
- `language`
- `validity`
- `source`
- `disposition`

Rules:

- Candidate selection remains the existing deterministic heuristic until a later calibrated milestone is authorized.
- Components are reported independently; unrelated dimensions are not averaged merely to create a new number.
- Generic fallback remains a selection-source attribute.
- Missing metadata remains neutral to content-selection confidence.
- Boilerplate decisions do not independently replace error/output hard gates.
- Completeness and structure begin as deterministic evidence and diagnostics, not calibrated probabilities.
- `validity` is derived from the existing `OutputQualityValidator`.
- No field is described as a probability unless it is empirically calibrated.

## 4. Ordered implementation milestones

### Milestone 45 — Confidence result model and schema compatibility

- **Objective:** Introduce a typed confidence-result model and additive report/manifest fields while preserving legacy `extraction_confidence`.
- **Gap-analysis recommendations addressed:** R2, R6, R15, R19, R20.
- **Dependencies:** Completed Milestones 39, 40, 41, 44.
- **Existing components affected:** `ContentCandidateModels.cs`, `ManifestModels.cs`, `ReportModels.cs`, `DryRunModels.cs`, `ExplanationModels.cs`, `ReportWriter.cs`, frontmatter provenance models.
- **Expected files/components:** Confidence result/model classes, report serialization fields, manifest migration additions, frontmatter optional fields, explain fields.
- **Implementation tasks:** Define separate selection, boilerplate, completeness, structure, metadata, language, validity, source, and disposition fields. Preserve legacy candidate confidence unchanged. Add schema/confidence-model version fields additively. Do not aggregate components into a probability.
- **Required automated tests:** Legacy frontmatter/manifest round-trip, default values, additive JSON/CSV/Markdown fields, schema migration, no output rewriting.
- **Real-world validation requirements:** 3–5 diverse pages with no scoring or threshold changes; verify the model does not alter existing dispositions or output.
- **Acceptance criteria:** Existing manifests/configurations remain valid; legacy confidence remains unchanged; new fields are deterministic; reports explain source/disposition; no output or page-state change occurs.
- **Compatibility risks:** Consumer assumptions, schema evolution, frontmatter parsing, rerun fingerprint behavior.
- **Definition of Done:** Synthetic compatibility suite passes and all modes expose the model without changing extraction behavior.

### Milestone 46 — Content-completeness diagnostics

- **Objective:** Add deterministic evidence for missing or suspicious document completeness.
- **Gap-analysis recommendations addressed:** R8, R14, R17, R18.
- **Dependencies:** Milestone 45.
- **Existing components affected:** Candidate selection, Markdown conversion, extraction planning, report/manifest/explain models.
- **Expected files/components:** Completeness evidence model and calculator, page diagnostics, report fields.
- **Implementation tasks:** Compare selected meaningful content with source-visible content conservatively. Detect candidate-region boundaries, disconnected selected regions, unusually short selected output, and missing heading/section evidence. Protect boilerplate and citations from artificial retention credit. Start with evidence/categories rather than a calibrated numeric probability.
- **Required automated tests:** Missing beginning, missing ending, truncation, short article, disconnected regions, retained boilerplate, protected citations, valid short articles, complete historical document.
- **Real-world validation requirements:** 3–5 historical or table-layout pages plus one known incomplete page if available. Human review is required before any completeness threshold is accepted.
- **Acceptance criteria:** Completeness evidence is reported independently; no document is deleted or rewritten solely for completeness uncertainty; complete and incomplete fixtures receive distinguishable diagnostics.
- **Compatibility risks:** False incompleteness for poetry, hymns, partial sermons, excerpts, and table-centric documents.
- **Definition of Done:** Completeness fixtures pass and real-world uncertainty is explainable without disposition changes.

### Milestone 47 — Structural-fidelity diagnostics

- **Objective:** Add independent evidence for Markdown structural fidelity.
- **Gap-analysis recommendations addressed:** R9, R12, R13, R18.
- **Dependencies:** Milestones 33, 35, 39, 45, 46.
- **Existing components affected:** Markdown converter, table analyzer, output-quality validator, report/manifest/explain models.
- **Expected files/components:** Structural diagnostic model, source-to-Markdown structure evidence, table/list/heading/quotation/outline/image diagnostics.
- **Implementation tasks:** Record whether headings, paragraphs, lists, nested outlines, quotations, tables, images, emphasis, and preformatted blocks were represented faithfully or retained safely as HTML. Distinguish syntax validity from fidelity. Do not infer fidelity solely from successful Markdown syntax validation.
- **Required automated tests:** Paragraph boundary loss, heading hierarchy loss, nested outline loss, simple/complex tables, safe HTML retention, quotations, images, inline emphasis, preformatted text.
- **Real-world validation requirements:** WordPress, historical flat HTML, table-layout, outline, and complex quotation pages. Human-reviewed expected structure is required for acceptance fixtures.
- **Acceptance criteria:** Structural diagnostics identify known structural transformations; valid Markdown does not imply full fidelity; no output change occurs until a future gated milestone.
- **Compatibility risks:** Historical formatting conventions, safe HTML tables, unusual valid Markdown, and strict output mode.
- **Definition of Done:** Human/minimized fixtures demonstrate meaningful structural differences and report them without changing extraction.

### Milestone 48 — Metadata and language independence

- **Objective:** Keep metadata and language out of content-selection confidence unless an explicit policy uses them.
- **Gap-analysis recommendations addressed:** R10, R11, R18.
- **Dependencies:** Milestones 36, 45.
- **Existing components affected:** `ContentCandidateScoringService.cs`, `MetadataExtractionService.cs`, `LanguageDetectionService.cs`, provenance/frontmatter/report models.
- **Expected files/components:** Candidate scoring without metadata-as-content bonuses, separate metadata/language components, migration-safe report fields.
- **Implementation tasks:** Remove or isolate title proximity/author/date/structured-article metadata from candidate-score selection bonuses. Preserve metadata extraction and confidence fields. Keep English-only and uncertain-language disposition rules explicit. Remove metadata/language aggregation from overall candidate confidence.
- **Required automated tests:** Missing metadata with correct article, conflicting metadata, owner/quoted author, English/non-English/mixed language, English-only skip/review, missing title, structured metadata.
- **Real-world validation requirements:** 3–5 pages with missing/conflicting metadata and 3–5 mixed-language or English pages.
- **Acceptance criteria:** Missing metadata does not reduce content-selection confidence; existing English-only behavior remains unchanged; extraction confidence meaning is documented.
- **Compatibility risks:** Candidate rankings that previously relied on metadata bonuses, report semantics, and language filtering.
- **Definition of Done:** Candidate-score fixtures demonstrate independence and existing metadata/language behaviors remain stable.

### Milestone 49 — Unified reporting and disposition explanations

- **Objective:** Make analyze/dry-run/extract/explain/report/manifest output describe the same confidence and disposition concepts.
- **Gap-analysis recommendations addressed:** R4, R5, R14, R16, R19.
- **Dependencies:** Milestones 45–48.
- **Existing components affected:** Shared disposition service, dry-run, extract, explain, report writer, manifest builder.
- **Expected files/components:** Compact dimensions in reports, detailed explain candidate evidence, disposition reason fields, warning formatter.
- **Implementation tasks:** Expose selected-source, legacy candidate confidence, independent component diagnostics, disposition kind/reason, and output-quality state consistently. Explain why generic fallback is accepted or review-required. Keep detailed candidate signal lists in explain/JSON only. Do not change disposition logic or thresholds.
- **Required automated tests:** Dry-run/extract disposition parity, explain text parity, JSON/CSV/Markdown/manifest fields, generic fallback ready/review, error rejection, output-quality failure.
- **Real-world validation requirements:** 5–10 low/high confidence pages, error pages, navigation pages, generic fallback, and valid table layouts.
- **Acceptance criteria:** All modes agree on processing state, readiness, disposition, and confidence meaning; warnings explain actual decisions; no source/output behavior change.
- **Compatibility risks:** Report schema consumers, warning text, explain output snapshots, legacy extraction-confidence interpretation.
- **Definition of Done:** Cross-mode fixtures pass and normal reports remain compact while explain/JSON remains diagnostic.

### Milestone 50 — Bounded calibration and held-out real-world acceptance

- **Objective:** Create reproducible labeled evidence before any calibrated replacement model is considered.
- **Gap-analysis recommendations addressed:** R3, R4, R5, R17, R18.
- **Dependencies:** Milestones 45–49.
- **Existing components affected:** Test fixtures and validation tooling; no production scoring changes unless a calibration-only report artifact is required.
- **Expected files/components:** Deterministic 96-page review manifest, minimized permanent fixtures, calibration metrics and fixture tooling.
- **Implementation tasks:** Implement the deterministic stratified sample protocol, human-label storage, tuning/held-out split, false-positive/false-negative metrics, reliability data, and source hash verification. This milestone measures the existing heuristic; it must not silently change it.
- **Required automated tests:** Reproducible sampling seed, strata balance, cross-website diversity, source hash stability, tuning/held-out isolation, metric calculation, no corpus memory loading.
- **Real-world validation requirements:** 96 planned pages, 24+ websites, 8 strata, 64 tuning/32 held-out, 12 maximum pages per website in the review manifest. Direct model inspection remains capped at 20 HTML files per session.
- **Acceptance criteria:** Reproducible labels and metrics exist; no score/threshold/disposition change occurs; held-out real layouts are represented; source/archive remains unchanged.
- **Compatibility risks:** Human-label quality, fixture copyright/minimization, sampling bias, corpus mirrors, and accidental archive writes.
- **Definition of Done:** Calibration tooling and held-out evidence pass without modifying existing page behavior.

### Milestone 51 — Optional calibrated confidence replacement

- **Objective:** Replace or supplement the legacy heuristic with empirically justified evidence and thresholds only after calibration.
- **Gap-analysis recommendations addressed:** R3, R4, R5, R17.
- **Dependencies:** Milestone 50; approved held-out metrics; no unresolved safety gate.
- **Existing components affected:** Candidate scoring, page disposition integration, reporting/schema, rerun behavior.
- **Expected files/components:** Calibrated model, threshold configuration, migration fields, compatibility tests.
- **Implementation tasks:** Introduce component weights or a calibrated overall score only if held-out results justify it. Preserve legacy confidence during migration. Compare old/new dispositions before enabling. Never lower thresholds solely for acceptance-rate improvement.
- **Required automated tests:** Calibration/reliability tests, threshold sensitivity, old/new disposition comparison, rerun non-overwrite, output preservation, configuration compatibility.
- **Real-world validation requirements:** Held-out 32-page set plus focused 3–5-file layout regressions; no production extraction.
- **Acceptance criteria:** Any probability claim is empirically supported; no unsafe disposition increase; existing Markdown/filename/fingerprint/human-edit behavior remains unchanged; migration is explicit and reversible.
- **Compatibility risks:** Page reclassification, report consumers, manifests, frontmatter, reruns, thresholds, and output ownership.
- **Definition of Done:** Approved held-out evidence and compatibility gates pass before enabling the replacement.

## 5. Gap-to-milestone coverage matrix

| Gap analysis recommendation | Status in gap analysis | Addressed milestone(s) | Verification |
|---|---|---|---|
| R1 deterministic ranking | IMPLEMENTED | 45, 48, 51 | Candidate ranking and legacy confidence fixtures |
| R2 bounded normalization | IMPLEMENTED | 45 | 0-1 legacy field and schema round-trips |
| R3 calibrated evidence weighting | DIFFERENT | 50, 51 | Calibration/held-out evidence required |
| R4 generic fallback | PARTIAL | 49, 50, 51 | Ready/review/error real-world and synthetic fixtures |
| R5 template corroboration | PARTIAL | 48, 50, 51 | Cross-layout/template false-positive tests |
| R6 selection dimension | PARTIAL | 45, 49 | Separate selection fields/reports |
| R7 boilerplate dimension | PARTIAL | 45, 49 | Page-level confidence/evidence and dispositions |
| R8 completeness dimension | MISSING | 46 | Missing/short/disconnected/truncated fixtures |
| R9 structural fidelity | MISSING | 47 | Structural overlap and conversion fixtures |
| R10 metadata independence | PARTIAL | 48 | Missing/conflicting metadata tests |
| R11 language separation | IMPLEMENTED | 45, 48, 49 | Existing language tests plus independence checks |
| R12 output validity hard gate | IMPLEMENTED | 45, 47, 49 | Existing validator plus cross-mode reporting |
| R13 shared disposition | IMPLEMENTED | 49 | Dry-run/extract/explain parity |
| R14 explain disposition reason | IMPLEMENTED | 49 | Decision reason/warning fixtures |
| R15 compact reporting | MISSING | 45, 49 | JSON/CSV/Markdown/manifests |
| R16 detailed explain evidence | IMPLEMENTED | 49 | Explain candidate evidence tests |
| R17 calibration methodology | MISSING | 50, 51 | Labels, held-out metrics, reliability data |
| R18 bounded 96-page validation | PARTIAL | 50 | Reproducible strata and human labels |
| R19 additive migration | PARTIAL | 45, 49, 51 | v1.0/v1.1 round-trip and schema tests |
| R20 preserve outputs/reruns | IMPLEMENTED | 45–51 | Human-edit, atomic-write, rerun and fingerprint tests |

No confirmed PARTIAL, MISSING, or DIFFERENT finding is omitted.

## 6. Dependency relationships

```text
45 Confidence result model
  -> 46 Completeness diagnostics
  -> 47 Structural-fidelity diagnostics
  -> 48 Metadata/language independence
  -> 49 Unified reporting
  -> 50 Calibration and held-out acceptance
  -> 51 Optional calibrated replacement
```

Milestone 48 may proceed independently of 46 and 47 after 45, but 49 should wait for all diagnostic providers.

## 7. Real-world validation strategy

Use the audit supplement sampling protocol:

- deterministic seed and source inventory;
- 96-page target, 8 strata, 12 pages per stratum;
- at least 24 independent websites;
- no more than 6 pages per website;
- 64 tuning and 32 held-out pages;
- keep source and output outside `L:\`;
- direct model inspection capped at 20 HTML files per session;
- prefer 3–5 files for focused bug investigations;
- use synthetic/minimized fixtures for permanent automated tests;
- never treat unreviewed Markdown as ground truth.

Include:

- historical flat HTML;
- WordPress;
- table-layout pages;
- navigation-heavy pages;
- error/redirect pages;
- missing metadata;
- complex outlines and quotations;
- image-bearing pages;
- low- and high-confidence pages.

Record sampling seed, source path, source hash, website, stratum, selection reason, and review labels.

## 8. Compatibility and migration strategy

- Preserve all original HTML and existing Markdown/manifests.
- Keep legacy `extraction_confidence` populated and unchanged during 45–50.
- Add fields additively; do not replace v1.0 keys.
- Introduce a report/schema confidence-model version.
- Preserve established names, collision rules, source/output fingerprints, and human ownership.
- Preserve shared page-disposition logic until a measured milestone explicitly proposes a change.
- Preserve error rejection and output-quality hard gates.
- Never overwrite existing Markdown solely because confidence fields or model version change.
- Compare old/new dispositions on fixtures before enabling Milestone 51.
- Keep calibrated replacement disabled unless held-out evidence and compatibility approval pass.

## 9. Final acceptance criteria

The confidence completion work is complete only when:

- all 45–51 gates are complete or Milestone 51 is explicitly deferred with evidence;
- every PARTIAL, MISSING, or DIFFERENT gap is covered;
- report, dry-run, extract, explain, manifest, and frontmatter meanings agree;
- completeness and structural diagnostics are independently testable;
- metadata/language are independent of candidate content confidence;
- no heuristic is represented as a probability without calibration;
- real-world held-out results are reproducible;
- existing page dispositions are preserved unless a measured change is approved;
- existing Markdown/manifests are never rewritten solely by confidence changes;
- source HTML remains byte-identifiable and unchanged;
- Release build and complete automated suite pass.

## 10. Unresolved questions

1. Which real-world pages are suitable for permanent human-reviewed fixtures.
2. How large a tuning set is needed before weight changes are statistically supportable.
3. How completeness should handle excerpts, hymns, poetry, and partial documents.
4. How structural fidelity should score safe HTML table retention.
5. Whether generic fallback should receive a calibrated deduction.
6. Whether boilerplate uncertainty should enter readiness or remain a review diagnostic.
7. Which schema confidence-model version is compatible with existing consumers.
8. Whether `extraction_confidence` will remain legacy permanently or be renamed after migration.
