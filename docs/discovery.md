# Collection and website discovery

`WebsiteDiscoveryService` inspects a source collection read-only and returns
website boundaries, evidence, confidence, ambiguity, and output-directory
mappings. It does not create an output directory or process pages for Markdown
conversion.

## Boundary evidence

Discovery combines configured source-directory/hostname mappings with:

- nested directories whose names resemble hostnames;
- directory-level `index.html` and `index.htm` pages;
- canonical URL and canonical metadata values;
- Open Graph URL metadata and absolute `BASE` URLs;
- absolute links to a host also declared by page URL metadata;
- recurring absolute-link hosts when stronger URL evidence is absent; and
- top-level directories or the collection root containing HTML pages.

Each evidence record includes its type, detail, and source-relative path when
available. Confidence is a deterministic evidence score from 0 to 1, not a
statistical probability. Automatic low-confidence or single-signal boundaries
are marked provisional; overlapping boundaries are marked ambiguous so callers
can route them for review.

Collection directories are traversed in stable order. The selected source root
is canonicalized; descendant filesystem reparse points are not followed.
Unreadable files or directories add diagnostics without stopping discovery of
unrelated entries.

## Explicit configuration

Configured `sourceDirectories` are interpreted relative to the collection root
and take precedence over inferred roots within those directories. Configured
hostnames without source directories attach to one unique discovered boundary;
no match or multiple matches are reported as diagnostics or ambiguity.
Invalid configuration prevents discovery from proceeding.

## Output mapping

Each discovered website has one or more source-relative roots and one safe
`OutputDirectoryName`, intended as a direct child of the output root. A safe,
meaningful source-directory name is preserved by default. An explicit
`output.directoryName` takes precedence. If automatically chosen names collide
after case-insensitive Unicode normalization, deterministic source-based
suffixes give each website a distinct mapping. No directories are created at
this stage; the mapping can be recorded by the later manifest and output
planning milestones.

Website boundaries and their evidence remain separate, even when two sites
share a parent folder. `HtmlFileDiscoveryService` then recursively inventories
`.html` and `.htm` files within each unambiguous website root, case-insensitively
and in stable order. It retains unreadable file entries with failure details,
continues after independent file/directory errors, skips filesystem reparse
points, excludes separate output-root content, and prevents a parent website
from absorbing another website's source root. It only opens files for a
readability check; HTML decoding and content analysis belong to later
milestones.

The current boundary detector does not yet infer sites from common-asset
inventories, shared navigation, or recurring-template structure. Those signals
remain for later discovery/template work; they are not represented as evidence
by this milestone.

## Per-website template discovery

`TemplateDiscoveryService` analyzes the parsed HTML pages from one website
inventory at a time. It summarizes element names, structural ancestor paths,
stable IDs and individual class tokens, ARIA roles, semantic landmarks,
headings and paragraphs, visible-text length, link density, metadata, tables,
and structural signatures for navigation, headers, footers, and sidebars.
Text-length evidence excludes script/style and other explicitly hidden or
non-content elements, including common inline `display:none` and
`visibility:hidden` declarations.
Repeated chrome signatures intentionally describe structure rather than link
text, so changing page-specific labels do not by themselves split a template.

Class and ID tokens that look generated, hash-like, build-specific, or appear
on too few pages are recorded as unstable and excluded from structural
similarity. Class attributes are compared as sets of tokens rather than as
ordered strings. Pages are processed in stable path order and grouped only
when each new page meets the similarity threshold against every page already
in the group. Single-page groups remain unmatched instead of being presented
as recurring templates.

Template IDs are deterministic hashes of the site's identity and the group's
feature population. Discovery rejects load results outside the supplied
website inventory, and does not combine structural evidence across websites.
Results are discovery evidence only; they do not update configuration or
activate extraction rules. Recommendation output is serialized separately as
described below.

## Discovered-profile recommendations

`DiscoveredProfileRecommendationSerializer` writes a versioned YAML document
whose `kind` and `trust` identify it as recommendation-only. It includes the
website identity and, for each recurring template, its ID, supporting page
count, candidate content/title selectors, recurring chrome exclusion
candidates, confidence, representative source paths, and warnings. Selector
and exclusion values are suggestions for user review, not active rules.

`DiscoveredProfileRecommendationWriter` writes only
`<output>/<website>/.extractor/discovered-profiles.yaml`, after validating the
destination with `PathSafetyValidator`. It does not write into the source tree
or the authoritative user configuration. If discovery finds no recurring
templates, it reports that no file was written. The recommendation schema is
deliberately distinct from the versioned active configuration and is not
consumed by the configuration resolver.

## Content candidate scoring

`ContentCandidateScoringService` consumes a page's configuration resolution,
its parsed DOM, and optional per-website template evidence. A matched
first-match or combine configuration remains authoritative; score mode ranks
the configured matches. If a required selector misses or configuration is
ambiguous, the service returns `NEEDS-REVIEW` without a generic fallback. A
non-required selector miss is reported before fallback evaluation.

Without a matched configured selector, discovered-template evidence contributes
support to matching structures but does not become an active rule. Generic
candidates are scored using independent structural, readable-prose, content
identity, metadata/title, and template signals, balanced against link density,
forms/controls, interface-like identities, and other chrome indicators.
Selection requires both an aggregate score and evidence from multiple
categories; a single semantic tag or keyword cannot select content by itself.
Low-scoring or similarly ranked unrelated candidates are returned for review.

BODY is considered only as a last resort when it has substantial readable
content, multiple evidence categories, and no other qualified candidate.
Candidate scores and confidence are deterministic heuristic indicators, not
statistical probabilities. This milestone does not classify error pages or
remove boilerplate; those remain later responsibilities.

## Error-page and confidence classification

`ErrorPageClassifier` evaluates each parsed page using its title and headings,
visible text, status metadata, known error selectors, configured text patterns,
optional discovered-template markers, readable-content length, candidate
selection, link density, website-chrome proportion, refresh redirects,
canonical metadata, frames, and common interstitial/downloader notices.
Configured `errorPagePatterns` are case-insensitive literal substrings, not
regular expressions.

Error terminology in body text is recorded as evidence but does not by itself
reject a page. An error classification requires corroborating structural,
metadata, configured-pattern, downloader, or template evidence and weak
document-content evidence. Substantial selected content protects an article
that discusses error codes from being rejected. Empty, placeholder,
content-free redirect, chrome-only, interstitial, and blank-frame cases are
classified separately. Canonical metadata is recorded but is not treated as a
redirect by itself.

The result records the source-relative path, classification, disposition,
confidence category, evidence, diagnostics, and (for rejected pages) a reason.
Confidence categories are deterministic and explainable, not statistical
probabilities. Ambiguous error-page signals and uncertain candidate selection
are routed to review. For other low-confidence content results,
`lowConfidenceAction` explicitly controls review, skip, or extract behavior;
the default is `review`. A skip disposition only proposes skipping and never
deletes or modifies source files.

## Conservative boilerplate detection

`BoilerplateDetectionService` consumes a page's prior error-page classification,
content-candidate selection, configuration resolution, and the per-website
template discovery result. Recurrence comparisons are restricted to the
target's discovered template within that website; loaded pages outside the
website inventory are ignored. If no recurring template is available, the
service can report possible interface material for review but does not infer
automatic exclusions.

Automatic exclusion requires a recurring structural signature in at least
two-thirds of the template pages and at least one interface-specific signal,
such as navigation density, a furniture-related ID/class/role, interface text,
or a generic copyright notice. Template similarity must also meet the service's
conservative confidence floor. Repeated text or structure alone never removes
content. Decisions consider semantic markup, neighboring document landmarks,
link density, selected-content boundaries, document-like prose and roles, and
configured exclude selectors.

Selected content, substantive prose, paragraph/quotation material, tables and
cells, and direct BODY text are preserved by default. When signals conflict or
page/template confidence is insufficient, the result records `NEEDS-REVIEW`
instead of proposing an automatic exclusion. Resolved user-configured exclude
selectors are returned as explicit high-confidence decisions. The service
returns element references, stable paths, evidence, and dispositions for later
cleanup; it does not mutate HTML or modify source files.

## Page title detection

`PageTitleDetectionService` selects a document title in this order: an exact
configured `pageTitle` on a matching rule or override; the first matching
configured title selector; the primary document H1; reliable title metadata;
Open Graph title; structured data; HTML `TITLE`; an index page's containing
directory; and finally the source filename without its extension. An index
file's containing directory is only used when no higher-priority source yields
a title. The complete source-relative HTML path is retained.

The result preserves the selected original title in `Title` and separately
provides `FilenameTitle` for later filename planning. Branding is considered
only when the selected source is the HTML `TITLE`. A configured literal brand
phrase is removed only when it is a complete title prefix or suffix separated
by `|`, a dash, `:`, or `/`. Without configuration, the service requires the
same edge phrase in the same position on at least two-thirds of at least two
usable pages from that website, with distinct remaining document titles.
Ambiguous or provisional website identities never supply cross-page proof.
Separators alone are not evidence of branding, and the original title is never
rewritten.
