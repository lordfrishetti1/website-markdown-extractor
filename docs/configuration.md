# Configuration

The extractor reads a versioned YAML configuration. Start with
[`../examples/extractor.example.yaml`](../examples/extractor.example.yaml) and
change the website mappings and selectors to fit the archive. `configVersion`
is required and currently must be `1`; unsupported versions are rejected rather
than reinterpreted.

Validate a configuration before using it:

```text
WebsiteMarkdownExtractor validate-config --config "extractor.yaml"
```

The command reports each diagnostic as `file: section.property: reason`.
Validation does not scan an archive, create output, or modify the configuration
file. A valid configuration exits with code 0; validation or load errors exit
with code 1; incorrect command arguments exit with code 2.

## Configuration sections

- `defaults` controls output organization, naming and rerun policy, preservation
  options, confidence thresholds, and content/link-density thresholds.
- `profiles` defines reusable content, title, branding, author, date,
  publication, and exclusion selectors. A profile can extend one other profile;
  circular or unknown inheritance references are invalid.
- `websites` maps a website by source directory and/or hostname, chooses its
  output directory and optional profile, and defines named path/template rules
  and exact-page or path-based overrides.
- `collectionSettings`, `errorPagePatterns`, `junkPatterns`, and
  `encodingFallbacks` hold collection-wide processing settings and patterns.

The schema also permits ordered content selectors through `contentSelection`.
Its `mode` is one of `first-match`, `combine`, or `score`; `combine` requires at
least one selector. `requireContentMatch: true` is valid only when a content
selector is configured on the override or one of its applicable website rules
or profiles.

Rule `match` dimensions are combined with AND: every configured dimension must
match. Multiple values within one dimension are alternatives. Supported
dimensions are `sourceDirectories`, `hostnames`, `paths`, `fileNames`,
`fileExtensions`, `templateIds`, `selectors` (CSS selector presence), `ids`,
`classTokens`, `metadata` (a key/value mapping), `canonicalUrls`, and
`originalUrls`. A path or glob rule outranks a template rule, which outranks a
rule using only the other match dimensions. More specific paths outrank broader
globs. Equally specific rules that assign conflicting settings are reported as
ambiguous rather than selected by declaration order.

For example:

```yaml
rules:
  - name: Legacy sermon pages
    match:
      sourceDirectories: [church.org]
      hostnames: [www.church.org]
      paths: [legacy/**]
      fileExtensions: [.html, .htm]
      selectors: [table.content]
      metadata:
        page-kind: sermon
```

## HTML encoding selection

The HTML loader chooses encoding using this order:

1. A byte-order mark (BOM).
2. A supported `<meta charset>` declaration.
3. A supported `http-equiv="content-type"` META charset declaration.
4. A website fallback from `encodingFallbacks.websites`.
5. The global `encodingFallbacks.global` value.
6. AngleSharp's parser detection when no earlier source supplies an encoding.

META declarations are inspected within the first 1024 bytes. Website fallback
keys are matched case-insensitively against the configured website name, the
discovered website name, output directory name, hostnames, and source directory
names, in that order. Unsupported metadata is reported and the next available
fallback is considered. Unsupported configured fallback values are errors;
they are never silently treated as valid.

The loader records the selected encoding and its source, fallback use,
replacement-character count, and decoding diagnostics. One or more replacement
characters produce a warning. A page is marked for review when decoding yields
at least five replacement characters, or at least two replacement characters
that account for 1% or more of the decoded text.

```yaml
encodingFallbacks:
  global: windows-1252
  websites:
    church.org: iso-8859-1
```

## Supported values and defaults

| Property | Default | Supported values or constraint |
|---|---|---|
| `outputMode` | `flat-per-site` | `flat-per-site`, `mirrored-per-site` |
| `filenameSource` | `title` | `title` |
| `rerunPolicy` | `changed` | `changed` |
| `modifiedOutputAction` | `review` | `review`, `skip`, `overwrite` |
| `missingSourceAction` | `preserve` | `preserve` |
| `preserveEstablishedNames` | `true` | Must remain `true` |
| `deleteMissingOutputs` | `false` | Must remain `false` |
| `collisionStrategy` | `meaningful-path` | `meaningful-path` |
| `stableSuffixFallback` | `true` | Boolean |
| `preserveLinks` | `true` | Boolean |
| `preserveImages` | `true` | Boolean |
| `preserveTables` | `true` | Boolean |
| `lowConfidenceAction` | `review` | `review`, `skip`, `extract` |
| `minimumContentCharacters` | `200` | Non-negative integer |
| `maximumLinkDensity` | `0.60` | Finite number from `0` to `1`, inclusive |
| Website `output.mode` | Inherits `defaults.outputMode` | `flat-per-site`, `mirrored-per-site` |

These settings preserve stable names and avoid deleting outputs when a source
page disappears. Output directory names must be safe single path segments on
Windows and must not collide after case-insensitive Unicode normalization.

## Paths, patterns, and selectors

Source-directory mappings and rule/override paths are relative paths. They
cannot contain rooted paths, `.` or `..` segments, empty segments, or NUL
characters. Globs support `*` and `?` within a path segment and `**` as a
complete segment (for example `articles/**`, `legacy/*/index.html`, and
`archive/19??/**`). Character-class globs are not supported. Website output
directory names cannot contain separators, reserved Windows device names, or
Windows-invalid filename characters.

Selectors use CSS selector syntax and are checked with AngleSharp when the
syntax error is detectable. Each profile/rule/override may provide content,
title, author, date, publication, and exclusion selectors. Empty selectors and
invalid selectors are reported with their configuration location.

Rules and page overrides may set `pageTitle` to provide an exact title for
matching pages. `brandingPattern` may be set on profiles, rules, or overrides;
it is a literal site-brand phrase, not a regular expression. It is removed only
from an HTML `<title>` when it is a complete prefix or suffix separated from the
document title by `|`, a dash, `:`, or `/`. The page title returned for
frontmatter remains unchanged; a separately exposed filename-title candidate
may omit a verified brand.

Profile inheritance is single-parent. Child values replace inherited values
only for the fields they specify; other selector fields continue to come from
the parent. The resolver reports each effective selector field's source, such
as an override, rule, or profile.

Content selectors in `first-match` mode are attempted in configured order; the
first selector with matches supplies the candidates. `combine` mode visits
selectors in configured order and omits nested matches when an ancestor is
already selected. If `requireContentMatch` is true and no configured selector
matches, the resolver marks the page `NEEDS-REVIEW`, records failed selectors,
and returns no content candidates rather than selecting `body`. The `score`
mode is preserved in the resolved configuration for the later content-scoring
stage.

## Precedence

Page configuration resolves in the specification's deterministic order:
exact page override, path rule, template rule, website rule, assigned reusable
profile, and global defaults. The resolver exposes the source of each effective
selector field and the output mode. Lower-priority explicit settings do not
silently override higher-priority values. Previously validated discovered
templates, current automatic template discovery, semantic heuristics, and
generic fallback heuristics are added by their later implementation milestones.
`validate-config` checks references and configuration consistency; it does not
resolve a page's effective settings.
