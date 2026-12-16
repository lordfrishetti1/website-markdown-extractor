# Real-World QA Correction Status v1.1

**Workstream:** `REAL-WORLD-QA-CORRECTIONS`  
**Plan:** [Real-World-QA-Correction-Plan-v1.1.md](./Real-World-QA-Correction-Plan-v1.1.md)  
**Status:** WME-QA-01 through WME-QA-05 are **COMPLETE**; WME-QA-06 through WME-QA-09 are **NOT STARTED**.

This document tracks the proposed QA-correction workstream only. It does not replace or modify the main v1.1 implementation status or the confidence-model status. Existing implementation milestones 32–44 and confidence-model milestones 45–49 remain **COMPLETE**. Confidence-model Milestone 50 remains **IN PROGRESS**; Milestone 51 remains **NOT STARTED/BLOCKED** pending Milestone 50's independent human-label and held-out metric gates.

The supplied findings identify 17 reported sample numbers. Sixteen source paths match manifest rows exactly; the reported Sample 43 path `noeo_net/centerWindow/htm` differs from the tuning-manifest row `noeo_net/centerWindow(.htm`, which the user confirmed is the intended source. The confirmed row's source fingerprint matches the manifest. Review observations are not, by themselves, proof that structured calibration `ReviewRecord` labels have been saved or that calibration metrics are complete. Do not fabricate labels or expose these tuning findings as held-out results.

## Milestone overview

| ID | Title | Priority | Dependencies | QA samples | Status |
|---|---|---|---|---|---|
| WME-QA-01 | Establish correct decoding and preview encoding parity | P0 prerequisite | None | 1, 4, 64 | COMPLETE |
| WME-QA-02 | Preserve complete content and make review preview faithful | P0 — highest severity | WME-QA-01 | 4, 5, 10, 12, 22, 30, 64 | COMPLETE |
| WME-QA-03 | Enforce error rejection and preview-only classification | P0 safety gate | WME-QA-01, WME-QA-02 | 43, 46 | COMPLETE |
| WME-QA-04 | Separate article content, website furniture, and meaningful indexes | P1 | WME-QA-02, WME-QA-03 | 5, 7, 9, 10, 11, 12, 16, 22, 49 | COMPLETE |
| WME-QA-05 | Preserve meaningful tables and flatten only verified layout | P1 | WME-QA-02, WME-QA-04 | 5, 9, 30 | COMPLETE |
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

- **Status:** COMPLETE
- **Confirmed root causes:** Historical pages use nested `<UL>`/`<OL>` markup containing paragraphs and nested lists without direct `<LI>` children. The Markdown converter returned an empty string for such lists, silently discarding their content. The review preview also previously bypassed shared extraction decisions and presented an incomplete representation. Sample 5 exposed a second content-fidelity defect: whitespace normalization discarded a whitespace-only text node between nonempty inline elements, joining neighboring words and making the retention ledger report `ANSWER` and `E` as missing.
- **Correction implemented:** Added a shared non-writing extraction pipeline for production extraction and review preview. It records source, candidate-selection, exclusion, sanitization, and converter retention evidence; clones the parsed DOM before conversion; and uses the existing page analysis, disposition, sanitization, table, and asset conversion paths. Lists without `<LI>` children now conservatively convert their child content instead of being dropped. Whitespace normalization now retains one separator when a whitespace-only node sits between content-bearing siblings while still trimming edge-only whitespace. Live previews verify the target fingerprint, discover and load the website's HTML inventory, and run template discovery across those peer pages before analysis. Preview diagnostics expose individual sanitization decisions as well as removal counts. Review rendering separates raw Markdown from safe rendered Markdown, clearly distinguishes source identity/disposition/preview/completeness/saved-review states, and keeps both preview frames sandboxed with `script-src 'none'`. The saved-review banner now reads the serialized `overall_verdict` field, so saved judgments are not mislabeled as unreviewed. The review app continues to use restrictive same-origin `script-src 'self'` and deferred `/review.js`; no inline or remote application script is enabled.
- **Synthetic regression coverage:** The long-document fixture checks beginning, middle, and ending paragraphs, citations, quotations, repeated and nested outline points, historical lists without `<LI>`, a retained complex HTML table, links, excluded footer/sidebar content, source immutability, extraction/preview parity, unsafe active content, and acronym-to-word boundaries in the retention ledger. A focused sanitizer regression proves that whitespace between adjacent inline elements is preserved while intentionally joined words remain joined. A review-server API test saves a synthetic judgment and restores it from a reopened storage instance. Non-Ready pages are covered to ensure no accepted-document preview is returned.
- **Release validation:** After the saved-review banner correction, `dotnet build .\WebsiteMarkdownExtractor.sln -c Release --no-restore` succeeded with **5 warnings and 0 errors**; all warnings were in untouched test files. `dotnet test .\WebsiteMarkdownExtractor.sln -c Release --no-restore` passed **608/608** tests. Focused sanitizer/preview tests passed **31/31**. The suite includes dry-run/extract parity and safe-rerun coverage.
- **Read-only real-world validation:** Samples 4, 5, 10, and 64 were verified as tuning rows and matched manifest SHA-256 fingerprints after preview. Full-site template context loaded 57 pages / 2 recurring templates for Sample 4, 383 / 11 for Sample 5, 476 / 8 for Sample 10, and 73 / 8 for Sample 64. Sample 64 retained all 6,246 selected source-visible characters and reports zero candidate-selection, sanitization, or converter word omissions; its preview includes the article through `Conclusion`. Sample 4 is complete with zero stage omissions. Sample 5 is complete, retains the article and title, and now reports zero candidate-selection, sanitization, or converter word omissions; the prior sanitizer token discrepancy is fixed. Sample 10 remains `partial`, with 142 words outside the selected candidate and zero later-stage losses; the preview explicitly requires review rather than presenting it as complete. Sample 64's target source is complete with zero stage losses, but its preview also requires review because peer `Paul_sal.htm` decoded with one replacement character during website template discovery.
- **Browser validation:** The actual browser loaded the first tuning document automatically, showed separate rendered and raw views plus diagnostics, and navigated among Samples 5, 10, and 64. The raw/rendered content remained available after the whitespace correction. Preview iframes remained sandboxed with `script-src 'none'`; browser console showed expected image blocks from `img-src 'none'` and no script-CSP violations. In a separate round-trip, a temporary, explicitly non-calibration Unsure entry saved to disposable review storage; after filtering back to the reviewed record, the browser restored its selected judgments and notes and displayed the saved verdict correctly. The disposable storage was removed immediately afterward; no calibration label or production data was retained.
- **Remaining limitations:** No production extractor configuration for the assigned archive websites was present in the workspace; archive previews therefore used the default configuration, while configured extraction/preview parity is covered synthetically. Sample 10's known partial selection and Sample 64's peer-page decoding warning are intentionally surfaced for human review and were not “fixed” by broadening selection or masking uncertainty.
- **Safety:** No archived HTML, production Markdown, or production calibration manifest was modified; no production extraction or human label was performed. No confidence weights, thresholds, or page-disposition logic were changed.
- **Stop conditions:** Preview remains preview-only and has no production writer path. WME-QA-02 acceptance criteria are satisfied. Stop here; do not start WME-QA-03 or confidence-model Milestone 51.

### WME-QA-03 — Enforce error rejection and preview-only classification

- **Status:** COMPLETE
- **Confirmed root cause:** The shared extraction pipeline already classifies pages and applies the shared disposition, but review previews did not expose the classification kind, classifier evidence, or an explicit diagnostic-only state. This made rejected and review-required pages ambiguous in the human review interface even when no accepted Markdown was available.
- **Correction implemented:** `ReviewPreviewService` now exposes classification kind and whether the preview is diagnostic-only, and includes classifier evidence in the Diagnostics view. The review UI labels classification and disposition/reason, and distinguishes diagnostic-only results from Ready previews that are not written to production. No classifier threshold or disposition rule was changed.
- **Synthetic regression coverage:** A synthetic extraction/preview regression covers an Apache server error, redirect-only page, uncertain page, and legitimate article discussing 404 errors. It verifies rejected/review pages produce no accepted Markdown, the classifier evidence is available in preview diagnostics, the legitimate article remains eligible, source bytes remain unchanged, and an unchanged rerun preserves existing output. Existing classifier tests cover IIS/Apache-style signatures. Review-interface tests verify the new script bindings.
- **Release validation:** `dotnet build .\WebsiteMarkdownExtractor.sln -c Release --no-restore` succeeded with **5 warnings and 0 errors**; all five warnings are in untouched test files. The focused WME-QA-03 regression passed **1/1**. `dotnet test .\WebsiteMarkdownExtractor.sln -c Release --no-build` passed **609/609** tests.
- **Read-only real-world validation:** Sample 43's reported path did not exist. The user confirmed the manifest tuning row `noeo_net/centerWindow(.htm` as the intended source; its SHA-256 `4c99fdf24f27fdbc081c27454908f4bbd5b3a13f9ddd5deaa79e25201916d53f` matches the calibration manifest. Read-only `explain` returned **Rejected** with error evidence for title, heading, body terminology, and a known server-error signature; it had no selected content region and reported inspect-only processing. Sample 46 exactly matches the tuning-manifest source `god-answers_org/Bible/EvangelismHandbook/ex_god_files/editdata.mso.htm`; its SHA-256 `99d48375fd2b5d481b71eeb992f880571061050258cdca2110e7480e1c47e7d3` matches the manifest. Read-only `explain` returned **Rejected** with independent title/heading, error-terminology, and server-signature evidence. The actual browser review preview for Sample 46 displayed `Classification ErrorPage`, `Disposition Rejected`, the reason, and `Diagnostic-only (no accepted output)`; Diagnostics showed the classifier evidence. No judgment was saved.
- **Remaining limitations:** No archive-specific extractor configuration was available, so read-only `explain` used the checked-in example configuration. It loads the target site's inventory and template context; no source HTML was copied into model context. Browser validation was performed on Sample 46, while Sample 43's read-only `explain` outcome and synthetic preview regressions verify the second sample and shared UI contract.
- **Safety:** No archive HTML, production Markdown, or calibration manifest was modified; no production extraction or human label was performed. No confidence weights, thresholds, or page-disposition logic were changed.
- **Stop conditions:** Both assigned tuning samples have documented read-only rejected outcomes and matching manifest fingerprints. Synthetic regressions preserve legitimate error-related writing and verify rejected/review-required pages have no accepted Markdown; browser validation confirms the review interface labels the rejected real page diagnostically. WME-QA-03 acceptance criteria are satisfied. Stop here; do not start WME-QA-04 or confidence-model Milestone 51.

### WME-QA-04 — Separate article content, website furniture, and meaningful indexes

- **Status:** COMPLETE
- **Confirmed root cause:** Synthetic reproductions confirmed that recurring site-identity evidence could outweigh author/source/citation text inside a footer, while semantic furniture heuristics could automatically exclude a headed topical index or leave a repeated one-link home graphic review-required instead of removing corroborated furniture. The four selected archive samples did not independently reproduce automatic furniture exclusion: the checked-in example configuration did not match their website identities, so the existing conservative fallback withheld exclusions and surfaced review decisions.
- **Correction implemented:** `BoilerplateDetectionService` now treats document-role text and headed high-link-density collections as protected/ambiguous evidence, withholding automatic exclusion when attribution, citation, or index content may be present. It recognizes a semantic one-link navigation container as furniture only when recurring template evidence corroborates it. No site-specific selectors, confidence weights, thresholds, or page-disposition logic were added or changed.
- **Synthetic regression coverage:** Added exact decision and conversion assertions for recurring header/footer/sidebar versus repeated article prose, author attribution and citations adjacent to a footer, a topical index whose links remain in converted Markdown, a repeated home graphic with a single link, and article-specific source/reference links. The focused `BoilerplateDetectionServiceTests` run passed **16/16**.
- **Files changed for this milestone:** `src/WebsiteMarkdownExtractor/Discovery/BoilerplateDetectionService.cs`, `tests/WebsiteMarkdownExtractor.Tests/Discovery/BoilerplateDetectionServiceTests.cs`, and this status document. Existing WME-QA-03 changes were preserved.
- **Release validation:** `dotnet build .\WebsiteMarkdownExtractor.sln -c Release --no-restore` succeeded with **0 warnings and 0 errors**. `dotnet test .\WebsiteMarkdownExtractor.sln -c Release --no-restore --no-build` passed **613/613** tests, including the repository's existing dry-run/extract parity and safe-rerun regressions.
- **Read-only real-world validation:** Samples 5 (`ds-churchofchrist_org/answer_world.html`), 7 (`gospelway_com/children-consistency.htm`), 12 (`jimmcguiggan_com/despised.htm`), and 16 (`gospelway_com/index6.htm`) were confirmed in the tuning manifest; all four SHA-256 fingerprints matched after validation. Read-only `explain` selected the expected body/content regions: Sample 5's centered table cell, Sample 7's body, Sample 12's `div#Layer2.maindiv`, and Sample 16's body. No automatic furniture exclusions were reported for these samples; ambiguous/high-link areas remained `NeedsReview`. Sample 16's informational index remained within the selected body, with its link-heavy descendants reviewable rather than removed. No archived content was extracted or written.
- **Remaining limitations:** The assigned archive websites have no matching extractor configuration in the workspace, so these explain results validate the conservative unmatched-site behavior but do not independently exercise automatic recurring-furniture exclusion on a real archive site. The defect-specific automatic decisions are covered by synthetic recurring-template fixtures and the shared conversion pipeline. Sample 49 was not used in the four-sample validation set; the prior collection-root explain attempt did not resolve that page.
- **Safety:** No archived HTML, production Markdown, or calibration manifest was modified; no production extraction was performed. No confidence weights, thresholds, or page-disposition logic were changed.
- **Acceptance:** All WME-QA-04 acceptance criteria passed. Protected content and index links are preserved; furniture exclusion requires corroborating evidence; uncertain material remains reviewable. Stop here; do not begin WME-QA-05 or confidence-model Milestone 51.

### WME-QA-05 — Preserve meaningful tables and flatten only verified layout

- **Status:** COMPLETE
- **Confirmed root causes:** Table analysis and conversion queried descendant rows/cells, so outer tables could include nested-table rows and duplicate or miscount content. High link density alone could imply navigation without corroborating identity, risking removal of link-heavy data/index tables. In table cells, block headings and source line wrapping could also distort verse text into Markdown headings or extra rows.
- **Correction implemented:** Table analysis and conversion now use only rows owned by the current table and direct cells of each row. Link density alone no longer confirms navigation; ambiguous link-heavy tables are retained, while explicit navigation roles/identities remain removable. Cell headings render inline, `<br>` remains an inline break, and ordinary source whitespace no longer creates unintended Markdown rows. Complex or irregular tables continue to be retained as HTML when flattening would be misleading. Confidence-model weights/thresholds and page-disposition logic were not changed.
- **Synthetic regression coverage:** Added exact-output checks for verse number/text association, nested-table duplication and row counts, a link-heavy table without navigation identity, questionnaire question/choice text, and content order in a complex table. Existing explicit-navigation removal coverage remains green.
- **Release validation:** Focused table-analysis and Markdown-conversion tests passed **87/87**. The Release solution build succeeded with **0 warnings and 0 errors**; the complete Release test suite passed **618/618**. The suite includes dry-run/extract parity and safe-rerun coverage. The focused build also reported a pre-existing xUnit1031 warning in the unchanged `Analyze_NonTableElement_ReturnsSkip` test; comparison with the repository baseline confirmed that line was not introduced by this milestone.
- **Read-only real-world validation:** Samples 5 (`ds-churchofchrist_org/answer_world.html`), 9 (`god-answers_org/as_bible/B01C012.htm`), and 30 (`livingletters_org/lesson6q1c2.htm`) were verified as tuning-manifest rows; their post-validation SHA-256 fingerprints matched the manifest. Sample 5's table uses its own 29 rows rather than descendant rows from its nested table and remains retained as HTML for its irregular structure. Sample 9's 21-row/42-cell verse table preserves verse-number/text association in the accepted preview; heading markup and source wrapping no longer distort table rows. Sample 30's 71-row/231-cell irregular table remains retained as HTML; its shared preview is `NeedsReview` with no accepted Markdown because candidate selection is inconclusive. This uncertain sample was not forced into accepted output or used to change page disposition.
- **Remaining limitations:** Sample 30 remains review-required, so this milestone does not claim an accepted questionnaire reconstruction; safe questionnaire reconstruction is addressed by later WME-QA-09. Complex tables are retained rather than flattened when their structure cannot be represented faithfully.
- **Safety:** No archived HTML, production Markdown, or calibration manifest was modified; no production extraction was performed. No confidence weights, thresholds, or page-disposition logic were changed.
- **Acceptance:** All WME-QA-05 acceptance criteria passed: meaningful content and relationships are covered by exact-output regressions, nested layout content is not duplicated, navigation requires corroborating identity, and complex/unresolved real-world tables remain preserved or review-required. Stop here; do not begin WME-QA-06 or confidence-model Milestone 51.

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

- WME-QA-01 changed only the decoding/review-preview implementation, its focused tests, and this status document. WME-QA-02 changes are limited to shared extraction/preview code, conversion, review rendering, focused tests, and this status document.
- WME-QA-01's three assigned tuning samples and WME-QA-02's four assigned tuning samples matched their calibration-manifest fingerprints before and after preview. No archived HTML was modified.
- No production Markdown or calibration manifest was modified.
- No production extraction was performed.
- No confidence weights, thresholds, or page-disposition logic were changed.
- Decoding diagnostics now require review for unsupported charset declarations and replacement characters; no classifier thresholds or disposition rules were changed.
- All 16 exact QA-path matches and the user-confirmed Sample 43 counterpart are in the manifest's tuning split. Held-out samples remain isolated.
- Read-only real-world validation and source-hash recording are required during implementation milestones; synthetic/minimized fixtures are required for permanent automated regressions.
- **WME-QA-04 validation:** Four assigned tuning samples matched their calibration-manifest SHA-256 fingerprints after read-only explain validation. Focused boilerplate regressions passed **16/16**, the Release build had **0 warnings and 0 errors**, and the complete Release test suite passed **613/613**. No production outputs or source files were modified.
- **WME-QA-05 validation:** Three assigned tuning samples matched their calibration-manifest SHA-256 fingerprints after read-only table/pipeline validation. Focused table regressions passed **87/87**, the Release build had **0 warnings and 0 errors**, and the complete Release test suite passed **618/618**. Samples 5 and 9 had accepted previews with table content preserved; Sample 30 remained `NeedsReview` with no accepted Markdown. No production outputs or source files were modified.
- **Next QA milestone:** WME-QA-06 — Resolve image purpose and missing-asset evidence. It remains **NOT STARTED**; stop after completing WME-QA-05.

