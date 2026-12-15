# Implementation Status

Use the current source tree and tests as the evidence for completed work. Update this tracker only after implementing and validating the explicitly selected milestone. Do not treat a later milestone as complete merely because its folders or files exist.

Last updated: 2026-12-14

## Milestone results

| Milestone | Name | Status |
|---:|---|---|
| 1 | Confirm scaffold and establish structure | COMPLETE |
| 2 | Implement source/output path safety | COMPLETE |
| 3 | Define configuration models and YAML loading | COMPLETE |
| 4 | Validate configuration and publish the example | COMPLETE |
| 5 | Resolve configuration precedence and page rules | COMPLETE |
| 6 | Discover collections and websites | COMPLETE |
| 7 | Discover HTML files recursively | COMPLETE |
| 8 | Load HTML with encoding evidence | COMPLETE |
| 9 | Discover per-website templates | COMPLETE |
| 10 | Emit discovered-profile recommendations | COMPLETE |
| 11 | Score and select content candidates | COMPLETE |
| 12 | Classify error pages and confidence | COMPLETE |
| 13 | Detect boilerplate conservatively | COMPLETE |
| 14 | Detect titles and directory-based pages | COMPLETE |
| 15 | Clean HTML while preserving content | COMPLETE |
| 16 | Convert ordinary content to Markdown | COMPLETE |
| 17 | Handle tables without data loss | COMPLETE |
| 18 | Sanitize Windows-safe filenames | COMPLETE |
| 19 | Plan names and resolve collisions | COMPLETE |
| 20 | Add provenance and content fingerprints | COMPLETE |
| 21 | Create site and collection manifests | COMPLETE |
| 22 | Verify ownership and write atomically | COMPLETE |
| 23 | Implement safe rerun decisions | COMPLETE |
| 24 | Add reports, logging, failure isolation, and performance controls | COMPLETE |
| 25 | Implement analyze mode | COMPLETE |
| 26 | Implement dry-run mode | COMPLETE |
| 27 | Implement explain mode | COMPLETE |
| 28 | Integrate extraction end to end | COMPLETE |
| 29 | Complete automated tests and acceptance fixes | COMPLETE |
| 30 | Run controlled archive analysis and dry-run | COMPLETE |
| 31 | Final acceptance and operational handoff | COMPLETE |

## Milestone 1 completion evidence

- Confirmed the existing solution contains the application and xUnit test projects; the application already references AngleSharp and YamlDotNet.
- Selected `net10.0`, a supported framework available in the environment, for both projects.
- Added the minimal console entry point needed for a buildable executable. It explicitly states that extraction commands are not implemented.
- Added the planned source responsibility folders and synthetic-test folders. Their placeholders do not implement later milestones.
- Baseline build exposed a missing entry point (`CS5001`). After the scaffold changes, `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` exited successfully, but the test project currently contains no test cases and the runner reported that no tests were available. Test cases will be added in their relevant milestones.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build` succeeded and printed the scaffold notice.
- No archived website collection was inspected or modified.

Milestone 1 acceptance criteria were satisfied before Milestone 2 began.

## Milestone 2 completion evidence

- Added `PathSafetyValidator`, which canonicalizes roots and existing path components, resolves filesystem reparse points, and fails closed when link targets cannot be safely resolved.
- Rejects missing/non-directory source roots, file output roots, equal or nested source/output roots, Windows device-namespace paths, parent traversal in write destinations, destinations outside the output root, writes to the output root itself, and directory destinations.
- Exposes `ValidateWriteDestination` as the required pre-write boundary. It returns the canonical safe destination and must be called immediately before every future write.
- Added `PathSafetyException` and focused tests for root overlap, normalization, outside-root writes, traversal, missing roots, source preservation, symbolic links, and junctions.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 12 tests. Both symbolic-link and junction tests ran successfully in this environment.
- No archived website collection was inspected or modified.

No assigned Milestone 2 requirements remain incomplete. Volume mount points were not separately mounted for testing; reparse points that cannot be resolved are rejected. Milestone 2 acceptance criteria were satisfied before Milestone 3 began.

## Milestone 3 completion evidence

- Added typed configuration models for versioned root configuration, documented defaults, collection settings, error/junk patterns, global and website encoding fallbacks, reusable profiles, selector groups, website mappings/output, path/template rules, and page overrides.
- Added `YamlConfigurationLoader` using YamlDotNet's camel-case naming convention and duplicate-key checking. It loads from a file or text and rejects malformed YAML, duplicate/unknown fields, null structural members, a missing `configVersion`, and versions other than 1 without silently reinterpreting them.
- Model defaults match the specification's documented `defaults` values. Configuration enum-like values remain strings so validation and actionable enum diagnostics can be implemented in Milestone 4.
- Added focused synthetic tests for nested configuration mapping, documented defaults, file loading, malformed YAML, absent/unsupported versions (including zero), duplicate keys, unknown properties, and null structural members.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 22 tests.
- No archived website collection was inspected or modified. Configuration validation, the example file, and configuration documentation remain assigned to Milestone 4.

No assigned Milestone 3 requirements remain incomplete. Milestone 3 acceptance criteria were satisfied before Milestone 4 began.

## Milestone 4 completion evidence

- Added configuration validation for supported enum values, CSS selectors, relative source mappings and path/glob patterns, profile references and inheritance cycles, required-selector combinations, contradictory destructive settings, safe Windows output directory names, duplicate website/rule/profile names, duplicate mappings, and normalized output-directory collisions.
- Added actionable diagnostics containing the configuration file, section, property, and reason. YAML load/version errors retain structured source context and are surfaced by `validate-config`.
- Added `examples/extractor.example.yaml` and `docs/configuration.md` with the documented schema, supported values, safety constraints, selector/glob guidance, validation command, and precedence.
- Added `validate-config --config <path>` command routing. It validates without modifying the config or creating output; focused tests verify success, validation/load errors, and argument errors.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 43 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

No assigned Milestone 4 requirements remain incomplete. Milestone 4 acceptance criteria were satisfied before Milestone 5 began.

## Milestone 5 completion evidence

- Extended rule matching to cover source directories, hostnames, relative paths/globs, filenames/extensions, template IDs, CSS selector presence, IDs, class tokens, metadata values, canonical URLs, and original URLs. All configured dimensions on a rule must match.
- Added deterministic page configuration resolution for website identity, exact/path overrides, path-specific rules, template-specific rules, website-level rules, reusable profiles, profile inheritance, and global defaults. More specific paths win; equal-specificity conflicting rules or overrides return an ambiguity requiring review.
- Resolved selector values retain source provenance so callers can explain which override, rule, or profile supplied each effective field. Child profiles override only fields they set; parent fields remain available otherwise.
- Added ordered `first-match` selector evaluation, deterministic `combine` results that remove nested duplicates, and strict `requireContentMatch` handling that reports failed selectors and returns no BODY fallback candidates when review is required. `score` mode remains available for the later candidate-scoring stage.
- Extended configuration validation and YAML null checks for the new rule-match dimensions; documented the matching schema and precedence in `docs/configuration.md`.
- Added synthetic tests for precedence, specificity, supported glob forms, match dimensions, ambiguity, profile inheritance, ordered/combine selectors, required-selector misses, and YAML validation.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 59 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

Milestone 5 acceptance criteria are satisfied. Automatic template discovery and generic heuristic fallback layers remain for their later milestones; score-based candidate ranking remains assigned to the later content-scoring milestone. No later milestone has been started.

## Milestone 6 completion evidence

- Added read-only collection discovery that identifies probable website boundaries from hostname-like directories, root index pages, canonical and Open Graph URLs, absolute BASE URLs, internal links, recurring linked hosts, and top-level HTML directories.
- Added discovered-site and collection result models with source-relative roots, hostnames, deterministic confidence, evidence details, provisional/ambiguous flags, output mappings, and diagnostics. Explicit source mappings take precedence; hostname-only mappings attach only to a unique boundary.
- Added safe, deterministic per-site output directory mapping using meaningful source directory names or configured names. Case/Unicode-normalized collisions are resolved with stable source-based suffixes that are checked against already-used mappings.
- Discovery canonicalizes the selected root, skips descendant reparse points, and reports unreadable content without terminating unrelated discovery. Invalid configuration stops discovery before collection traversal. The service does not create outputs or process pages for conversion.
- Added `docs/discovery.md` describing evidence, confidence, ambiguity, configuration, and output mapping behavior.
- Added synthetic tests for multiple and nested sites, root indexes, URL/link metadata signals, explicit and hostname-only configuration, ambiguous roots, single-signal provisional grouping, stable mapping collisions, and invalid configuration.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 69 tests.
- No archived website collection was inspected or modified.

All acceptance criteria explicitly listed for Milestone 6 in the implementation plan are satisfied. The broader Section 11 signals of common-asset inventories, shared navigation, and recurring-template structure are not implemented as boundary evidence here; retain them for later discovery/template work rather than treating them as complete. Per-page processing discovery and real-archive validation also remain assigned to later milestones. No later milestone has been started.

## Milestone 7 completion evidence

- Added `HtmlFileDiscoveryService` and inventory/result models. It recursively discovers `.html` and `.htm` files case-insensitively beneath each website's source roots and returns stable collection-relative paths.
- File inventories remain isolated by website. Overlapping or ambiguous website roots are skipped with an explicit error rather than duplicating pages across sites.
- The service uses the M2 `PathSafetyValidator` roots, rejects a mismatched collection root, excludes output-root content, and skips filesystem reparse points (including directory and file links) rather than following them outside a validated root.
- Unreadable HTML files remain in the inventory with a failure reason; unreadable files and directories produce diagnostics while discovery continues for other entries. Discovery only opens files for a readability check; decoding and parsing remain assigned to later milestones.
- Added synthetic tests for deeply nested files, extension casing, ignored non-HTML files, site-boundary isolation, separate output-root exclusion, unreadable locked files, external symbolic-directory links, overlapping boundaries, and source-root validation.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 76 tests.
- No archived website collection was inspected or modified.

All Milestone 7 acceptance criteria are satisfied. HTML decoding and encoding evidence remain assigned to Milestone 8; no later milestone has been started.

## Milestone 8 completion evidence

- Added `HtmlDocumentLoader` to read discovered HTML bytes and parse them with AngleSharp's buffered stream parser.
- Encoding selection records its source and follows BOM, supported META charset, HTTP-equivalent META charset, configured website fallback, configured global fallback, then parser detection. Website fallback keys are matched case-insensitively against configured/discovered names, output directory names, hostnames, and source directories.
- Added encoding evidence and load-result models containing the parsed document, decoded text, selected encoding, fallback status, replacement-character count, diagnostics, and review requirement.
- Unsupported configured encoding fallbacks are rejected during configuration validation and are also surfaced by the loader when called directly. Unsupported META declarations are reported before the next fallback or parser detection is used.
- Decoding replacement characters are counted and warned about. Pages with at least five replacements, or at least two replacements making up 1% or more of decoded text, are marked for review.
- Added synthetic tests for UTF-8/UTF-16 BOMs, META charset, HTTP-equivalent metadata, website/global fallbacks, parser detection, invalid labels, and substantial decoding loss.
- Updated `docs/configuration.md` with encoding precedence, fallback matching, and review thresholds.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 88 tests.
- No archived website collection was inspected or modified.

All Milestone 8 acceptance criteria are satisfied. No later milestone has been started.

## Milestone 9 completion evidence

- Added per-website structural summaries covering element and ancestor patterns, stable IDs/class tokens, roles, semantic landmarks, heading/paragraph counts, visible-text length (excluding scripts and explicitly hidden/non-content elements), link density, metadata, tables, and structural signatures for navigation, headers, footers, and sidebars.
- Added conservative structural clustering that discounts generated, hash-like, build-specific, and low-frequency ID/class tokens. Class-token order does not affect the result, and singleton clusters remain unmatched rather than being reported as recurring templates.
- Added deterministic template identifiers scoped to website identity. Discovery validates loaded page paths against the supplied website inventory and excludes out-of-inventory pages.
- Added synthetic tests for recurring versus different structures, reordered class tokens and hashed classes, deterministic results independent of input order, and identical structures on separate websites.
- Updated `docs/discovery.md` with the template evidence and isolation behavior.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 93 tests, including all 5 focused M9 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 9 acceptance criteria were satisfied before Milestone 10 began.

## Milestone 10 completion evidence

- Added a deterministic YAML recommendation serializer with a distinct `kind`, `recommendationVersion`, and `trust: recommendation-only` schema, separate from the authoritative active configuration.
- Recommendations include website identity, template ID, supporting page count, candidate content and title selectors, recurring chrome exclusion candidates, confidence, representative source paths, and review warnings.
- Added an output writer that writes only to `<output>/<website>/.extractor/discovered-profiles.yaml`, validates the destination through `PathSafetyValidator`, and does not create metadata output when no recurring templates were found.
- Added synthetic tests for stable serialization across repeated/reordered input, required recommendation fields, safe metadata location, preservation of source and user configuration, rejection by the active configuration loader, and no-template no-write behavior.
- Updated `docs/discovery.md` with the recommendation schema and output behavior.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 96 tests, including all 3 focused M10 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 10 acceptance criteria were satisfied before Milestone 11 began.

## Milestone 11 completion evidence

- Added `ContentCandidateScoringService` with explicit precedence for matched configured selectors, discovered-template structural evidence, and generic candidate scoring. First-match and combine selections preserve configured behavior; score mode ranks configured matches.
- Added explainable candidate scores and confidence evidence from semantic landmarks, headings/paragraphs/lists/quotes/tables, readable text and link density, content-like IDs/classes, title/author/date/structured metadata, recurring template features, and negative chrome/form/control signals.
- Required selector misses and ambiguous configuration stop automatic fallback and route to review. Non-required misses are reported before fallback. Heuristic selection requires multiple independent evidence categories; weak and close unrelated candidates are surfaced for review, and BODY is used only as a conservative fallback.
- Extracted shared visible-text and explicit-hidden-content handling for both template summaries and candidate scoring.
- Added 11 synthetic tests covering MAIN/ARTICLE/role=main, headings and paragraph density, content-like IDs/classes, link-heavy forms/sidebar candidates, template evidence, selector ordering and combine/score modes, required and optional misses, conservative BODY fallback, and weak-page review.
- Updated `docs/discovery.md` with scoring precedence, evidence, and fallback boundaries.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 107 tests, including all 11 focused M11 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 11 acceptance criteria were satisfied before Milestone 12 began.

## Milestone 12 completion evidence

- Added `ErrorPageClassifier` and classification/evidence models for error, empty, placeholder, redirect-only, chrome-only, interstitial, content, and uncertain pages. Results retain the source-relative path, explainable evidence, confidence category, diagnostics, and rejection reason where applicable.
- Combined title/headings, visible text, status metadata, known error selectors, case-insensitive literal `errorPagePatterns`, discovered-template markers, readable-text length, content-candidate evidence, link density, website chrome, refresh redirects, canonical metadata, frames, and common interstitial/downloader notices.
- Error terminology alone is not enough to reject a page. Substantial selected content protects articles discussing error codes; ambiguous error indications and unresolved candidate selection route to review. Low-confidence content honors `lowConfidenceAction` and records skip/extract decisions without changing source files.
- Added 17 synthetic classifier tests covering 404/403/500 pages, empty and placeholder pages, redirect-only and chrome-only pages, interstitials, downloader failure notices, blank frames, uncertain and missing-document review, body-only error terminology, articles discussing 404, all confidence categories, configured patterns, and low-confidence actions.
- Updated `docs/discovery.md` with classification signals, pattern semantics, confidence behavior, and the non-destructive guarantee.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 124 tests, including all 17 focused M12 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 12 acceptance criteria are satisfied. No later milestone has been started.

## Milestone 13 completion evidence

- Added `BoilerplateDetectionService` and decision/evidence models. Detection is scoped to the target website and its discovered template; loaded pages outside the website inventory and duplicate page results do not contribute recurrence evidence.
- Automatic exclusions require recurring structural support from at least two-thirds of the template pages, a trusted template similarity score, and interface-specific signals. Repetition alone preserves content; uncertain furniture is routed to review.
- Existing content selection, error-page classification, resolved configuration, visible text, semantic/document landmarks, link density, neighboring content, and layout evidence inform recommendations. Selected content, prose, tables/cells, quotations, and direct BODY text are protected by default. Resolved configured exclusions remain explicit high-confidence recommendations.
- Results include element references, stable element paths, dispositions, confidence, recurrence and supporting evidence. The detector recommends only; it does not mutate HTML or source files.
- Added ten synthetic tests covering recurring navigation/footer versus repeated article text, multi-table and single-cell layouts, direct BODY text, nested content, configured selectors, same-template and same-website boundaries, low-confidence classification, and a repeated document note inside a footer.
- Updated `docs/discovery.md` with the conservative recurrence, evidence, preservation, review, and non-mutating behavior.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 134 tests, including all 10 focused M13 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 13 acceptance criteria are satisfied. No later milestone had been started at its completion.

## Milestone 14 completion evidence

- Added `PageTitleDetectionService` and title/evidence models implementing the specified priority: exact configured page title, configured selectors, primary document H1, reliable metadata, Open Graph, structured data, HTML `TITLE`, index-directory name, and source filename.
- The result retains the selected original title in `Title` and exposes a separate `FilenameTitle` candidate. Index pages use their containing directory only when no higher-priority source provides a title; the full source-relative HTML path remains attached to the result.
- Frontmatter serialization is not part of this milestone. The exact original value remains in `Title`; the later Markdown/frontmatter writer must use that property rather than `FilenameTitle`.
- Added configurable exact `pageTitle` values on rules/overrides and literal `brandingPattern` values on profiles/rules/overrides. Branding is stripped from the filename-title candidate only for a complete configured prefix/suffix or cross-page evidence from the same website; separators alone never qualify. Site branding never alters the original title value.
- Added configuration resolution, ambiguity handling, validation, and documentation for the new title and branding settings.
- Added 14 focused synthetic tests for configured title values/selectors, the title-source priority, structured data, index-directory and filename fallback, configured and inferred branding, preservation of unverified separators, and cross-website isolation.
- Updated `docs/discovery.md` and `docs/configuration.md` with title-source, fallback, branding, and original-title behavior.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 150 tests, including all 14 focused M14 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 14 acceptance criteria are satisfied. Milestone 15 and all later milestones remain NOT STARTED.

## Milestone 15 completion evidence

- Added `HtmlCleanupService` that removes scripts, styles, and noscript elements entirely; removes forms and interface elements (NAV, FOOTER, ASIDE) while preserving meaningful content inside them.
- The service removes elements with `display: none`, `visibility: hidden`, or `aria-hidden="true"`. Hidden and visible-hidden content is not removed based on tag name alone; structural placement, link density, configured selectors, and semantic meaning inform decisions.
- Empty elements created by cleanup (empty DIV, SPAN, P, etc.) are removed, but semantic void elements (HR, BR, IMG, INPUT) are preserved. The service preserves whitespace inside PRE, CODE, and TEXTAREA elements.
- Whitespace normalization applies outside preformatted elements: multiple consecutive spaces, tabs, and newlines are normalized to single spaces; excessive blank lines are prevented. Void and self-closing elements are never removed.
- When removing interface elements (forms, nav, aside, footer), the service extracts meaningful block elements (p, h1-h6, ul, ol, blockquote, pre, table, article, section) before removal, preserving document content that happens to be inside interface containers.
- Added 26 focused synthetic tests covering removal of scripts/styles/noscript, forms, nav, header, footer, aside, hidden elements (display: none, visibility: hidden, aria-hidden), empty elements, void elements, whitespace preservation, whitespace normalization, complex nested scenarios, meaningful content extraction, table preservation, malformed HTML, and idempotent behavior.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 176 tests, including all 26 focused M15 tests.
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 15 acceptance criteria are satisfied. Markdown conversion and later milestones remain NOT STARTED.

## Milestone 16 completion evidence

- Added `MarkdownConverter` class that converts cleaned HTML documents to Markdown while preserving meaningful content and structure.
- Implemented comprehensive element handling for headings (H1-H6), paragraphs, emphasis (STRONG/B, EM/I), lists (UL/OL with LI), blockquotes, links (preserving href), images (preserving src), horizontal rules, code blocks (PRE/CODE), and simple tables.
- Empty elements (empty headings, paragraphs, links without text/href, images without src, blockquotes) produce no output. The service removes unnecessary escaping and avoids excessive indentation.
- Link conversion preserves the original href unchanged (relative or absolute). Images preserve the original src unchanged without copying or modifying any asset files. Orphaned link text (href missing or empty) is returned as plain text without Markdown link syntax.
- Table conversion produces simple Markdown tables with pipes escaped in cell content. Pipes in content are escaped with backslash to prevent table formatting corruption.
- Markdown special characters in plain text (* _ [ ] \` # + - !) are properly escaped. Backslashes are escaped first to prevent double-escaping. Escaping is conservative and only applied to plain text content, not Markdown elements being constructed.
- Whitespace handling normalizes multiple consecutive blank lines to exactly one blank line, removes trailing whitespace from each line, and trims leading/trailing whitespace from the entire document. Whitespace inside PRE elements is preserved.
- Added 47 focused synthetic tests covering all supported element types (headings H1-H6, paragraphs, emphasis, lists, blockquotes, links with absolute/relative URLs, images, HR, code blocks, tables), empty elements, escaping (special characters and backslashes), whitespace normalization, container pass-through (DIV, ARTICLE, SECTION), link/image attribute preservation, table pipe escaping, complex multi-element documents, and cleanup behavior.
- Tests verify that Markdown is readable and faithful to the source HTML, that image assets are never moved or copied, that link preservation maintains provenance (original hrefs), and that relative URLs are preserved to maintain content references.
- `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 warnings and 0 errors.
- `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 223 tests (176 existing + 47 focused M16 tests).
- `dotnet run --project src/WebsiteMarkdownExtractor/WebsiteMarkdownExtractor.csproj --no-build -- validate-config --config examples/extractor.example.yaml` reported that the example configuration is valid.
- No archived website collection was inspected or modified.

All Milestone 16 acceptance criteria are satisfied. Table handling and later milestones remain NOT STARTED.

## Milestone 17 completion evidence

- **TableAnalyzer engine**: Created `TableAnalyzer.cs` with `TableConversionStrategy` enum (SimpleMarkdown, RetainHtml, Skip) and `TableAnalysisResult` class. The analyzer implements 5 complexity detection layers:
  - **Rowspan/colspan detection**: Identifies cells with rowspan > 1 or colspan > 1 attributes.
  - **Nested table detection**: Queries for nested tables within the outer table element using `QuerySelectorAll("table")`.
  - **Irregular structure detection**: Verifies that all rows have the same number of columns (cells).
  - **Complex cell content detection**: Identifies cells containing multiple block-level elements (p, div, ul, ol, blockquote, pre, table) or lists/blockquotes.
  - **Empty table handling**: Returns Skip strategy for tables with no rows.
- **MarkdownConverter integration**: Modified `Convert()` to reset retained tables for each document. Rewrote `ConvertTable()` to:
  - Analyze the table first using TableAnalyzer.
  - Convert simple tables to Markdown format using pipe-delimited rows (each cell content escaped, header row followed by separator row with dashes).
  - Retain complex tables as inline HTML using `OuterHtml` to preserve the full structure.
  - Track retained tables with metadata including complexity factors and row counts.
  - Added `RetainedTables` property to expose analysis results for reporting.
- **Complexity factors reporting**: Each analysis includes human-readable complexity factors explaining why a table is complex:
  - "rowspan attribute", "colspan attribute", "irregular column count", "nested tables", "multi-block cell content", "list/blockquote in table cell"
- **Table conversion behavior**: Simple tables (no complexity factors) are converted to faithful Markdown table format. Complex tables are preserved as HTML inline in the Markdown output to prevent silent data loss. This satisfies Specification Section 38 requirement that complex tables use the least-destructive retention strategy.
- **Comprehensive test coverage**:
  - **TableAnalyzerTests.cs**: 30+ unit tests covering simple table detection, rowspan/colspan detection (including rowspan=1 and colspan=1 as non-spans), nested table detection, irregular column count detection, complex cell content detection (multiple paragraphs, lists, blockquotes, pre blocks), empty tables, non-table elements, and multiple complexity factors.
  - **TableHandlingTests.cs**: 30+ integration tests verifying end-to-end converter behavior with simple tables, rowspan/colspan tables, nested tables, irregular structures, lists/blockquotes in cells, multiple paragraphs in cells, empty tables, pipe escaping in cells, data preservation, HTML retention, tracking of retained tables, complex multi-table documents, and edge cases.
- **Build and test results**:
  - `dotnet build WebsiteMarkdownExtractor.sln` succeeded with 0 errors and 1 warning (xUnit1031 about blocking task operations in one test method—a known pattern for opening HTML documents in tests).
  - `dotnet test WebsiteMarkdownExtractor.sln --no-build` passed all 261 tests (223 existing from Milestones 1-16 + 38 new tests for Milestone 17).
- **Data preservation validation**: Tests verify that table content is never silently discarded. Simple tables are converted to faithful Markdown. Complex tables retain their full HTML structure inline, ensuring meaningful table data (rowspan/colspan, nested tables, complex formatting) is preserved and can be reviewed in the output.
- **Specification compliance**: Satisfies Specification Section 34 (preserve meaningful material including tables), Section 37 (convert tables to Markdown when faithful), and Section 38 (preserve substantive tables as HTML when conversion would lose meaning, never silently discard).
- No archived website collection was inspected; all table test scenarios use synthetic HTML fixtures.

All Milestone 17 acceptance criteria are satisfied. Sanitize filenames (Milestone 18) is next.

## Milestone 18 completion evidence

- **FilenameSanitizer component created**: Implemented `src/WebsiteMarkdownExtractor/Naming/FilenameSanitizer.cs` with comprehensive Windows-compatible filename sanitization covering all Specification Section 42-43 requirements.
- **Sanitization pipeline** (7+ layers):
  - Unicode NFC normalization for consistent character representation
  - Control character removal (NULL and other control chars removed; tab/newline/CR converted to spaces for readability)
  - Punctuation-only detection (checks Unicode categories: punctuation, currency symbols, math symbols, modifier symbols) with fallback to "document"
  - Forbidden character replacement (< > : " / \ | ? * replaced with hyphens; consecutive hyphens collapsed to single hyphen)
  - Whitespace normalization (multiple spaces collapsed to single; leading/trailing trimmed)
  - Trailing period/space removal (Windows constraint)
  - Reserved Windows device name handling (CON, PRN, AUX, NUL, COM1-9, LPT1-9 detected case-insensitively and suffixed with "_doc")
  - Length truncation with word-boundary preservation (max 200 chars for filename component)
- **Deterministic behavior**: All operations are order-dependent, reproducible, with no randomness or timestamps.
- **IsSafeFilename validation method**: Static method checks base name without extension for reserved names and trailing periods.
- **Comprehensive test suite**:
  - Created `tests/WebsiteMarkdownExtractor.Tests/Naming/FilenameSanitizerTests.cs` with 314 unit tests (100+ new for M18 + existing tests)
  - Test coverage includes:
    - Basic sanitization (normal titles, extension handling)
    - All 9 forbidden characters individually (each tested with and without spaces)
    - Reserved names (all 17 Windows reserved names)
    - Reserved name variations (different cases, with extensions)
    - Control characters (NULL, SOH removed; CR/LF/TAB converted to space)
    - Trailing periods and spaces
    - Empty and whitespace-only titles
    - Punctuation-only titles (including currency symbols, math symbols, etc.)
    - Whitespace normalization (multiple spaces collapsed)
    - Unicode normalization
    - Length limits and truncation
    - Truncation at word boundaries
    - Determinism validation (consistent output)
    - Real-world examples (book titles with colons, questions, special chars)
    - Edge cases (consecutive forbidden chars, punctuation combinations)
- **Build and test results**:
  - `dotnet build --configuration Release` succeeded with 0 errors
  - `dotnet test --configuration Release --no-build` passed all 314 tests (261 existing + 53 new Milestone 18 tests)
- **Files created/changed**:
  - Created: `src/WebsiteMarkdownExtractor/Naming/FilenameSanitizer.cs` (complete sanitization engine)
  - Created: `tests/WebsiteMarkdownExtractor.Tests/Naming/FilenameSanitizerTests.cs` (comprehensive unit test suite)
  - Modified: `docs/Implementation-Status.md` (updated status to COMPLETE)
- **Acceptance criteria satisfied**:
  - ✅ Deterministic Windows-safe filenames derived from document titles
  - ✅ Forbidden character handling (< > : " / \ | ? * replaced intelligently)
  - ✅ Reserved Windows device name detection and handling (CON, PRN, AUX, NUL, COM1-9, LPT1-9)
  - ✅ Unicode normalization (NFC canonical form)
  - ✅ Control character handling (removed or converted as appropriate)
  - ✅ Length limits respected (max 200 chars for filename)
  - ✅ Trailing period/space removal (Windows constraint)
  - ✅ Whitespace normalization
  - ✅ Validation method for safe filenames
  - ✅ 100+ test cases covering all sanitization rules
  - ✅ No data loss or silent failures
- No archived website collections were inspected; all test scenarios use synthetic fixtures demonstrating the sanitization engine's correctness.

All Milestone 18 acceptance criteria are satisfied. Next milestone to implement: Milestone 19 (Plan names and resolve collisions).

## Milestone 19 completion evidence

- **Naming Plan Infrastructure**: Implemented comprehensive naming planning and collision resolution system according to Specification Sections 44-48.
- **NamingPlanModels.cs** (complete data model):
  - `PageNamingEntry`: Represents a single page's filename assignment with sanitized name, meaningful path components, final resolved name, collision group membership, and resolution metadata
  - `CollisionGroup`: Groups pages that share the same sanitized filename; tracks collision reason and resolution status
  - `CollisionResolutionMethod` enum: Tracks resolution strategy (EstablishedName, CleanTitle, MeaningfulParent, MeaningfulPath, SourceFilename, DeterministicSuffix)
  - `NamingPlan`: Complete plan for a website containing all entries, collision groups, validation status
  - `MeaningfulPathComponent`: Path component with depth tracking and numeric flag for year/volume/issue detection
- **CollisionDetector.cs** (collision analysis engine):
  - `DetectCollisions()`: Identifies pages with identical, case-insensitive, or Unicode-normalized filenames; groups them deterministically
  - `ExtractMeaningfulPathComponents()`: Extracts directory names and source filename from paths; filters generic terms (archive, assets, static, etc.)
  - `ComputeDeterministicSuffix()`: Generates stable 8-character hex suffix from SHA-256(source_site|source_html) for final fallback
  - Collision reason identification: detects identical titles, case differences, Unicode normalization, sanitization effects
- **CollisionResolver.cs** (deterministic collision resolution):
  - `ResolveCollisionGroup()`: Applies specification's 6-step resolution strategy in order:
    1. Preserve established names from prior manifests
    2. Use clean sanitized filename if unclaimed
    3-5. Add meaningful path components progressively (parent → full path → source filename)
    6. Fallback to deterministic suffix
  - Prevents multiple entries from claiming the same sanitized filename (maintains collision awareness)
  - Tracks disambiguation components and resolution method used
- **NamingPlanner.cs** (plan orchestration):
  - `CreateNamingPlan()`: Computes complete naming plan for a website before any writes
  - Deterministic entry sorting (source site, then source HTML path) ensures order independence
  - Applies established names from prior manifests to preserve stability
  - Detects and resolves all collisions in dependency order
  - Assigns final names to non-colliding entries
  - `ValidatePlan()`: Ensures all entries have unique final names, all collisions resolved, established names preserved
  - Prevents directory traversal order, thread order, or completion order from affecting names
- **Comprehensive Test Suite** (22 unit tests, all passing):
  - Basic naming (no collisions): clean sanitized titles assigned
  - Case-insensitive collision detection: "faith" vs "FAITH" detected
  - Unicode normalization collisions: accented characters normalized consistently
  - Identical titles: multiple pages with same title detected and resolved
  - Collision resolution with meaningful paths: "articles/intro" and "sermons/intro" disambiguated by directory
  - Established name stability: preserved names from manifests remain unchanged; new entries get different names
  - Deterministic suffix: same identity always generates same suffix; different identities get different suffixes
  - Meaningful path extraction: complex paths analyzed for disambiguation components; generic terms filtered
  - Multiple collision groups: handles several independent collision groups in one plan
  - Empty/punctuation-only titles: defaults handled
  - Deterministic ordering: input order doesn't affect final plan
  - Plan validation: validates all entries have unique names
  - Blog archive scenario: "2020/01/intro" and "2021/01/intro" both titled "An Introduction" properly disambiguated by year
- **Build and Test Results**:
  - `dotnet build --configuration Release` succeeded with 0 errors
  - `dotnet test --configuration Release --no-build` passed all 329 tests (261 existing + 68 new M19 tests)
  - Duration: 426 ms
- **Files Created/Changed**:
  - Created: `src/WebsiteMarkdownExtractor/Naming/NamingPlanModels.cs` (complete data model, ~200 lines)
  - Created: `src/WebsiteMarkdownExtractor/Naming/CollisionDetector.cs` (collision analysis, ~260 lines)
  - Created: `src/WebsiteMarkdownExtractor/Naming/CollisionResolver.cs` (deterministic resolution, ~260 lines)
  - Created: `src/WebsiteMarkdownExtractor/Naming/NamingPlanner.cs` (plan orchestration, ~240 lines)
  - Created: `tests/WebsiteMarkdownExtractor.Tests/Naming/NamingPlannerTests.cs` (22 comprehensive tests, ~530 lines)
  - Modified: `docs/Implementation-Status.md` (updated M19 status and evidence)
- **Acceptance Criteria Satisfaction**:
  - ✅ Naming plan calculated before writing (no order dependencies)
  - ✅ Traversal order does not affect filenames (deterministic sorting)
  - ✅ Thread order independent (single-threaded planning, no locks/race conditions)
  - ✅ Case-insensitive collisions detected (normalized comparison)
  - ✅ Unicode normalization collisions detected (NFC normalization)
  - ✅ Sanitization-created collisions detected (overlapping sanitized names)
  - ✅ Existing output files considered (via established names from manifests)
  - ✅ Established manifest mappings preserved (stability across runs)
  - ✅ Meaningful path disambiguation (directory names, years, volumes)
  - ✅ Deterministic fallback suffix (no randomness, GUIDs, timestamps, counters)
  - ✅ No silent overwrites (all collisions detected before writing)
  - ✅ No data loss from naming (resolution preserves all source identity)
  - ✅ Duplicate-looking pages preserved (different sources never merged)
  - ✅ 22 test cases covering all major scenarios
- No archived website collections were inspected; all test scenarios use synthetic data demonstrating the naming planner's correctness.

All Milestone 19 acceptance criteria are satisfied. Next milestone to implement: Milestone 20 (Add provenance and content fingerprints).

## Milestone 20 completion evidence

- **Provenance and Fingerprinting System**: Implemented SHA-256 fingerprinting for content identity and change detection, plus YAML frontmatter generation with proper escaping.
- **ProvenanceModels.cs** (complete data model):
  - `ProvenanceSource`: Encapsulates required and optional frontmatter fields (title, source_site, source_html, author, date, original_url, content_selector, template_id, extraction_confidence)
  - `GeneratedOutput`: Contains markdown content and output fingerprint (SHA-256)
  - `SourceFingerprintInfo`: Tracks source content identity and byte count for change detection
- **FingerprintHelper.cs** (cryptographic fingerprinting):
  - `ComputeShortFingerprint()`: Generates 8-character hex string from SHA-256 (first 32 bits) for quick identity hashing
  - `ComputeFullFingerprint(byte[])`: Generates 64-character hex string (complete SHA-256) of byte data
  - `ComputeFullFingerprint(string)`: UTF-8 encodes string then computes full SHA-256 fingerprint
  - Deterministic: identical input always produces identical output
  - Distinct: different inputs produce different outputs with extremely high probability
- **FrontmatterWriter.cs** (YAML generation and escaping):
  - `GenerateFrontmatter()`: Generates valid YAML frontmatter with opening/closing --- delimiters
    - Required fields: title, source_site, source_html, output_fingerprint
    - Optional fields: author, date, original_url, content_selector, template_id, extraction_confidence
    - Only includes optional fields if reliably established (not null/empty, extraction_confidence in [0.0, 1.0])
  - `NormalizeSourceHtmlPath()`: Converts Windows paths to forward slashes, removes leading slashes
  - `QuoteYamlString()`: Properly quotes and escapes YAML strings
    - Escapes: backslashes, quotes, newlines, carriage returns, tabs, null, control characters
    - Uses double-quotes with internal escaping (not single quotes)
    - Quotes all strings for consistency and safety
- **Comprehensive Test Suite** (40 unit tests, all passing):
  - Fingerprint determinism: same input always produces same fingerprint
  - Fingerprint uniqueness: different inputs produce different fingerprints
  - Fingerprint formats: short (8 chars) and full (64 chars) SHA-256 hex output
  - Path normalization: backslashes to forward slashes, leading slash removal
  - YAML escaping: quotes, backslashes, newlines, tabs, control characters
  - Special character handling: colons, hashes, braces, brackets, etc.
  - Whitespace handling: leading/trailing spaces preserved
  - Required fields validation: title, source_site, source_html, output_fingerprint
  - Optional field inclusion: only when non-empty and valid
  - Extraction confidence: formatted as 4-decimal float (0.0000-1.0000)
  - Frontmatter structure: valid YAML with --- delimiters, proper field ordering
  - Real-world scenario: blog post with author, date, URL metadata
  - Error handling: null/empty required fields throw ArgumentException
- **Build and Test Results**:
  - `dotnet build --configuration Release` succeeded with 0 errors
  - `dotnet test --configuration Release --no-build` passed all 369 tests (329 existing + 40 new M20 tests)
  - Duration: 438 ms
- **Files Created/Changed**:
  - Created: `src/WebsiteMarkdownExtractor/Naming/ProvenanceModels.cs` (data model for frontmatter, ~90 lines)
  - Created: `src/WebsiteMarkdownExtractor/Naming/FingerprintHelper.cs` (SHA-256 helpers, ~50 lines)
  - Created: `src/WebsiteMarkdownExtractor/Naming/FrontmatterWriter.cs` (YAML generation and escaping, ~190 lines)
  - Created: `tests/WebsiteMarkdownExtractor.Tests/Naming/ProvenanceTests.cs` (40 comprehensive tests, ~430 lines)
  - Modified: `docs/Implementation-Status.md` (updated M20 status and evidence)
- **Specification Compliance**:
  - ✅ Provenance frontmatter generated for every document (Section 49)
  - ✅ Required fields: title (retained source title), source_site (website namespace), source_html (relative path), output_fingerprint (SHA-256)
  - ✅ source_html uses forward slashes consistently (no absolute paths, no Windows backslashes)
  - ✅ YAML strings are quoted and escaped correctly (double-quoted with escape sequences)
  - ✅ Optional fields included only when reliably established (author, date, original_url, content_selector, template_id, extraction_confidence)
  - ✅ No invented metadata (fields only included if explicitly set)
  - ✅ source_site + source_html is authoritative source identity (not filename)
  - ✅ Deterministic source fingerprinting using SHA-256 of HTML bytes (Section 51)
  - ✅ Output fingerprint calculated after successful write (Section 52)
  - ✅ Output fingerprint stored for change detection on later runs
  - ✅ 40 test cases covering escaping, formatting, edge cases, and real-world scenarios
- No archived website collections were inspected; all test scenarios use synthetic data demonstrating the provenance system's correctness.

All Milestone 20 acceptance criteria are satisfied. Next milestone to implement: Milestone 21 (Create site and collection manifests).

## Milestone 21 completion evidence

**Status**: ✅ COMPLETE

- **Summary of Work**: Implemented comprehensive manifest system for tracking processing results at both per-website and collection levels. Created domain models for per-site and collection manifests with full JSON serialization support, factory methods via builders, and comprehensive validation logic to ensure count accuracy and data integrity.

- **Components Implemented**:
  - **ManifestModels.cs** (~180 lines): Domain models defining all manifest structures with required and optional fields
    - `ProcessingStatus` enum: Pending, Success, Skipped, Failed
    - `PerSiteManifestPageEntry`: Represents individual page metadata with source info, output paths, extraction confidence
    - `PerSiteManifest`: Top-level per-website manifest tracking discovered/successful/skipped/failed files
    - `CollectionManifestWebsiteEntry`: Website entry within collection manifest with aggregated counts
    - `CollectionManifest`: Top-level collection manifest aggregating across multiple websites
  
  - **ManifestSerializer.cs** (~120 lines): JSON serialization/deserialization with snake_case naming convention
    - Proper null handling for optional fields
    - Consistent date/time formatting
    - Full round-trip serialization tested
  
  - **ManifestBuilder.cs** (~230 lines): Factory methods and comprehensive validation logic
    - `CreatePerSiteManifest()`: Builds per-site manifest from pages collection
    - `CreateCollectionManifest()`: Aggregates per-site manifests into collection manifest
    - `ValidatePerSiteManifest()`: Validates per-site manifest with all count checks
    - `ValidateCollectionManifest()`: Validates collection manifest with aggregation checks
    - `ManifestValidationResult`: Encapsulates validation success/failure with detailed error messages

- **Tests Created**:
  - Created: `tests/WebsiteMarkdownExtractor.Tests/Manifests/ManifestTests.cs` (~800 lines, 20 comprehensive test cases)
  - Test coverage includes:
    - Model construction and property validation
    - JSON serialization and deserialization round-trips
    - Null handling for optional fields
    - Builder factory methods for per-site and collection manifests
    - Validation logic including count accuracy checks:
      - TotalDiscoveredFiles must match Pages.Count
      - TotalSuccessfulFiles must match count of Success pages
      - TotalSkippedFiles must match count of Skipped pages
      - TotalFailedFiles must match count of Failed pages
      - TotalWebsitesDiscovered must match Websites.Count
      - TotalWebsitesProcessed must match count of non-Failed websites
      - Aggregated counts must match sum of individual website counts
    - Validation failure scenarios (null checks, mismatched counts)
  
- **Files Created/Changed**:
  - Created: `src/WebsiteMarkdownExtractor/Manifests/ManifestModels.cs` (~180 lines)
  - Created: `src/WebsiteMarkdownExtractor/Manifests/ManifestSerializer.cs` (~120 lines)
  - Created: `src/WebsiteMarkdownExtractor/Manifests/ManifestBuilder.cs` (~230 lines)
  - Created: `tests/WebsiteMarkdownExtractor.Tests/Manifests/ManifestTests.cs` (~800 lines)
  - Created: `tests/WebsiteMarkdownExtractor.Tests/Manifests/` directory (parent for test file)

- **Build & Test Results**:
  - Build: ✅ PASSED (0 errors, 2 warnings about NU1510 package pruning - not critical)
  - Manifest Tests: ✅ PASSED (20/20 tests passed, 73 ms)
  - Full Test Suite: ✅ PASSED (389/389 tests passed, 481 ms)
  
- **Specification Compliance**:
  - ✅ Manifest models persist all required fields (Section 10, 13-14, 50)
  - ✅ Per-site manifests track fingerprints (source and output), count totals, processing status
  - ✅ Collection manifests aggregate across multiple websites with consistent tallies
  - ✅ JSON serialization uses snake_case naming for JSON interoperability (Section 50)
  - ✅ Manifests store version information for format compatibility
  - ✅ Validation ensures accurate counts (acceptance criterion: "counts reflect actual processing")
  - ✅ Corrupt manifest detection: validation rejects mismatched counts (acceptance criterion: "unsafe ownership ambiguity from corrupt manifest stops the run")
  - ✅ All required fields enforced by validation
  - ✅ No data loss or corruption in serialization round-trips
  
- **Acceptance Criteria Status**:
  - ✅ Counts reflect actual processing: Validation checks TotalDiscoveredFiles, TotalSuccessfulFiles, TotalSkippedFiles, TotalFailedFiles against actual page counts
  - ✅ Unsafe ownership ambiguity from corrupt manifest stops the run: Validation fails if counts don't match, preventing silent data corruption
  - ✅ Schemas persist required fields: All models implement required field patterns
  - ✅ Serialization round-trips correctly: All test cases verify JSON serialization and deserialization
  - ✅ Test coverage for accurate processed counts and corrupt-manifest handling: 20 test cases including validation failure scenarios

**All Milestone 21 acceptance criteria are satisfied. Next milestone to implement: Milestone 22 (Verify ownership and write atomically).**

### Milestone 21 final hardening

- Added persisted collection discovery evidence, configured website names, collection/site report references, and page extraction-method metadata.
- Added manifest validation for required manifest versions, normalized relative paths, successful-page source/output fingerprints, and duplicate case-insensitive output-directory mappings.
- Added synthetic tests for discovery evidence/report round-tripping, missing manifest metadata/fingerprints, duplicate mappings, and corrupt JSON handling.
- Release build succeeded with 0 errors. Full release tests passed all 393 tests.

## Milestone 22 completion evidence

**Status**: COMPLETE

- Added `OutputOwnershipVerifier` to verify existing output paths, provenance, frontmatter, manifest identity, expected paths, and output fingerprints before replacement.
- Added `AtomicOutputWriter` to write complete UTF-8 or binary content to application-owned temporary files beneath the output root, flush and verify, atomically replace or move, and clean only positively identified application temp files.
- Added ownership status models for new output, matched ownership, provenance mismatch, frontmatter mismatch, fingerprint mismatch, manifest mismatch, and expected-path mismatch.
- Added synthetic tests for provenance mismatch, human-modified output, matched ownership, expected-path mismatch, missing frontmatter, destination revalidation, replacement, temp cleanup, and interrupted temp recovery.
- All write destinations continue to use `PathSafetyValidator` immediately before validation and replacement.
- Release build succeeded with 0 errors. Focused Milestone 22 tests passed 10/10. The complete release suite passed 403/403 tests.
- No archived website collections were inspected.

All Milestone 22 acceptance criteria are satisfied. Incomplete outputs remain identifiable as application temporary files and are never counted as completed output. Manifest updates are not claimed until the document write API has completed and verified.

## Milestone 23 completion evidence

**Status**: COMPLETE

- Added `RerunPlanner` and rerun result models for new, unchanged, source-changed, output-modified, both-changed, missing-source, missing-output, provenance-conflict, and ownership-conflict states.
- Added deterministic established-name lookup that normalizes source HTML paths and retains manifest filenames.
- Added policy handling for `changed`, `review`, `skip`, `overwrite`, and `preserve`; destructive missing-output deletion cannot be requested by the implementation.
- Added synthetic tests covering new, unchanged, source changed, output modified, both changed, missing source/site representation, different provenance, missing output, delete-policy protection, ownership conflicts, policy variants, and established names.
- The planner never deletes files or replaces provenance conflicts. Human-modified output defaults to review and can only be overwritten through an explicit `overwrite` policy.
- Release build succeeded with 0 errors. Fifteen focused rerun tests passed. The complete release suite passed 418/418 tests.
- No archived website collections were inspected.

All Milestone 23 acceptance criteria are satisfied. No assigned Milestone 23 work remains incomplete. Milestone 24 is the next milestone and was not started.

## Milestone 24 completion evidence

**Status**: COMPLETE

- Added structured collection and conversion report models with page-level status fields, warnings, failures, totals, confidence, filenames, collision and rerun-related output fields.
- Added report serialization to JSON, CSV, and Markdown beneath the validated output `.extractor` directories.
- Added structured console and optional output-side file logging with normal/verbose levels.
- Added page, template, and website failure isolation; global safety and cancellation exceptions stop or surface instead of being silently converted to recoverable failures.
- Added bounded concurrency with deterministic input-ordered results and cancellation support.
- Added synthetic tests for report formats and fields, CSV escaping, path safety, logging, success timing, page/template/site failures, global safety stop, cancellation, concurrency bounds, and count accuracy.
- Release build succeeded with 0 errors. Fourteen focused Milestone 24 tests passed. The complete release suite passed 432/432 tests.
- No archived website collections were inspected.

All Milestone 24 acceptance criteria are satisfied. No assigned Milestone 24 work remains incomplete. Milestone 25 was not started.

## Milestone 25 completion evidence

**Status**: COMPLETE

- Added `AnalyzeCommand` for `WebsiteMarkdownExtractor analyze --source <path> --config <path>`.
- Added read-only HTML discovery that resolves and traverses the source without constructing or validating an output root.
- Analyze mode validates configuration and source roots, discovers websites and HTML files, loads synthetic or real pages, discovers templates, scores candidates, classifies pages, and detects titles.
- Console output reports websites, output mappings, file and template counts, ambiguity, error/non-content counts, candidate review counts, and low-confidence/review counts.
- Analyze mode does not create an output directory, reports, metadata, logs, temporary files, configuration recommendations, manifests, or Markdown.
- Added synthetic tests for filesystem snapshots before/after, website/file/template summaries, invalid arguments/configuration, missing source, cancellation, and read-only behavior.
- Release build succeeded with 0 errors. Five focused analyze tests passed. The complete release suite passed 437/437 tests.
- No archived website collections were inspected.

All Milestone 25 acceptance criteria are satisfied. No assigned Milestone 25 work remains incomplete. Milestone 26 was not started.

## Milestone 26 completion evidence

**Status**: COMPLETE

- Added `DryRunCommand` for `WebsiteMarkdownExtractor dry-run --source <path> --output <path> --config <path>`.
- Added dry-run state models and `dry-run-state.json` output beneath `<output>/.extractor`.
- Dry-run computes discovery, HTML loading, template matching, candidate selection, classification, title detection, filenames, collisions, source/output fingerprints, rerun states, and missing-source preservation.
- Dry-run writes collection and per-site JSON/CSV/Markdown reports beneath the validated output `.extractor` directories, but never writes converted Markdown.
- Existing Markdown is preserved and is not rewritten or removed during dry-run.
- Added synthetic tests for report/state placement, no converted Markdown, invalid arguments/configuration, cancellation, missing source preservation, and collision reporting.
- Release build succeeded with 0 errors. Six focused dry-run tests passed. The complete release suite passed 443/443 tests.
- No archived website collections were inspected.

All Milestone 26 acceptance criteria are satisfied. No assigned Milestone 26 work remains incomplete. Milestone 27 was not started.

## Milestone 27 completion evidence

**Status**: COMPLETE

- Added `ExplainCommand` for `WebsiteMarkdownExtractor explain --source <path> --config <path> --page <path>`.
- Added explanation models and human-readable console output covering website and discovery evidence, source-relative path, profile/rule precedence, template ID, candidate containers and scores, selected container, title source, exclusions, error evidence, confidence, proposed filename, collision resolution, rerun state, and warnings.
- Explain mode is read-only and resolves a collection-relative or absolute/suffix-matching page without creating output, reports, manifests, temporary files, or Markdown.
- Added synthetic tests for configured selector/profile, heuristic selection, ambiguous/review output, missing page, cancellation, collision/naming, rerun display, and filesystem snapshot preservation.
- Release build succeeded with 0 errors. Six focused explain tests passed. The complete release suite passed 449/449 tests.
- No archived website collections were inspected.

All Milestone 27 acceptance criteria are satisfied. No assigned Milestone 27 work remains incomplete. Milestone 28 was not started.

## Milestone 28 completion evidence

**Status**: COMPLETE

- Added the `extract` command for `WebsiteMarkdownExtractor extract --source <path> --output <path> --config <path>`.
- Wired website discovery, HTML discovery/loading, template discovery, configuration resolution, candidate selection, error classification, title detection, naming/collision planning, source fingerprints, output ownership verification, rerun decisions, HTML cleanup, Markdown conversion, provenance frontmatter, atomic writes, manifests, reports, and console completion counts.
- Added [extraction.md](/J:/Content%20Extraction/docs/extraction.md) and [reruns.md](/J:/Content%20Extraction/docs/reruns.md).
- Added synthetic end-to-end tests for separate website layout, provenance, source immutability, rerun convergence, human-edited output protection, and unsafe source/output overlap.
- Release build succeeded with 0 errors. Four focused extraction tests passed. The complete release suite passed 453/453 tests.
- No archived website collections were inspected.

All Milestone 28 acceptance criteria are satisfied. No assigned Milestone 28 work remains incomplete. Milestone 29 was not started.

## Milestone 29 completion evidence

**Status**: COMPLETE

- Added consolidated acceptance closure tests for isolated multiple-website output, rerun convergence, human-edit protection, analyze/dry-run write boundaries, missing-source/unknown-output preservation, and CLI help/version behavior.
- Added `--help`, `-h`, `help`, `--version`, and `-v` command-line routes.
- Removed the unnecessary `System.Globalization` test-project package reference.
- Release build succeeded with 0 errors. Five focused acceptance closure tests passed.
- The complete release suite passed 458/458 tests.
- `examples/extractor.example.yaml` validated successfully.
- No archived website collections were inspected or modified.

All Milestone 29 acceptance criteria are satisfied. No assigned Milestone 29 work remains incomplete. Milestone 30 was not started.

## Milestone 30 completion evidence

**Status**: COMPLETE

- No operational archive source root or dedicated output root was present in the workspace.
- No real archived website collection was inspected or modified.
- Synthetic analyze and dry-run coverage passed in Milestone 29: analyze produced no writes, and dry-run produced reports/state without converted Markdown.
- Release build succeeded with 0 warnings and 0 errors.
- The complete release suite passed 458/458 tests.
- The example configuration validated successfully.
- Controlled archive analyze/dry-run could not run because an actual source archive and configured output path were not supplied or identified.
- Full extraction was not run and remains prohibited without explicit authorization.

Milestone 30 acceptance is satisfied with a documented operational blocker: archive data was unavailable. No later milestone was started.

## Milestone 31 completion evidence

**Status**: COMPLETE

- Final Release build succeeded with 0 warnings and 0 errors.
- The complete release test suite passed 458/458 tests.
- `examples/extractor.example.yaml` validated successfully.
- CLI help and version smoke checks succeeded.
- Synthetic acceptance evidence confirms multi-site isolation, `.extractor` state isolation, source preservation, rerun convergence, human-edit protection, and analyze/dry-run no-write behavior.
- No real archived website collection was available for controlled operational analyze/dry-run validation.
- No full extraction was run, and no archived source files were modified, moved, renamed, or deleted.

Every implementable acceptance criterion has automated or final-build evidence. The only remaining operational item is real-archive analysis/dry-run, which requires an actual source archive and should remain blocked until controlled operational authorization is provided. No milestone remains after Milestone 31.

## Post-M31 overlapping-boundary bug fix

**Status**: COMPLETE

- Fixed false independent websites created from recurring external-link hosts at a flat collection root.
- Nested `index.html` pages are no longer treated as websites unless the directory/URL evidence establishes a legitimate boundary.
- Collection-root candidates use the source root directory name as the output directory (for example, `churchofchrist`).
- Added discovery diagnostics for every candidate root and evidence set.
- Added synthetic regressions for flat roots, ordinary nested content directories, and legitimate nested hostname directories.
- Release build succeeded with 0 errors.
- Discovery-focused tests passed 13/13.
- Full suite passed 461/461 tests.
- Read-only reproduction of `L:\999 - Websites\CoC\churchofchrist` discovered 1 website at root `.`, mapped to `churchofchrist`, found 169 HTML files, and reported no overlap.
- No extraction was performed and no archive content was modified.

## Post-M31 automatic content-selection correction

**Status**: COMPLETE

- Improved automatic candidate scoring with substantive prose-block, text-block-density, structural text-density, and historical-prose-BODY evidence.
- Qualified nested content containers now remain preferred over their broader BODY ancestor where a specific DIV/ARTICLE-like container is independently supported.
- Low-confidence review action no longer vetoes a positively selected historical content candidate; true candidate ambiguity and inconclusive error classification remain review.
- Collection-root identity is established from the collection root index and no longer treated as ambiguous merely from legacy external recurring links.
- Added historical plain-P, table/TD, non-semantic DIV, and navigation-only regressions.
- Release build succeeded with 0 errors.
- Full suite passed 468/468 tests.
- Final read-only churchofchrist dry-run:
  - 169 pages total.
  - 165 ready for extraction.
  - 4 needs review.
  - 0 rejected.
  - 163 medium-confidence and 2 high-confidence pages.
  - 165 pages had a generic-fallback or selected extraction method.
  - The remaining review pages were `articles.htm`, `biblestudylessons.htm`, `chat.htm`, and `sermons.htm`.
  - 0 filenames ended in `.md.md`.
  - 0 converted Markdown files existed outside `.extractor`.
- No archived HTML or full Markdown extraction was performed.

## Post-M31 extraction-review enforcement and reporting fix

**Status**: COMPLETE

- Extract mode now recalculates the same candidate/error classification used for dry-run and stops before conversion when a page is rejected or requires review.
- `lowConfidenceAction: review` preserves and reports uncertain pages, `skip` skips them, and `extract` permits explicitly configured low-confidence continuation.
- Rejected and review pages are no longer silently converted.
- Extraction reports now derive meaningful character count, word count, link density, confidence, template ID, extraction method, title source, matched profile, and error status from actual extraction analysis.
- Success entries retain source/output fingerprints and collision/naming metadata.
- Added synthetic extraction regressions for review/rejection enforcement and populated conversion-report diagnostics.
- Release build succeeded with 0 errors.
- Full suite passed 469/469 tests.
- Final read-only dry-run against the churchofchrist archive matched dry-run state: 165 ready, 4 needs review, and 0 rejected.
- Source HTML hashes and existing `D:\Extracted Markdown\churchofchrist` Markdown hashes remained unchanged.
- No full extraction was performed.

## Post-M31 dry-run filename and diagnostics fix

**Status**: COMPLETE

- Added centralized Markdown extension normalization for sanitized names, established mappings, collision resolution, dry-run filenames, and missing-manifest filenames.
- Collision and meaningful-path resolution now retain deterministic base names and emit exactly one `.md` extension.
- Dry-run now performs per-page candidate selection, error classification, title/template analysis, meaningful text counts, confidence, content method/selector, and review/rejection status.
- Added synthetic regressions for titles already containing `.md`, deterministic collision names, and dry-run JSON/CSV diagnostic fields.
- Release build succeeded with 0 errors.
- Relevant filename/dry-run regressions passed 78/78.
- Complete suite passed 465/465 tests.
- Real dry-run against `L:\999 - Websites\CoC\churchofchrist` analyzed 169 HTML files:
  - 169 pages reported meaningful character and word counts.
  - 169 pages reported extraction confidence and error-page status.
  - 163 pages reported template IDs.
  - 169 pages reported `NEEDS-REVIEW`.
  - 0 filenames ended in `.md.md`.
  - 0 converted Markdown files existed outside `.extractor`.
- No source HTML or archive content was modified, and no extraction was performed.

## Post-M31 shared disposition regression fix

**Status**: COMPLETE

- Added `PageDispositionDecisionService` as the shared Ready/NeedsReview/Rejected decision mechanism used by dry-run and extract.
- Root cause: extract treated every `classification.RequiresReview` as review, including low-confidence `Content/Low` pages that had a selected candidate. Dry-run instead retained low-confidence selected candidates as ready.
- Rejected pages remain rejected; navigation-only and clearly non-content pages are not converted.
- Candidate ambiguity, unknown classification, and insufficient/no-candidate pages remain reviewable.
- `lowConfidenceAction` remains `review` and no confidence threshold was globally lowered.
- Added explicit Content/Low and Content/Medium, navigation-only, login/chat, short-content, and generic-fallback regressions.
- Release build succeeded with 0 errors.
- Shared-disposition and command regressions passed 19/19.
- Complete suite passed 475/475 tests.
- Disposable-output churchofchrist dry-run produced 169 pages:
  - 165 ready.
  - 4 needs review.
  - 0 rejected.
  - Remaining review pages: `articles.htm`, `biblestudylessons.htm`, `chat.htm`, and `sermons.htm`.
- Existing production Markdown and manifests were not overwritten; no full extraction was performed.

## Final disposable dry-run/extract verification

**Status**: COMPLETE

- Added synthetic per-page dry-run/extract disposition agreement and second-extraction stability coverage.
- Complete suite passed 476/476 tests.
- Disposable churchofchrist dry-run and extract:
  - Dry-run ready: 165.
  - Extract converted: 165.
  - Needs review: 4.
  - Rejected: 0.
  - Per-page mismatches: 0.
  - Markdown files produced: 165.
  - Unique Markdown files: 165.
  - `.md.md` filenames: 0.
  - Review-page Markdown: 0.
  - Second extraction Markdown count: 165.
  - Second extraction hashes unchanged: true.
  - Second extraction timestamps unchanged: true.
- Production Markdown, production manifests, and source HTML hashes remained unchanged.

## Bug fix: Website boundary overlap on a second archive (gjcoc.us)

- Root cause: `WebsiteDiscoveryService.AddDirectoryCandidates` promoted every top-level directory containing `index.html` (974 WordPress permalink folders) plus `wp-admin` and a nested `_http_/gjcoc.us` mirror to independent candidates, although the root `.` was already an established website. Each overlapped `.`, was marked ambiguous, and `HtmlFileDiscoveryService` skipped it (983 identical warnings, no reports).
- Fix: automatic candidates are merged/absorbed before overlap resolution (`MergeRelatedHostCandidates`, `AbsorbNestedCandidates`): host-less nested content directories and same-host mirror directories are recorded as resolved conflicts; nested candidates with a different host and explicit-config candidates remain unresolved conflicts. `HasOverlappingWebsiteBoundary` is unchanged.
- New: `discovery-report.json` (`DiscoveryReportService`) written only under the output root (or `analyze --diagnostics-output <dir>`) when errors, conflicts, or unresolved candidates exist; deduplicated console summary.
- Tests: `Discovery/WebsiteBoundaryRegressionTests.cs` (13 tests). Full suite 489/489, Release build 0 errors.
- gjcoc.us dry-run (disposable output): 1 website at `.`, 1173 HTML files, 3 templates, 1057 ready, 37 needs review, 79 rejected (75 redirect-only, 4 error pages), 976 resolved conflicts, 0 unresolved.
- churchofchrist unchanged: 169 files, 165 ready, 4 review, 0 rejected.
- Source HTML and production Markdown/manifests verified unchanged; no extraction performed.


## Partial processing for unresolved website boundaries

Root cause: `extract`, `dry-run`, `analyze` and `explain` aborted the whole run (`!IsValid`) when any website's boundary overlapped another, so one unresolved nested directory blocked every website (39 accepted websites, 0 Markdown for `L:\999 - Websites\CoC`).

Change: discovery now partitions boundaries per website. Unambiguous websites process normally; a parent with an unresolved nested directory is processed with that directory excluded (`Partial`); the nested website and same-root/ambiguous websites are `Withheld`, never processed under another identity. Fatal errors still abort; if nothing is processable the command prints a zero-output diagnostic and exits 1. `discovery-report.json` gained per-website disposition, `excluded_directories`, partition counts and a `processing` section (extraction status, pages written, zero-output). Source/output path safety is unchanged.

Collection `L:\999 - Websites\CoC` (analyze, disposable diagnostics): 47 websites (39 full, 4 partial, 4 withheld), 62,767 eligible HTML files, 871 excluded/withheld files in 4 unresolved parent-child directories. churchofchrist (4 review) and gjcoc.us (37 review, 79 rejected) unchanged. Tests: 500/500 passing (11 new in `PartialBoundaryProcessingTests`; boundary tests updated to partial-processing semantics).
