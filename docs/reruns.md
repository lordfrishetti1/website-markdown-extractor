# Rerun Behavior

Safe reruns compare source fingerprints, manifest identity, frontmatter, and output fingerprints.

- New source: extract.
- Unchanged source and unchanged output: skip.
- Changed source and unchanged output: re-extract while retaining an established safe filename.
- Human-modified output: default to review and preserve.
- Changed source and modified output: report both conditions and require review.
- Missing source: preserve existing Markdown and report `SOURCE-MISSING`.
- Different provenance: never overwrite; route for review.

No normal rerun performs destructive synchronization or deletes missing-source output.
