PROJECT: WebsiteMarkdownExtractor
RELEASE: v1.1

SELECTED MILESTONE: NEXT

============================================================
AUTHORITATIVE DOCUMENTS
============================================================

Read:

- docs/Specification.md
- docs/Specification-v1.1.md
- docs/Implementation-Plan-v1.1.md
- docs/Implementation-Status-v1.1.md
- docs/Confidence-Model-Audit-v1.1.md

If filenames differ, locate their equivalents.

The v1.0 specification remains authoritative for
existing functionality and safety requirements.

The v1.1 specification defines the current release.

The confidence-model audit provides additional
recommendations and validation guidance.

Do not treat audit recommendations as permission to
change requirements assigned to later milestones.

============================================================
MILESTONE SELECTION
============================================================

If SELECTED MILESTONE is a milestone number,
implement that milestone.

If SELECTED MILESTONE is NEXT, select the first
milestone in the v1.1 implementation plan whose
status is not COMPLETE.

If the selected milestone is IN PROGRESS,
resume it rather than starting another milestone.

Do not skip BLOCKED or INCOMPLETE milestones.

If prerequisites are incomplete, report the
dependency and stop.

============================================================
SCOPE
============================================================

Implement ONLY the selected milestone.

Before making changes:

1. Read all requirements and acceptance criteria
   for the selected milestone.

2. Review the existing implementation.

3. Preserve correct prior work.

4. Do not implement later milestones.

5. Preserve all v1.0 safety guarantees.

6. Do not modify original archived HTML.

7. Do not overwrite production Markdown or manifests.

8. Do not perform production extraction.

============================================================
REAL-WORLD TESTING
============================================================

The complete archived website corpus is located on:

L:\

Treat the entire corpus as strictly read-only.

When the selected milestone involves HTML discovery,
content extraction, scoring, formatting, metadata,
language detection, or output validation:

1. Follow the sampling recommendations in
   docs/Confidence-Model-Audit-v1.1.md.

2. Use representative real-world HTML samples
   when they would materially improve testing.

3. Use stratified sampling across different websites
   and historical HTML structures.

4. Do not rely exclusively on churchofchrist.

5. Limit direct model inspection to 20 HTML files
   per development session.

6. Prefer 3–5 files for focused bug investigations.

7. Use local C# or PowerShell tools for bulk inventory
   and analysis.

8. Do not load the entire corpus into model context.

9. Use synthetic or minimized fixtures for permanent
   automated regression tests.

10. Record sampled source paths and selection reasons.

11. Do not write temporary files to L:\.

12. Use disposable output directories for testing.

============================================================
IMPLEMENTATION
============================================================

Complete only the requirements assigned to the
selected milestone.

Follow the dependencies and architecture established
in the v1.1 implementation plan.

Do not weaken requirements merely to make tests pass.

Do not introduce website-specific hardcoding as a
substitute for general-purpose extraction improvements.

Preserve original author wording and meaningful content.

============================================================
VALIDATION
============================================================

1. Build the solution in Release configuration.

2. Run all tests relevant to the selected milestone.

3. Run the complete automated test suite when practical.

4. Add regression tests for corrected behavior.

5. Verify that previously completed functionality
   continues to work.

6. Verify that source files and production outputs
   remain unchanged.

7. When relevant, compare real sampled HTML against
   disposable Markdown output.

8. Verify content preservation, not merely file creation.

9. Check for:
   - Missing content
   - Boilerplate contamination
   - Broken paragraphs
   - Incorrect tables
   - Missing images
   - Unsafe JavaScript
   - Metadata errors
   - Incorrect confidence or review decisions

============================================================
COMPLETION REPORT
============================================================

When finished:

1. Identify the selected milestone.

2. Summarize what was implemented.

3. List files created or changed.

4. Report build and test results.

5. Report real-world sample testing, if performed.

6. Identify requirements that could not be completed.

7. State whether every acceptance criterion passed.

8. Update docs/Implementation-Status-v1.1.md accurately.

9. Mark the milestone COMPLETE only when all
   acceptance criteria are satisfied.

10. If incomplete, mark it IN PROGRESS or BLOCKED
    and explain what remains.

11. Identify the next milestone without beginning it.

============================================================
STOP CONDITION
============================================================

STOP after completing the selected milestone.

Do not begin another milestone.

Do not perform production extraction.

Do not modify archived HTML.

Do not modify production Markdown or manifests.

Preserve all existing functionality.