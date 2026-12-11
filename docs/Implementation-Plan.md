# Website Markdown Extractor Implementation Plan

This plan decomposes [`Specification.md`](./Specification.md) into independently implementable milestones. The specification remains the source of truth: if an implementation detail in this plan appears inconsistent or incomplete, preserve the specification's full requirement.

## Instructions for future implementation sessions

1. Read `docs/Specification.md` and this file before changing code.
2. Inspect the existing solution, source, tests, configuration, and documentation first. Treat the current workspace as the source of truth for completed work; preserve it and do not replace or redo earlier milestones unnecessarily.
3. Implement **only** the milestone explicitly requested by the user. Do not start a later milestone, even if it appears convenient or is a prerequisite for a future feature.
4. Use synthetic HTML fixtures during development. Do not inspect archived website collections during planning or ordinary implementation milestones.
5. Run the smallest relevant build and test commands for the requested milestone. Report any unmet acceptance criteria or specification requirement explicitly.
6. Stop after reporting the requested milestone. Do not run full extraction unless the user explicitly authorizes it.
7. For the later controlled archive-validation milestone, run `analyze` first and only run `dry-run` if analysis succeeds. Never perform a full archive extraction without explicit authorization.

## Milestones

### Milestone 1 — Confirm scaffold and establish structure

- **Objective:** Inspect the solution and existing project configuration, confirm the supported framework and dependencies, and establish the proposed source, test, documentation, and example-configuration structure.
- **Specification requirements:** Sections 6–7; section 68, steps 1–3; section 72.
- **Expected files/components:** Existing solution/project files as needed; source areas for Commands, Configuration, Discovery, Html, Extraction, Markdown, Naming, Manifests, Reporting, Safety, Models, and Utilities; corresponding test areas.
- **Tests required:** Confirm baseline build/test discovery; no archived data.
- **Acceptance criteria:** Existing work is retained, the solution builds, and the intended project structure is established without archive inspection or modification.
- **Dependencies:** None.

### Milestone 2 — Implement source/output path safety

- **Objective:** Canonicalize paths and reject source/output overlap, unsafe links or redirections, and write paths that cannot be proven safe.
- **Specification requirements:** Sections 4–5; related requirements in sections 58, 65, 69–71.
- **Expected files/components:** Safety path guard, safety exception, and a single enforceable write boundary.
- **Tests required:** Equal/nested roots, `..`, symlinks/junctions where testable, redirected destinations, and attempted writes into source.
- **Acceptance criteria:** Unsafe path configurations stop before writing; tests show source files remain unchanged.
- **Dependencies:** Milestone 1.

### Milestone 3 — Define configuration models and YAML loading

- **Objective:** Model the versioned configuration schema and deserialize defaults, profiles, websites, rules, and overrides into typed data.
- **Specification requirements:** Sections 18, 20–21.
- **Expected files/components:** Configuration models, YAML loader, and model-level serialization conventions.
- **Tests required:** Valid configuration shapes, malformed YAML, absent required fields, supported version, and unsupported version.
- **Acceptance criteria:** Configuration loads deterministically into typed models; invalid input is not silently ignored.
- **Dependencies:** Milestone 1.

### Milestone 4 — Validate configuration and publish the example

- **Objective:** Validate enums, selectors, globs, references, inheritance, contradictions, required-selector combinations, output safety, duplicate mappings/collisions, and provide actionable diagnostics.
- **Specification requirements:** Sections 20–22.
- **Expected files/components:** Configuration validators; `examples/extractor.example.yaml`; `docs/configuration.md`; `validate-config` command integration.
- **Tests required:** Focused valid/invalid tests for each validation category, including circular inheritance, duplicate names/mappings, unsafe output paths, and actionable error locations.
- **Acceptance criteria:** The example configuration validates; validation errors identify file, section, property, and reason; unsupported versions and all specified invalid configurations are rejected.
- **Dependencies:** Milestones 2–3.

### Milestone 5 — Resolve configuration precedence and page rules

- **Objective:** Resolve profile inheritance and the specified precedence; match rules by supported dimensions, specificity, and ambiguity.
- **Specification requirements:** Sections 19, 21, 24–26.
- **Expected files/components:** Rule matcher, profile resolver, specificity/ambiguity models.
- **Tests required:** Precedence at every level; path, glob, metadata, hostname, template and selector matching; ties; required-content-match behavior; ordered and combine selectors.
- **Acceptance criteria:** Rule selection is deterministic; equally specific conflicting rules are reported; a required selector miss routes to review rather than BODY fallback.
- **Dependencies:** Milestones 3–4 and 9.

### Milestone 6 — Discover collections and websites

- **Objective:** Discover site boundaries from configured mappings and directory, hostname, index, URL, and link signals, retaining discovery evidence, confidence, and ambiguity.
- **Specification requirements:** Sections 10–12.
- **Expected files/components:** Collection/site discovery models and detectors; output mapping models.
- **Tests required:** Synthetic multi-site collections, nested hostname folders, root index, canonical/metadata/link signals, explicit configuration, ambiguous boundaries, mapping-name collisions.
- **Acceptance criteria:** Websites stay logically separate; every inferred boundary records its evidence and confidence.
- **Dependencies:** Milestones 2–4.

### Milestone 7 — Discover HTML files recursively

- **Objective:** Find `.html` and `.htm` files case-insensitively under each website without following external links or treating output as input.
- **Specification requirements:** Sections 15–16.
- **Expected files/components:** Recursive file discovery and per-file failure records.
- **Tests required:** Nested files, extension casing, unreadable files, output exclusion, and site-boundary isolation.
- **Acceptance criteria:** A page read failure does not stop other pages; discovery does not write into or follow links outside the source root.
- **Dependencies:** Milestones 2 and 6.

### Milestone 8 — Load HTML with encoding evidence

- **Objective:** Detect encoding from BOM and HTML metadata, use configured per-site/global fallbacks, and record decoding warnings and replacement-character counts.
- **Specification requirements:** Section 41; section 16's discovery/extraction stages.
- **Expected files/components:** Byte decoder, tolerant HTML loader, encoding-evidence model.
- **Tests required:** BOM, meta charset, http-equiv, configured fallback, malformed bytes, replacement counts, and serious decoding warnings.
- **Acceptance criteria:** Detection source and fallback use are reported; serious decoding problems can route a page to review.
- **Dependencies:** Milestone 7.

### Milestone 9 — Discover per-website templates

- **Objective:** Identify recurring structures using ancestor paths, ids/classes, roles, main/article elements, link density, and repeated site chrome; discount unstable tokens.
- **Specification requirements:** Section 17.
- **Expected files/components:** Structural summaries, template clustering, deterministic template identifiers.
- **Tests required:** Same/different template pages, order-insensitive class tokens, hashed/unstable tokens, and independent websites.
- **Acceptance criteria:** Template discovery is deterministic and never combines patterns across websites.
- **Dependencies:** Milestones 6–8.

### Milestone 10 — Emit discovered-profile recommendations

- **Objective:** Serialize discovered templates as recommendations without changing user configuration or activating recommendations implicitly.
- **Specification requirements:** Section 23.
- **Expected files/components:** Recommendation serializer and output-side `discovered-profiles.yaml` writer.
- **Tests required:** Stable output, no mutation of user configuration, recommendation versus active-rule distinction.
- **Acceptance criteria:** Recommendations are written only under the permitted output metadata location and are never silently promoted to trusted settings.
- **Dependencies:** Milestones 2 and 9.

### Milestone 11 — Score and select content candidates

- **Objective:** Implement configured selectors, discovered-template patterns, positive/negative signals, candidate scores, confidence evidence, and generic fallback behavior.
- **Specification requirements:** Sections 25–29.
- **Expected files/components:** Candidate model, scoring/selection logic, confidence evidence.
- **Tests required:** Main/article/role, H1 and paragraph density, content-like ids/classes, high-link-density candidates, forms/sidebar candidates, selector ordering, and fallback/review outcomes.
- **Acceptance criteria:** No single signal determines content; configured and discovered patterns follow precedence; uncertain results are visible for review.
- **Dependencies:** Milestones 5, 8, and 9.

### Milestone 12 — Classify error pages and confidence

- **Objective:** Detect error, empty, placeholder, redirect-only, and chrome-only pages using multiple signals and explainable confidence.
- **Specification requirements:** Sections 31 and 62.
- **Expected files/components:** Error-page classifier, evidence and confidence models.
- **Tests required:** 404/403/500, empty/placeholder, redirect-only/chrome-only, uncertain cases, and an article discussing “404”.
- **Acceptance criteria:** Error words alone never reject a page; uncertain cases become review items with recorded evidence.
- **Dependencies:** Milestones 8 and 11.

### Milestone 13 — Detect boilerplate conservatively

- **Objective:** Compare pages only within the same website/template, identify repeated chrome conservatively, and retain repeated material when its status is uncertain.
- **Specification requirements:** Sections 30, 34–35.
- **Expected files/components:** Boilerplate comparison and exclusion handling.
- **Tests required:** Repeated nav/footer versus repeated legitimate article text; table-based, single-cell, body-direct, and nested content.
- **Acceptance criteria:** Repetition alone never removes meaningful content; content is not rejected merely because of its HTML tag or location.
- **Dependencies:** Milestones 9, 11, and 12.

### Milestone 14 — Detect titles and directory-based pages

- **Objective:** Implement the full title-source priority, retain exact original titles, handle index/MVC-style routes, and strip branding only when configured or proven.
- **Specification requirements:** Sections 32–33 and 42.
- **Expected files/components:** Title detector and title-source evidence.
- **Tests required:** Configured titles, H1, metadata, Open Graph, structured data, `<title>`, index directory names, filename fallback, and branding cases.
- **Acceptance criteria:** `index.html` does not automatically become `index.md`; frontmatter preserves the exact original title.
- **Dependencies:** Milestones 5, 8, 11, and 12.

### Milestone 15 — Clean HTML while preserving content

- **Objective:** Remove scripts, styles, controls, junk, and spacers without discarding meaningful content based only on tag or location.
- **Specification requirements:** Sections 34–36.
- **Expected files/components:** HTML cleanup and normalized content tree.
- **Tests required:** Specified junk categories, nested content, meaningful content in typically structural tags, empty elements, and JS/CSS leakage.
- **Acceptance criteria:** Cleanup removes specified junk while preserving original wording and meaningful page content.
- **Dependencies:** Milestones 11–14.

### Milestone 16 — Convert ordinary content to Markdown

- **Objective:** Convert headings, paragraphs, emphasis, lists, blockquotes, links, images, horizontal rules, and fenced code; retain meaningful original hrefs and image references.
- **Specification requirements:** Sections 37, 39–40.
- **Expected files/components:** Markdown converter and link/image validation.
- **Tests required:** Supported elements, escaping and blank lines, junk/tracking links, missing image targets, and proof that assets are not copied.
- **Acceptance criteria:** Markdown is readable and faithful; image assets are neither moved nor copied.
- **Dependencies:** Milestone 15.

### Milestone 17 — Handle tables without data loss

- **Objective:** Convert simple tables and select the least-destructive readable representation for complex tables.
- **Specification requirements:** Section 38; preservation requirements in sections 34 and 37.
- **Expected files/components:** Table converter and retained-HTML reporting.
- **Tests required:** Simple, rowspan/colspan, nested, malformed, and single-cell tables.
- **Acceptance criteria:** No table content is silently dropped; pages retaining HTML are reported.
- **Dependencies:** Milestones 15–16.

### Milestone 18 — Sanitize Windows-safe filenames

- **Objective:** Derive filenames from titles and handle reserved names, invalid characters, Unicode normalization, trailing dots/spaces, and length limits.
- **Specification requirements:** Sections 42–43.
- **Expected files/components:** Filename sanitizer and path-length checks.
- **Tests required:** Reserved Windows names, empty/punctuation-only titles, invalid characters, long names, and normalization conflicts.
- **Acceptance criteria:** Sanitization is deterministic and safe; frontmatter titles remain unchanged.
- **Dependencies:** Milestone 14.

### Milestone 19 — Plan names and resolve collisions

- **Objective:** Compute and validate the complete per-site naming plan before writes; keep established names and resolve conflicts using meaningful paths before a stable identity hash.
- **Specification requirements:** Sections 44–48.
- **Expected files/components:** Naming planner, collision groups, resolution evidence.
- **Tests required:** Traversal-order independence, case/Unicode conflicts, established-name stability, meaningful parent/source components, duplicate-looking pages.
- **Acceptance criteria:** No randomness, timestamps, arbitrary counters, or processing order affect names; duplicate-looking pages are never merged or discarded.
- **Dependencies:** Milestones 6, 14, and 18.

### Milestone 20 — Add provenance and content fingerprints

- **Objective:** Generate required quoted frontmatter and SHA-256 fingerprints, using `source_site + source_html` as authoritative identity.
- **Specification requirements:** Sections 49, 51–52.
- **Expected files/components:** Provenance model/writer and source/output fingerprint helpers.
- **Tests required:** YAML escaping, forward-slash relative paths, no absolute paths, byte-exact source hashes, and output-modification detection.
- **Acceptance criteria:** Identity is stable; optional metadata is included only when reliable.
- **Dependencies:** Milestones 6, 8, 14, and 19.

### Milestone 21 — Create site and collection manifests

- **Objective:** Persist required manifest fields, site mappings, discovery evidence, totals, status, warnings, and report references.
- **Specification requirements:** Sections 10, 13–14, and 50.
- **Expected files/components:** Per-site and collection manifest schemas and serializers.
- **Tests required:** Required fields, versions/fingerprints, accurate processed counts, and corrupt-manifest handling.
- **Acceptance criteria:** Counts reflect actual processing; unsafe ownership ambiguity from a corrupt manifest stops the run.
- **Dependencies:** Milestones 6 and 19–20.

### Milestone 22 — Verify ownership and write atomically

- **Objective:** Verify manifest identity, frontmatter, output fingerprint, and expected path before replacement; use output-root temp files, flush/verify, replace atomically, then update manifests atomically.
- **Specification requirements:** Sections 5 and 55–57.
- **Expected files/components:** Atomic writer, ownership verifier, interrupted-run recovery.
- **Tests required:** Provenance mismatch, modified output, interrupted temp writes, temp cleanup ownership, and path revalidation before every write.
- **Acceptance criteria:** Incomplete outputs are not treated as success; manifests never claim an unwritten document.
- **Dependencies:** Milestones 2 and 20–21.

### Milestone 23 — Implement safe rerun decisions

- **Objective:** Apply all rerun states and policies, including preservation of missing sources/sites and protection of unknown or human-modified outputs.
- **Specification requirements:** Sections 53–54 and 58.
- **Expected files/components:** Rerun planner and policy handling.
- **Tests required:** New, unchanged, source-changed/output-unmodified, output-modified/source-unchanged, both changed, missing source/site, different provenance, and policy variants.
- **Acceptance criteria:** Reruns converge safely; no implicit deletion, destructive synchronization, or overwrite of unowned/modified content.
- **Dependencies:** Milestones 19–22.

### Milestone 24 — Add reports, logging, failure isolation, and performance controls

- **Objective:** Produce collection/site reports, console and output-side logs, isolate failures at the required scope, and bound concurrency/cancellation.
- **Specification requirements:** Sections 62–66.
- **Expected files/components:** Report writers, logging, failure result models, bounded processing controls.
- **Tests required:** JSON/CSV/Markdown fields; normal/verbose logging; continued processing after page/template/site failures; global safety stop; cancellation; deterministic results.
- **Acceptance criteria:** A successful write is logged only after completion; failures are explicit and counts reflect actual processing.
- **Dependencies:** Milestones 6–23.

### Milestone 25 — Implement analyze mode

- **Objective:** Run collection discovery and analysis while writing nothing.
- **Specification requirements:** Sections 8–9 and 60; section 68.
- **Expected files/components:** `analyze` command and console-only analysis output.
- **Tests required:** Filesystem snapshot before/after; site/template/content/error summaries; zero writes.
- **Acceptance criteria:** Analyze writes no reports, metadata, temp files, or other output.
- **Dependencies:** Milestones 3–14 and 24.

### Milestone 26 — Implement dry-run mode

- **Objective:** Compute extraction decisions, naming plan, fingerprints, rerun states, and reports without writing converted Markdown.
- **Specification requirements:** Sections 8–9 and 59; section 68.
- **Expected files/components:** `dry-run` command and output-side report/state writers.
- **Tests required:** All proposed action types; confirm reports/state stay in `.extractor` and no Markdown is produced.
- **Acceptance criteria:** Reports show planned actions; dry-run never creates converted documents.
- **Dependencies:** Milestones 2–24.

### Milestone 27 — Implement explain mode

- **Objective:** Explain one page's discovery evidence, profile/rule precedence, candidates/scores, selected content, title source, confidence, filename/collision, rerun state, and warnings.
- **Specification requirements:** Sections 8 and 61.
- **Expected files/components:** `explain --page` command and explanation model.
- **Tests required:** Configured selector, heuristic selection, ambiguous/review case, missing page, and collision/rerun explanation.
- **Acceptance criteria:** Output covers every explanation item in the specification and writes nothing.
- **Dependencies:** Milestones 5–24.

### Milestone 28 — Integrate extraction end to end

- **Objective:** Wire discovery, planning, conversion, ownership checks, safe writes, rerun behavior, reports, and logging into `extract`.
- **Specification requirements:** Sections 2, 8–16, 49–58, 63–66, 70–71.
- **Expected files/components:** `extract` command and orchestration; `docs/extraction.md`; `docs/reruns.md`.
- **Tests required:** Synthetic multi-site end-to-end extraction, rerun convergence, source immutability, page/site failure continuation, and output layout.
- **Acceptance criteria:** Output remains in the required site/collection layouts; converted documents have provenance; manual edits are protected.
- **Dependencies:** Milestones 1–24.

### Milestone 29 — Complete automated tests and acceptance fixes

- **Objective:** Close requirement-level test gaps and resolve build/test failures without expanding scope.
- **Specification requirements:** Sections 67–69; section 68, steps 34–38.
- **Expected files/components:** Synthetic fixtures and focused tests across Safety, Discovery, Configuration, Extraction, Naming, Reruns, Markdown, and Modes.
- **Tests required:** Every category in section 67: safety, discovery, configuration/precedence, templates, extraction/preservation, errors, titles/MVC, Markdown, filenames, provenance, reruns, and modes.
- **Acceptance criteria:** Solution builds, automated tests pass, and the example configuration validates.
- **Dependencies:** Milestones 1–28.

### Milestone 30 — Run controlled archive analysis and dry-run

- **Objective:** After synthetic acceptance passes, inspect the archive collection operationally: run analyze first, and run dry-run only if analyze succeeds.
- **Specification requirements:** Section 68, steps 39–41; sections 69–70.
- **Expected files/components:** No core feature expected; use application-generated reports.
- **Tests required:** Confirm source files remain unchanged; review mappings, templates/rules, probable error pages, collisions, low-confidence pages, modified outputs, missing sources, and safety concerns.
- **Acceptance criteria:** Findings and blockers are reported. Do **not** run full extraction without explicit user instruction.
- **Dependencies:** Milestones 25–29.

### Milestone 31 — Final acceptance and operational handoff

- **Objective:** Confirm end-to-end acceptance against the specification and document remaining limitations or review items.
- **Specification requirements:** Sections 69–72.
- **Expected files/components:** Directly related documentation updates only if operational results reveal a needed clarification.
- **Tests required:** Final build, test suite, example-config validation, and confirmation of non-destructive analyze/dry-run behavior.
- **Acceptance criteria:** Every acceptance criterion has evidence; no full extraction occurs without explicit authorization.
- **Dependencies:** Milestones 29–30.

## Cross-milestone requirements

- **Source safety and non-destructive behavior:** Milestones 2, 6–8, 10, 20–23, and 25–31.
- **Website isolation and provenance identity:** Milestones 6, 9–11, and 19–23, 28, 30.
- **Uncertainty, confidence, and review routing:** Milestones 9–14 and 24–27.
- **Determinism:** Milestones 5–6, 9–11, 19, and 24–27.
- **Manual-edit and rerun protection:** Milestones 20–23, 28, and 30–31.
- **Reports, logs, counts, and failure isolation:** Milestones 21, 24–31.
- **Content preservation:** Milestones 11–17, 20, and 28–31.
- **Test coverage:** Add focused tests in each milestone; complete the specification-wide test inventory in milestone 29 and validate operationally in milestones 30–31.

## Requirement-to-milestone coverage

| Specification section(s) | Milestone(s) |
|---|---|
| 1–3 — Role, mission, guiding principle | 1, 6–28 |
| 4–5 — Source safety and path validation | 2, 22–23, 25–28, 30–31 |
| 6–7 — Technology and solution structure | 1 |
| 8–9 — CLI and operating modes | 1, 25–28 |
| 10–16 — Collection, website mapping, output organization, file discovery, processing model | 6–8, 21, 28 |
| 17–19 — Templates, configurability, precedence | 3–5, 9–11 |
| 20–23 — Example configuration, inheritance, validation, recommendations | 3–4, 10 |
| 24–26 — Rule matching, required match, multiple selectors | 5, 11 |
| 27–30 — Content detection signals and boilerplate | 11, 13 |
| 31–33 — Error pages, titles, MVC/directory pages | 12, 14 |
| 34–41 — Preservation, junk/HTML cleanup, Markdown, tables, links, images, encoding | 8, 13, 15–17 |
| 42–48 — Filename source/safety, naming plan, collisions, stability, duplicates | 14, 18–19 |
| 49–52 — Provenance, manifests, fingerprints | 20–21 |
| 53–58 — Reruns, ownership, atomic writes, recovery, non-destructive policy | 22–23 |
| 59–62 — Dry-run, analyze, explain, confidence | 12, 24–27 |
| 63–66 — Reports, logging, failure isolation, performance | 24–28 |
| 67–68 — Automated tests and implementation order | 1–31, especially 29–31 |
| 69–71 — Acceptance, operational model, preservation rules | 2, 13–17, 20–24, 28–31 |
| 72 — First-action instructions | 1, 30–31 |

**Coverage check:** Sections 1–72 are mapped. Cross-cutting requirements are explicitly identified above; no specification section is intentionally omitted or weakened.
