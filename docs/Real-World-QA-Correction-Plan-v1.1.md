# Real-World QA Correction Plan v1.1

**Workstream:** `REAL-WORLD-QA-CORRECTIONS`  
**Project release:** WebsiteMarkdownExtractor v1.1  
**Plan type:** Planning only; no correction milestone has started.

## 1. Executive summary

Human QA identified recurring extraction and review-preview defects across 17 reported sample numbers from a 64-page tuning review. The observations span decoding, content selection and retention, table and image handling, historical structure, metadata, page classification, and review-preview fidelity. Sixteen reported source paths match calibration-manifest rows exactly. Sample 43's supplied `noeo_net/centerWindow/htm` path does not; the manifest contains the possible related row `noeo_net/centerWindow(.htm` in the tuning split, and that identity must be confirmed before inspection. Several likely component mismatches are confirmed by the current code paths; the root cause of each real page's reported output remains unconfirmed until a bounded read-only reproduction is made.

The highest-risk report is Sample 64, where substantial meaningful content, quotations, and outline points are reportedly missing. Do not begin cosmetic formatting work until decoded input and end-to-end content retention are measurable. The current review preview is not an authoritative extraction result: it decodes bytes as UTF-8 and runs cleanup/conversion without the configured extraction pipeline, selected-content logic, website/template context, error classification, or asset context. Those are confirmed architecture gaps in the preview path, not proof that the production extractor has the same defect.

The plan proposes nine small correction milestones with a separate `WME-QA-XX` identifier range. Encoding is scheduled first as the prerequisite for trustworthy content comparisons, while content preservation remains the highest-severity objective. Error rejection and preview labeling follow before broader extraction corrections. The plan does not reopen implementation Milestones 32–44 or confidence-model Milestones 45–49, and it does not change scoring, thresholds, or page-disposition logic. Confidence-model Milestone 50 remains **IN PROGRESS** until its human-label and held-out metric requirements are complete.

The supplied source paths were checked against [Confidence-Calibration-Sample-v1.1.json](./Confidence-Calibration-Sample-v1.1.json). Sixteen exact matches and the possible Sample 43 counterpart are all in the **tuning** split. Confirm the Sample 43 identity before using that source. These observations are not held-out evidence and must not be used to inspect, tune against, or report held-out results.

## 2. Scope, evidence rules, and current architecture

This is a plan, not an implementation request. Do not edit application code, extract the production corpus, alter archived files, production Markdown, or production manifests. Preserve existing review records and do not synthesize human labels from this issue inventory.

Evidence labels used below:

- **Reported:** the supplied QA notes say the effect was observed; it was not independently replayed during this planning task.
- **Confirmed path gap:** inspected code clearly does not pass through a required stage or does not represent a required field. This confirms an architectural mismatch, not necessarily the whole real-page cause.
- **Suspected:** plausible cause based on component responsibilities; reproduce before changing behavior.
- **Unresolved:** needs source-level evidence, staged output comparisons, or a regression fixture.

The inspected architecture includes:

- Production input decoding in `Discovery/HtmlDocumentLoader.cs`, which parses bytes and considers BOM, HTML charset metadata, configured website/global fallbacks, and parser-detected encoding.
- Production candidate selection, error classification, title/metadata, boilerplate, and completeness in `Commands/ExtractCommand.cs` and the `Discovery` services.
- Shared page disposition in `Discovery/PageDispositionDecision.cs`; `ExtractCommand` records a rejected page and continues without ordinary Markdown output.
- Cleanup in `Html/HtmlCleanupService.cs`; table conversion/classification in `Markdown/TableAnalyzer.cs` and `Markdown/MarkdownConverter.cs`; asset evidence in `Markdown/AssetReferenceResolver.cs`.
- The review path in `Review/ReviewPreviewService.cs`, `Review/ReviewHttpServer.cs`, and `Review/review.js`. It currently hashes the original bytes, decodes them with `Encoding.UTF8.GetString`, parses/sanitizes the full document, and invokes the converter without the extraction configuration, selected candidate, boilerplate/template analysis, classification/disposition, or asset-resolution context.
- The browser's current “Rendered” Markdown panel is a `<pre>` containing Markdown source, not a rendered Markdown document. The review header reports source fingerprint status, while the review queue separately has review status; the current sample view does not clearly distinguish these states.
- `HtmlCleanupService` removes form subtrees without extracting their contents. `MarkdownConverter` maps semantic H1–H6 to headings but treats `FONT` and `CENTER` as generic containers. These are concrete behaviors to cover, not proof of any individual archive output.
- The author/date result model contains author and publication/modification date fields; it has no category field. Title detection is separate.

No archived page was opened and no extraction was run for this plan. Only the calibration manifest's path/split metadata was checked. The observations below therefore remain user-reported; the implementation evidence narrows, but does not replace, the required reproductions.

## 3. Consolidated defect inventory and root-cause classification

| QA sample(s) | Reported effect | Current-code evidence / likely boundary | Root-cause status and required separation |
|---|---|---|---|
| 1 — `geocities_com/gen1.htm` | Replacement characters in source and Markdown previews | `ReviewPreviewService` forces UTF-8 decoding. Production `HtmlDocumentLoader` is byte/charset-aware. | **Confirmed path gap** in preview decoding; archive charset, extraction decoding, and any production Markdown corruption remain **unresolved**. |
| 4 — `gj_net/~samatm/Sermon43Contend.htm` | Mojibake and damaged nested outline | Same preview-decoding gap; converter handles semantic lists but not every historical presentation pattern. | Encoding and outline defects may be independent. **Suspected** source encoding/fallback and structure conversion causes; reproduce each separately. |
| 5 — `ds-churchofchrist_org/answer_world.html` | Layout tables, image-heavy navigation, weak article isolation | Candidate selection, template/boilerplate analysis, table strategy, and image-role handling are separate stages. Review preview bypasses them. | **Suspected** selection/table/navigation causes; no one component is established from the report alone. |
| 7 — `gospelway_com/children-consistency.htm` | Footer/related links retained, attribution mixed with navigation, malformed Markdown | Cleanup has semantic footer handling; boilerplate is separately detected. Output validation checks syntax but does not prove semantic fidelity. | **Suspected** furniture classification, attribution context, and Markdown syntax may be three defects; preserve copyright/attribution while removing only unrelated furniture. |
| 9 — `god-answers_org/as_bible/B01C012.htm` | Verse-number table retained as HTML; return-to-index link retained | `TableAnalyzer` supports both simple Markdown tables and retained HTML; boilerplate has a separate navigation decision. | **Suspected** table classification and navigation removal are independent. Verify verse-to-text association before flattening or removing. |
| 10 — `electronicgospel.com/.../they-devoted-themselves.html` | Repeated navigation/tagline retained; article boundary unclear | Template and boilerplate services exist in production; review preview does not invoke them. | **Suspected** template scope, candidate selection, or boilerplate evidence; compare production stages and preview separately. |
| 11 — `jimmcguiggan_com/93.htm` | Missing images not clearly identified; home/back image links retained | Production converter accepts asset context; review preview calls the overload without it. Image purpose still needs contextual classification. | **Confirmed path gap** for review-preview asset diagnostics; production missing-asset and navigation-image behavior is **unresolved**. |
| 12 — `jimmcguiggan_com/despised.htm` | Navigation precedes article; sidebar contaminates content | Candidate scoring and website/template boilerplate services are the likely owners. | **Suspected** candidate boundary and furniture classification; verify article-specific links are preserved. |
| 16 — `gospelway_com/index6.htm` | Link-heavy topical index, malformed links/formatting, decorative images | Candidate and error logic can use link density; there is no dedicated “informational index” output type in the inspected classification model. | **Suspected** index may be mistaken for weak/non-content. Link density alone must never justify deleting a meaningful index. Link formatting and decorative-image handling need separate tests. |
| 22 — `EO_HTML/1PE/1PE_17.HTM` | Previous/Index/Next retained; false blockquote markers; damaged nested outline | Boilerplate, preformatted conversion, and blockquote conversion are distinct stages. | **Suspected** navigation classification, source markup interpretation, and converter behavior. Do not suppress a genuine quotation to remove false quote markers. |
| 30 — `livingletters_org/lesson6q1c2.htm` | Questionnaire/layout retained as raw HTML | Cleanup removes form elements and their subtree; tables may be retained when complex. The supplied output may be outside a `<form>` or may come from the preview path. | **Confirmed risk** of losing question/choice text inside form markup; reported raw HTML cause is **unresolved**. Recover readable questions and choices without controls or inferred answers. |
| 37 — `or_us/Html/Chhis3.htm` | Presentation heading and section hierarchy lost | Converter handles H1–H6, while `FONT`/`CENTER` currently pass through generic container conversion. | **Confirmed capability gap** for inferring semantic heading levels from presentation markup; actual expected hierarchy needs a fixture and conservative evidence rules. |
| 43 and 46 — error-like samples | Error-page content shown as Markdown; extraction rejection not established | Review preview does not invoke `ErrorPageClassifier` or `PageDispositionDecisionService`. Production `ExtractCommand` does. The Sample 43 path (`noeo_net/centerWindow/htm`) does not exactly match the manifest's possible counterpart (`noeo_net/centerWindow(.htm`). | **Confirmed preview-path gap**. Production acceptance is **unresolved**; verify Sample 43 identity and test both pages separately. |
| 49 — `katycoc_com/sermons/990418b.htm` | Homepage navigation and decorative separator retained; presentation heading missed | Single-link furniture, decorative separators, and presentation heading detection have different evidence. | **Suspected** boilerplate and heading causes; separator handling must not erase meaningful rules or quoted structure. |
| 51 — `electronicgospel.com/.../a-member-of-the-bodya28b.html` | Title not a heading; author/date/category remain in body | Title detection and author/date extraction exist; the inspected metadata result has no category property and the converter does not emit a document header from metadata by itself. | Title/header separation and category capture are **likely gaps**; verify page evidence and avoid inventing metadata or duplicating body text. |
| 64 — `marshall_edu/~cole8/sermons/Rearing.htm` | Substantial text, quotations, and outline points missing | Review preview bypasses production candidate selection/boilerplate/configuration and converts the cleaned full document. Production completeness diagnostics are evidence-only and do not recover content. | **Reported critical defect; production root cause unresolved.** Trace decoded source → parsed DOM → selected candidate → boilerplate/exclusions → sanitized DOM → Markdown; compare exact missing spans. No corrective change until a minimal reproduction establishes the dropping stage. |

### Shared root-cause groups

1. **Preview is not a faithful extraction pipeline** (samples 1, 5, 10, 11, 43, 46, 64): confirmed by the review service's direct UTF-8/full-document cleanup/conversion path.
2. **Encoding and decoding** (1, 4, 64): preview decoder mismatch is confirmed; source encoding declaration/fallback failure and production corruption are hypotheses.
3. **Content boundary and boilerplate** (5, 7, 10, 12, 16, 22, 49, 64): likely interactions between candidate selection, template evidence, and removal decisions; must not be collapsed into a converter-only diagnosis.
4. **Tables and historical layout** (5, 9, 30): table strategy exists; the relevant source structures and expected cell relationships need fixtures.
5. **Markdown structure and semantic fidelity** (4, 7, 16, 22, 37, 49, 51): list, quote, heading, link, and metadata-header behavior must be investigated independently.
6. **Assets and image purpose** (5, 11, 16): preview omission of asset context is confirmed; production resolution and navigation/decorative decisions need evidence.
7. **Error safety and classification** (43, 46): review-preview bypass is confirmed; production classifier accuracy is not established by preview output.
8. **Questionnaire and document type** (16, 30): informational indexes and educational questionnaires are meaningful non-article content, not generic navigation or interactive UI to discard.

## 4. Priority order and dependency graph

Severity follows the requested priority order. `WME-QA-01` is scheduled before `WME-QA-02` only because text-retention comparisons are invalid when the bytes are decoded incorrectly; `WME-QA-02` remains the highest-severity correction objective.

```text
WME-QA-01 Encoding baseline
  -> WME-QA-02 Critical completeness and preview parity
       -> WME-QA-03 Error rejection and preview classification
            -> WME-QA-04 Content boundaries and boilerplate
                 -> WME-QA-05 Table classification/conversion
                 -> WME-QA-06 Image and asset fidelity
                 -> WME-QA-07 Historical Markdown structure
                      -> WME-QA-08 Metadata/header separation
                 -> WME-QA-09 Questionnaire reconstruction
```

WME-QA-06 may be developed alongside WME-QA-05 after WME-QA-04 only if image/table interactions are still validated together on Sample 5. All P0 acceptance gates must pass before any production extraction is considered.

## 5. Bounded correction milestones

### WME-QA-01 — Establish correct decoding and preview encoding parity

- **Priority:** P0 prerequisite.
- **Objective:** Decode source bytes using the established HTML encoding pipeline before any content or fidelity comparison.
- **QA samples:** 1, 4, 64.
- **Root causes:** Preview's forced UTF-8 decode is a confirmed code-path gap. Per-page declaration quality, website fallback, parser detection, and production decoding are suspected until observed in the named tuning files.
- **Dependencies:** Existing Milestones 32–44 and 45–49 remain complete; no new correction milestone dependency.
- **Components affected:** `Discovery/HtmlDocumentLoader.cs`, `Discovery/HtmlEncodingModels.cs`, `Review/ReviewPreviewService.cs`, configuration fallback resolution, and HTML loading tests.
- **Implementation tasks:** Inspect a bounded 3–5 real samples read-only; compare raw byte hash, detected charset/source, replacement count, decoded text, and parser DOM. Route review preview through byte-aware decoding. Add explicit diagnostics for unsupported/ambiguous encoding and replacement characters. Use configuration fallback only when supported and attributable; do not silently guess or transliterate.
- **Required regression tests:** Synthetic BOM, declared charset, configured fallback, parser-detected charset, unsupported declaration, and undecidable encoding. Include quote/apostrophe and non-ASCII text preservation; assert exact source bytes unchanged and no introduced U+FFFD.
- **Real-world validation:** Read-only 3–5 tuning files from Samples 1 and 4 plus, if needed, one Sample 64 source. Record path, SHA-256, declared/detected encoding, and reason for selection. Stay within the 20-file direct-inspection cap per development session.
- **Acceptance criteria:** Source preview and extraction pipeline use equivalent decoded characters; any undecidable input is diagnosed for review; no silent substitution or wording change.
- **Compatibility risks:** Charset precedence, legacy Windows code pages, existing fallback configuration, reproducible output, and accidental reinterpretation of valid UTF-8.
- **Definition of Done:** Encoding fixture suite passes, targeted real examples preserve expected characters, and the archive hash is unchanged.

### WME-QA-02 — Preserve complete content and make review preview faithful

- **Priority:** P0 — highest severity.
- **Objective:** Diagnose and eliminate silent content loss, especially Sample 64, and make the review preview representative of the extractor's actual decisions.
- **QA samples:** 64 (critical); 4, 5, 10, 12, 22, and 30 as supporting retention cases.
- **Root causes:** Sample 64's production loss is unclassified. Review preview bypassing configured selection, website/template discovery, boilerplate decisions, asset context, and extraction diagnostics is confirmed. `ContentCompletenessService` measures evidence but does not restore content.
- **Dependencies:** WME-QA-01.
- **Components affected:** Extraction orchestration/core conversion stage in `Commands/ExtractCommand.cs`; `Discovery/ContentCompletenessService.cs`; candidate/boilerplate outputs; `Review/ReviewPreviewService.cs`; `Review/ReviewHttpServer.cs`; `Review/review.js`.
- **Implementation tasks:** Trace Sample 64 through byte decode, DOM, configuration, selected candidates, exclusions, sanitization, converter, and preview. Add a loss ledger for the first stage where expected meaningful spans disappear. Reuse a non-writing extraction pipeline for review previews; it must apply the same page configuration, selection, boilerplate, sanitization, conversion, table, and asset behavior as extraction without invoking production writers. Mark every result `preview-only`. Display selected content and extraction diagnostics, not a fabricated success-shaped Markdown result. Render Markdown as Markdown using a local safe renderer; keep raw Markdown available separately. Clearly distinguish source fingerprint status, extractor disposition, preview status, and saved human-review status.
- **Required regression tests:** Synthetic long document with beginning/middle/end paragraphs, quotations, citations, repeated and nested outline points, article links, footer, and sidebar. Assert every expected meaningful span survives each permitted stage and final Markdown, excluded furniture is separately enumerated, and source hash is unchanged. Add parity assertions between review preview and non-writing extraction output for Ready pages. For failed/rejected/NeedsReview pages, assert no ordinary accepted-document preview is presented.
- **Real-world validation:** First use only Sample 64 and 3–5 additional tuning pages after the fixture exists. Record each missing/preserved span and the exact stage boundary. Do not produce or write production Markdown.
- **Acceptance criteria:** No meaningful content is silently lost in the critical fixture; ambiguous completeness is explicitly surfaced for review; preview uses the same extraction decisions and is clearly not a production artifact; raw and rendered Markdown views are distinct and safe.
- **Compatibility risks:** Avoid broadening selected regions in a way that contaminates output with furniture; avoid changing existing Ready/Review/Rejected behavior while sharing pipeline code; preserve filenames, ownership, manifest schema, and all human labels.
- **Definition of Done:** Critical fixture proves full meaningful-content preservation; preview/extraction parity tests pass; no production writer is reachable from preview; source and output safety tests pass.

### WME-QA-03 — Enforce error rejection and preview-only classification

- **Priority:** P0 safety gate.
- **Objective:** Ensure recognized error/non-content pages are not presented or written as ordinary extracted documents.
- **QA samples:** 43 and 46.
- **Root causes:** Review preview omission of `ErrorPageClassifier` and shared disposition is confirmed. Correct classification of the two named pages and any production acceptance defect remain unverified.
- **Dependencies:** WME-QA-01 and WME-QA-02.
- **Components affected:** `Discovery/ErrorPageClassifier.cs`, `Discovery/PageDispositionDecision.cs`, `Commands/ExtractCommand.cs`, reports/manifests, and `Review/ReviewPreviewService.cs`/UI.
- **Implementation tasks:** Reproduce both pages through `explain`/dry-run semantics and a no-write preview. Confirm classifier evidence, selected candidate, and shared disposition. Add any evidence-based classifier correction without changing thresholds or weakening article false-positive protection. Show kind, disposition, reason, and diagnostic-only status in the review UI. A rejected or review-required page must not be represented as accepted output.
- **Required regression tests:** Synthetic server error, IIS/Apache-style error, document discussing an error, redirect-only page, unknown/ambiguous page, and classifier result shown in preview. Assert rejected pages cause no ordinary Markdown result and preserve established output under rerun rules.
- **Real-world validation:** Read the two named tuning samples read-only; use dry-run/explain or the non-writing review path, never production extraction. Capture reported disposition and evidence.
- **Acceptance criteria:** Known errors are rejected by the shared path; legitimate content discussing errors remains protected; preview accurately labels rejection/review and does not imply acceptance.
- **Compatibility risks:** Existing classifier thresholds, `lowConfidenceAction`, output preservation, and page-disposition behavior. Do not alter thresholds or disposition logic without separate evidence and approval.
- **Definition of Done:** Focused classifier/disposition and preview tests pass; both named pages have documented read-only outcomes; source/output fingerprints remain unchanged.

### WME-QA-04 — Separate article content, website furniture, and meaningful indexes

- **Priority:** P1.
- **Objective:** Improve content boundaries and recurring-furniture removal while preserving meaningful link-heavy pages and article-specific attribution.
- **QA samples:** 5, 7, 10, 12, 16, 22, 49.
- **Root causes:** Candidate selection, template scope, and boilerplate decisions are likely; no individual real-page root cause is confirmed. Sample 16 specifically requires proving that an informational topical index is not removed merely for high link density.
- **Dependencies:** WME-QA-02 and WME-QA-03.
- **Components affected:** `Discovery/ContentCandidateScoringService.cs`, `Discovery/TemplateDiscoveryService.cs`, `Discovery/BoilerplateDetectionService.cs`, configuration overrides, and report evidence.
- **Implementation tasks:** Compare candidate and exclusion boundaries on article/sidebar/footer examples. Corroborate recurrence with context and structure; preserve copyright, author attribution, citations, footnotes, article-specific links, and index link lists. Treat ambiguous boundaries as review evidence, not an automatic delete. Keep heuristics general-purpose and avoid website-specific selectors as a substitute for shared behavior.
- **Required regression tests:** Synthetic repeated navigation/footer/sidebar versus repeated article prose; attribution adjacent to footer; links inside an article; a legitimate link-heavy topical index; a single-link home/back graphic; and uncertain recurrence. Assert exact retained text and decisions.
- **Real-world validation:** Read-only 3–5 representative pages selected across Samples 5, 7, 10, 12, 16, 22, and 49 in each focused session; record boundaries/exclusions and human expectation.
- **Acceptance criteria:** Unrelated furniture is removed only with sufficient evidence; indexes and meaningful links are retained; protected content is not removed; uncertain pages remain reviewable.
- **Compatibility risks:** Existing conservative removal, configured selectors, template IDs, and review reasons. Preserve default extraction behavior unless fixtures demonstrate a defect.
- **Definition of Done:** Boundary fixtures pass with expected text and diagnostics; no website-specific hardcoding; rerun and source-safety regressions pass.

### WME-QA-05 — Preserve meaningful tables and flatten only verified layout

- **Priority:** P1.
- **Objective:** Select faithful Markdown conversion for data tables and safe readable flattening for layout/questionnaire tables.
- **QA samples:** 5, 9, 30.
- **Root causes:** Table classification/conversion is suspected; the existing analyzer already distinguishes data, layout, navigation, nested, mixed, and retained-HTML strategies. Actual outcomes require a staged reproduction.
- **Dependencies:** WME-QA-02 and WME-QA-04.
- **Components affected:** `Markdown/TableAnalyzer.cs`, `Markdown/MarkdownConverter.cs`, retained-table evidence, sanitization, and reports.
- **Implementation tasks:** Determine whether each table is data, layout, navigation, article-container, or mixed. Preserve verse-number/text relationships in Sample 9. Keep article prose inside layout tables. For complex/unfaithful structures, retain safe HTML or produce readable text with review diagnostics; never silently drop content.
- **Required regression tests:** Genuine two-column verse table with exact cell association; navigation table; nested and image-heavy layout; irregular/rowspan/colspan data table; article text inside a table; questionnaire with question/choice text and controls. Compare meaningful output, not merely strategy names.
- **Real-world validation:** Read-only Sample 5 and Sample 9 plus one questionnaire/layout example as needed, within the per-session inspection cap.
- **Acceptance criteria:** Meaningful cells and relationships survive; verified layout is flattened without content loss; navigation is removed only when corroborated; complex data is retained or review-required.
- **Compatibility risks:** Existing safe-HTML retention and output validation; avoid flattening complex data into misleading order or removing mixed article content.
- **Definition of Done:** Focused table fixtures and existing table regression suite pass; source table contents remain recoverable in the output/evidence.

### WME-QA-06 — Resolve image purpose and missing-asset evidence

- **Priority:** P1.
- **Objective:** Report missing assets clearly and distinguish content images from decorative/navigation graphics.
- **QA samples:** 5, 11, 16, 49.
- **Root causes:** Review-preview omission of asset context is confirmed; production purpose classification is not. Relative path and missing-file outcomes must be verified without downloading assets.
- **Dependencies:** WME-QA-04; validate interaction with WME-QA-05 on table-layout pages.
- **Components affected:** `Markdown/AssetReferenceResolver.cs`, `Markdown/MarkdownConverter.cs`, preview asset context, reports, and image tests.
- **Implementation tasks:** Feed source-root/document-path context into the preview pipeline. Distinguish found local, missing local, remote, malformed, decorative, and navigation-linked references. Preserve meaningful alt text/captions. Record a safe placeholder/report decision for missing content images. Evaluate the requested marker `[image missing - filename.ext]` against the existing configurable missing-image policy before setting any default.
- **Required regression tests:** Local found/missing, nested relative path, unsafe path, remote reference, decorative pixel, meaningful content image, image inside a navigation link, alt text and caption. Assert no network request or file write.
- **Real-world validation:** Read-only Sample 11 and a representative image-heavy layout from Sample 5 or 16. Verify local targets only; do not download remote assets.
- **Acceptance criteria:** Missing assets are explicit; content images remain represented; navigation/decorative graphics are removed only with context; preview diagnostics agree with extraction evidence.
- **Compatibility risks:** Configured preserve/placeholder/omit behavior, source-root containment, Markdown consumers, and existing image references.
- **Definition of Done:** Asset tests pass and reports distinguish missing/decorative/navigation outcomes without changing source assets.

### WME-QA-07 — Reconstruct historical headings, outlines, quotations, and Markdown

- **Priority:** P1.
- **Objective:** Correct presentation-based structure and malformed Markdown while preserving words, punctuation, and intended quotation meaning.
- **QA samples:** 4, 7, 16, 22, 37, 49, 51.
- **Root causes:** Converter capability gaps are confirmed for presentation-based heading inference; nested outline, link/emphasis, false-quote, and separator causes remain hypotheses.
- **Dependencies:** WME-QA-01, WME-QA-04, and WME-QA-05.
- **Components affected:** `Markdown/MarkdownConverter.cs`, `Discovery/StructuralFidelityService.cs`, `Reporting/OutputQualityValidator.cs`, and historical HTML fixtures.
- **Implementation tasks:** Add evidence-based historical heading detection using context and presentation cues without promoting ordinary text. Preserve nested outline hierarchy and intentional preformatted whitespace. Distinguish actual blockquotes from indentation/presentation markup. Correct link/emphasis serialization based on minimal repros. Keep title/header output consistent and avoid duplicated title text.
- **Required regression tests:** Nested sermon outline; true blockquote versus indented outline; centered/font-size/bold heading with following sections; inline apostrophes, emphasis, links, punctuation, and unusual Unicode; non-heading centered prose; valid horizontal rule versus decorative separator. Assert exact wording and valid Markdown structure.
- **Real-world validation:** Read-only Samples 4, 22, 37, and 49 after minimal fixtures exist; use 3–5 pages per focused session.
- **Acceptance criteria:** Expected structure is represented validly; no false headings/quotes/lists; original wording is preserved; output validation and existing Markdown fixtures remain green.
- **Compatibility risks:** Existing historical FONT/BR, headings, lists, quotations, code/preformatted text, and valid unusual markup.
- **Definition of Done:** Focused output comparisons and full relevant Markdown/quality regression suites pass.

### WME-QA-08 — Separate title, author/date/category, and article body

- **Priority:** P2.
- **Objective:** Preserve reliable article metadata and recognizable document headers without mixing metadata into body text or inventing values.
- **QA samples:** 51.
- **Root causes:** Author/date extraction and title detection already exist; the inspected metadata result has no category field. The article-specific header boundary and category evidence are unverified.
- **Dependencies:** WME-QA-01, WME-QA-02, and WME-QA-07.
- **Components affected:** `Discovery/MetadataExtractionService.cs`, `MetadataExtractionModels.cs`, `PageTitleDetectionService.cs`, frontmatter writer, and preview/report surfaces.
- **Implementation tasks:** Inspect title, author, publication date/time, and category evidence and provenance. Distinguish publication from modification values and preserve original visible text when normalization is uncertain. Decide additively whether category belongs in metadata; do not infer missing values. Keep one canonical title and preserve source header content when extraction confidence is insufficient.
- **Required regression tests:** Synthetic article header with title, author, date, time, category, conflicting publication/modification date, quoted author, and missing category. Assert exact body wording and no metadata duplication or inference.
- **Real-world validation:** Read-only Sample 51 and, only if needed, one comparable article; record selector/evidence provenance.
- **Acceptance criteria:** Reliable provided values are captured; uncertain values stay in body/diagnostics or are omitted from metadata with review evidence; article body remains intact.
- **Compatibility risks:** Additive metadata schema, frontmatter consumers, established title/filename behavior, provenance, and legacy output.
- **Definition of Done:** Metadata fixtures pass and existing frontmatter/manifest/rerun compatibility remains unchanged.

### WME-QA-09 — Reconstruct educational questionnaires safely

- **Priority:** P2.
- **Objective:** Preserve question wording and available answer choices as readable content while removing interactive form machinery.
- **QA samples:** 30; Sample 16 remains a protected informational-index case from WME-QA-04.
- **Root causes:** Cleanup's removal of form subtrees without extracting their contents is a confirmed implementation risk. Whether Sample 30's raw HTML retention comes from form elements, layout tables, or another structure remains unresolved.
- **Dependencies:** WME-QA-02, WME-QA-04, and WME-QA-05.
- **Components affected:** `Html/HtmlCleanupService.cs`, `Markdown/MarkdownConverter.cs`, table handling, sanitization, and review diagnostics.
- **Implementation tasks:** Build a minimal fixture from observed questionnaire controls and surrounding text. Preserve visible question text, labels, and answer choices represented by safe text/value attributes. Strip form submission, controls, event handlers, and active elements. Do not choose or invent correct answers. If reconstruction is ambiguous, preserve safe text and require review.
- **Required regression tests:** Radio/checkbox/text controls, labels, choices, numbered questions, nested tables, form action/submit controls, event handlers, missing labels, and no inferred answer. Assert all expected prose and choice text survives while executable/interactive markup is absent.
- **Real-world validation:** Read-only Sample 30 after fixture-driven behavior is ready; compare before/after visible wording and choice sequence.
- **Acceptance criteria:** Questionnaire is readable Markdown or safe preview content; question/choice wording is preserved; controls and submission machinery do not execute; no answer is fabricated.
- **Compatibility risks:** Existing policy that removes forms, safety requirements for active content, and normal form/search/navigation removal. Restrict changes to evidenced educational content patterns.
- **Definition of Done:** Questionnaire fixtures pass, existing form/navigation sanitization tests pass, and the named sample is validated read-only.

## 6. QA sample-to-milestone coverage

| Sample | Manifest source (relative to `L:\999 - Websites\CoC`) | Split | Correction milestone(s) |
|---:|---|---|---|
| 1 | `geocities_com/gen1.htm` | tuning | WME-QA-01, WME-QA-02 |
| 4 | `gj_net/~samatm/Sermon43Contend.htm` | tuning | WME-QA-01, WME-QA-02, WME-QA-07 |
| 5 | `ds-churchofchrist_org/answer_world.html` | tuning | WME-QA-02, WME-QA-04, WME-QA-05, WME-QA-06 |
| 7 | `gospelway_com/children-consistency.htm` | tuning | WME-QA-04, WME-QA-07 |
| 9 | `god-answers_org/as_bible/B01C012.htm` | tuning | WME-QA-05, WME-QA-04 |
| 10 | `electronicgospel.com/articles/2009/10/27/they-devoted-themselves.html` | tuning | WME-QA-02, WME-QA-04 |
| 11 | `jimmcguiggan_com/93.htm` | tuning | WME-QA-06, WME-QA-04 |
| 12 | `jimmcguiggan_com/despised.htm` | tuning | WME-QA-02, WME-QA-04 |
| 16 | `gospelway_com/index6.htm` | tuning | WME-QA-04, WME-QA-06, WME-QA-07 |
| 22 | `EO_HTML/1PE/1PE_17.HTM` | tuning | WME-QA-02, WME-QA-04, WME-QA-07 |
| 30 | `livingletters_org/lesson6q1c2.htm` | tuning | WME-QA-05, WME-QA-09 |
| 37 | `or_us/Html/Chhis3.htm` | tuning | WME-QA-07 |
| 43 | QA source: `noeo_net/centerWindow/htm`; possible manifest counterpart: `noeo_net/centerWindow(.htm` | tuning candidate; identity unresolved | WME-QA-03 |
| 46 | `god-answers_org/Bible/EvangelismHandbook/ex_god_files/editdata.mso.htm` | tuning | WME-QA-03 |
| 49 | `katycoc_com/sermons/990418b.htm` | tuning | WME-QA-04, WME-QA-06, WME-QA-07 |
| 51 | `electronicgospel.com/articles/2009/10/13/a-member-of-the-bodya28b.html` | tuning | WME-QA-07, WME-QA-08 |
| 64 | `marshall_edu/~cole8/sermons/Rearing.htm` | tuning | WME-QA-01, WME-QA-02 |

## 7. Regression-test strategy

1. Use synthetic/minimized fixtures for permanent regression tests. Do not put full copyrighted archive pages into the test suite.
2. For every repro, assert expected Markdown text and structure, excluded text, diagnostics, and decision evidence. File existence alone is not acceptance.
3. Preserve exact wording, punctuation, citations, quotations, answer choices, and meaningful links. Normalize only presentation whitespace that the relevant requirement permits.
4. Instrument or test intermediate extraction stages so a missing span is attributed to decode, parse, selection, exclusion, sanitization, conversion, or preview rendering.
5. Exercise the same synthetic source through the non-writing extraction pipeline and review preview; compare output and disposition where parity is required.
6. Test errors, redirects, incomplete pages, and ambiguity separately. Assert rejected output is not written as an ordinary document and existing outputs remain protected.
7. Keep HTML/Markdown preview sanitization tests for scripts, event handlers, forms, unsafe links, remote resources, and embedded objects. Verify no remote download or execution.
8. Add rerun tests that preserve established names, fingerprints, human-edited Markdown, manifests, and atomic writes.
9. Run focused component tests for each milestone, then the complete Release suite at the P0 gate and final acceptance.

## 8. Review-interface fidelity requirements

- Decode original bytes using the same proven encoding logic as extraction. Display detected encoding and replacement-character diagnostics.
- Render source HTML in a restricted sandbox; block scripts, event handlers, forms, embedded objects, remote scripts/styles/images, and unsafe URLs. Do not relax CSP or use remote rendering code.
- Render converted Markdown as Markdown in the rendered view using a local, sanitized renderer. Keep raw Markdown in a separate raw view.
- Generate preview content through the same non-writing selection, template, boilerplate, asset, table, sanitization, validation, and classification path used by extraction. Do not call production write/rerun methods.
- Label every generated document preview-only. A rejected page may show a separately identified diagnostic-only preview, never an accepted document.
- Display source fingerprint verification separately from extractor disposition, preview availability, and human review status. “Verified source” must not imply “reviewed” or “accepted.”
- Preserve review JSON records. Never populate human fields from confidence, extraction disposition, or a prior review automatically. Mark changed source/configuration/extractor versions stale rather than silently reusing labels.
- Ensure saved labels remain associated with the stable sample ID and the existing tuning/held-out split. QA tuning findings must not contaminate held-out evaluation.

## 9. Compatibility safeguards

- Preserve completed implementation milestones 32–44 and confidence-model milestones 45–49. Add regression evidence; do not relabel or reopen completed work without a separate, evidenced decision.
- Keep Milestone 50 **IN PROGRESS** until the structured human labels and held-out false-positive/false-negative metrics required by its status document are complete. This QA workstream is not a substitute for those labels or metrics.
- Do not change extraction-confidence weights, thresholds, confidence interpretation, or page-disposition behavior as part of this plan.
- Keep source and production output roots separate. Use only disposable output for approved real-world validation; none is needed for review-preview rendering.
- Preserve `L:\` byte hashes. Never write temporary files, Markdown, manifests, or review records to the archive.
- Preserve output ownership, atomic writes, human-edit protection, deterministic naming, website boundaries, and source/output fingerprints.
- Do not configure site-specific selectors merely to make the named examples pass; any such overrides require independent evidence and explicit justification.
- Keep all QA examples in the tuning split. Held-out pages remain isolated until deliberate held-out evaluation after tuning is complete.

## 10. Final acceptance criteria

The correction workstream is acceptable only when:

1. All nine milestones are completed or explicitly deferred with evidence and owner.
2. Sample 64's missing meaningful content is traced to a stage and fixed with a focused fixture proving wording/quotation/outline preservation.
3. Sample 1 and 4 decoding and preview text are correct or uncertainty is surfaced without silent corruption.
4. The review preview is pipeline-faithful, rendered safely, clearly preview-only, and distinguishes source integrity from extraction and human-review states.
5. Samples 43 and 46 are correctly rejected or classified for review; no recognized error page becomes ordinary accepted Markdown.
6. Link-heavy indexes, article-specific links, attribution, citations, questionnaire choices, data tables, and meaningful images remain represented.
7. Unrelated boilerplate and navigation are removed only with adequate evidence; uncertain cases remain reviewable.
8. Historical headings, outlines, quotations, links, and Markdown structure pass content-level assertions.
9. Synthetic regression tests, focused Release checks, full Release build, and complete test suite pass.
10. Read-only validation records source paths/hashes and reasons; archive, production Markdown, production manifests, and review labels are unchanged except for explicitly authorized review-record updates outside the archive.
11. No scoring, thresholds, disposition logic, or Milestone 51 work is introduced by this workstream.
12. Confidence-model Milestone 50 remains **IN PROGRESS** until its human-label and held-out metric gates are independently met.

## 11. Unresolved questions

1. What are the actual byte encodings and charset declarations for Samples 1, 4, and 64, and which fallback configuration is approved when a page omits or misstates its encoding?
2. Which exact text spans are missing from Sample 64, and at which pipeline stage are they first lost?
3. Do Samples 43 and 46 currently receive a rejected disposition in `explain`/dry-run, or is their issue limited to review-preview rendering?
4. Does Sample 30 encode its questions/choices as visible text, labels, input values, or table cells, and which structures must become Markdown?
5. Should `[image missing - filename.ext]` be the default marker or a configurable variant of the existing missing-image policy?
6. Which local Markdown renderer (if any) is acceptable for the review UI without remote code or unsafe HTML?
7. Which visible categories on Sample 51 are explicit metadata versus body text, and should category be added as a versioned additive metadata field?
8. What subset of minimized, human-reviewed fixtures may be retained for regression tests without copying substantial copyrighted page content?
9. Are the QA observations already entered as structured `ReviewRecord` labels, or are they a separate diagnostic inventory? Do not infer this from this plan; reconcile before calculating calibration metrics.
10. What is the approved real-world validation cadence and sample cap per focused implementation session while preserving the audit's bounded inspection protocol?

