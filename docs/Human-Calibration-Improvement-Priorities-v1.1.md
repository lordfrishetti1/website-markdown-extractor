# Human Calibration Improvement Priorities v1.1

**Workstream:** `HUMAN-CALIBRATION-FINDINGS`
**Mode:** Planning only
**Scope:** Three tuning samples with detailed human-assisted review

## 1. Executive summary

The first three reviewed tuning samples expose two P0 content-safety risks and one P1 structural-fidelity cluster:

1. The article-header heuristic can promote ordinary sermon-outline text or a quotation into a title or metadata.
2. Completeness and loss-ledger evidence can report preserved or complete content even when text is displaced, merged, split, or altered.
3. Microsoft Word and historical presentation markup is not consistently converted into a truthful nested outline with intact word boundaries.

Additional findings affect title selection, low-confidence review behavior, return-navigation boilerplate, and Markdown escaping.

This plan is preliminary. Only three tuning samples have detailed findings; the 64-sample tuning set and all held-out samples remain unreviewed or unexamined for this purpose.

Existing review records for all three reviewed tuning rows contain **Unacceptable** verdicts. Those records must be preserved and used only as evidence. No correction is implemented here.

## 2. Evidence from the three samples

| Sample | Confirmed human finding | Likely responsible area |
|---:|---|---|
| 1 | `1. Col. 1:16 --` is incorrectly treated as the title | Article-header extraction and title fallback |
| 1 | Biblical quotation is displaced into author metadata; author becomes `Him all things were created` | Metadata/article-header extraction and body/header separation |
| 1 | Colossians quotation disappears from the Markdown body | Header separation or selected-region/conversion pipeline |
| 1 | Completeness reports no omitted words | Completeness and loss-ledger measurement |
| 1 | Nested outline hierarchy and wrapped lines are damaged | Historical structure and line/paragraph conversion |
| 2 | Visible title `TEN BIG THINGS` is replaced by filename fallback `Sermon47Big` | Title detection |
| 2 | Nested numbered/lettered outline hierarchy is inconsistent | Historical outline conversion |
| 2 | `Return to Home page` remains in Markdown | Navigation/link boilerplate cleanup |
| 2 | Low confidence with `lowConfidenceAction=review` is paired with `Ready` disposition | Page confidence, low-confidence action, and disposition coordination |
| 2 | Author `Samuel A. Matthews` is correct | Existing metadata extraction success |
| 3 | Correct title is metadata but absent from Markdown body | Header title separation or title insertion |
| 3 | Nested outline hierarchy is damaged | Historical structure conversion |
| 3 | Wrapped lines become separate paragraphs | Paragraph and continuation-line conversion |
| 3 | `LutheranChurch`, `BaptistChurch`, and `PentecostalChurch` lose boundaries | Inline/text-node whitespace and/or source line reconstruction |
| 3 | Markdown emphasis and escaping are inconsistent | Context-aware Markdown serialization |
| 3 | Author/date remain in body and are not metadata | Visible byline/date recognition |
| 3 | Completeness reports no omitted words despite text-fidelity defects | Completeness and structural fidelity measurement |

Encoding and basic candidate selection for these pages are reported as correct. Those findings should not be repeated as primary defects.

## 3. Consolidated defect inventory

### P0: Content safety

- **False-positive header/title promotion:** Outline or quotation text can enter the article-header/title/metadata path.
- **Meaningful content relocation:** A biblical quotation or sermon byline/date can be removed from the body or misclassified as metadata.
- **Word-boundary corruption:** Inline markup or source wrapping can merge or split words unexpectedly.
- **Completeness blind spot:** Token retention alone cannot prove that displaced, merged, altered, or missing source content remains correctly represented.

### P1: Structural fidelity

- **Outline hierarchy:** Roman numerals, Arabic numerals, letters, indentation, nested lists, and continuation lines are not handled consistently.
- **Microsoft Word markup:** `FONT`, `CENTER`, legacy `<PRE>`, style attributes, and presentation markup may need conservative semantic reconstruction.
- **Title selection:** Filename fallbacks can beat prominent visible headings when no H1 or reliable metadata exists.
- **Author/date evidence:** Visible byline/date recognition is insufficient or insufficiently separated from body content.
- **Low-confidence review coordination:** Low confidence and configured review action may not agree with page disposition.

### P2: Output cleanup

- **Single-link navigation:** `Return to Home page` can survive if navigation evidence is not corroborated.
- **Markdown escaping:** Plain-text special characters are escaped without sufficient awareness of surrounding Markdown syntax.
- **Emphasis:** Bold/italic markup may be serialized inconsistently around boundaries.

## 4. Root-cause hypotheses

### Confirmed by the human evidence

- Samples 1 and 3 show false or incomplete article-header/metadata behavior.
- Sample 2 shows title fallback and retained navigation.
- All three show some structural or text-fidelity deficiency.
- The existing three saved human judgments are `Unacceptable`.

### Supported by code inspection

- `ArticleHeaderExtractionService` promotes styled or heading candidates followed by up to three siblings that look like metadata. The evidence currently does not require a sufficiently strong distinction between an actual title/byline and a sermon outline item or quotation.
- `PageExtractionPipeline` removes title and recognized metadata elements from the isolated conversion clone. If header recognition is false, meaningful content can disappear.
- `MetadataExtractionService` accepts article-header byline/date evidence at medium/low confidence and can then mark headers for separation.
- `PageTitleDetectionService` checks primary H1, metadata, Open Graph, structured data, article header, HTML title, and filename fallback in that order. A prominent visible heading implemented with `FONT`/`CENTER` is not an H1 and may fall through to the HTML title or filename.
- `ContentCompletenessService` compares normalized source and selected text, while `PageExtractionPipeline` also computes staged word omissions. Neither is a semantic or exact-text-fidelity test for header relocation, altered punctuation, merged words, or split/continuation lines.
- `HistoricalStructureHeuristics` has Roman presentation-heading and mixed outline support, but nested numbering/lettering depends on source indentation and text shape rather than a complete DOM-aware hierarchy.
- `MarkdownConverter` converts `<P>`, `<BR>`, inline formatting, and text nodes independently. It has no explicit semantic continuation-line model for all historical Word/legacy HTML layouts.
- `MarkdownConverter.EscapeMarkdown` escapes broad plain-text punctuation even when it is not syntactically ambiguous.
- `PageDispositionDecisionService` can return `Ready` for low-confidence content when a low-confidence `classification.RequiresReview` result has kind `Content`. This is confirmed in code and has an explicit test asserting `Ready` for generic fallback low confidence.
- `BoilerplateDetectionService` intentionally requires corroboration before removing ambiguous navigation; a repeated or semantic home link should be recognized only when evidence is strong enough.

### Hypotheses requiring real-page reproduction

- The Colossians quotation was removed specifically because the header extraction or body/header separation matched the wrong element, rather than by the converter alone.
- The merged church denomination words are caused by missing source whitespace in adjacent inline markup or by whitespace normalization, not necessarily by escaping.
- Wrapped sermon lines are represented by `<BR>`, `<P>`, or raw text-line structure differently across the three pages.
- The nested outline failures reflect layout markup and preformatted text rather than a single semantic `<OL>/<UL>` defect.

## 5. Prioritized correction tasks

### P0-A: Harden article-header and metadata separation

- **Priority:** P0
- **Objective:** Prevent sermon outline markers and quotations from becoming titles or author metadata, and prevent meaningful body content from being removed during header separation.
- **Evidence:** Samples 1 and 3.
- **Responsible component:** `ArticleHeaderExtractionService`, `MetadataExtractionService`, `PageTitleDetectionService`, `PageExtractionPipeline`.
- **Dependencies:** Confirmed DOM behavior from the two real sample files; no held-out data.
- **Proposed correction:**
  - Require stronger title and byline/date adjacency evidence.
  - Reject outline-like or quotation-like candidates as header-title/author evidence.
  - Do not treat arbitrary neighboring text as author metadata.
  - Preserve title/byline/date in the body until separation has strong evidence and no conflict.
  - Require explicit author/date evidence before removing a body element.
  - Preserve all uncertain header candidates for review rather than guessing.
- **Regression tests:**
  - Quotation followed by outline marker must remain body text.
  - Colossians-style quote must not become metadata or disappear.
  - Genuine title plus author/date fixture must separate safely.
  - Contradictory header metadata must remain in the body and require review.
  - Header separation must not alter source spelling or punctuation.
- **Real-world acceptance:**
  - Sample 1 title and author are no longer false; quotation remains in Markdown.
  - Sample 3 title appears in Markdown and author/date appear as metadata only with sufficient evidence.
- **Compatibility risks:** Over-restricting header separation can leave legitimate metadata in the body, and title detection may become less aggressive. Preservation must dominate over extraction.

### P0-B: Add semantic completeness and text-fidelity checks

- **Priority:** P0
- **Objective:** Make completeness diagnostics detect relocation, displacement, merged words, split words, altered text, and missing quotation content.
- **Evidence:** Samples 1 and 3.
- **Responsible component:** `ContentCompletenessService`, `StructuralFidelityService`, `PageExtractionPipeline`.
- **Dependencies:** P0-A if corrected metadata separation changes source-to-body accounting.
- **Proposed correction:**
  - Compare meaningful source spans to final Markdown with a conservative span ledger.
  - Include header-separated text explicitly in source retention totals.
  - Detect merged adjacent inline words and whitespace splits.
  - Compare exact paragraphs and outline points, not only word-frequency counts.
  - Keep `complete` reserved for exact or conservatively equivalent text preservation.
  - Surface uncertainty for quote/metadata relocation or text reconciliation ambiguity.
- **Regression tests:**
  - Quotation relocated to metadata but absent from body must be `partial` or `uncertain`.
  - Adjacent inline words must remain separate.
  - Merged and split word variants must not return zero omissions.
  - Header-separated title/byline/date must be accounted for without double-counting.
  - Existing complete articles must remain complete.
- **Real-world acceptance:**
  - Samples 1 and 3 do not report zero omissions for displaced or altered text.
  - Meaningful source wording is reconciled to body Markdown or metadata with visible provenance.
- **Compatibility risks:** More sensitive diagnostics may increase review volume and could flag benign punctuation or whitespace differences.

### P1-A: Reconstruct historical outlines and continuation lines

- **Priority:** P1
- **Objective:** Preserve Roman-number, numbered, and lettered sermon hierarchy; join continuation lines appropriately; and preserve word boundaries.
- **Evidence:** Samples 1, 2, and 3.
- **Responsible component:** `HistoricalStructureHeuristics`, `MarkdownConverter`, `HtmlCleanupService`, `HtmlTextUtilities`.
- **Dependencies:** P0-A and P0-B for safe header/body and fidelity accounting.
- **Proposed correction:**
  - Build DOM-aware reconstruction for Roman, numeric, and alphabetic outline levels.
  - Use indentation and source markup evidence rather than inferring hierarchy from font style alone.
  - Distinguish continuation text from a new paragraph or outline item.
  - Reconstruct adjacent inline text as separate words only when the DOM/source evidence requires a boundary.
  - Preserve Greek and other non-Latin text.
- **Regression tests:**
  - Roman I/II/III with nested A/B/C and numeric subpoints.
  - Wrapped source lines become continuation text, not separate paragraphs.
  - `<br>`, `<p>`, `<div>`, and raw wrapped text are compared across distinct fixture layouts.
  - Adjacent inline denomination names remain `Lutheran Church`, `Baptist Church`, and `Pentecostal Church` only when source evidence supports boundaries.
  - Mixed genuine blockquotes remain blockquotes.
- **Real-world acceptance:**
  - Samples 1 and 2 preserve nested hierarchy and original numbering/lettering.
  - Sample 3 wrapped text and denomination boundaries are correct.
- **Compatibility risks:** False continuation joining could merge unrelated paragraphs; false nesting could fabricate hierarchy. Conserve evidence and require review for ambiguous layouts.

### P1-B: Improve title evidence and low-confidence review coordination

- **Priority:** P1
- **Objective:** Recognize a prominent visible sermon title and align low-confidence diagnostics with disposition/review behavior.
- **Evidence:** Sample 2.
- **Responsible component:** `PageTitleDetectionService`, `ArticleHeaderExtractionService`, `ErrorPageClassifier`, `PageDispositionDecisionService`.
- **Dependencies:** P0-A.
- **Proposed correction:**
  - Add a ranked, evidenced visible-heading candidate for `FONT`, `CENTER`, and styled heading text before HTML-title or filename fallbacks.
  - Keep H1 and reliable metadata above weaker visual headings.
  - Add navigation-level and low-confidence evidence to review explanations.
  - Align `lowConfidenceAction=review` with `NeedsReview` instead of allowing an otherwise content-valid candidate to mask the low-confidence classification.
  - Preserve existing `extract` and `skip` behavior.
- **Regression tests:**
  - `TEN BIG THINGS` remains visible-title evidence rather than filename fallback.
  - HTML title and metadata precedence remain compatible.
  - Styled sermon headings are recognized only without navigation/markup ambiguity.
  - Low-confidence content with `review` returns `NeedsReview`.
  - Existing low-confidence `extract` and `skip` behavior remains unchanged.
- **Real-world acceptance:**
  - Sample 2 proposes `TEN BIG THINGS` as the title.
  - Sample 2 is review-sensitive for low confidence and candidate uncertainty rather than silently `Ready`.
- **Compatibility risks:** Changing historical generic-fallback behavior could increase review volume. Existing test `HistoricalGenericFallbackWithContentLowIsReady` intentionally codifies current behavior and should be revised only if explicit product behavior is changed.

### P2-A: Improve navigation cleanup and Markdown serialization

- **Priority:** P2
- **Objective:** Remove clearly unrelated single-link navigation and produce valid, minimally escaped Markdown.
- **Evidence:** Samples 2 and 3.
- **Responsible component:** `BoilerplateDetectionService`, `AssetReferenceResolver`, `MarkdownConverter`.
- **Dependencies:** P1-A and P1-B; P0 findings should be stable before cleanup.
- **Proposed correction:**
  - Remove a single navigation link only with strong semantic or recurring-template evidence.
  - Preserve meaningful article-specific links.
  - Escape Markdown punctuation only where it is syntactically ambiguous.
  - Serialize bold/italic with whitespace and boundary awareness.
- **Regression tests:**
  - `Return to Home page` removed when navigation context is confirmed.
  - Meaningful return/source links remain.
  - Plain prose punctuation remains minimally escaped.
  - Emphasis at line, word, and inline boundaries remains valid.
  - Greek and historical punctuation remain unchanged.
- **Real-world acceptance:**
  - Sample 2 no longer retains clearly unrelated home navigation.
  - Sample 3 Markdown is valid and emphasis is consistent.
- **Compatibility risks:** Removing links too aggressively could erase source provenance or meaningful article references.

## 6. Regression-test requirements

Minimum fixture coverage:

- Synthetic article-header fixture resembling a numbered outline and Colossians-style quotation.
- Synthetic byline/date fixture for visible author and exact sermon date.
- `TEN BIG THINGS`-style document with styled visible title and HTML filename fallback.
- Roman/numeric/alpha nested outline fixture.
- Word-wrapped paragraph fixture with `<BR>`, raw line wraps, and separate `<P>` elements.
- Adjacent inline fixture for `Lutheran`, `Baptist`, and `Pentecostal` word boundaries.
- Genuine title plus quotation and genuine byline fixture.
- Low-confidence generic fallback fixtures for `review`, `extract`, and `skip`.
- Single navigation link and meaningful source/reference link fixtures.
- Markdown punctuation and emphasis boundary fixtures.
- Displacement and relocation completeness ledger fixtures.

Real tuning fixtures should be minimized and synthetic for permanent tests. They should not copy the complete archive corpus into test assets.

## 7. Risks and dependencies

- **Header overcorrection:** No overbroad title or author rules based on a few words.
- **Line-overjoining:** Do not join separate `<P>` elements unless the source uses a demonstrated continuation pattern.
- **Outline fabrication:** Roman numerals in quotations or prose must not create headings or list levels.
- **Word-boundary ambiguity:** Missing source whitespace must not be guessed beyond conservative evidence.
- **Completeness false confidence:** Word counts alone are insufficient.
- **Disposition changes:** Any disposition correction must preserve existing skip/reject behavior and be tested separately.
- **Existing test conflict:** `HistoricalGenericFallbackWithContentLowIsReady` explicitly asserts current behavior and will require a decision before implementation.

## 8. Recommended implementation order

1. P0-A article-header and metadata safety.
2. P0-B completeness and text-fidelity accounting.
3. P1-A historical outline and continuation-line reconstruction.
4. P1-B visible-title and low-confidence disposition coordination.
5. P2-A navigation and Markdown serialization cleanup.

P0-A and P0-B should share fixtures because header separation and completeness accounting are coupled.

## 9. Existing test coverage and gaps

Already covered:

- Styled article-header extraction and visible date/byline separation.
- Quoted-author and owner/quoted-author negative metadata cases.
- Historical outline, heading, blockquote, and nested outline synthetic coverage.
- Wrapped text cleanup.
- Adjacent inline text coherence in synthetic extraction.
- Low-confidence `skip` and `extract` classifier behavior.
- Generic fallback low confidence explicitly remains `Ready`.
- Navigation-link and boilerplate protections.
- Markdown heading, strong, emphasis, link, and table serialization.

Not sufficiently covered:

- A sermon outline marker falsely promoted into title/author evidence.
- A biblical quotation being converted into metadata or removed.
- The exact word-boundary and denomination merge cases.
- Roman/numeric/lettered nested outline continuation across real Word HTML.
- Header separation included in exact completeness/span fidelity.
- Low-confidence `review` disposition mismatch.
- Filename fallback incorrectly beating a prominent visible sermon title.
- Single-link `Return to Home page` cleanup under shared evidence.
- Context-aware Markdown escaping and emphasis boundaries.

## 10. Unresolved questions

- Is Sample 1's false title derived from `ArticleHeaderExtractionService`, title fallback, or both?
- Does the Colossians quote remain in the DOM and disappear during header removal or selected-region conversion?
- Which exact DOM features distinguish the three word-boundary cases from real source whitespace?
- Which source structures represent wrapped continuation lines in Samples 1 and 3?
- Is Sample 2's prominent title a styled `FONT/CENTER` heading or another semantic container?
- Should low-confidence `review` always force `NeedsReview` even when a content candidate exists?
- Should title/byline/date remain in the Markdown body in addition to frontmatter for compatibility?

## 11. Coverage limitation

Only three tuning samples have detailed human-assisted findings. The five tasks above are provisional and evidence-based. They must not be interpreted as a comprehensive 64-sample correction plan. Broader human review is required before any milestone series or implementation is finalized.

Held-out samples were not inspected or used.
