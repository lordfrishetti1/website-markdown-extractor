# Confidence-Model Implementation Gap Analysis v1.1

Investigation scope: verify the recommendations in `docs/Confidence-Model-Audit-v1.1.md` against the current C# implementation. This is a planning and gap-analysis document only.

## 1. Executive summary

The confidence audit recommendations are **not fully implemented**.

The current application has a mature deterministic heuristic for content-candidate selection, a separate error classifier, a separate boilerplate classifier, separate metadata and language confidences, output-quality validation, and a shared page-disposition service. It also reports many of these values in JSON/CSV/Markdown, manifests, dry-run state, and `explain`.

The major remaining gaps are:

- The public extraction-confidence value remains a normalized candidate-selection heuristic, not an overall extraction-quality measure or calibrated probability.
- Fixed bonuses and penalties still dominate candidate scoring.
- Generic fallback has no independent numeric calibration or dimension; it is a source label plus candidate evidence.
- Boilerplate, completeness, structural fidelity, metadata, language, and output validity are not represented as a single coherent set of component confidences.
- Content completeness has no explicit implementation or score.
- Structural-fidelity confidence is not calculated as a post-conversion confidence dimension.
- Metadata availability can provide positive candidate evidence; missing metadata is not itself a candidate penalty, but metadata is not fully independent.
- Normal reporting and `explain` expose evidence, but not the recommended compact six-dimension confidence model.
- No empirical calibration dataset or held-out real-world ground truth is implemented.
- The 96-page sampling protocol exists only as a recommendation; no permanent calibrated dataset or labels are present.

Classification counts for the audited recommendations:

| Status | Count |
|---|---:|
| IMPLEMENTED | 8 |
| PARTIAL | 8 |
| MISSING | 3 |
| DIFFERENT | 1 |
| NOT APPLICABLE | 0 |

The current confidence score is heuristic and not sufficiently validated as a probability or end-to-end quality estimate. The warning and disposition systems generally agree in the implementation, but the terminology can be ambiguous because numeric candidate confidence, error-page confidence, processing status, and review readiness are reported as if they were the same concept.

## 2. Current confidence architecture

The implementation currently uses several independent confidence mechanisms:

1. **Content-candidate heuristic**
   - `ContentCandidateScoringService.ScoreElement`
   - Raw additive score in points
   - Clamp to 0-100
   - Divide by 100
   - Stored as `ScoredContentCandidate.Confidence`
   - Used as `ContentCandidateSelectionResult.Confidence`

2. **Candidate selection policy**
   - Minimum score 52
   - Minimum evidence categories 2
   - BODY fallback minimum 48
   - Ambiguous competitor margin 5
   - `ChooseCandidate`

3. **Error-page confidence**
   - `ErrorPageClassifier.DetermineContentConfidence`
   - Classifies page as High/Medium/Low/Rejected
   - Uses generic fallback, loading review, link density, text length, title, chrome ratio, candidate trust, and review state
   - This is separate from candidate numeric confidence

4. **Boilerplate confidence**
   - `BoilerplateDetectionService`
   - Decisions are High/Medium/Low
   - Recurrence and context determine Exclude/Preserve/NeedsReview
   - It does not feed back into candidate numeric confidence

5. **Metadata confidence**
   - `MetadataExtractionService`
   - Author/date confidence is High/Medium/Low
   - Converts to 0.90/0.65/0.35 in extract reporting
   - Separate from candidate confidence

6. **Language confidence**
   - `LanguageDetectionService`
   - Fixed heuristics and script evidence
   - English: 0.72 or 0.92
   - Mixed: 0.78
   - Non-Latin script: 0.82
   - Separate from candidate confidence

7. **Output-validity confidence**
   - `OutputQualityValidator`
   - Hard-error and review-recommendation model
   - No numeric validity score
   - Independent of candidate confidence

8. **Table confidence**
   - `TableAnalyzer` assigns fixed 0.70-0.96 conversion-confidence values
   - Used for table strategy/reporting
   - Not combined into extraction confidence

9. **Page disposition**
   - `PageDispositionDecisionService`
   - Shared by dry-run and extract
   - Ready/NeedsReview/Rejected/Skipped
   - Hard gates include error rejection and candidate ambiguity

## 3. Component inventory

| Component | File/class/method | Responsibility | Outputs | Tests |
|---|---|---|---|---|
| Candidate generation/scoring | `Discovery/ContentCandidateScoringService.cs`, `ScoreElement`, `ChooseCandidate`, `ScoreElements` | Add fixed evidence bonuses/penalties and rank candidates | Score 0-100, normalized confidence 0-1, evidence | `ContentCandidateScoringServiceTests`, disposition tests |
| Candidate models | `Discovery/ContentCandidateModels.cs` | Store candidate and selection source/confidence | Source, candidates, confidence, review | Candidate and reporting tests |
| Template recognition | `Discovery/TemplateDiscoveryService.cs`, `TemplateDiscoveryModels.cs` | Discover recurring page structure | Template ID, similarity confidence | `WebsiteDiscoveryServiceTests`, template tests |
| Boilerplate | `Discovery/BoilerplateDetectionService.cs`, `Detect`, `Decide` | Conservative recurring-furniture decisions | Exclude/Preserve/NeedsReview, confidence | `BoilerplateDetectionServiceTests` |
| Error classification | `Discovery/ErrorPageClassifier.cs`, `DetermineContentConfidence` | Reject or review error/non-content pages | Kind, disposition, High/Medium/Low confidence | `ErrorPageClassifierTests`, disposition tests |
| Page disposition | `Discovery/PageDispositionDecision.cs`, `PageDispositionDecisionService.Decide` | Shared Ready/Review/Rejected/Skipped decision | Disposition and report status | `PageDispositionDecisionTests`, metadata disposition tests |
| Metadata | `Discovery/MetadataExtractionService.cs`, `Extract` | Author/date extraction and metadata evidence | Author/date, category confidence, review | `MetadataAndLanguageTests`, provenance tests |
| Language | `Discovery/LanguageDetectionService.cs`, `Detect` | Primary-language and mixed-language classification | Language, numeric confidence, review | `MetadataAndLanguageTests` |
| Output quality | `Reporting/OutputQualityValidator.cs`, `Validate`, `ValidateYaml`, `ValidateMarkdown` | Validate YAML/Markdown and unsafe content | Valid/review/error diagnostics | `OutputQualityValidatorTests` |
| Reporting | `Reporting/ReportModels.cs`, `DryRunModels.cs`, `ExplanationModels.cs`, `ReportWriter.cs` | Expose confidence and quality evidence | JSON/CSV/Markdown/dry-run/explain fields | Reporting and command tests |
| Manifests | `Manifests/ManifestModels.cs`, `ManifestBuilder.cs` | Persist page extraction evidence | Metadata/language/output/extraction confidence | `ManifestTests`, migration tests |
| Explain | `Commands/ExplainCommand.cs`, `ExplainConfidence`, `WriteExplanation` | Categorize and explain candidate/page confidence | Human-readable category and evidence | `ExplainCommandTests` |

## 4. Recommendation-to-implementation matrix

| ID | Recommendation | Status | Evidence | Missing tests/gaps | Recommended action | Complexity/dependencies |
|---|---|---|---|---|---|---|
| R1 | Keep deterministic candidate ranking | IMPLEMENTED | Fixed candidate scoring and `ChooseCandidate` | Limited calibrated ground truth | Preserve as ranking-only component | Small |
| R2 | Normalize candidate score into bounded 0-1 | IMPLEMENTED | Clamp 0-100 and divide by 100 | No calibration validation | Preserve legacy field; add new dimension names | Small |
| R3 | Replace fixed bonuses/penalties with capped/evidence-calibrated weighting | DIFFERENT | Additive constants remain at 2-25 points | No weight sensitivity or calibration test | Calibrate after human labels; do not tune globally now | Large |
| R4 | Treat generic fallback explicitly | PARTIAL | `GenericFallback` source label is supported; no fallback dimension/penalty | No fallback false-accept/review study | Add fallback evidence and optional uncertainty component | Medium |
| R5 | Use template evidence as corroboration | PARTIAL | Template +9 candidate score and similarity threshold 0.65 | Template evidence may repeat across many pages | Separate template corroboration from correctness | Medium |
| R6 | Separate content-selection confidence | PARTIAL | Candidate `0-1` exists and is detailed in evidence | The field is not a dimension namespace | Add `selectionConfidence` alongside legacy confidence | Medium |
| R7 | Separate boilerplate-removal confidence | PARTIAL | High/Medium/Low decisions exist | It does not produce a numeric page dimension or affect candidate confidence | Add page-level `boilerplateConfidence` aggregate | Medium |
| R8 | Add content-completeness confidence | MISSING | No beginning/ending, disconnected-region, or retention-ratio score exists | No completeness fixtures or labels | Measure source-to-selected-content retention and uncertain regions | Large |
| R9 | Add structural-fidelity confidence | PARTIAL | Tables and Markdown syntax are classified/validated, but no scalar structure score exists | No structural-overlap or fidelity label | Add deterministic structural diagnostics and later scalar confidence | Large |
| R10 | Separate metadata confidence | PARTIAL | Metadata and author/date confidence fields exist | Candidate score can gain title/author/structured metadata bonuses | Make metadata neutral to content score; preserve separate fields | Small/Medium |
| R11 | Keep language confidence separate | IMPLEMENTED | `LanguageDetectionService` and `LanguageConfidence` fields exist | Needs stronger real-world mixed-language validation | Preserve and expand tests | Medium |
| R12 | Use output validity as an independent hard gate | IMPLEMENTED | `OutputQualityValidator` blocks invalid accepted writes | Hard gate and review gate are not fully reflected in every dry-run state | Preserve; ensure extract/dry-run parity in reports | Small |
| R13 | Preserve independent hard disposition gates | IMPLEMENTED | Shared `PageDispositionDecisionService` and error rejection are used | Boilerplate/output quality are not always inputs to the service | Keep the service; add quality inputs deliberately if needed | Medium |
| R14 | Explain Ready/Review/Rejected/Skipped decisions | IMPLEMENTED | Shared disposition, reason, warnings, explain evidence | Low-confidence warning may imply review while default action remains Ready | Improve warning wording and add disposition reason | Small |
| R15 | Add compact confidence-dimension reporting | MISSING | No selection/boilerplate/completeness/structure/metadata/validity namespace exists | JSON/CSV/Markdown do not expose component dimensions | Add additive schema fields | Medium |
| R16 | Provide detailed candidate signal breakdown | IMPLEMENTED | Candidate evidence and `explain` print all positive/negative signal names and values | Normal reports do not expose the complete breakdown | Keep detailed only in explain/JSON diagnostics | Small |
| R17 | Calibrate confidence with labeled data | MISSING | No ground truth or calibration metrics exist | No held-out calibration or reliability tests | Build the labeled tuning/held-out dataset | Large |
| R18 | Apply the bounded 96-page corpus sample | PARTIAL | Protocol exists in the audit supplement | No fixed labels or permanent fixture set exist | Create deterministic reviewed manifest and fixture subset | Medium/Large |
| R19 | Additive schema migration and compatibility | PARTIAL | v1.1 manifests/reports are additive and v1.0 migration exists | No confidence-model schema version or legacy/semantic migration fields | Add schema/version and legacy-confidence documentation | Medium |
| R20 | Preserve existing output and disposition unless justified | IMPLEMENTED | Rerun, ownership, human-edit, and atomic-write protections exist | Not specifically tied to confidence-change behavior | Add confidence-change rerun acceptance tests | Medium |

## 5. Confirmed implemented functionality

- Fixed-point candidate scoring and 0-1 normalization are implemented.
- Minimum candidate score and evidence-category selection are implemented.
- Configured/first-match/combine/score selection modes are implemented.
- Generic fallback and template-supported fallback are distinguishable by source.
- Candidate ambiguity and unrelated competitor separation require review.
- Historical prose/BODY fallback is supported.
- Error rejection and article false-positive protection are implemented.
- Boilerplate decisions are conservative and reported.
- Metadata author/date and language confidence are separately reported.
- Output frontmatter and Markdown validation is implemented.
- Invalid output blocks accepted writes and preserves existing output.
- `lowConfidenceAction` supports review/skip/extract behavior.
- The shared disposition service is used in dry-run and extract.
- Explain reports candidate evidence and error-page evidence.
- JSON/CSV/Markdown/manifests include extraction-confidence fields.
- Rerun and human-edit protections remain independent of confidence.

## 6. Partial implementation

- Generic fallback is labeled but not calibrated or dimensionally normalized.
- Template evidence contributes a fixed +9 score but is not tested against selection correctness across layouts.
- Boilerplate confidence exists at element level, but no page-level dimension feeds overall confidence or disposition.
- Structural fidelity is partly represented by table and Markdown diagnostics, but not a confidence dimension.
- Metadata confidence exists, but missing metadata does not uniformly remain neutral: author/date/title/structured-metadata availability can add candidate score.
- Language confidence is separate, but its fixed values are not empirically calibrated.
- Output quality is separate, but dry-run/explain set review flags for candidate/error/language/boilerplate rather than running the same final Markdown validator; this is not the same validation path.
- The migration layer preserves v1.0 data but does not document or version a change in extraction-confidence semantics.

## 7. Missing functionality

- Content-completeness confidence.
- Compact confidence dimensions across normal reports and manifests.
- Calibration against manually reviewed real-world examples.

No overall calibrated probability or Brier/reliability methodology exists.

## 8. Different implementation requiring review

The audit recommends evidence-calibrated and potentially multiplicative weighting. The implementation still uses a raw additive sum with fixed constants and a 5-point ambiguity margin. This is a valid heuristic but is **different** from the recommended calibrated architecture.

The explain command also combines two concepts into `ExtractionConfidence`:

- numeric candidate confidence
- error-page category
- review state

It converts this combination into low/medium/high/rejected text, while reports also emit a separate candidate numeric value. That is a significant reporting ambiguity.

## 9. Scoring-model weaknesses

Fixed positives and negatives remain in `ContentCandidateScoringService.ScoreElement`. The 68-point profile observed in historical pages comes from repeated structural bonuses. Candidate confidence is therefore:

- dominated by fixed content-density, text-density, paragraph, heading, and link-density signals;
- sensitive to exact thresholds;
- not a probability;
- able to give the same score to substantially similar DOM profiles regardless of actual retained completeness;
- unable to distinguish:
  - correct article;
  - article contaminated by navigation;
  - incomplete article;
  - malformed Markdown;
  - missing metadata;
  - error page;
  - navigation-only page.

The error classifier and boilerplate evaluator cover some of these cases, but their results are not aggregated into one extraction-quality value.

## 10. Confidence-dimension findings

| Dimension | Exists | Calculation | Overall score effect | Disposition effect | Reporting | Tests |
|---|---|---|---|---|---|---|
| Selection | Yes | Fixed additive candidate score | Direct extraction confidence | Candidate review/ready | Candidate evidence, numeric confidence | Strong synthetic coverage |
| Boilerplate | Partial | Recurrence/context category | No | Suppresses exclusions; may require review | Element decisions | Strong synthetic coverage |
| Completeness | No | None | No | No explicit completeness gate | No | Missing |
| Structural fidelity | Partial | Table strategy + Markdown syntax diagnostics | No | Output quality may reject/recommend | Table/quality fields | Strong table/quality tests |
| Metadata | Partial | High/Medium/Low category | No direct overall score, but candidate bonuses can be affected by metadata availability | Rarely; metadata missing does not itself review | JSON/CSV/Markdown/manifest/frontmatter | Strong synthetic coverage |
| Output validity | Yes | YAML/Markdown hard error/review model | No numeric effect | Invalid writes are failed | Quality fields/diagnostics | Strong unit coverage |
| Language | Yes | Fixed script/word heuristic confidence | No overall score | English-only policy can skip/review | Report/manifest/frontmatter | Strong synthetic coverage |

## 11. Real-world sample results

Sampling seed: `20261215`.

Deterministically selected 12 files from independent website roots:

1. `L:\999 - Websites\CoC\churchofchrist\article088.htm`
2. `L:\999 - Websites\CoC\gjcoc.us\new-testament-sermons\57-philemon\index.html`
3. `L:\999 - Websites\CoC\www.biblebanner.com\ga_art\church\identity.html`
4. `L:\999 - Websites\CoC\padfield_com\bible-times\potter-and-clay\index.html`
5. `L:\999 - Websites\CoC\gospelway_com\arabic\lord_supper_day.arabic.html`
6. `L:\999 - Websites\CoC\www.biblestudylessons.com\miracles.php.htm`
7. `L:\999 - Websites\CoC\restmov\oracles4th\2cor.html`
8. `L:\Websites\Church of Christ\gewatkins.net\the-renewing-of-our-mind\index.html`
9. `L:\999 - Websites\CoC\jordanpark_org\kjv\02-exo-d.html`
10. `L:\999 - Websites\CoC\glasgow-coc_org\toc-sermons.html`
11. `L:\999 - Websites\CoC\watchmanmag_com\0405\040516.htm`
12. `L:\999 - Websites\CoC\studywell_org\articles\whatwillittake.htm`

No selected file was modified. No extraction or production-output path was used.

Observations:

- The classification pass found historical flat/article layouts, table layouts, image-bearing layouts, WordPress signatures, outlines, navigation-like records, and at least one error-like table page.
- `churchofchrist\article088.htm` selected `html>body` at 0.68 and preserved the selected BODY as content. Boilerplate decisions preserved article paragraphs and text rather than excluding them.
- The earlier complete pilot on `gjcoc.us\http.html` showed a WordPress error page rejected by the error classifier with a 0.28 top candidate.
- The earlier pilot on `www.biblebanner.com\anchor.html` showed a 0.31 table/ BODY profile and a low-confidence report.
- The earlier pilot on `padfield_com\aboutsit.html` showed a 0.60 BODY and 0.48 nested-table score.

These are read-only observations and **not manually verified ground-truth labels**. They support the audit hypothesis that layout and selected container differ substantially across websites, and that generic low confidence may coexist with safe ready/rejected dispositions. They do not establish calibration.

## 12. Disposition consistency findings

Dry-run and extract both call `PageDispositionDecisionService.Decide` with candidates, error classification, language, and language filter.

Implemented consistency:

- Rejected error classification is decisive.
- Candidate ambiguity requires review or skip.
- `lowConfidenceAction=skip` produces skipped disposition.
- Default review behavior routes candidate uncertainty to review.
- English-only policy is applied by the shared service.
- Dry-run and extract use the same service for the main candidate/error/language disposition.

Potential discrepancies:

- Dry-run output-quality fields are currently defaults/placeholder values rather than running the final `OutputQualityValidator` on generated Markdown.
- Explain's `OutputQualityRequiresReview` is a combined classification/candidate/language/boilerplate review flag, not a complete Markdown quality result.
- Extraction `OutputQualityValidator` runs only after frontmatter and Markdown are generated.
- The explain result does not print detailed page disposition, only the confidence category and warnings.
- Numeric candidate confidence and explain's category can disagree in semantics, even though they are both conservative and deterministic.

## 13. Reporting consistency findings

Consistent fields exist across:

- per-page manifests;
- conversion reports;
- dry-run state;
- explain output;
- frontmatter extraction-confidence field.

Remaining reporting gaps:

- No separate `selection`, `boilerplate`, `completeness`, `structure`, `metadata`, `validity`, or overall field namespace.
- Candidate evidence is detailed in explain but summarized poorly in normal reports.
- Generic fallback and low confidence are reported without a clear acceptance explanation.
- Explain does not show the final shared disposition decision.
- Metadata-confidence and language-confidence are present in reports/manifests, but metadata availability can still affect candidate score.
- A changed confidence score may be persisted but does not currently trigger output overwrite by itself; actual rerun behavior remains fingerprint/ownership based.

## 14. Missing regression coverage

Strong coverage exists for:

- candidate ranking and configured selectors;
- generic fallback and ambiguous competitors;
- error-page classes;
- boilerplate element decisions;
- metadata/language;
- YAML/Markdown quality;
- report/dry-run/explain/manifest fields;
- rerun ownership and human edits.

Missing or weak coverage:

- manually reviewed real-world ground truth;
- tuning and held-out confidence calibration;
- direct completeness fixtures for missing beginning/ending/regions;
- wrong-container vs correct-container overlap;
- contamination with navigation without rejection;
- article correctly extracted despite missing metadata;
- article incorrectly selected despite high candidate confidence;
- malformed Markdown with high candidate confidence;
- candidate confidence and output-validity interaction;
- generic fallback accepted versus generic fallback review;
- score threshold sensitivity;
- cross-website template and boilerplate false positives;
- explain final disposition parity;
- confidence-model schema migration;
- confidence-score changes with no Markdown/output rewrite.

## 15. Compatibility and migration risks

Safe compatibility is already prioritized:

- legacy `extraction_confidence` remains 0-1;
- existing frontmatter remains valid;
- v1.0 manifests remain readable;
- rerun protection and human ownership remain separate;
- atomic writes prevent invalid replacements;
- filename, collision, source fingerprint, and output fingerprint behavior remain independent;
- error rejection remains strong.

Any future confidence work may risk:

- silently reclassifying accepted or review pages;
- mixing ranking confidence with probability claims;
- changing report consumers that expect a 0-1 candidate field;
- lowering thresholds without held-out evidence;
- overwriting established Markdown after a confidence-only change;
- changing rerun behavior through stale confidence fields;
- misrepresenting missing metadata as content uncertainty.

Recommended migration:

1. Keep `extraction_confidence` as legacy candidate confidence until consumers migrate.
2. Add dimension fields additively.
3. Add a report/schema version or confidence-model version.
4. Add `selection_source`, `selection_confidence`, `disposition`, and component confidence fields.
5. Never generate an overall probability without held-out calibration.
6. Run old/new dispositions across fixtures before enabling changes.
7. Do not overwrite existing output solely from a confidence-model version change.
8. Preserve human-edited and ownership-ambiguous files.

## 16. Prioritized corrective recommendations

### Priority 1: no confidence replacement yet

Keep the current score and thresholds unchanged until calibrated evidence exists.

### Priority 2: separate candidate confidence from disposition

Rename or document `extraction_confidence` as legacy candidate confidence. Add selection source and page disposition as independent fields.

### Priority 3: add completeness evidence

Implement only a deterministic completeness diagnostic initially:

- source-visible versus selected text retention;
- beginning/ending evidence;
- disconnected/selected region evidence;
- suspiciously short or partial output;
- no numeric claim until validated.

### Priority 4: add compact component reporting

Add additive fields for selection, boilerplate, completeness, structure, metadata, and validity confidence. Expose detailed signals only in explain/JSON.

### Priority 5: decouple metadata and language from selection confidence

Metadata and language should remain separate and should not add or remove candidate content confidence except through explicit disposition policies.

### Priority 6: calibrate

Use the 96-page protocol, human labels, tuning/held-out split, and false-positive/false-negative metrics. Preserve existing dispositions unless measured.

### Priority 7: improve warning accuracy

Warnings should explain:

- candidate evidence;
- generic fallback;
- why fallback remains safe;
- explicit error or quality gate;
- why the page is ready or review.

## 17. Suggested milestone breakdown

No existing completed milestone should be reopened or marked incomplete without evidence.

### Confidence reporting clarification

- Scope: rename/document legacy fields, add disposition and selection-source fields, improve warnings.
- Acceptance: extract/dry-run/explain parity; no output or threshold changes.
- Dependencies: Milestone 40 patterns and shared disposition service.

### Completeness and structural diagnostics

- Scope: deterministic completeness and structural-fidelity evidence only.
- Acceptance: retained text, missing regions, table/list/heading/quotation diagnostics, synthetic fixtures.
- Dependencies: Milestones 33, 35, 39.

### Metadata and language independence

- Scope: remove metadata availability as candidate-score input and preserve separate report fields.
- Acceptance: missing/conflicting metadata does not alter content-selection confidence.
- Dependencies: Milestone 36.

### Calibration and real-world validation

- Scope: 96-page protocol, permanent reviewed subset, tuning/held-out metrics, compatibility reports.
- Acceptance: reproducible sampling seed, human labels, held-out disposition stability.
- Dependencies: Milestones 43 and 44.

### Optional calibrated model replacement

- Scope: replace or supplement the legacy heuristic only after evaluation.
- Acceptance: probability calibration, no unsafe dispositions, additive migration, rerun safety.
- Dependencies: all previous confidence work.

## 18. Unresolved questions

1. Should `extraction_confidence` remain a legacy field indefinitely or be replaced after a migration period?
2. What is the minimum human-review dataset needed for reliable calibration?
3. How should completeness be measured for historical and table-layout pages?
4. How should structural fidelity handle intentionally retained safe HTML tables?
5. Should generic fallback receive a negative calibrated deduction or remain a source/method label?
6. Should boilerplate uncertainty affect readiness or only `NeedsReview` evidence?
7. What are the approved thresholds for a future actual probability?
8. What confidence schema version should be introduced in manifests and reports?
9. How should held-out real-world examples become permanent synthetic or minimized fixtures without introducing copyrighted or sensitive archive content?
10. Which real-world pages should receive human labels before future weighting changes?

## 19. Explicit confirmation

- No confidence scoring weights or thresholds were changed.
- No page-disposition logic was changed.
- No application source code was modified.
- No original HTML on `L:\` was modified.
- No production Markdown or manifests were modified.
- No production extraction was performed.
- The complete automated test suite passed: 578/578.
