# Extraction

Run extraction:

```text
WebsiteMarkdownExtractor extract --source <source-root> --output <output-root> --config <config-path>
```

Extraction discovers and processes each website separately. It writes provenance-bearing Markdown beneath the website output directory and writes manifests and reports beneath `.extractor`.

Source files remain untouched. Existing files are replaced only when provenance and fingerprints remain safe. Human-modified or unrelated files are preserved for review.
