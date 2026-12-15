PROJECT: WebsiteMarkdownExtractor
RELEASE: v1.1

SELECTED MILESTONE: NEXT

AUTHORITATIVE DOCUMENTS:

Read:
- docs/Specification.md
- docs/Specification-v1.1.md
- docs/Implementation-Plan-v1.1.md
- docs/Implementation-Status-v1.1.md

MILESTONE SELECTION:

If SELECTED MILESTONE is a milestone number, select that
milestone from the v1.1 implementation plan.

If SELECTED MILESTONE is NEXT, select the first milestone
in the v1.1 implementation plan whose status is not COMPLETE.

If the selected milestone is IN PROGRESS, resume it rather
than starting another milestone.

Do not skip BLOCKED or INCOMPLETE milestones.

If a prerequisite is incomplete, report the dependency
and stop rather than implementing milestones out of order.

SCOPE:

Implement ONLY the selected milestone.

Before making changes:

1. Read all requirements and acceptance criteria for
   the selected milestone.

2. Review the existing implementation and completed work.

3. Preserve correct prior work.

4. Do not implement requirements assigned to later milestones.

5. Do not inspect archived website collections unless
   this milestone explicitly requires it.

6. Use synthetic HTML fixtures whenever practical.

7. Preserve all v1.0 functionality and safety guarantees.

8. Do not modify original archived HTML.

9. Do not overwrite existing production Markdown or
   manifests during development or testing.

10. Do not perform production extraction.

IMPLEMENTATION:

Complete all requirements assigned to the selected milestone.

Follow the dependencies and architecture established in
the v1.1 implementation plan.

Do not weaken requirements merely to make tests pass.

Do not introduce website-specific hardcoding as a substitute
for general-purpose extraction improvements.

VALIDATION:

1. Build the solution in Release configuration.

2. Run all tests relevant to the selected milestone.

3. Run the complete automated test suite when practical.

4. Add regression tests for corrected behavior.

5. Verify that previously completed functionality
   continues to work.

6. Verify that existing source files and production
   outputs remain unchanged.

COMPLETION REPORT:

When finished:

1. Summarize what was implemented.

2. List files created or changed.

3. Report build and test results.

4. Identify anything assigned to the selected milestone
   that could not be completed.

5. State whether every acceptance criterion is satisfied.

6. Update docs/Implementation-Status-v1.1.md accurately.

7. Mark the milestone COMPLETE only when all acceptance
   criteria are satisfied.

8. If incomplete, mark it IN PROGRESS or BLOCKED and
   explain what remains.

9. Identify the next milestone, but do not begin it.

STOP after the selected milestone.

Do not begin another milestone.