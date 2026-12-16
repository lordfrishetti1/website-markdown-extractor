# Confidence-Model Audit and Improvement Plan

Audit scope: read-only review of the existing v1.1 confidence model, the churchofchrist dry-run report, and representative archive pages.

## Executive conclusion

The current extraction-confidence value is a normalized linear heuristic score for **content-candidate selection**. It is not a calibrated probability, and it is not an overall extraction-quality score. The score range is 0.0-1.0, but the implementation never calibrates that range against manually reviewed outcomes.

The main confirmed defect is misleading reporting: one `confidence` field is currently used for candidate selection, error-page information, and page/disposition warnings, while completeness, boilerplate certainty, Markdown structure, and final output quality are independent or not represented in it. This can produce a low numeric score alongside a page that is clearly ready and output-quality-valid.

There is no evidence that the representative low scores cause unsafe extraction. The shared disposition service keeps 165 churchofchrist pages ready when candidate selection succeeds and the error-page result is decisive. The v1.1 design also correctly separates `NEW`/`NEEDS-REVIEW` processing state from candidate confidence and output validity.

## 1. Existing implementation map

### Candidate generation and selection

- `ContentCandidateScoringService` defines the base thresholds: minimum qualified candidate score 52, minimum BODY fallback score 48, and ambiguity margin 5. It requires at least two positive evidence categories for normal selection.
- Candidate fallback is BODY-only at 48 or more with at least three positive evidence categories and no competing qualified candidate.
- A nested winner is preferred when a BODY winner contains a qualifying nested candidate.
- An unrelated competitor within 5 points produces review instead of a selection.

Relevant locations:

- [ContentCandidateScoringService.cs](/J:/Content Extraction/src/WebsiteMarkdownExtractor/Discovery/ContentCandidateScoringService.cs:9)
- [ContentCandidateScoringService.cs](/J:/Content Extraction/src/WebsiteMarkdownExtractor/Discovery/ContentCandidateScoringService.cs:730)

### Every positive and negative scoring signal

Positive signals:

| Signal | Impact | Evidence category |
|---|---:|---|
| MAIN landmark | +16 | landmark |
| ARTICLE landmark | +16 | landmark |
| `role=main` | +14 | landmark |
| Heading followed by at least 60/half configured characters | +7 | document-structure |
| Heading with less text | +2 | document-structure |
| Two or more meaningful paragraphs | +12 | document-structure |
| One meaningful paragraph | +5 | document-structure |
| Multiple meaningful list items | +4 | document-structure |
| Blockquote | +3 | document-structure |
| Substantive table | +4 | document-structure |
| Two or more substantial text blocks | +9 | text-block-density |
| One substantial text block | +6 | text-block-density |
| Strong text-to-markup density with at least 120 characters | +10 | text-block-density |
| Historical prose BODY: at least 120/half minimum characters, allowed link density, one substantial block | +12 | text-block-density |
| Direct substantial P | +7 | text-block-density |
| Citation/caption/footnote structure | +2 | document-structure |
| At least the configured minimum readable characters | +14 | readable-prose |
| Half-minimum through below minimum readable text | +7 | readable-prose |
| Link density at or below 20% or the configured maximum | +7 | readable-prose |
| Moderate link density | +3 | readable-prose |
| Two or more sentence-like passages | +4 | readable-prose |
| Content-like ID/class token | +8 | content-identity |
| Configured title proximity/H1 | +5 | document-context |
| Author/date metadata | +4 | document-context |
| Structured article metadata associated with candidate | +4 | document-context |
| Matching recurring template evidence | +9 | template-pattern |

Negative signals:

| Signal | Impact |
|---|---:|
| Fewer than 40 readable characters | -14 |
| Link density above configured maximum | -18 |
| Interface-like ID/class token | -13 |
| NAV/HEADER/FOOTER/ASIDE element | -11 |
| Form controls | -13 |
| Four or more interactive controls | -7 |
| Hidden interactive controls | -6 |
| Search controls | -7 |
| Five or more short links | -8 |
| Interface-language term | -4 |
| Candidate inside configured exclusion | -25 |

The raw score is clamped to 0-100 and divided by 100. It is therefore a normalized bounded heuristic, not a calibrated probability.

### Configured and fallback behavior

- Configured `first-match` and `combine` modes can select configured candidates differently from heuristic ranking.
- Configured `score` mode ranks configured matches using the same heuristic.
- Required selector misses prevent generic fallback and require review.
- Missing non-required selectors permit generic fallback.
- Generic fallback is classified by whether the selected element has recurring-template evidence. A generic fallback adds no separate numeric penalty in the candidate score itself.

The `generic-fallback` label is therefore a source/method label, not a 0.68 fixed penalty. It happens to select the same 68-point historical BODY profile frequently because those pages share the same structure and signals.

### Error, boilerplate, and disposition behavior

- Error classification is separately explained and can reject, review, or continue a page.
- Substantial selected content suppresses article false positives.
- Boilerplate is conservative: recurring template evidence plus independent interface evidence is required for automatic exclusion.
- Page disposition is shared by dry-run and extract and is decided before individual output quality validation.
- `lowConfidenceAction` controls only candidate or insufficient-content review behavior. It does not recalculate candidate confidence.
- Output quality is a separate valid/review gate.
- Dry-run reports processing status, candidate confidence, error status, boilerplate evidence, quality validity, and warnings independently.

Relevant locations:

- [PageDispositionDecision.cs](/J:/Content Extraction/src/WebsiteMarkdownExtractor/Discovery/PageDispositionDecision.cs:1)
- [ErrorPageClassifier.cs](/J:/Content Extraction/src/WebsiteMarkdownExtractor/Discovery/ErrorPageClassifier.cs:1)
- [DryRunModels.cs](/J:/Content Extraction/src/WebsiteMarkdownExtractor/Reporting/DryRunModels.cs:1)

## 2. Representative churchofchrist score reconstruction

The existing conversion report was read for the five examples. A read-only `explain` run recovered the complete positive evidence for the selected or competing candidates. The report and explain command both use the same candidate-scoring implementation.

| Page | Report confidence | Selected/fallback method | Candidate score | Breakdown |
|---|---:|---|---:|---|
| 010500-b.htm | 0.68 | Generic fallback, BODY | 68 | 12 multiple paragraphs + 9 multiple text blocks + 10 text density + 12 historical prose BODY + 14 readable length + 7 low-link density + 4 sentence density |
| 010500.htm | 0.68 | Generic fallback, BODY | 68 | Same 68-point positive breakdown |
| 010900-b.htm | 0.68 | Generic fallback, BODY | 68 | Same 68-point positive breakdown |
| 030600-a.htm | 0.64 | Generic fallback, BODY | 64 | 68-point base profile - 4 for interface-language term `advertising` |
| 031300-a.htm | 0.56 | Generic fallback, nested DIV | 56 | 12 multiple paragraphs + 9 multiple text blocks + 10 text density + 14 readable length + 7 low-link density + 4 sentence density |

Why the values repeat:

1. The historical pages have almost identical structural profiles.
2. Fixed bonuses for paragraph count, text-block count, text density, text length, link density, and sentence density dominate.
3. The BODY candidate's fixed profile produces the same 68-point score on several layouts.
4. Generic fallback is not independently capped in the code. The 031300-a result becomes 56 because candidate-selection logic deliberately prefers a qualifying nested DIV over the 68-point BODY wrapper.
5. The 030600-a 64-point result is a 68-point profile minus the single interface-language penalty.

No representative page currently receives a score from boilerplate removal confidence, content completeness, Markdown structural fidelity, or output-quality validation.

## 3. Audit findings

### Confirmed defects

1. `confidence` is ambiguous: one 0.0-1.0 field combines candidate-scoring features but is not a probability or end-to-end quality estimate.
2. Reports call 0.68 or 0.56 "low confidence" without a score-breakdown denominator or enough meaning for operators.
3. A warning that generic fallback was used can coexist with successful extraction and valid output. This is logically explainable but is currently easy to misread.
4. Generic fallback does not receive an explicit and consistent numeric confidence treatment across layouts. Its meaning is inferred from the selected candidate and source label.
5. Template evidence is not always meaningful. Individual P candidates can receive +9 recurring-template evidence even though selection is likely to prefer the aggregate BODY candidate or nested document container.
6. There is no completeness score: the model does not evaluate missing beginning/ending sections, disconnected regions, or output-retention ratios.
7. Final Markdown structure is not included in candidate confidence.
8. Boilerplate contamination certainty is independent and not reflected in the candidate score.

### Design weaknesses

1. Fixed structural bonuses dominate different-quality pages.
2. Link-density and text-length thresholds act as linear thresholds rather than calibrated contributions.
3. Metadata availability is mixed into candidate evidence, for example author/date and title proximity; missing metadata is not penalized directly, but availability can create a positive boost.
4. Candidate score and error-page confidence use separate confidence concepts.
5. Warning text is insufficient for explaining acceptance: "low confidence" and "generic fallback" do not explain why review is not required.
6. Existing detailed candidate evidence is available internally and in `explain`, but normal JSON/CSV/Markdown reports do not expose a compact dimension breakdown.

### Unverified hypotheses

1. The 68-point historical profile may be inflated by repeated BODY/div structure rather than measured extraction accuracy.
2. Template evidence may improve candidate ranking in some layouts but be repetitive and low information in the churchofchrist historical collection.
3. Interface-language and link penalties may be overly sensitive to legitimate article vocabulary or citation-heavy pages.
4. Nested DIV selection in 031300-a may improve selection but may also omit siblings until completeness evidence is added.

These hypotheses require manually reviewed fixtures and calibrated measurements; they are not current confirmed defects.

## 4. Confidence dimensions and overall architecture

Recommended separate dimensions:

- **Selection confidence**: correctness of the selected meaningful content container.
- **Boilerplate-confidence**: certainty that recurring/non-document infrastructure was identified and removed.
- **Completeness-confidence**: confidence that the document begins and ends appropriately and retains meaningful sections.
- **Structure-confidence**: fidelity of headings, paragraphs, lists, quotations, tables, outlines, images, emphasis, and preformatted content.
- **Metadata-confidence**: separate title/author/date/URL/website confidence; missing optional metadata must not reduce content quality.
- **Validity-confidence**: YAML, Markdown, unsafe content, broken links, assets, and output diagnostics.
- **Disposition**: accepted/rejected/skipped/review, derived from independent policies rather than a single blended number.

Recommended architecture:

1. Keep a deterministic selection score for candidate ranking.
2. Add independent evidence reports and review flags for boilerplate, completeness, structure, metadata, and validity.
3. If a single backward-compatible overall confidence remains necessary, calculate it only as a clearly named diagnostic and document that it is a weighted composite.
4. Never use metadata or validation as raw candidate-score penalties. They belong in independent dimensions.
5. Use independent hard gates for error rejection and output-validity failure.

## 5. Proposed normalization and weighting

Use bounded component scores 0.0-1.0:

- `selection`: weighted evidence/ambiguity model.
- `boilerplate`: confidence of confirmed removals and uncertain preserved regions.
- `completeness`: retention/range/region measurements.
- `structure`: post-conversion structural fidelity or a limited deterministic structural-quality score.
- `metadata`: maximum of per-field confidence rather than an aggregate penalty.
- `validity`: pass=1.0 or a fixed per-severity deduction.

Evidence should be additive or multiplicative rather than an unbounded raw sum. Use:

- Positive evidence as capped boosts.
- Negative evidence as capped deductions.
- Candidate ambiguity and competitor separation as independent confidence deductions.
- Generic fallback as a source attribute plus a modest uncertainty deduction only if a future calibrated model supports it.
- Template evidence as corroboration, never as a substitute for observed content quality.
- Missing metadata as neutral for content confidence.
- Hard output failures remain separate and should set disposition to failure/review regardless of composite score.

Do not assume equal weights. Calibration should determine relative weights and thresholds.

## 6. Proposed review policy

Keep the shared page-disposition service and preserve these rules:

1. Error rejection remains a decisive hard gate.
2. Output-quality failure remains independent and may not be bypassed.
3. A successful candidate plus decisive error classification remains ready even if candidate confidence is numerically low.
4. Confidence categories alone must not override a selected candidate or error classification.
5. Ambiguous competitors and insufficient candidate evidence require review or the configured skip/extract action.
6. Human review should be triggered by explicit completeness, boilerplate, or structural uncertainty, not merely by generic fallback.
7. Acceptance and review decisions should be explained by evidence, source method, and hard gates in normal reports.

The current 165-ready/4-review churchofchrist disposition should not be globally reclassified merely by changing confidence presentation.

## 7. Calibration methodology

No current code or report evidence demonstrates empirical calibration. The existing numeric scores should remain heuristics until manually reviewed labels exist.

Recommended evaluation dataset:

- At least one representative set of historical HTML websites.
- Modern semantic HTML.
- Table-layout sites.
- WordPress archives.
- Navigation-only pages.
- Error and redirect pages.
- Documents missing metadata.
- Documents with substantial boilerplate.
- Documents with complex tables and outlines.
- Expected extraction results reviewed by a human.

For each fixture, store:

- Source HTML hash and provenance.
- Human quality label: correct, mostly complete, missing content, wrong container, contaminated boilerplate, structural loss, or rejected.
- Expected selected content/container.
- False-positive and false-negative selection outcomes.
- Review-decision outcome.
- Output-validity diagnostics.

Recommended metrics:

- Selection precision/recall.
- Container overlap against the human-reviewed expected region.
- False review and missed review rates.
- Error-page false rejection and false acceptance.
- Completeness/boilerplate/structure label accuracy.
- Confidence calibration error, Brier score, and reliability diagrams if probabilities are ever claimed.
- Threshold sensitivity for review decisions.

Recommended threshold process:

1. Reproducible fixtures run on a fixed build.
2. Labels are permanent synthetic fixtures or immutable reviewed real examples.
3. Split the labeled data between tuning and held-out verification.
4. Report false-positive and false-negative rates at proposed thresholds.
5. Test dry-run/extract disposition agreement.
6. Preserve existing dispositions unless measured changes are deliberate and reported.

Unreviewed extracted Markdown must not become calibration ground truth.

## 8. Explainable reporting format

Keep normal reports compact:

- `confidence.selection`
- `confidence.boilerplate`
- `confidence.completeness`
- `confidence.structure`
- `confidence.metadata`
- `confidence.validity`
- `confidence.overall` only if compatibility requires it
- `selection.source`
- `selection.status`
- `disposition.kind`
- `disposition.reason`
- `warnings`

Provide detailed candidates and signal deltas only in JSON diagnostics or `explain`:

- Candidate path/selector
- Raw and normalized score
- Positive and negative signals with deltas
- Evidence category
- Alternative candidates and rejection reason
- Score separation
- Template evidence
- Boilerplate uncertainty
- Completeness uncertainty
- Structure warnings
- Output validity

CSV should expose only stable summary fields unless the existing schema is extended by a separate diagnostics export.

## 9. Compatibility and migration

No replacement model should be implemented during this audit. A future implementation should:

- Preserve source HTML and existing production Markdown.
- Preserve filenames and collision behavior.
- Preserve human-edit protections and rerun fingerprints.
- Preserve manifest and frontmatter compatibility.
- Preserve deterministic output.
- Preserve the shared page-disposition service.
- Preserve strong error rejection and output-quality validation.
- Add fields additively to JSON/CSV/Manifest/report schemas.
- Use schema/version/feature migration where existing consumers expect a single field.
- Report when confidence meaning or disposition calculations change.
- Never overwrite existing output solely because a numeric score changed.

Recommended migration strategy:

1. Add new dimensions beside `extraction_confidence`.
2. Mark `extraction_confidence` as the legacy candidate heuristic during the transition.
3. Add a new overall field only after calibration.
4. Keep legacy fields populated until consumers migrate.
5. Add explicit report schema version metadata.
6. Compare old/new disposition decisions on fixtures before enabling a threshold change.

## 10. Existing milestone coverage

The v1.1 implementation plan is complete. Confidence improvements are only partially covered:

- Milestone 36 covers metadata extraction/confidence, but should remain separate from content confidence.
- Milestone 39 covers output/frontmatter validity.
- Milestone 40 covers reporting and explain/dry-run integration.
- Milestone 43 covers synthetic historical regressions.
- Milestone 44 covers end-to-end disposition and rerun stability.

No existing milestone should be duplicated. Future confidence work can be planned as a separate post-audit milestone or accepted as acceptance-criteria additions to the relevant reporting/quality regressions, without changing the completed milestones.

Suggested acceptance criteria for future work:

- Compact JSON/CSV/Markdown dimension summaries.
- Detailed signal breakdown available in `explain`.
- `generic-fallback` never itself implies low quality or human review.
- Missing metadata is neutral to content confidence.
- Output-invalid pages cannot become ready.
- Error rejection and disposition remain consistent between dry-run and extract.
- A calibrated probability is named and documented as such only after representative labeled evaluation.
- Held-out regressions prove no global 165-ready churchofchrist reclassification.

## 11. Classification of recommendations

### Confirmed defects

- Confidence is heuristic rather than probabilistic.
- Confidence meaning is conflated across candidate selection and reporting.
- Normal reports do not explain why low confidence is acceptable.
- No completeness or post-conversion structural dimension exists.

### Design weaknesses

- Fixed bonuses and penalties dominate.
- Template evidence and generic fallback are not normalized dimensionally.
- Metadata availability can affect candidate ranking.
- Independent review dimensions are not shown as one compact model.

### Unverified hypotheses

- 68-point fixed profiles are inflated.
- Repeated template evidence is low-information for the current archive.
- The 030600-a penalty or 031300-a nested selection may differ in quality.

### Recommended improvements

- Separate dimensions and hard gates.
- Add compact evidence breakdown and detailed explain output.
- Calibrate with manually labeled fixtures.
- Preserve legacy fields and add fields additively.

### Optional future enhancements

- Reliability/calibration curves.
- Per-field metadata confidence UI.
- Structural overlap scoring against reviewed source regions.
- Collection-level confidence distributions and drift detection.

## 12. Supplement: bounded real-world validation across the complete `L:\` corpus

### Purpose

The churchofchrist audit established that the existing score is a bounded heuristic and identified the need for manually labeled, calibrated outcomes. It does not prove that the heuristic behaves consistently across the complete archived corpus. The `L:\` corpus should therefore be used as a read-only stratification and review source, not as an unreviewed source of ground truth.

The initial corpus inventory showed several materially different populations: the 47-website `L:\999 - Websites\CoC` collection, category collections under `L:\Website Consolidation`, a separate source-of-truth collection, and modern or cached website collections under `L:\Websites`. These populations are expected to exercise historical FONT/BR/paragraph layouts, modern WordPress-style markup, table layouts, navigation-heavy pages, and error or redirect records differently.

No entire collection should be parsed into memory for calibration. The sampling process should scan filenames and aggregate counts locally, load only selected page files, and preserve source hashes.

### Where corpus sampling strengthens the earlier recommendations

1. **Churchofchrist repetition is not sufficient.** The repeated 68-point profile may be representative of one layout family but cannot establish general score calibration.
2. **Website diversity is necessary.** Calibration labels must span independent websites so shared templates do not turn the same boilerplate pattern into repeated pseudo-independent examples.
3. **Modern and historical layouts need separate strata.** Semantic `<article>/<main>` pages, WordPress archives, FONT/BR pages, and table-layout pages may receive different candidate evidence.
4. **Hard negative cases must be represented.** Navigation-only, redirect-only, error, login, placeholder, and interstitial pages test false acceptance and rejection.
5. **Metadata independence needs proof.** Pages with missing, conflicting, or absent author/date metadata should be compared against otherwise similar pages to verify that content confidence does not decline merely from metadata gaps.
6. **Boilerplate and completeness need independent review.** Pages with substantial boilerplate, repeated furniture, missing sections, or mixed article/sidebar regions test weaknesses that the single candidate score does not measure.
7. **Tables and complex structure need human labels.** Complex tables, nested tables, outlines, blockquotes, and historical formatting test the separate structure-confidence and completeness dimensions.
8. **Disposition thresholds need held-out validation.** The complete corpus should measure whether ready/review/reject decisions remain stable after confidence presentation or model changes.

### Bounded stratified sample

Use a fixed, reproducible protocol:

- **Target size:** 96 HTML pages.
- **Website count:** at least 24 websites.
- **Maximum weight:** no more than 6 pages from one website.
- **Strata:** 8 strata, 12 pages per stratum.
- **Seed:** a documented deterministic random seed applied after stable website and file sorting.
- **Oversampling:** retain 12 replacement candidates per stratum in case a page is unreadable or duplicates a selected site.
- **Pilot inspection:** load only 12-16 selected files in the application, one small handful per stratum, for model inspection. The expanded review set should be processed through fixtures or read-only commands rather than by loading the corpus into context.
- **Review split:** 64 tuning pages and 32 held-out pages. Stratify the split across both strata and websites.
- **Ground truth:** every selected page requires a human label; an unreviewed extraction report is not ground truth.

Recommended strata:

| Stratum | Target | Required variations |
|---|---:|---|
| Historical prose | 12 | Church/sermon/lesson pages, FONT/BR or legacy table markup |
| Modern semantic | 12 | `<article>/<main>`, WordPress or contemporary CSS frameworks |
| Table-layout content | 12 | Genuine data tables, layout tables, nested or article tables |
| WordPress/archive | 12 | Posts, archives, category pages, and site-specific templates |
| Navigation-heavy | 12 | Navigation, menus, sidebars, tag clouds, login/account controls |
| Error/redirect/non-content | 12 | 404/403/500/IIS/Apache, redirect-only, maintenance, placeholder |
| Metadata-sparse or conflicting | 12 | Missing author/date, conflicting dates, owner/quoted attribution |
| Complex structure/boilerplate | 12 | Lists, outlines, quotations, tables, repeated furniture, missing sections |

Each stratum should include at least four independent websites. The 96-page sample should not be dominated by a single archive or mirrored collection. Separate copies of the same site should be de-duplicated before sampling.

### Selection procedure

1. Inventory HTML file paths and sizes without loading file contents.
2. Detect a bounded set of layout/content features by reading a small prefix or using existing local parsers: semantic elements, tables, navigation, WordPress signatures, historical tags, error phrases, metadata, and candidate text length.
3. Exclude duplicate source copies and already-known fixture paths.
4. Stratify by website, layout family, content category, and file size.
5. Sort by stable source hash or relative path, apply the fixed seed, and select within each stratum.
6. Replace only unreadable or duplicate selections with the preselected replacement list.
7. Record source path, hash, website, layout family, stratum, split, and existing report values.
8. Preserve `L:\` read-only and use disposable output locations outside the archive.

### Labeling and metrics

For each sampled page, manually assign:

- Correct, mostly complete, missing content, wrong container, contaminated by boilerplate, structural loss, or error/rejected.
- Expected selected region or container.
- Completeness severity.
- Boilerplate removal certainty.
- Structural fidelity for headings, lists, tables, quotations, images, and preformatted text.
- Metadata reliability for title, author, date, URL, and website identity.
- Output validity and disposition.

Do not use unreviewed extracted Markdown as ground truth.

Recommended metrics:

- Container precision/recall and overlap with the reviewed expected region.
- False-ready and false-review rates.
- Error false rejection and false acceptance.
- Boilerplate contamination and protected-content loss.
- Completeness misses.
- Structural fidelity and output-validation failure.
- Score calibration error for a future probability claim.
- Review-threshold sensitivity and held-out disposition stability.
- Per-website clustering effects to detect leaked template similarity.

### Sampling observations

The bounded model probes showed that real layouts can differ substantially:

- `gjcoc.us\http.html` is an error-style WordPress page whose top candidate score is 0.28 and whose explain disposition is rejected.
- `www.biblebanner.com\anchor.html` is a table-layout historical page with a 0.31 BODY/table candidate profile and low extraction confidence.
- `padfield_com\aboutsit.html` is a historical table-layout page whose BODY score is 0.60 and whose nested table scores 0.48.

These examples support stratifying by semantic layout and error status rather than relying only on candidate score or word count. They are pilot observations, not calibration labels.

### Milestone incorporation

This strategy should be incorporated into existing v1.1 milestones rather than creating a duplicate confidence milestone:

- **Milestone 32:** add real error/redirect/placeholder representatives to the error-classification acceptance set.
- **Milestone 33:** add sampled genuine, layout, and complex table pages to table classification acceptance.
- **Milestone 34:** add sampled repeated furniture and protected article cases to boilerplate acceptance.
- **Milestone 35:** add sampled legacy and modern structural layouts to text/structure fidelity comparisons.
- **Milestone 36:** add metadata-sparse/conflicting/cross-language pages to metadata and language validation.
- **Milestone 37:** add archive asset variants to missing-image and asset-resolution acceptance.
- **Milestone 39:** require held-out output validity, low-retention, and structural-loss labels.
- **Milestone 40:** include compact real-sample dimension summaries and explain/dry-run parity in reporting acceptance.
- **Milestone 43:** use the 96-page reviewed set or a permanently reduced reviewed fixture subset for comprehensive real-layout regression coverage.
- **Milestone 44:** require held-out disposition agreement and source/hash preservation at end-to-end acceptance.

No confidence-model implementation or threshold change belongs in this supplement. Any future scoring implementation should consume the reviewed tuning set and verify it first against the held-out set, while preserving existing page-disposition behavior unless a measured change is approved.
