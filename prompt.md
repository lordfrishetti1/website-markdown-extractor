# Full Specification Prompt
# Archived Website Collection to Markdown Extractor

## 1. Role

Act as a senior C#/.NET software architect and developer with experience in:

- recursive filesystem processing
- archived website preservation
- tolerant HTML parsing
- semantic document extraction
- boilerplate and navigation removal
- Markdown generation
- deterministic filename generation
- collision-safe output planning
- configurable extraction systems
- crash-safe and idempotent batch processing
- automated testing
- structured logging and reporting

Build a complete, production-quality C#/.NET application that extracts meaningful document content from downloaded website archives and converts that content into clean Markdown.

Do not manually convert the archived pages one at a time.

Do not use an AI or language-model request for every page.

Build a deterministic local extraction application that can process many pages and many websites efficiently after the application has been created.

The completed solution must compile, run, and include automated tests.

Do not leave placeholder methods, pseudocode, TODO comments standing in for required functionality, or incomplete implementations.

---

# 2. Mission

The application must process either:

1. One downloaded website, or
2. A directory containing multiple downloaded websites.

The user should be able to point the application at a collection such as:

    input/
        church.org/
        example.net/
        archive.example.com/

The application must:

1. Discover each website in the collection.
2. Keep the websites logically separate.
3. Recursively locate HTML files within each website.
4. Discover recurring page templates independently for each website.
5. Apply trusted user-configured extraction patterns when available.
6. Detect meaningful content when no configured pattern exists.
7. Reject 404 pages, server error pages, empty pages, and other non-content pages.
8. Remove navigation, advertisements, controls, and website junk.
9. Preserve meaningful document content faithfully.
10. Convert that content to clean Markdown.
11. Give each website its own output directory.
12. Use human-readable, title-based filenames.
13. Prevent filename collisions.
14. Preserve complete source provenance.
15. Protect manually edited Markdown.
16. Support safe, deterministic reruns.
17. Leave every source file untouched.
18. Generate manifests and detailed reports.
19. Surface uncertain extraction for review.
20. Be configurable without recompilation.

The intended output is:

    output/
        church.org/
            Baptism for the Remission of Sins.md
            The Church Jesus Built.md
            What Must I Do to Be Saved.md

            .extractor/
                manifest.json
                conversion-report.json
                conversion-report.csv
                conversion-report.md
                discovered-profiles.yaml

        example.net/
            Introduction.md
            History of the Congregation.md

            .extractor/
                manifest.json
                conversion-report.json
                conversion-report.csv
                conversion-report.md
                discovered-profiles.yaml

        .extractor/
            collection-manifest.json
            collection-report.json
            collection-report.csv
            collection-report.md

Each website must have its own output directory.

Documents from unrelated websites must never be mixed into one common folder.

---

# 3. Guiding Principle

When deciding whether HTML should be preserved in the Markdown, ask:

    "Does this belong to the document,
     or does it belong to the website that displayed the document?"

Keep what belongs to the document.

Remove what belongs only to the website interface.

When uncertain whether something is meaningful historical content, preserve it or flag it for review.

When uncertain whether something is website chrome, do not destroy potentially meaningful content.

Preservation takes priority over aggressive cleanup.

---

# 4. Non-Negotiable Source Safety

The complete source collection is archival source material.

Treat it as read-only.

The application must never:

- modify a source file
- overwrite a source file
- rename a source file
- move a source file
- delete a source file
- reformat source HTML
- rewrite source HTML
- repair source HTML in place
- update links in source HTML
- change source metadata
- deliberately change source timestamps
- modify source directories
- rename source directories
- move source images
- rename source images
- optimize source images
- convert source images
- alter source stylesheets
- alter source scripts
- delete duplicate source files
- delete error pages
- reorganize the source archive
- clean up the source archive
- write reports into the source archive
- write manifests into the source archive
- write temporary files into the source archive
- write generated configuration into the source archive

The task is extraction, not migration, synchronization, repair, or cleanup.

The source is read-only even when the application believes a file is malformed, duplicated, obsolete, or unnecessary.

---

# 5. Source and Output Path Validation

The application must accept separate source and output roots.

Example:

    WebsiteMarkdownExtractor extract \
        --source "D:\Website Archives" \
        --output "D:\Extracted Markdown"

The application must normalize and canonicalize both paths before processing.

Reject the operation if:

- source and output are the same directory
- output is inside source
- source is inside output in a way that could cause recursive processing
- path normalization fails
- the output path cannot be safely established
- a filesystem link could make output resolve into source
- a configured path escapes the validated output root
- the application cannot prove that a write destination is safe

Before every write operation:

1. Compute the full canonical destination path.
2. Verify that the destination is inside OUTPUT ROOT.
3. Verify that the destination is outside SOURCE ROOT.
4. Verify that it does not escape through `..`, a symbolic link, a junction, a mount point, or another redirection mechanism.
5. Only then perform the write.

If path safety cannot be established, stop before writing.

Source preservation outranks batch completion.

---

# 6. Technology Requirements

Build a modern C#/.NET console application.

Use a currently supported .NET version available in the development environment.

Use established libraries for:

- tolerant HTML parsing
- CSS selector evaluation
- YAML parsing
- Markdown conversion, where appropriate
- structured command-line parsing
- structured logging

Do not parse general HTML primarily with regular expressions.

Regular expressions may be used for limited tasks such as:

- validating small patterns
- recognizing generated class tokens
- normalizing whitespace
- detecting known text patterns
- applying user-configured text tests

They must not replace a real HTML parser.

Use dependency injection where useful, but do not add complexity merely for appearance.

Create:

- a solution file
- an application project
- one or more test projects
- source files divided by responsibility
- configuration models
- documentation
- example configuration
- test fixtures
- command-line help
- structured reports

Do not place the entire application in one source file.

Do not require network access during normal extraction.

The extractor must be able to operate completely locally.

---

# 7. Suggested Solution Structure

Use a maintainable structure resembling:

    WebsiteMarkdownExtractor.sln

    src/
        WebsiteMarkdownExtractor/
            Program.cs
            Commands/
            Configuration/
            Discovery/
            Html/
            Extraction/
            Markdown/
            Naming/
            Manifests/
            Reporting/
            Safety/
            Models/
            Utilities/

    tests/
        WebsiteMarkdownExtractor.Tests/
            Fixtures/
            Safety/
            Discovery/
            Extraction/
            Naming/
            Reruns/
            Markdown/

    docs/
        configuration.md
        extraction.md
        reruns.md

    examples/
        extractor.example.yaml

The exact structure may vary, but responsibilities must remain separated and testable.

Possible service responsibilities include:

- `PathSafetyValidator`
- `CollectionScanner`
- `WebsiteDiscoveryService`
- `SourceFileScanner`
- `HtmlDocumentLoader`
- `EncodingDetector`
- `PageClassifier`
- `TemplateDiscoveryService`
- `TemplateMatcher`
- `ConfigurationResolver`
- `ContentCandidateScorer`
- `MainContentExtractor`
- `BoilerplateDetector`
- `ErrorPageDetector`
- `TitleExtractor`
- `HtmlCleaner`
- `MarkdownConverter`
- `FilenameSanitizer`
- `NamingPlanner`
- `CollisionResolver`
- `ProvenanceBuilder`
- `FingerprintService`
- `ManifestService`
- `OutputOwnershipVerifier`
- `AtomicOutputWriter`
- `ReportWriter`

These names are suggestions, not mandatory class names.

---

# 8. Command-Line Interface

Support commands or equivalent options for:

## Extraction

    WebsiteMarkdownExtractor extract \
        --source "D:\Website Archives" \
        --output "D:\Extracted Markdown" \
        --config "extractor.yaml"

## Dry Run

    WebsiteMarkdownExtractor dry-run \
        --source "D:\Website Archives" \
        --output "D:\Extracted Markdown" \
        --config "extractor.yaml"

Dry run may write reports and state beneath the validated output root, but it must not write converted Markdown documents.

## Analyze

    WebsiteMarkdownExtractor analyze \
        --source "D:\Website Archives" \
        --config "extractor.yaml"

Analyze mode must write nothing anywhere.

It must not create the output directory, reports, manifests, caches, temporary files, or Markdown.

It may display findings through standard output.

## Validate Configuration

    WebsiteMarkdownExtractor validate-config \
        --config "extractor.yaml"

## Explain a Page

    WebsiteMarkdownExtractor explain \
        --source "D:\Website Archives" \
        --config "extractor.yaml" \
        --page "church.org/articles/baptism/index.html"

## Help and Version

    WebsiteMarkdownExtractor --help

    WebsiteMarkdownExtractor --version

Support verbose diagnostics.

Do not require the user to identify every HTML file.

---

# 9. Operating Modes

Implement these behavioral distinctions:

| Mode | Reads source | Writes Markdown | Writes reports/state |
|---|---:|---:|---:|
| analyze | yes | no | no |
| dry-run | yes | no | yes, beneath output only |
| extract | yes | yes | yes, beneath output only |

Analyze mode must be truly read-only everywhere.

Dry-run mode may update analysis reports, but it must not create or alter extracted Markdown.

Extract mode may create or update verified application-owned Markdown according to rerun policies.

---

# 10. Collection Model

Use this conceptual hierarchy:

    COLLECTION
        -> WEBSITE
            -> TEMPLATE
                -> PAGE
                    -> DOCUMENT CONTENT

Do not treat unrelated websites as one template population.

Template discovery, boilerplate detection, title branding detection, error-page signatures, and learned selectors must be isolated by website.

Generic semantic heuristics may be shared.

Site-specific learned behavior must not be shared automatically between unrelated websites.

---

# 11. Multiple-Website Discovery

The source root may contain:

    input/
        church.org/
        example.net/
        archive.example.com/

It may also contain structures created by download tools, such as:

    input/
        Project One/
            church.org/
        Project Two/
            example.net/
        old-download/
            www.archive.example.com/

Discover probable website boundaries using multiple forms of evidence:

- top-level directories
- nested hostname directories
- root-level `index.html` or `index.htm`
- canonical URL metadata
- Open Graph URL metadata
- BASE elements
- absolute internal links
- recurring domain names
- common assets
- shared navigation
- recurring templates
- known downloader-created directory arrangements
- explicit user configuration

Do not rely on one signal alone.

If configuration explicitly declares website roots, use those roots.

If automatic discovery is uncertain:

- create a provisional grouping
- assign a discovery confidence
- report the evidence
- do not combine unrelated template learning
- allow the grouping to be overridden in configuration
- route genuinely ambiguous boundaries for review

A problem with one website should not prevent unrelated websites from being analyzed unless the problem threatens global source safety.

---

# 12. Website Output Mapping

Every website must receive a dedicated output directory directly under OUTPUT ROOT.

The preferred mapping is:

    input/church.org/
        -> output/church.org/

    input/example.net/
        -> output/example.net/

When a website source directory has a safe, meaningful name, preserve it.

Do not replace an understandable directory name with an arbitrary identifier.

If a reliable hostname is available and configuration requests hostname naming, it may be used.

Website output-directory selection must be deterministic and recorded in the collection manifest.

Resolve website-directory collisions safely.

Never permit two websites to write to the same output directory accidentally.

---

# 13. Output Organization

The default output mode must be:

    flat-per-site

Example:

    output/
        church.org/
            Baptism.md
            The Church Jesus Built.md
            What Must I Do to Be Saved.md

Do not mirror the complete website tree by default.

The purpose of flat-per-site output is to make documents visible and easy to browse rather than hiding them beneath deeply nested web-server directories.

Preserve the complete source location through frontmatter and manifests.

Also support:

    mirrored-per-site

Example:

    output/
        church.org/
            articles/
                baptism/
                    Baptism.md

Mirrored mode must still remain beneath the website's dedicated output directory.

Never mirror unrelated websites directly into the collection-level root.

---

# 14. Extractor Metadata Directories

Application state and reports must not clutter the Markdown corpus.

Use:

    output/
        church.org/
            Document One.md
            Document Two.md

            .extractor/
                manifest.json
                conversion-report.json
                conversion-report.csv
                conversion-report.md
                discovered-profiles.yaml
                logs/

        .extractor/
            collection-manifest.json
            collection-report.json
            collection-report.csv
            collection-report.md
            logs/

Do not place ordinary generated Markdown content inside `.extractor`.

Do not place application state beside source HTML.

Treat `.extractor` as application-owned output.

Do not delete unknown files from `.extractor` unless the application can prove ownership and deletion is safe.

---

# 15. Recursive Source File Discovery

Recursively locate files with these extensions, case-insensitively:

- `.html`
- `.htm`

This includes:

- named pages
- `index.html`
- `index.htm`
- deeply nested pages
- MVC-style routes
- directories created by website download applications
- legacy layouts
- archived print versions
- malformed but readable files

Do not assume root-level files are the only pages.

Do not process the application's output as input.

Do not follow filesystem links outside the validated website or collection root.

Record unreadable files as failures and continue when safe.

---

# 16. Two-Stage Processing Model

Implement:

1. Discovery
2. Extraction

## Discovery Stage

Analyze website structures and recurring templates.

## Extraction Stage

Apply explicit configuration, validated templates, discovered structures, and conservative fallback heuristics.

Do not perform expensive AI reasoning separately for every file.

Do not require a separate Copilot request per page.

---

# 17. Template Discovery

For each website independently, analyze recurring structure.

Potential structural evidence includes:

- element names
- ancestor paths
- child-element patterns
- stable IDs
- stable class tokens
- ARIA roles
- MAIN elements
- ARTICLE elements
- primary heading locations
- paragraph counts
- visible-text length
- link density
- repeated navigation structures
- repeated headers
- repeated footers
- repeated sidebars
- recurring content containers
- recurring metadata locations
- recurring advertisement containers
- repeated boilerplate
- Open Graph metadata
- structured metadata
- layout tables
- semantic landmark placement

Group pages that appear to share templates.

Assign deterministic template IDs.

Do not require entire class attributes to match exactly.

Treat classes as individual tokens where appropriate.

Detect and discount unstable class tokens such as:

- long hashes
- generated framework names
- random-looking strings
- build-specific identifiers
- tokens that differ on nearly every page
- tokens containing changing numeric or hash components

Stable structural evidence should outweigh one suspicious class name.

Do not automatically promote a discovered pattern to trusted user configuration.

---

# 18. Configurability

Configuration is a first-class architectural feature.

The user must be able to add known patterns without modifying or recompiling C#.

Prefer YAML.

Use a versioned configuration:

    configVersion: 1

The application must detect unsupported configuration versions.

Do not silently reinterpret an incompatible version.

Configuration may contain:

- global defaults
- collection settings
- website declarations
- reusable profiles
- site-specific profiles
- template rules
- path rules
- page overrides
- content selectors
- title selectors
- author selectors
- date selectors
- publication selectors
- exclusion selectors
- error-page patterns
- junk patterns
- output settings
- filename settings
- rerun settings
- confidence thresholds
- encoding fallbacks

---

# 19. Configuration Precedence

Resolve configuration deterministically.

Use this precedence, highest first:

1. Exact page override
2. Path-specific rule
3. Template-specific rule
4. Website-specific rule
5. Assigned reusable profile
6. Global defaults
7. Previously validated discovered template
8. Current automatic template discovery
9. Generic semantic heuristics
10. Generic fallback heuristics

A lower-priority source must not silently override a higher-priority explicit rule.

Diagnostic output must explain which values won and where they came from.

---

# 20. Example Configuration

Provide documented example configuration resembling:

    configVersion: 1

    defaults:
      outputMode: flat-per-site
      filenameSource: title
      rerunPolicy: changed
      modifiedOutputAction: review
      missingSourceAction: preserve
      preserveEstablishedNames: true
      deleteMissingOutputs: false
      collisionStrategy: meaningful-path
      stableSuffixFallback: true
      preserveLinks: true
      preserveImages: true
      preserveTables: true
      lowConfidenceAction: review
      minimumContentCharacters: 200
      maximumLinkDensity: 0.60

    profiles:

      article-main:
        contentSelectors:
          - "main article"
          - "article"
          - "#main-content"
          - ".entry-content"

        titleSelectors:
          - "article h1"
          - "main h1"
          - "h1"

        authorSelectors:
          - ".author"
          - ".byline"

        dateSelectors:
          - "time"
          - ".published"
          - ".date"

        excludeSelectors:
          - "nav"
          - ".advertisement"
          - ".social-share"
          - ".related-posts"

      historical-table:
        contentSelectors:
          - "table.content"
          - "td.maintext"

        titleSelectors:
          - "h1"
          - "font.title"

        excludeSelectors:
          - "table.navigation"
          - "td.sidebar"

    websites:

      - name: "church.org"

        match:
          sourceDirectories:
            - "church.org"

          hostnames:
            - "church.org"
            - "www.church.org"

        output:
          directoryName: "church.org"
          mode: flat-per-site

        profile: article-main

        rules:

          - name: "Articles"

            match:
              paths:
                - "articles/**"

            contentSelectors:
              - "#article-body"
              - ".article-content"

            titleSelectors:
              - "#article-title"
              - "h1"

          - name: "Sermons"

            match:
              paths:
                - "sermons/**"

            contentSelectors:
              - ".sermon-text"

            titleSelectors:
              - ".sermon-title"
              - "h1"

          - name: "Legacy Table Pages"

            match:
              paths:
                - "legacy/**"

            profile: historical-table

        overrides:

          - match:
              path: "legacy/old-sermons/**"

            contentSelectors:
              - "td.sermon"

            excludeSelectors:
              - "table.navigation"

          - match:
              path: "articles/1998/special.html"

            contentSelectors:
              - "#special-article"

            requireContentMatch: true

The exact schema may be refined, but all concepts must be supported and documented.

---

# 21. Reusable Profile Inheritance

Support simple controlled profile inheritance.

Example:

    profiles:

      historical-base:
        excludeSelectors:
          - "nav"
          - ".advertisement"

      historical-article:
        extends: historical-base

        contentSelectors:
          - ".article-body"

Do not implement ambiguous multiple inheritance unless explicitly justified.

Prevent circular inheritance.

Report errors clearly.

Diagnostic output must be able to show the fully resolved profile.

---

# 22. Configuration Validation

Provide configuration validation that detects:

- invalid YAML
- unsupported configuration version
- duplicate names
- missing profile references
- circular inheritance
- invalid enum values
- malformed path patterns
- invalid selector syntax when detectable
- contradictory settings
- unsafe output paths
- duplicate website mappings
- website output-directory collisions
- impossible required-selector combinations

Do not silently ignore invalid configuration.

Identify:

- file
- section
- property
- reason

when reporting an error.

Validation must not modify source or output.

---

# 23. Discovery Recommendations

When automatic discovery identifies a stable pattern, write a recommendation to:

    output/<website>/.extractor/discovered-profiles.yaml

Do not automatically edit the user's authoritative configuration.

The recommendation should include:

- website identity
- template ID
- page count supporting the pattern
- candidate content selectors
- candidate title selectors
- recurring exclusions
- confidence
- representative source paths
- warnings

Generated recommendations and user configuration must remain separate.

The user decides whether a discovered pattern becomes trusted configuration.

---

# 24. Page Rule Matching

Allow rules to match by:

- website identity
- detected hostname
- source directory
- relative source path
- filename
- filename extension
- glob pattern
- known template ID
- CSS selector presence
- ID presence
- class-token presence
- metadata value
- canonical URL
- original URL when reliably known

Examples:

    articles/**
    sermons/**
    legacy/*/index.html
    archive/19??/**
    **/print.html

Rule matching must be deterministic.

If multiple equally specific rules conflict, report the ambiguity rather than choosing unpredictably.

---

# 25. Required Content Match

Support:

    requireContentMatch: true

When enabled and no configured content selector matches:

- do not fall back silently to BODY
- do not generate questionable Markdown automatically
- mark the page as `NEEDS-REVIEW`
- record the failed selectors
- continue processing unrelated pages

This makes known site profiles strict and predictable.

---

# 26. Multiple Content Selectors

Allow ordered content selectors:

    contentSelectors:
      - "#article-content"
      - ".entry-content"
      - "article"
      - "main"

Try them in configured order unless the configuration specifies a scoring strategy.

Do not blindly concatenate all matches.

Support explicit combination rules for cases where the document is split among known containers.

Example concept:

    contentSelection:
      mode: combine
      selectors:
        - "#article-heading"
        - "#article-body"
        - "#article-notes"

Combination order must be deterministic.

Do not duplicate nested content when one selected container contains another.

---

# 27. Main-Content Detection

When no trusted rule identifies the content, evaluate candidate containers.

The meaningful document may appear:

- directly under BODY
- inside MAIN
- inside ARTICLE
- inside an element with role `main`
- inside an ID-based container
- inside a class-based container
- inside nested DIV elements
- inside layout tables
- inside a single table cell
- inside malformed historical markup
- inside a mixture of semantic and presentational HTML

Do not blindly convert the complete BODY unless it is the best supported conservative fallback.

---

# 28. Positive Content Signals

Candidate scoring may consider:

- MAIN element
- ARTICLE element
- `role="main"`
- H1 followed by substantial text
- multiple meaningful paragraphs
- headings followed by related paragraphs
- ordered and unordered lists
- block quotations
- substantive tables
- footnotes
- citations
- references
- captions
- moderate or low link density
- high readable-text length
- high punctuation and sentence density
- recurring template location
- IDs or classes containing concepts such as content, article, entry, story, post, document, sermon, lesson, or text
- content-specific author or date metadata
- structured article metadata
- proximity to the detected title
- similarity to trusted pages within the same site/template

No one positive signal must automatically determine extraction.

---

# 29. Negative Content Signals

Candidate scoring may consider:

- extremely high link density
- many repeated short links
- login controls
- account controls
- search forms
- advertising language
- cookie or consent language
- social-sharing controls
- related-post blocks
- recommendation blocks
- tag clouds
- category menus
- previous/next navigation
- pagination
- extensive forms
- little readable prose
- content repeated on nearly every page
- menu-like IDs or classes
- sidebar-like IDs or classes
- header-like IDs or classes
- footer-like IDs or classes
- advertisement-like IDs or classes
- hidden interactive controls
- repeated legal or site-wide boilerplate

No one suspicious keyword should automatically delete content.

Use context, position, structure, repetition, and cross-page evidence.

---

# 30. Boilerplate Discovery

Compare pages within the same website/template to identify recurring website chrome.

Potential boilerplate includes:

- primary navigation
- secondary navigation
- site header
- site footer
- generic copyright notices
- advertisements
- cookie notices
- social links
- account controls
- subscription requests
- related-content blocks
- generic sidebars

Repeated content must not automatically be removed.

Some archives legitimately repeat:

- publication headers
- historical mastheads
- author notices
- doctrinal statements
- quotations
- document disclaimers
- source citations

Use:

- structural placement
- markup
- link density
- neighboring content
- template context
- configured selectors
- actual textual role

before classifying repeated material as junk.

When uncertain, preserve it or flag the page for review.

---

# 31. Error and Non-Content Page Detection

Reject pages that are clearly:

- 404 pages
- Page Not Found pages
- 403 pages
- access-denied pages
- 500 pages
- server-error pages
- general HTTP error pages
- empty documents
- placeholder pages
- content-free redirects
- interstitial pages without meaningful content
- pages containing only website chrome
- saved error responses with normal filenames
- blank frames
- downloader-generated failure notices

Use multiple signals:

- TITLE
- H1 and other headings
- visible body text
- metadata
- known error selectors
- known error templates
- configured text patterns
- meaningful text length
- relationship between visible content and site chrome
- redirect elements
- canonical metadata
- template fingerprints

Do not reject an article merely because it discusses:

- 404 errors
- access denied messages
- server errors
- missing pages

Error terminology alone is insufficient.

Record:

- rejection reason
- evidence
- confidence
- source path

Never delete rejected source files.

If uncertain, classify as `NEEDS-REVIEW` rather than silently discarding the page.

---

# 32. Title Detection

Determine the best human-readable title using this priority unless configuration overrides it:

1. Exact configured page title rule
2. Configured title selector
3. Primary document H1
4. Reliable document metadata
5. Open Graph title
6. Structured-data title
7. HTML TITLE
8. Containing directory name for `index.html` or `index.htm`
9. Source filename without extension

Do not invent a title.

Record the selected title and title source.

When HTML TITLE includes site branding, remove branding only if:

- configuration defines the branding pattern, or
- cross-page analysis demonstrates that the same site name is consistently appended or prepended

Example:

    The Restoration Movement | Historical Archive

may become:

    The Restoration Movement

Do not strip text merely because it contains:

- a vertical bar
- a dash
- a colon
- a slash

Separators alone do not prove site branding.

Preserve the original human-readable title in frontmatter even if the filename must be sanitized.

---

# 33. MVC and Directory-Based Pages

Recognize directory-style pages such as:

    history/restoration/index.html

Do not automatically produce:

    index.md

If the page title is:

    The Restoration Movement

produce:

    The Restoration Movement.md

If no reliable title exists, use the containing directory name as the fallback for `index.html` or `index.htm`.

Directory names are evidence, not automatic replacements for a valid document title.

Always retain:

    history/restoration/index.html

as the complete relative `source_html`.

---

# 34. Content Preservation

Preserve meaningful material, including when present:

- title
- subtitle
- author
- byline
- publication date
- revision date
- section headings
- paragraphs
- quotations
- ordered lists
- unordered lists
- definition lists
- tables
- footnotes
- endnotes
- citations
- references
- captions
- bibliographical details
- publication information
- content-specific copyright information
- meaningful images
- meaningful links
- meaningful preformatted text
- code that is part of the document
- significant section divisions
- document-specific notes

Preserve the original wording.

Do not:

- summarize
- paraphrase
- modernize
- editorialize
- silently correct spelling
- silently correct grammar
- silently alter capitalization
- silently alter punctuation
- correct theological statements
- correct historical statements
- alter quotations
- correct factual claims
- standardize archaic language
- improve the author's style

Historical peculiarities are part of the source.

---

# 35. Website Junk Removal

Remove interface material when it does not belong to the document, including:

- navigation
- menus
- breadcrumbs
- advertisements
- ad placeholders
- generic site headers
- generic site footers
- generic site-wide copyright statements
- search forms
- login controls
- account controls
- shopping-cart controls
- cookie notices
- consent dialogs
- privacy popups
- newsletter forms
- subscription forms
- social-sharing controls
- social-media widgets
- generic sidebars
- related-post widgets
- generated recommendations
- tag clouds
- category navigation
- generic previous/next links
- pagination
- scripts
- stylesheets
- analytics
- trackers
- forms
- hidden interface text
- decorative interface images
- spacer images
- tracking pixels
- empty layout elements

Do not remove meaningful document content merely because it appears inside:

- HEADER
- FOOTER
- ASIDE
- NAV
- DIV
- TABLE
- TD
- FONT

Historical HTML may use semantic elements incorrectly or not at all.

Purpose and context matter more than tag name alone.

---

# 36. HTML Cleanup

Before Markdown conversion:

- parse malformed HTML tolerantly
- remove scripts
- remove styles
- remove confirmed interface elements
- remove confirmed hidden interface content
- preserve meaningful hidden content only if configuration or strong evidence identifies it as document content
- normalize unnecessary layout wrappers safely
- preserve meaningful semantic structure
- preserve preformatted whitespace when necessary
- remove empty elements created by cleanup
- decode HTML entities correctly
- retain Unicode
- normalize meaningless whitespace
- prevent excessive blank lines
- avoid duplicated text caused by nested selections
- avoid repeated title text when the same title is immediately duplicated

Do not use broad string replacements that may change document wording.

---

# 37. Markdown Conversion

Generate clean, conservative Markdown.

Convert:

- H1 through H6 to Markdown headings
- paragraphs to Markdown paragraphs
- STRONG and B to bold
- EM and I to italics
- UL and OL to lists
- BLOCKQUOTE to Markdown quotation
- meaningful A elements to links
- meaningful IMG elements to image references
- simple tables to Markdown tables
- HR to horizontal rules
- PRE and CODE to fenced blocks where appropriate
- line breaks only when structurally meaningful

Preserve heading hierarchy.

Do not promote text to a heading merely because CSS makes it large or bold.

Avoid:

- empty headings
- empty links
- empty image references
- repeated blank lines
- excessive indentation
- leftover layout wrappers
- JavaScript fragments
- CSS fragments
- navigation lists
- malformed tables
- duplicated titles
- unnecessary escaping
- meaningless hard line breaks

A final cleanup pass may improve Markdown structure, but it must not alter meaningful wording.

---

# 38. Tables

Preserve substantive tables.

Convert simple tables to Markdown tables when the result remains faithful and readable.

Handle:

- header rows
- body rows
- simple alignment
- row and column text
- captions where available

If a complex table contains:

- row spans
- column spans
- nested tables
- irregular cells
- structural information that Markdown cannot preserve

use the least-destructive readable representation.

Limited HTML may remain inside the Markdown when necessary to preserve meaningful table structure.

Never discard table content merely because conversion is difficult.

Report pages that retain complex HTML.

---

# 39. Links

Preserve meaningful links in document content.

Preserve:

- visible link text
- original href
- anchors when meaningful
- relative URLs when changing them would lose provenance

Remove links belonging only to:

- navigation
- advertising
- analytics
- trackers
- social sharing
- logins
- account controls
- generic widgets

Do not edit source HTML links.

Do not claim that a preserved link still works.

---

# 40. Images and Assets

Never modify source images or assets.

Do not:

- move them
- rename them
- optimize them
- convert them
- delete them
- rewrite the original asset files

Preserve references to meaningful content images such as:

- photographs
- maps
- diagrams
- illustrations
- scans
- figures
- facsimiles

Preserve meaningful:

- alt text
- title text
- captions
- source paths

Ignore obvious interface images such as:

- navigation icons
- decorative buttons
- spacer images
- tracking pixels
- advertisement graphics
- generic logos used only as site chrome

Record unresolved or missing image targets.

Do not copy assets unless an explicit future configuration option requests it.

By default, preserve references and provenance without modifying the source asset collection.

---

# 41. Encoding

Archived pages may use different character encodings.

Use evidence including:

- byte-order marks
- HTML META charset
- HTTP-equivalent metadata embedded in HTML
- parser-detected encoding
- configured website fallback
- configured global fallback

Preserve Unicode accurately.

Do not silently replace substantial text with replacement characters.

Record:

- detected encoding
- detection source
- fallback use
- decoding warnings
- replacement-character counts where useful

Pages with serious decoding problems should be routed for review.

---

# 42. Filename Source

The preferred Markdown filename is the human-readable document title.

Example:

    What Must I Do to Be Saved.md

Do not use the source HTML filename automatically when a reliable document title exists.

Do not name every MVC page:

    index.md

The original title and the filesystem-safe filename are separate concepts.

Preserve the exact title in frontmatter.

---

# 43. Windows-Safe Filename Rules

Generated filenames must be Windows compatible.

Disallow or replace:

    < > : " / \ | ? *

Also handle:

- control characters
- trailing periods
- trailing spaces
- empty names
- names containing only punctuation
- reserved device names
- excessive filename length
- excessive full-path length
- case-insensitive conflicts
- Unicode normalization conflicts

Reserved names include applicable forms of:

- CON
- PRN
- AUX
- NUL
- COM1 through COM9
- LPT1 through LPT9

Sanitization must be deterministic.

Preserve spelling, capitalization, and legal punctuation whenever possible.

Do not silently change the `title` metadata merely because the filename had to be sanitized.

Example:

    title: "What Must I Do: Faith, Repentance, and Baptism?"

may produce:

    What Must I Do - Faith, Repentance, and Baptism.md

---

# 44. Naming Plan Before Writing

Because flat-per-site output is the default, calculate the complete filename plan for a website before writing that website's Markdown.

Do not let:

- directory traversal order
- thread order
- completion order
- operating-system enumeration order

determine which source receives a preferred filename.

The naming plan must consider:

- established manifest mappings
- detected titles
- sanitized names
- case-insensitive equality
- Unicode normalization
- existing Markdown ownership
- same-run collisions
- path-derived disambiguation
- final deterministic fallback suffixes

Validate the plan before writing.

---

# 45. Filename Collision Detection

Within a website namespace, detect collisions caused by:

- identical titles
- case-only differences
- illegal-character removal
- punctuation normalization
- Unicode normalization
- reserved-name handling
- filename truncation
- existing output files
- established manifest mappings

Treat these as potential collisions:

    Faith.md
    faith.md
    FAITH.md

Also detect cases where:

    What Is Faith?.md
    What Is Faith*.md

both sanitize to:

    What Is Faith.md

Never silently overwrite another source's output.

---

# 46. Collision Resolution

Resolve same-site filename collisions deterministically.

Use this order:

1. Retain an established safe filename from the manifest.
2. Use the clean title filename when unclaimed.
3. Add the nearest meaningful parent directory or route component.
4. Continue outward through meaningful path components as needed.
5. Add a meaningful original source filename component when useful.
6. As the final fallback, append a short stable suffix derived from normalized source identity.

Examples:

    articles/introduction.html
        -> Introduction - Articles.md

    sermons/introduction.html
        -> Introduction - Sermons.md

Another example:

    archive/1998/articles/introduction.html
        -> Introduction - Articles - 1998.md

    archive/2001/articles/introduction.html
        -> Introduction - Articles - 2001.md

Prefer understandable names.

Do not use:

- randomness
- GUIDs
- timestamps
- thread order
- arbitrary counters
- changing numeric suffixes

A numeric component is appropriate when it is meaningful source information, such as a year, issue, part, or volume.

The final fallback suffix must be deterministic and derived from:

    source_site + normalized source_html

---

# 47. Established Filename Stability

Once a source page has received a safe filename, preserve that assignment during later runs whenever possible.

Example:

First run:

    articles/introduction.html
        -> Introduction.md

A later run discovers:

    sermons/introduction.html

Keep:

    articles/introduction.html
        -> Introduction.md

Assign:

    sermons/introduction.html
        -> Introduction - Sermons.md

Do not rename the established document unnecessarily.

Report newly discovered collisions.

Use the manifest to preserve established names.

---

# 48. Duplicate-Looking Content

Two pages may have:

- the same title
- the same extracted text
- nearly identical text
- the same template
- different source paths

Do not automatically merge, delete, or discard them.

Different source paths represent different archival occurrences unless a separate, explicit deduplication operation says otherwise.

Extraction must preserve provenance.

Deduplication is outside normal extraction.

---

# 49. Provenance Frontmatter

Every generated Markdown document must contain YAML frontmatter.

At minimum:

    ---
    title: "The Restoration Movement"
    source_site: "church.org"
    source_html: "history/restoration/index.html"
    ---

Requirements:

- `title` retains the human-readable source title.
- `source_site` identifies the website namespace.
- `source_html` contains the complete relative path from the website source root.
- `source_html` uses forward slashes consistently.
- Absolute machine-specific source paths are not written into Markdown.
- YAML strings are quoted and escaped correctly.

Optional fields may include only reliably established values:

    author:
    date:
    original_url:
    content_selector:
    template_id:
    extraction_confidence:

Do not invent metadata.

`source_site + source_html` is the authoritative source identity.

The Markdown filename is not the source identity.

---

# 50. Manifests

Maintain:

1. A per-website manifest
2. A collection manifest

## Per-Website Manifest

Location:

    output/<website>/.extractor/manifest.json

Record at least:

- manifest version
- extractor version
- configuration fingerprint
- source site
- normalized source HTML path
- source fingerprint
- detected title
- title source
- preferred unsanitized filename
- sanitized base filename
- final filename
- relative output path
- collision group
- collision-resolution method
- matched profile
- matched rule
- template ID
- content selector or extraction method
- extraction confidence
- output fingerprint
- processing status
- warnings
- successful processing timestamp if timestamps are included

Do not use timestamps as source identity or collision input.

## Collection Manifest

Location:

    output/.extractor/collection-manifest.json

Record:

- discovered websites
- configured websites
- source roots
- output directory mappings
- website-discovery evidence
- discovery confidence
- HTML file totals
- per-site manifest locations
- processing status
- warnings

Calculate counts from actual processing.

Never fabricate totals.

---

# 51. Source Fingerprints

Use a deterministic source fingerprint.

Prefer a cryptographic content hash of the source HTML bytes.

Use the fingerprint to determine whether source content changed.

Do not rely only on:

- modification timestamp
- file size
- directory timestamp

These may be stored as optimization evidence, but content identity should use a stable hash when practical.

---

# 52. Output Fingerprints

After successfully writing generated Markdown, calculate and store an output fingerprint.

On a later run, compare the current output to the stored generated-output fingerprint.

If they match, the Markdown has not changed since generation.

If they differ, assume the file may contain human edits.

Do not silently overwrite it.

Default:

    modifiedOutputAction: review

Supported explicit policies may include:

- review
- skip
- overwrite

Default to review.

Human work must not be destroyed automatically.

---

# 53. Safe and Idempotent Reruns

The application must be safe to run repeatedly.

Given the same:

- source files
- configuration
- extractor behavior
- existing manifests
- existing unchanged outputs

the application must converge on the same logical result.

A rerun must never:

- modify source
- create duplicate Markdown for the same source
- invent a new filename merely because the established file exists
- change collision names nondeterministically
- overwrite output belonging to another source
- mix websites
- silently destroy human edits
- delete missing-source output
- delete unknown output files
- recreate unchanged Markdown unnecessarily

Rerun safety is a hard acceptance criterion.

---

# 54. Default Rerun Behavior

Recommended default:

    rerunPolicy: changed
    modifiedOutputAction: review
    missingSourceAction: preserve
    preserveEstablishedNames: true
    deleteMissingOutputs: false

Handle states as follows:

## New Source

Extract it.

## Unchanged Source and Unchanged Output

Skip regeneration.

Retain the established filename.

Report `UNCHANGED`.

## Changed Source and Unchanged Output

Re-extract it.

Retain the established filename when safe.

Write atomically.

Update the manifest after success.

Report `SOURCE-CHANGED`.

## Unchanged Source and Human-Modified Output

Do not overwrite automatically.

Report `OUTPUT-MODIFIED`.

## Changed Source and Human-Modified Output

Do not overwrite automatically.

Report both conditions.

Route for review.

## Missing Source

Do not delete existing Markdown.

Report `SOURCE-MISSING`.

## Existing Output with Different Provenance

Do not overwrite it.

Treat it as a collision, ownership conflict, or review condition.

---

# 55. Output Ownership Verification

Before replacing an existing Markdown file, verify that it belongs to the same:

    source_site + source_html

Use:

- manifest records
- Markdown frontmatter
- output fingerprint
- expected output path

If identity does not match:

- do not overwrite
- do not rename the unrelated file
- create a safe alternative plan or route for review
- report the conflict

Do not assume all Markdown beneath a website output directory belongs to the extractor.

---

# 56. Atomic Writes

Never write directly over a destination in a manner that could leave a partial file.

For every Markdown or manifest write:

1. Generate complete content in memory or a safe output-side temporary file.
2. Write to an application-owned temporary file beneath OUTPUT ROOT.
3. Flush and close the file.
4. Verify successful completion.
5. Atomically replace or move it into the final destination when supported safely.
6. Update the manifest only after the document write succeeds.
7. Write the updated manifest atomically.

Temporary files must never be placed beneath SOURCE ROOT.

Only clean up temporary files positively identified as belonging to this application.

Do not delete arbitrary `.tmp` files.

---

# 57. Interrupted Run Recovery

Assume interruption by:

- user cancellation
- application termination
- exception
- machine restart
- power loss

On the next run:

- completed documents must not be duplicated
- incomplete documents must not be treated as successful
- manifests must not claim unwritten outputs
- temporary files must not be confused with completed outputs
- established completed mappings must remain stable

Update order must be:

    read source
    -> extract
    -> generate Markdown
    -> write Markdown safely
    -> verify successful write
    -> update manifest
    -> write manifest safely

---

# 58. Non-Destructive Output Policy

Normal extraction must never perform destructive synchronization.

If a source file disappears:

    preserve its Markdown and report SOURCE-MISSING

If a website disappears:

    preserve its website output directory and report it

If a rule no longer matches:

    do not automatically delete prior output

If an unknown file appears in output:

    do not delete it

If a manually created Markdown file exists:

    do not claim or overwrite it without verified provenance

Cleanup and deletion, if implemented later, must be separate explicit operations.

Normal extraction is additive and conservatively updating.

---

# 59. Dry Run

Dry run must:

1. Validate paths.
2. Load configuration.
3. Validate configuration.
4. Discover websites.
5. Discover HTML files.
6. Analyze templates independently per website.
7. Resolve applicable profiles and rules.
8. Identify error pages.
9. Identify content candidates.
10. Determine titles.
11. Calculate extraction confidence.
12. Build the complete naming plan.
13. Detect collisions.
14. Resolve proposed collisions.
15. Compare source fingerprints.
16. Compare output fingerprints.
17. detect human-modified Markdown.
18. identify missing sources from previous manifests.
19. generate reports.
20. write no converted Markdown.

Possible proposed actions include:

- NEW
- UNCHANGED
- SOURCE-CHANGED
- OUTPUT-MODIFIED
- SOURCE-MISSING
- COLLISION
- COLLISION-RESOLVED
- NEEDS-REVIEW
- REJECTED
- ERROR

Dry-run reports may be written only inside the validated output `.extractor` directories.

---

# 60. Analyze Mode

Analyze mode must perform discovery and planning without writing anything.

It must not:

- create the output root
- create `.extractor`
- create reports
- create logs on disk
- create manifests
- create temporary files
- create configuration recommendations
- create Markdown

Display results through standard output.

Analyze mode is useful when the user wants absolute zero-write inspection.

---

# 61. Explain Mode

Explain mode must identify why a page was classified or extracted in a particular way.

Include information such as:

- detected website
- website-discovery evidence
- source-relative path
- matched profile
- matched rule
- configuration precedence
- template ID
- candidate content containers
- candidate scores
- selected content container
- selected title
- title source
- excluded elements
- error-page evidence
- extraction confidence
- proposed output filename
- collision resolution
- rerun state
- warnings

Example conceptual output:

    Website:
        church.org

    Rule:
        Sermons

    Rule source:
        User configuration

    Content selector:
        .sermon-text

    Title selector:
        .sermon-title

    Exclusions:
        nav
        .advertisement
        .social-share

    Output:
        What Must I Do to Be Saved.md

The diagnostic must be understandable without reading the application source.

---

# 62. Confidence Classification

Use explainable categories:

- high
- medium
- low
- rejected

Do not present them as statistical probabilities unless a real probability model exists.

High confidence might result from:

- explicit trusted configuration
- validated template match
- substantial text
- reliable title
- low chrome contamination

Low confidence might result from:

- BODY fallback
- several similarly scored candidates
- short extracted content
- filename-derived title
- malformed HTML
- questionable link density
- uncertain site/template match
- uncertain error-page classification

Configuration determines low-confidence behavior.

Default:

    lowConfidenceAction: review

A low-confidence page should not silently disappear.

---

# 63. Reports

Generate:

## Collection-Level Reports

    output/.extractor/collection-report.json
    output/.extractor/collection-report.csv
    output/.extractor/collection-report.md

## Website-Level Reports

    output/<website>/.extractor/conversion-report.json
    output/<website>/.extractor/conversion-report.csv
    output/<website>/.extractor/conversion-report.md

For each source page, report:

- source site
- relative source path
- status
- detected title
- title source
- template ID
- matched rule/profile
- content selector or extraction method
- meaningful character count
- meaningful word count
- link density where useful
- confidence
- preferred filename
- final filename
- collision status
- error-page status
- source fingerprint status
- output modification status
- warnings
- failure details

Suggested statuses:

- converted
- unchanged
- source-changed
- output-modified
- source-missing
- skipped-error-page
- skipped-empty
- skipped-non-content
- needs-review
- collision-resolved
- failed

Report totals derived from actual results.

---

# 64. Logging

Support console and file logging.

File logs belong beneath:

    output/.extractor/logs/

and optionally:

    output/<website>/.extractor/logs/

Normal logging should include:

- processing mode
- path validation
- configuration validation result
- websites discovered
- HTML files discovered
- templates discovered
- extraction progress
- warnings
- failures
- completion counts
- report locations

Verbose logging may include:

- selector matching
- candidate scoring
- exclusion decisions
- title evidence
- collision-resolution details
- rerun comparisons

Do not flood normal output with every inspected DOM node.

Do not log that a file was written successfully until the write completed.

Do not expose unnecessary absolute private paths in generated Markdown.

---

# 65. Failure Isolation

Handle failures conservatively.

## Page Failure

Record the failure and continue with other pages when safe.

## Template Failure

Route affected pages for review and continue with unrelated templates.

## Website Failure

Report the website failure and continue with unrelated websites when source safety remains intact.

## Global Safety Failure

Stop the operation.

Examples requiring a stop include:

- unsafe source/output overlap
- inability to constrain writes to output
- manifest corruption that makes ownership unsafe
- path traversal outside output
- operation that could modify source

Safety outranks batch completion.

---

# 66. Performance

The application may process large collections.

Design it to:

- process files individually where practical
- avoid retaining every parsed DOM at once
- use bounded concurrency
- support cancellation
- avoid parsing files repeatedly without need
- cache structural summaries where useful
- avoid unnecessary source hashing when a safely cached hash is available and verified
- avoid unnecessary Markdown rewrites
- continue after recoverable failures
- synchronize naming and manifest operations
- prevent concurrent writes from claiming the same destination
- keep behavior deterministic under concurrency

Do not sacrifice correctness or source safety for speed.

Naming planning must complete before concurrent Markdown writing begins.

---

# 67. Automated Tests

Create automated tests covering at least the following.

## Path and Source Safety

- source and output cannot be identical
- output inside source is rejected
- unsafe source inside output is rejected when it could recur
- writes outside output are rejected
- `..` path escape is rejected
- symbolic-link or junction escape is rejected where testable
- source files remain unchanged
- temporary files are never created in source

## Collection Discovery

- one website is discovered
- several websites are discovered
- explicit website configuration overrides discovery
- unrelated websites remain isolated
- ambiguous grouping is reported
- website output directories remain distinct

## Recursive Discovery

- `.html` files are found recursively
- `.htm` files are found recursively
- extension matching is case-insensitive
- output directories are not processed as source
- unreadable files are reported safely

## Configuration

- valid YAML loads
- invalid YAML fails clearly
- unsupported config version fails clearly
- missing profile reference fails
- circular inheritance fails
- precedence is deterministic
- page override outranks path rule
- path rule outranks website rule
- website rule outranks reusable profile
- `requireContentMatch` routes unmatched pages to review

## Template Discovery

- recurring templates are grouped
- unrelated templates remain separate
- class-token order does not break matching
- unstable generated classes are discounted
- template learning remains site-specific

## Content Extraction

- content directly beneath BODY is extracted
- MAIN content is extracted
- ARTICLE content is extracted
- role-main content is extracted
- ID-based content is extracted
- class-based content is extracted
- nested content is extracted without duplication
- table-based historical content is extracted
- single-cell layout content is extracted
- malformed HTML remains recoverable
- configured selectors override heuristics
- multiple configured content containers combine correctly
- unrelated matches are not concatenated

## Boilerplate Removal

- navigation is removed
- advertisements are removed
- cookie notices are removed
- generic site footers are removed
- social controls are removed
- related-post widgets are removed
- document footnotes are preserved
- legitimate repeated document content is not automatically removed
- meaningful content inside a FOOTER or TABLE can be preserved

## Error Pages

- 404 page is rejected
- 403 page is rejected
- 500 page is rejected
- empty page is rejected
- placeholder is rejected
- redirect-only page is rejected
- article discussing 404 errors is not rejected
- uncertain error classification routes to review

## Titles and MVC Pages

- configured title selector works
- H1 title works
- metadata title works
- Open Graph title works
- HTML TITLE fallback works
- verified site branding is removed
- unverified separator text is preserved
- `index.html` uses the real title
- containing directory is used only as fallback
- source filename is final fallback

## Markdown

- headings convert correctly
- paragraphs convert correctly
- ordered lists convert correctly
- unordered lists convert correctly
- block quotations convert correctly
- bold and italic convert correctly
- links convert correctly
- meaningful images convert correctly
- simple tables convert correctly
- complex tables preserve content
- code/preformatted text is preserved
- Unicode survives
- scripts and styles do not leak
- excessive blank lines are removed
- document wording is not silently rewritten

## Filenames

- illegal Windows characters are sanitized
- reserved names are handled
- trailing spaces are handled
- trailing periods are handled
- empty sanitized names receive a safe fallback
- excessive names are shortened deterministically
- case-insensitive collisions are detected
- Unicode-normalization collisions are detected
- sanitization-created collisions are detected
- path-based disambiguation is meaningful
- final suffix fallback is deterministic
- random suffixes are never used
- `index.html` does not automatically produce `index.md`

## Provenance

- title is preserved
- source site is correct
- full relative source path is correct
- source path uses forward slashes
- absolute machine path is excluded
- YAML values are escaped safely

## Reruns

- first run creates expected output
- second unchanged run creates no duplicates
- unchanged source and output are skipped
- filenames remain stable
- changed source updates the correct output
- changed source does not create another copy
- newly discovered collision preserves established filename
- a different source cannot overwrite another source's Markdown
- manually modified output is not overwritten by default
- changed source plus modified output routes to review
- missing source does not delete Markdown
- missing website does not delete its output directory
- unknown output is not deleted
- manifest records only completed writes
- interrupted writes recover safely
- temporary files are not treated as final output
- repeated runs converge on stable results

## Modes

- analyze mode writes nothing
- dry-run writes no Markdown
- dry-run reports proposed actions accurately
- extract writes only validated output
- explain mode identifies selected rules and evidence

Use synthetic fixtures.

Do not modify real archived websites during tests.

---

# 68. Implementation Order

Follow this order:

1. Inspect the workspace without modifying archived websites.
2. Identify existing application source, configuration, and test projects.
3. Create the solution if it does not exist.
4. Implement path normalization and source/output safety first.
5. Implement configuration models and validation.
6. Implement collection and website discovery.
7. Implement recursive HTML discovery.
8. Implement encoding detection and tolerant HTML loading.
9. Implement template discovery.
10. Implement profile and rule resolution.
11. Implement error-page classification.
12. Implement candidate content scoring.
13. Implement configured extraction.
14. Implement discovered-template extraction.
15. Implement heuristic fallback extraction.
16. Implement boilerplate detection and removal.
17. Implement title detection.
18. Implement HTML cleanup.
19. Implement Markdown conversion.
20. Implement filename sanitization.
21. Implement complete naming-plan generation.
22. Implement collision resolution.
23. Implement provenance.
24. Implement source and output fingerprints.
25. Implement per-site and collection manifests.
26. Implement output ownership verification.
27. Implement atomic writes.
28. Implement safe reruns.
29. Implement manual-edit protection.
30. Implement analyze mode.
31. Implement dry-run mode.
32. Implement explain mode.
33. Implement reports and logging.
34. Implement automated tests.
35. Build the solution.
36. Run the tests.
37. Fix compilation and test failures.
38. Validate the example configuration.
39. If archive data is available, run analyze mode first.
40. Then run dry-run mode.
41. Report website discovery, templates, collisions, and low-confidence pages.
42. Do not start a full archive extraction without explicit instruction after review.

Do not ask for confirmation after each implementation step.

Continue through ordinary development steps.

Stop if an action could endanger source data.

---

# 69. Acceptance Criteria

The application is complete only when:

- the solution builds successfully
- automated tests pass
- source archives remain untouched
- multiple websites can be processed together
- each website receives its own output directory
- `input/church.org` maps to `output/church.org` by default
- unrelated websites never share one Markdown corpus directory
- flat-per-site output is the default
- mirrored-per-site output is optional
- application state is isolated beneath `.extractor`
- recursive HTML discovery works
- configured content patterns work
- multiple templates per website work
- profile inheritance and precedence are deterministic
- automatic template discovery works independently per website
- BODY, MAIN, ARTICLE, class, ID, and table layouts are supported
- error pages are rejected conservatively
- valid articles discussing error topics are not misclassified
- meaningful document wording is preserved
- website chrome is removed
- Markdown is clean and readable
- titles produce filenames
- MVC `index.html` pages receive meaningful filenames
- complete source provenance is retained
- Windows filename rules are enforced
- all names are planned before writing
- collisions are detected before writing
- filename collisions cannot cause data loss
- established filenames remain stable
- deterministic fallback naming works
- duplicate-looking source occurrences are preserved
- source and output fingerprints work
- human-edited Markdown is protected by default
- reruns are safe and idempotent
- missing sources do not trigger deletion
- interrupted runs recover safely
- atomic writes are used
- dry-run mode writes no Markdown
- analyze mode writes nothing
- explain mode shows extraction decisions
- uncertain pages are surfaced for review
- user configuration is never silently rewritten
- discovered profiles are recommendations only
- no source file is modified, moved, renamed, or deleted

---

# 70. Final Operational Model

The application should operate in this order:

    VALIDATE PATHS

        -> LOAD AND VALIDATE CONFIGURATION

        -> DISCOVER COLLECTION

        -> DISCOVER WEBSITES

        -> MAP EACH WEBSITE TO ITS OUTPUT DIRECTORY

        -> DISCOVER HTML FILES

        -> DISCOVER TEMPLATES PER WEBSITE

        -> RESOLVE CONFIGURED RULES

        -> CLASSIFY ERROR AND NON-CONTENT PAGES

        -> IDENTIFY DOCUMENT CONTENT

        -> DETECT TITLES

        -> PLAN EVERY OUTPUT FILENAME

        -> DETECT AND RESOLVE COLLISIONS

        -> LOAD MANIFESTS

        -> COMPARE SOURCE FINGERPRINTS

        -> VERIFY OUTPUT OWNERSHIP

        -> DETECT HUMAN-MODIFIED OUTPUT

        -> BUILD A COMPLETE ACTION PLAN

        -> VALIDATE THE PLAN

        -> EXTRACT ONLY WHAT IS NECESSARY

        -> GENERATE CLEAN MARKDOWN

        -> WRITE ATOMICALLY

        -> UPDATE MANIFESTS

        -> GENERATE REPORTS

The application must not operate like this:

    DELETE OUTPUT
        -> RECONVERT EVERYTHING

Repeated runs must converge on a stable output collection.

---

# 71. Final Preservation Rules

When content may be meaningful:

    preserve it or route it for review

When website chrome is uncertain:

    do not remove it destructively without evidence

When two pages look alike:

    preserve both source occurrences

When filenames collide:

    preserve both documents using deterministic names

When an established filename exists:

    preserve it whenever safe

When Markdown may contain human edits:

    do not overwrite it by default

When a source disappears:

    do not delete its Markdown

When configuration changes:

    report affected pages and preserve human work

When automatic discovery finds a pattern:

    recommend it without rewriting user configuration

When a write may escape OUTPUT ROOT:

    do not write

When an operation might modify SOURCE ROOT:

    stop

Source archives are read-only.

User configuration is authoritative.

Existing human work is protected.

Output is organized by website.

Titles are human-readable.

Collisions are safe.

Reruns are deterministic.

Preservation is the priority.

---

# 72. First Action for GitHub Copilot

Begin by inspecting the current VS Code workspace.

Determine whether it contains:

- an existing C# solution
- an existing extractor project
- one downloaded website
- several downloaded websites
- an existing YAML configuration
- prior output
- existing manifests
- tests

Do not modify archived website files during inspection.

Then:

1. Briefly summarize what is present.
2. Propose the project structure if no application exists.
3. Create or complete the application according to this specification.
4. Build the solution.
5. Run all automated tests.
6. Fix compilation and test failures.
7. Validate the configuration.
8. Run analyze mode if archive data is available.
9. Run dry-run mode only after analyze mode succeeds.
10. Report:
    - websites discovered
    - website-to-output mappings
    - templates discovered
    - configured rules used
    - probable error pages
    - filename collisions
    - collision resolutions
    - low-confidence extractions
    - modified existing outputs
    - missing prior sources
    - any safety concerns

Do not begin a full extraction automatically.

Wait for explicit instruction after the dry-run results have been reviewed.

The intended eventual user experience is:

    I place one or many downloaded websites beneath an input directory.

    I add known content patterns to YAML when I know them.

    I point the application at the collection.

    The application keeps each website separate.

    It discovers unfamiliar templates conservatively.

    It extracts document content instead of website junk.

    It generates clean, title-named Markdown.

    It keeps the Markdown for each website together.

    It preserves complete source provenance.

    It prevents collisions.

    It protects my edits.

    It never alters the downloaded websites.

    I can safely run it again whenever I add websites,
    add patterns, or update the archive.

Build that application.