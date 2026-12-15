# WebsiteMarkdownExtractor v1.1 Implementation Plan

All milestones are initialized as NOT STARTED. Implement them only in numbered workflow sessions. Use synthetic fixtures except for narrowly scoped, read-only real-archive evidence when explicitly needed.

## Milestone 32 — Error classification and active-content sanitization

- **Objective:** Strengthen error/non-content classification and remove unsafe active content.
- **Requirements covered:** V1.1-001, V1.1-004, V1.1-015 (partial), V1.1-017 (fixtures).
- **Dependencies:** Existing `ErrorPageClassifier`, `HtmlCleanupService`, `PageClassificationModels`, report/manifests.
- **Existing components affected:** `Discovery/ErrorPageClassifier.cs`, `Html/HtmlCleanupService.cs`, `Reporting/*`, `Manifests/*`.
- **Expected files/components:** Evidence-weighted classifier additions, safe-URL/attribute sanitizer, sanitization result model.
- **Implementation tasks:** Add redirect/status/metadata/template evidence and false-positive suppression for articles discussing errors. Remove script/style/noscript, event handlers, `javascript:` URLs, tracking frames/widgets, and unsafe embedded markup while preserving visible text. Add per-page sanitization evidence.
- **Automated tests:** IIS/Apache/Nginx/custom/placeholder/maintenance/redirect/empty cases; article-about-404; uncertain case; inline scripts/events; tracking pixels; safe links; visible fallback text.
- **Acceptance criteria:** No unsafe active content reaches Markdown; error words alone do not reject; uncertain pages review; source HTML unchanged.
- **Risks and compatibility:** Sanitization must be less aggressive than classifying document text as chrome. Preserve v1.0 eventless safe links.
- **Definition of Done:** Build/tests pass; report evidence is machine-readable; no later requirement implemented.

## Milestone 33 — Table classification and safe conversion

- **Objective:** Classify tables and recursively convert or retain meaningful table content.
- **Requirements covered:** V1.1-002, V1.1-006 (partial), V1.1-014 (partial), V1.1-015 (partial).
- **Dependencies:** Existing `TableAnalyzer`, `MarkdownConverter`, cleanup pipeline.
- **Existing components affected:** `Markdown/TableAnalyzer.cs`, `Markdown/TableRetentionInfo.cs`, converter/report models.
- **Expected files/components:** Table classification model, row/column grid analysis, layout flattening, safe nested-table converter.
- **Implementation tasks:** Score data/layout/navigation/article-container/mixed/nested tables. Flatten layout tables. Preserve text. Retain only safe sanitized HTML for complex structures or mark review. Report table strategy/factors.
- **Automated tests:** Data table, navigation table, nested layout, rowspan/colspan, malformed grid, mixed table, single-cell table, article text in cells.
- **Acceptance criteria:** Genuine data faithfully converts; no meaningful text is dropped; complex structures are retained or reviewed.
- **Risks and compatibility:** The HTML fallback must pass active-content validation and preserve v1.0 simple-table behavior.
- **Definition of Done:** Focused table fixtures prove content fidelity and report accuracy.

## Milestone 34 — Conservative boilerplate and table-boilerplate removal

- **Objective:** Improve recurring boilerplate detection and preserve document-specific repeated content.
- **Requirements covered:** V1.1-003, V1.1-014 (partial), V1.1-015 (partial).
- **Dependencies:** Existing template discovery and `BoilerplateDetectionService`.
- **Existing components affected:** `Discovery/BoilerplateDetectionService.cs`, models, cleanup integration.
- **Expected files/components:** Enhanced recurrence/context decisions and exclusion provenance.
- **Implementation tasks:** Combine semantic/structural/link-density/recurrence evidence; cover historical tags/tables. Protect citations, footnotes, article-specific links, and repeated legitimate text. Add explicit uncertain decisions and override support.
- **Automated tests:** Nav/footer/sidebar/ad/social/search/form/comment/breadcrumb/tag-cloud; table and nested boilerplate; repeated sermon paragraph vs repeated chrome; configured overrides.
- **Acceptance criteria:** Repetition alone is insufficient; uncertain removal requires review; meaningful content remains.
- **Risks and compatibility:** Do not weaken existing protected-content and selected-candidate behavior.
- **Definition of Done:** Boilerplate fixtures pass with exact expected preserved text.

## Milestone 35 — Text normalization and structural reconstruction

- **Objective:** Reconstruct readable text and historical document structure without altering wording.
- **Requirements covered:** V1.1-005, V1.1-006.
- **Dependencies:** Cleanup and Markdown converter; table service is not required for core behavior.
- **Existing components affected:** `HtmlCleanupService`, `MarkdownConverter`, text utilities.
- **Expected files/components:** Paragraph reconstruction pass, historical element normalizer, structural validation helpers.
- **Implementation tasks:** Normalize entity/line whitespace safely; join presentation wraps; preserve intentional breaks and preformatted whitespace; avoid heading/list false positives; support FONT/BR/inline styles and nested outlines.
- **Automated tests:** Hard wraps, broken paragraphs, adjacent text nodes, lists/outlines, blockquotes, poetry/hymns, preformatted/code, inline emphasis, FONT/BR, broken emphasis.
- **Acceptance criteria:** Original words remain exact aside from presentation whitespace; no grammar/spelling/theological rewriting; ambiguous text review.
- **Risks and compatibility:** Preserve v1.0 list/table/converter behavior and biblical quotation text.
- **Definition of Done:** Meaningful expected Markdown comparisons pass.

## Milestone 36 — Author, date, and language metadata

- **Objective:** Add evidence-based metadata extraction and primary-language detection.
- **Requirements covered:** V1.1-008, V1.1-009, V1.1-012 (partial).
- **Dependencies:** Configuration profile author/date selectors and frontmatter models.
- **Existing components affected:** `PageTitleDetectionService` or dedicated metadata service, configuration resolver, provenance/frontmatter.
- **Expected files/components:** `MetadataExtractionModels/Service`, `LanguageDetectionService`, configurable language policy.
- **Implementation tasks:** Extract author/date/publication with provenance/confidence. Distinguish owner/quoted author/modification/publication. Preserve uncertain date text. Detect language from meaningful text with HTML lang as evidence only. Add opt-in English-only filtering and mixed-language handling.
- **Automated tests:** Structured metadata, OG, byline, WordPress, missing/conflicting metadata, quoted author, English/non-English/mixed/Greek-Hebrew-Aramaic.
- **Acceptance criteria:** Missing values are never inferred; reliable metadata is marked; uncertain/excluded pages report correctly.
- **Risks and compatibility:** Default extraction behavior remains unchanged; language filtering is opt-in.
- **Definition of Done:** Metadata and language evidence are accurate and included in reports/frontmatter as applicable.

## Milestone 37 — Image and asset resolution

- **Objective:** Resolve and validate images without downloading or modifying assets.
- **Requirements covered:** V1.1-007, V1.1-013 (partial), V1.1-015 (partial).
- **Dependencies:** Source HTML paths, Markdown converter, source/output safety.
- **Existing components affected:** `MarkdownConverter`, report/manifest models, configuration defaults.
- **Expected files/components:** Asset reference resolver, missing-image policy model, image report evidence.
- **Implementation tasks:** Resolve relative/absolute/local references, validate targets, preserve alt/captions, distinguish decorative/tracking assets, and implement configured missing-image policy.
- **Automated tests:** Relative/absolute/local/missing/malformed references, alt/caption, tracking pixel, configurable omit/preserve/placeholder.
- **Acceptance criteria:** Meaningful images remain represented; missing assets are reported; source assets are untouched.
- **Risks and compatibility:** Remote assets remain references only; no source copying.
- **Definition of Done:** Image fixtures and path-safety tests pass.

## Milestone 38 — Exact and near-duplicate detection

- **Objective:** Add deterministic exact and near-duplicate content indexing/reporting.
- **Requirements covered:** V1.1-010, V1.1-011, V1.1-015 (partial), V1.1-018 (partial).
- **Dependencies:** Selected normalized meaningful content and output/fingerprints.
- **Existing components affected:** `FingerprintHelper`, report/manifests, extraction command orchestration.
- **Expected files/components:** Canonical content normalizer, exact index, bounded near-similarity index, duplicate models.
- **Implementation tasks:** Fingerprint normalized meaningful Markdown/content. Compare exact groups, configurable near-duplicate thresholds, revisions/syndication candidates, and preserve provenance. Use bounded/incremental/indexed comparisons.
- **Automated tests:** Formatting-only exact; same boilerplate no duplicate; cross-site duplicate; near-duplicate; revised edition; threshold boundaries; rerun stability.
- **Acceptance criteria:** No merge/delete/overwrite; every member has source provenance; determinism and incremental behavior pass.
- **Risks and compatibility:** Avoid whole-collection memory and quadratic comparisons.
- **Definition of Done:** Large synthetic collection and duplicate fixtures pass within bounded resources.

## Milestone 39 — Frontmatter and Markdown output validation

- **Objective:** Validate generated YAML and Markdown before atomic accepted writes.
- **Requirements covered:** V1.1-012, V1.1-013, V1.1-015 (partial), V1.1-016 (partial).
- **Dependencies:** Frontmatter writer, Markdown converter, atomic writer, rerun planner.
- **Existing components affected:** `FrontmatterWriter`, `MarkdownConverter`, `AtomicOutputWriter`, reports/manifests.
- **Expected files/components:** YAML validation, Markdown structural validator, quality diagnostics/model.
- **Implementation tasks:** Escape and validate frontmatter against a YAML parser. Validate headings/lists/tables/links/images/raw HTML/active content/emphasis/empty or low-retention output. Block clearly invalid replacements while preserving existing output.
- **Automated tests:** Difficult titles/Unicode/control characters, duplicate keys, malformed Markdown, empty output, broken links/images/emphasis, valid unusual historical formatting, unsafe HTML.
- **Acceptance criteria:** Accepted output passes validation; invalid replacement leaves existing Markdown unchanged; validation appears in reports.
- **Risks and compatibility:** Validation must not reject valid historical formatting. v1.0 frontmatter remains readable.
- **Definition of Done:** Validation and atomic-preservation tests pass.

## Milestone 40 — Quality reporting and explain/dry-run integration

- **Objective:** Expose all v1.1 decisions consistently in machine and human reports.
- **Requirements covered:** V1.1-015, V1.1-001/002/003/004/007/008/009/010/011/013 (reporting aspects).
- **Dependencies:** Milestones 32–39 and existing reporting/explain/dry-run.
- **Existing components affected:** `ReportModels`, `ReportWriter`, `ExplainCommand`, `DryRunModels`, `Manifests`.
- **Expected files/components:** Extended page/collection schema, quality diagnostics, report serializers.
- **Implementation tasks:** Report classification, container/method/template/confidence, metadata/language, removed boilerplate, table/image/sanitization/duplicate/validation decisions and review reasons. Keep JSON/CSV/Markdown and collection/site consistency.
- **Automated tests:** Accepted/rejected/review/failed pages; JSON/CSV/Markdown fields; dry-run vs extract parity; reporting after failure.
- **Acceptance criteria:** Reports explain actual behavior and remain available on failure; no empty diagnostics when evidence exists.
- **Risks and compatibility:** Additive schema evolution only.
- **Definition of Done:** Cross-mode report tests pass.

## Milestone 41 — Manifest and rerun migration compatibility

- **Objective:** Extend v1.1 quality fields without weakening v1.0 safety.
- **Requirements covered:** V1.1-016, V1.1-012/015 (manifest aspects).
- **Dependencies:** Existing ownership, rerun, manifest, atomic-write, and frontmatter components.
- **Existing components affected:** `ManifestModels`, `ManifestBuilder`, `RerunPlanner`, `OutputOwnershipVerifier`, `FrontmatterWriter`.
- **Expected files/components:** Additive manifest v1.1 fields, migration detector, stale-quality status models.
- **Implementation tasks:** Read v1.0 manifests, add v1.1 fields without losing records, detect current-quality mismatch, preserve old output, protect human edits, and support missing sources.
- **Automated tests:** Existing v1.0 manifests, both/none/source/output changed, human edits, missing source/site, quality-rule change, corrupt/partial manifest.
- **Acceptance criteria:** No old output deleted or overwritten solely by v1.1 rules; reruns converge and ownership remains established.
- **Risks and compatibility:** Schema evolution must remain backward/forward safe.
- **Definition of Done:** Upgrade rerun fixtures pass and source/output fingerprints remain stable.

## Milestone 42 — Performance, caching, and interruption safety

- **Objective:** Bound resources and support incremental v1.1 processing.
- **Requirements covered:** V1.1-018.
- **Dependencies:** Stable template/duplicate/quality components.
- **Existing components affected:** Commands, discovery/extraction orchestration, cache helpers, logging/reporting.
- **Expected files/components:** Template/fingerprint caches, incremental page state, bounded concurrency/checkpoint metadata.
- **Implementation tasks:** Avoid repeated unchanged-file analysis, cache reusable data, bound duplicate and memory work, report progress, preserve partial work safely, and validate deterministic output after interruption.
- **Automated tests:** Large synthetic collection, unchanged rerun, cancellation, interruption/checkpoint, bounded memory/concurrency, deterministic results.
- **Acceptance criteria:** Incremental reruns avoid unnecessary work while preserving accuracy and partial completion.
- **Risks and compatibility:** No cache may bypass source/output fingerprint or ownership checks.
- **Definition of Done:** Synthetic scale tests and interruption tests pass.

## Milestone 43 — Comprehensive quality regressions

- **Objective:** Complete representative v1.1 fixture coverage before final integration.
- **Requirements covered:** V1.1-017 and all quality requirements through cross-fixture verification.
- **Dependencies:** Milestones 32–42.
- **Existing components affected:** Test project fixtures and directly affected services.
- **Expected files/components:** Shared representative historical HTML fixtures, expected Markdown/report assertions.
- **Implementation tasks:** Add IIS/custom errors, table, WordPress, FONT/BR, malformed HTML, image, script, metadata, language, duplicate, filename, YAML, human-edit, and rerun cases.
- **Automated tests:** Output comparisons, retained text checks, boilerplate removal checks, report assertions, rerun/atomicity checks.
- **Acceptance criteria:** Tests prove actual quality rather than mere file existence; no production archive modified.
- **Risks and compatibility:** Keep fixtures synthetic and maintainable.
- **Definition of Done:** Full relevant suite passes and all focused criteria have evidence.

## Milestone 44 — End-to-end integration and final acceptance

- **Objective:** Integrate v1.1 behavior through all CLI modes and verify release acceptance.
- **Requirements covered:** Cross-cutting V1.1-001 through V1.1-018.
- **Dependencies:** Milestones 32–43.
- **Existing components affected:** `ExtractCommand`, `AnalyzeCommand`, `DryRunCommand`, `ExplainCommand`, end-to-end orchestration.
- **Expected files/components:** Integration tests and directly related v1.1 documentation corrections.
- **Implementation tasks:** Verify analyze/dry-run/explain/extract behavior, report consistency, source safety, rerun migration, and quality decisions end to end.
- **Automated tests:** Full build/test suite, synthetic collection, mode snapshots, source hash verification, disposable output reruns.
- **Acceptance criteria:** Every v1.1 requirement has passing evidence; no source/archive/production Markdown modification; translation remains excluded.
- **Risks and compatibility:** Any full archive processing is a separate authorization and out of scope for normal implementation.
- **Definition of Done:** Release acceptance report and status record are complete.

## Dependency critical path

32 -> 33 -> 35 -> 39 -> 41 -> 44  
32 -> 34 -> 35 -> 39 -> 40 -> 44  
36 -> 39 -> 40 -> 41 -> 44  
37 -> 39 -> 40 -> 44  
38 -> 40 -> 42 -> 43 -> 44

Tables and boilerplate depend on conservative cleanup. Validation depends on text/structure and metadata/image/duplicate output. Reporting depends on all diagnostic providers. Rerun migration depends on validation and ownership. Performance follows stable fingerprint/index behavior.

## Compatibility and migration

- Keep v1.0 configuration and manifest fields valid.
- Add fields additively and version evolved records.
- Preserve default output, naming, rerun, and human-edit behavior.
- Treat language filtering and stricter quality policy as opt-in until explicitly enabled.
- Never perform destructive migration of existing outputs or archives.

## Testing strategy

Use synthetic HTML for unit and integration coverage. Use small read-only real samples only when necessary and only outside source/output write paths. Compare meaningful Markdown, not file existence. Verify source trees and existing production Markdown/manifests remain unchanged. Run targeted tests per milestone and the full suite at milestones 43–44.

## Requirement-to-milestone coverage matrix

| Requirement | Milestones | Dependencies | Completion verification | Existing functionality preserved | Unresolved decisions |
|---|---|---|---|---|---|
| V1.1-001 Error-page detection | 32, 40, 43, 44 | Error classifier, template/candidate evidence | Synthetic 404/403/500/IIS/Apache/Nginx/custom/placeholder/redirect/empty and legitimate 404-discussion tests; report evidence; source hash unchanged | Existing v1.0 classification, source safety, review routing | Error-threshold calibration for custom pages |
| V1.1-002 Table classification | 33, 40, 43, 44 | Cleanup, Markdown table converter | Output comparisons for data/layout/navigation/nested/complex/mixed tables; retained-table/report assertions | Simple-table conversion and v1.0 text preservation | HTML retention policy for complex mixed tables |
| V1.1-003 Boilerplate identification | 34, 40, 43, 44 | Template discovery, boilerplate service | Synthetic repeated-chrome and repeated-article fixtures; no protected-link/text loss | Conservative v1.0 chrome removal and selected-content protection | Template and recurrence thresholds need tune through fixtures |
| V1.1-004 Active-content sanitization | 32, 39, 43, 44 | HTML parser and cleanup | Script/event/URL/widget/tracking tests; safe-link and visible-text assertions | Existing script/style removal and source preservation | Dynamic-widget fallback representation |
| V1.1-005 Text normalization | 35, 39, 43, 44 | Text utilities, cleanup | Expected-text comparisons for wraps, paragraphs, entities, whitespace, emphasis | V1.0 wording fidelity and preformatted handling | Ambiguity threshold for paragraph joins |
| V1.1-006 Structure reconstruction | 33, 35, 39, 43, 44 | Cleanup, Markdown converter | Structural Markdown comparisons for headings/lists/quotes/outlines/preformatted historical markup | Existing supported element conversion | Historical tag-to-structure confidence policy |
| V1.1-007 Images/assets | 37, 39, 40, 43, 44 | Source-relative paths and converter | Relative/absolute/local/missing/malformed/alt/caption/tracking fixture assertions | Existing image reference preservation and no asset copying | Final placeholder syntax for missing images |
| V1.1-008 Author/date metadata | 36, 39, 40, 43, 44 | Profile selectors, frontmatter models | Metadata/conflict/missing/quoted-author/WordPress fixture assertions; provenance/confidence output | Existing title/frontmatter/source provenance | Date normalization format while preserving original text |
| V1.1-009 Language detection/filtering | 36, 40, 43, 44 | Meaningful-content extraction | English/non-English/mixed/Greek/Hebrew/Aramaic fixtures; report/manifest/opt-in filter assertions | Default v1.0 compatibility and no translation | Local deterministic library/heuristic choice |
| V1.1-010 Exact duplicates | 38, 40, 42, 43, 44 | Normalized content and fingerprint helpers | Exact-formatting, boilerplate-exclusion, cross-site, rerun, provenance assertions | Existing source fingerprints and no-delete rerun behavior | Canonical fingerprint fields and cache format |
| V1.1-011 Near duplicates | 38, 40, 42, 43, 44 | Exact index and normalized content | Threshold, syndication, revision, score, scale, and rerun assertions | Documents remain separate; no merge/delete | Default threshold and candidate limit |
| V1.1-012 Frontmatter validation | 36, 39, 41, 43, 44 | Frontmatter writer, YAML parser | Difficult title/Unicode/control/quote/colon tests; no duplicate/malformed keys; v1.0 manifest compatibility | Required v1.0 frontmatter fields | YAML library validation output schema |
| V1.1-013 Markdown validation | 39, 40, 41, 43, 44 | Converter and atomic writer | Invalid/empty/low-retention/unsafe/broken syntax tests; existing output remains unchanged | Atomic writes and human-edit protection | Configurable quality error threshold |
| V1.1-014 Content fidelity | 33, 34, 35, 37, 43, 44 | Cleanup, converter, reports | Text-preservation/quotation/footnote/copyright/link/image fixtures and source hashes | v1.0 preservation priority | No implementation conflict identified |
| V1.1-015 Quality reporting | 32, 33, 34, 36, 37, 38, 39, 40, 43, 44 | Diagnostic providers and report writers | JSON/CSV/Markdown fields, mode parity, failure reporting, review reason assertions | Existing per-site and collection reports | CSV field stability for additive schema |
| V1.1-016 Rerun/manifest compatibility | 39, 41, 42, 43, 44 | Existing ownership/rerun/manifest logic | v1.0 manifest, changed output/source, human-edit, missing source, quality-mismatch rerun tests | All v1.0 rerun and atomic ownership behavior | Manifest v1.1 version number and evolution policy |
| V1.1-017 Quality regression tests | 43, 44 | All v1.1 implementation milestones | Representative fixture suite; meaningful output/report assertions; production archive untouched | Existing 500-test baseline | No implementation conflict identified |
| V1.1-018 Performance safety | 38, 42, 43, 44 | Incremental fingerprints/caches/concurrency | Large synthetic collection, cancellation/interruption, cache, rerun determinism, bounded-memory assertions | Existing bounded processing and partial-work safety | Cache persistence/location and invalidation policy |

## Critical unresolved architectural questions

1. Which local deterministic library is preferred for language identification, and what confidence threshold is appropriate?
2. What is the default near-duplicate similarity threshold, and how will candidate limits scale across the collection?
3. Which exact HTML fragment set is permitted in the Markdown fallback for complex tables?
4. What placeholder syntax is safest and most useful for missing images under Markdown application policies?
5. Which additive manifest version and quality-status fields should be introduced while preserving v1.0 parsers?

These questions do not block planning or synthetic milestone implementation. They must be resolved by configuration defaults or explicit milestone tests before milestone acceptance.

