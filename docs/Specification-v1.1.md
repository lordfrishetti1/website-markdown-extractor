# WebsiteMarkdownExtractor v1.1 Specification

## Release overview

Version 1.1 strengthens extraction quality for archived historical websites. It extends v1.0 while preserving source safety, deterministic filenames, collision protection, provenance, rerun protection, atomic writes, manifests, reports, and all existing extraction behavior.

The v1.1 release must distinguish document content from website infrastructure and preserve the author's words. It must remain a local, deterministic C#/.NET application. Copilot must not call an AI or language model for ordinary page extraction.

## Acceptance criteria

- Error and non-content pages are not converted as ordinary articles and uncertain cases are explicitly reviewable.
- Genuine tables become Markdown tables when faithful; layout/navigation tables are flattened or removed only when verified; complex and nested tables retain safe content and are reported.
- Boilerplate is identified within a website/template context and is removed only with sufficient evidence.
- Executable JavaScript, event attributes, and `javascript:` links do not reach Markdown output.
- Text and document structure are reconstructed conservatively without rewriting the author's wording.
- Relative and absolute images are resolved; missing or malformed assets are reported and handled according to policy.
- Author, date, and language metadata is extracted only with sufficient evidence and with provenance/confidence.
- Exact and near-duplicate content is reported deterministically without deleting or merging sources or outputs.
- Generated YAML and Markdown are validated before accepted writes.
- Existing v1.0 manifests and Markdown remain safely rerunnable and migratable.
- Reports, dry-run, analyze, and explain modes expose v1.1 decisions and warnings.
- Synthetic regression coverage proves meaningful output quality; production archives remain read-only.

## V1.1-001 Error-page detection

Detect 404, 403, 500, IIS, Apache, Nginx, custom, placeholder, access-denied, maintenance, redirect-only, and effectively empty pages using title, visible text, known phrases, structure, metadata, redirects, density, and template evidence.

- A false match must not reject legitimate articles that discuss HTTP errors.
- Error classifications must be explainable and uncertain pages must require review.
- Preserve source paths and classification details in reports/manifests.
- Preserve original source HTML.
- Support historical formats.

## V1.1-002 HTML table classification

Classify genuine data, layout, navigation, nested layout, article-container, and mixed tables using structure and content evidence.

- Convert faithful genuine tables to Markdown.
- Flatten layout tables into meaningful structure.
- Remove navigation table boilerplate only when verified.
- Preserve article text in all cells.
- Recurse through nested tables.
- Never silently corrupt rowspans, colspans, or other complex structures.
- Retain safe HTML or require review when faithful Markdown representation is unavailable.
- Never discard meaningful text because it appears in a table.

## V1.1-003 Boilerplate identification

Identify recurring navigation, headers, footers, sidebars, ads, sharing widgets, search/login forms, tracking elements, related articles, repeated notices, pagination, breadcrumbs, tag clouds, comment forms, and repeated link collections.

- Compare only within an applicable website/template scope.
- Use DOM structure, similarity, link density, recurrence, and context.
- Support tables and non-semantic historical HTML.
- Preserve citations, references, and document-specific links.
- Repetition alone never removes meaningful content.
- Report uncertain decisions and allow configured overrides.
- Ordinary layouts must not require manually configured selectors.

## V1.1-004 JavaScript and active-content sanitization

Remove scripts, inline event handlers, `javascript:` URLs, embedded script fragments, tracking scripts, dynamic-widget markup, and unsafe placeholders.

- Preserve meaningful visible text associated with removed elements when appropriate.
- Preserve ordinary safe hyperlinks.
- Record significant sanitization decisions.
- Output must be safe to render in Markdown applications.

## V1.1-005 Paragraph and text normalization

Reconstruct paragraphs conservatively from structure and context. Join presentation-wrapped lines, preserve intentional boundaries and structured writing such as poetry, hymns, quotations, and outlines, normalize whitespace and entities, and preserve adjacent text and inline emphasis.

- Preserve punctuation and original wording.
- Do not correct spelling or grammar.
- Do not rewrite sentences or merge unrelated paragraphs.
- Do not alter biblical quotations.
- Mark ambiguous reconstruction for review.

## V1.1-006 Document structure reconstruction

Reconstruct headings, subheadings, paragraphs, nested lists/outlines, quotations, rules, emphasis, superscript/subscript, preformatted text, and code blocks.

- Preserve intended hierarchy and valid Markdown.
- Recognize historical formatting conventions.
- Do not promote ordinary text to headings or paragraphs to lists.
- Preserve preformatted whitespace.
- Support tables, FONT, BR, and inline-style historical markup.
- Avoid malformed Markdown.

## V1.1-007 Image and asset resolution

Resolve relative images against the source document, absolute URLs, and downloaded local assets. Detect missing and malformed references, preserve useful alt text/captions, and distinguish content images from decorative images/tracking pixels.

- Never silently discard meaningful images.
- Preserve original image references in provenance.
- Do not download remote assets or modify source assets.
- Support missing-image policy: preserve with warning, replace with a non-executable placeholder, or omit with report.

## V1.1-008 Author and date extraction

Extract author/publication/modification data from metadata, structured data, article headers/bylines, publication notices, historical conventions, WordPress metadata, and templates.

- Distinguish publication from modification dates.
- Distinguish article authors from owners or quoted authors.
- Never infer missing values.
- Preserve original date text when normalization is uncertain.
- Record provenance/confidence and include reliable values in frontmatter.
- Preserve attribution and copyright information.

## V1.1-009 English-language detection

Detect the primary language from meaningful text rather than exclusively from the HTML `lang` attribute. Support mixed-language and English documents containing Greek, Hebrew, Aramaic, or other quotations.

- Support configurable filtering.
- Default behavior preserves v1.0 compatibility.
- English-only mode may exclude non-English pages.
- Record excluded/uncertain pages in reports and manifests.
- No translation or source modification.

## V1.1-010 Exact duplicate detection

Compare normalized meaningful content fingerprints, not source HTML bytes. Detect exact duplicates within/across websites, exclude boilerplate, preserve every provenance reference, and report groups deterministically.

- Do not delete or merge source or Markdown files.
- Support incremental detection and reruns.

## V1.1-011 Near-duplicate detection

Provide configurable deterministic similarity for formatting differences, small wording differences, syndication, revisions, and substantial overlap.

- Compare meaningful content, excluding boilerplate.
- Report thresholds and scores.
- Keep exact and near-duplicate groups distinct.
- Do not merge/delete documents or assume revised editions are interchangeable.
- Scale safely and avoid unnecessary rescans.

## V1.1-012 YAML frontmatter validation

Generate valid YAML delimiters and correctly escape quotes, colons, apostrophes, Unicode, and special characters. Preserve title, provenance, source-relative paths, reliable author/date, confidence, and extraction method.

- No duplicate keys or malformed/incomplete frontmatter.
- Validate output before writes.
- Preserve v1.0 manifest compatibility.
- Add difficult historical-title/metadata regressions.

## V1.1-013 Markdown output validation

Validate frontmatter, heading/list/table/link/image syntax, unsafe content, unexpected raw HTML, empty output, excessive boilerplate, low retention, and broken emphasis.

- Distinguish hard errors from review recommendations.
- Never commit clearly invalid output.
- Preserve existing Markdown when replacement validation fails.
- Use atomic writes for accepted output.
- Record validation in reports and allow appropriate configuration.
- Avoid rejecting unusual but valid historical formatting.

## V1.1-014 Content preservation and fidelity

Preserve original words, quotations, biblical references/quotations, article links, footnotes/references, attribution, publication information, tables, images, and copyright notices.

- Never paraphrase or summarize.
- Never silently correct spelling or theology.
- Record uncertain removal decisions.
- Retain sufficient provenance for every extracted document.

## V1.1-015 Extraction quality reporting

Extend JSON, CSV, and Markdown reports with classification, selected container/method, template, confidence, author/date/language, error classification, removed boilerplate, table conversion, unresolved tables, missing images, sanitization, duplicate groups, validation, retention warnings, and review reasons.

- Explain accepted/rejected/skipped/review decisions.
- Keep dry-run and extract reporting consistent.
- Support site and collection reports.
- Reporting remains available after extraction failure.

## V1.1-016 Safe rerun and manifest compatibility

Preserve v1.0 source safety, deterministic names, collision protection, fingerprints, human-edit detection, atomic writes, missing-source handling, and manifests.

- Support evolved manifest schemas and upgrade reruns.
- Preserve completed output when quality rules change.
- Never delete old output solely due to new quality rejection.
- Record existing output that no longer satisfies current quality.
- Provide safe migration behavior for v1.0 collections.

## V1.1-017 Automated quality regression testing

Use representative historical HTML fixtures for IIS/custom errors, navigation/nested/layout/data/complex tables, WordPress, FONT/BR pages, broken paragraphs, outlines, images, scripts, metadata, languages, duplicates, filenames, malformed YAML, human-edited Markdown, v1.0 manifests, and reruns.

- Verify meaningful output, content preservation, boilerplate removal, uncertain-page safety, and rerun behavior.
- Tests must not merely check that files exist.
- Do not modify production archives.

## V1.1-018 Performance and collection safety

Avoid unnecessary full collection memory use and repeated analysis of unchanged files. Cache templates/fingerprints and support bounded memory, incremental processing, resumption, progress, and partial completed work.

- Avoid quadratic duplicate comparisons where practical.
- Preserve deterministic behavior and extraction accuracy.
- Support safe interruption and resume.

## Scope exclusions

Automatic translation, rewriting, grammar/spelling correction, AI paraphrasing, duplicate deletion/merging, source modification, remote asset downloading, uncontrolled Markdown overwrite, and website-specific hardcoding are out of scope.

## V1.0 conflicts and resolutions

- **Existing quality gaps:** v1.0 content preservation and cleanup are intentionally conservative. v1.1 adds evidence-based remediation but must not turn uncertainty into aggressive deletion.
- **Existing frontmatter:** v1.1 may add optional fields but must retain required v1.0 title/source/provenance/output fingerprint fields.
- **Manifest evolution:** new fields are additive; v1.0 manifests remain readable and reruns remain possible.
- **Existing Markdown:** v1.1 never overwrites human-edited or ownership-ambiguous output. Quality rejection is reported without deleting established output.
- **Table HTML:** v1.1 may retain safe HTML rather than degrade complex structure; raw HTML must be non-active and validated.
- **Language filtering:** default behavior remains compatible with v1.0; filtering is opt-in unless explicitly configured.

