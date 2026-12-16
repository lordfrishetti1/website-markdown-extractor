let state;
let items = [];
let index = -1;
let dirty = false;
let previewMode = "rendered";
let current;

const $ = selector => document.querySelector(selector);
const judgmentFields = [
    "contentSelection",
    "contentCompleteness",
    "boilerplateRemoval",
    "structuralFidelity",
    "tableImageFidelity",
    "metadataAccuracy",
    "pageClassification",
    "overallVerdict"
];
const jsonFieldNames = {
    contentSelection: "content_selection",
    contentCompleteness: "content_completeness",
    boilerplateRemoval: "boilerplate_removal",
    structuralFidelity: "structural_fidelity",
    tableImageFidelity: "table_image_fidelity",
    metadataAccuracy: "metadata_accuracy",
    pageClassification: "page_classification",
    overallVerdict: "overall_verdict"
};

function choices(name, values) {
    return `<div class="field"><label>${name}</label>${values.map(value =>
        `<label><input type="radio" name="${name}" value="${value}"> ${value}</label>`
    ).join("")}</div>`;
}

function initForm() {
    $("#judgments").innerHTML = [
        choices("contentSelection", ["Pass", "Fail", "Unsure"]),
        choices("contentCompleteness", ["Pass", "Fail", "Unsure"]),
        choices("boilerplateRemoval", ["Pass", "Fail", "Unsure"]),
        choices("structuralFidelity", ["Pass", "Fail", "Unsure"]),
        choices("tableImageFidelity", ["Pass", "Fail", "Unsure", "Not Applicable"]),
        choices("metadataAccuracy", ["Pass", "Fail", "Unsure", "Not Applicable"]),
        `<div class="field"><label>Page classification</label>${[
            "Content", "Navigation/non-content", "Error", "Redirect", "Uncertain"
        ].map(value =>
            `<label><input type="radio" name="pageClassification" value="${value}"> ${value}</label>`
        ).join("")}</div>`,
        `<div class="field"><label>Extractor classification correct</label>
         <label><input type="radio" name="extractorClassificationCorrect" value="true"> Yes</label>
         <label><input type="radio" name="extractorClassificationCorrect" value="false"> No</label></div>`
    ].join("");
    $("#verdict").innerHTML = ["Acceptable", "Unacceptable", "Unsure"].map(value =>
        `<label><input type="radio" name="overallVerdict" value="${value}"> ${value}</label>`
    ).join("");
    document.querySelectorAll("input,textarea").forEach(element =>
        element.addEventListener("change", () => { dirty = true; }));
}

async function loadState() {
    const response = await fetch(`/api/state?filter=${encodeURIComponent($("#filter").value)}`);
    if (!response.ok) {
        $("#meta").textContent = `Could not load review queue (${response.status}).`;
        return;
    }

    state = await response.json();
    items = state.items;
    if (index < 0 && items.length) index = 0;
    updateProgress();
    if (items.length) {
        await loadSample(index);
    } else {
        current = null;
        $("#meta").textContent = "No samples match this view";
    }
}

async function loadSample(sampleIndex) {
    if (dirty && !confirm("Discard unsaved changes?")) return;
    index = sampleIndex;
    const item = items[index];
    if (!item) return;

    const response = await fetch(`/api/sample/${item.stableSampleId}`);
    if (!response.ok) {
        $("#meta").textContent = `Could not load sample (${response.status}).`;
        return;
    }

    current = await response.json();
    render(current);
    dirty = false;
}

function render(data) {
    const row = data.row;
    const sampleNumber = index + 1;
    $("#meta").innerHTML = `<span><b>Sample</b> ${sampleNumber}/${items.length}</span>
        <span><b>Website</b> ${escapeHtml(row.website)}</span>
        <span><b>Source path</b> ${escapeHtml(row.source_path)}</span>
        <span><b>Stratum</b> ${escapeHtml(row.stratum)}</span>
        <span><b>Split</b> ${escapeHtml(row.split)}</span>
        <span><b>Source identity</b> ${escapeHtml(data.preview.sourceStatus)}</span>
        <span><b>Confidence</b> ${row.existing_confidence ?? "heuristic/unavailable"}</span>
        <span><b>Classification</b> ${escapeHtml(data.preview.classificationKind || "Unavailable")}</span>
        <span><b>Disposition</b> ${escapeHtml(data.preview.disposition || "Unavailable")}
            ${escapeHtml(data.preview.dispositionReason || "")}</span>
        <span><b>Preview mode</b> ${data.preview.previewOnly
            ? data.preview.diagnosticOnly
                ? "Diagnostic-only (no accepted output)"
                : "Preview-only (Ready; not written to production)"
            : "Unavailable"}</span>
        <span><b>Completeness</b> ${escapeHtml(data.preview.completenessStatus || "Unavailable")}
            ${data.preview.previewRequiresReview ? "(review required)" : ""}</span>
        <span><b>Saved human review</b> ${escapeHtml(
            data.review?.overall_verdict || (data.review?.skipped ? "Skipped" : "Unreviewed")
        )}</span>`;
    setView(previewMode);
    fill(data.review);
}

function setView(mode) {
    previewMode = mode;
    if (!current) return;

    if (mode === "rendered") {
        $("#left").innerHTML = `<iframe sandbox="" srcdoc="${escapeAttribute(
            renderedDocument(current.preview.sourceHtml)
        )}"></iframe>`;
        $("#right").innerHTML = current.preview.hasAcceptedExtractionPreview
            ? `<iframe sandbox="" title="Rendered Markdown" srcdoc="${escapeAttribute(
                renderedMarkdownDocument(current.preview.renderedMarkdownHtml)
            )}"></iframe>`
            : current.preview.diagnosticPreviewMarkdown
                ? `<div class="diagnostic-preview">
                    <strong>Diagnostic-only questionnaire reconstruction — not accepted output</strong>
                    <iframe sandbox="" title="Diagnostic questionnaire reconstruction" srcdoc="${escapeAttribute(
                        renderedMarkdownDocument(current.preview.renderedDiagnosticPreviewHtml)
                    )}"></iframe>
                   </div>`
                : `<pre>No accepted extraction preview: ${escapeHtml(
                current.preview.dispositionReason || current.preview.disposition || "Disposition unavailable."
            )}</pre>`;
    } else if (mode === "raw") {
        $("#left").innerHTML = `<pre>${escapeHtml(current.preview.rawHtml)}</pre>`;
        $("#right").innerHTML = current.preview.diagnosticPreviewMarkdown
            ? `<pre>Diagnostic-only questionnaire reconstruction — not accepted output\n\n${escapeHtml(
                current.preview.diagnosticPreviewMarkdown
            )}</pre>`
            : `<pre>${escapeHtml(current.preview.rawMarkdown)}</pre>`;
    } else if (mode === "diagnostics") {
        $("#left").innerHTML = `<pre>${escapeHtml((current.preview.diagnosticItems || []).join("\n") ||
            current.preview.diagnostics || "No diagnostics available.")}</pre>`;
        $("#right").innerHTML = `<pre>${escapeHtml((current.preview.lossLedger || []).join("\n") ||
            "No conversion loss ledger available.")}</pre>`;
    } else if (mode === "metadata") {
        $("#left").innerHTML = `<pre>Extracted metadata
Title: ${escapeHtml(current.preview.title || "(none)")}
Title source: ${escapeHtml(current.preview.titleSource || "(none)")}
Author: ${escapeHtml(current.preview.author || "(none)")}
Publication date: ${escapeHtml(current.preview.publicationDate || "(none)")}
Modification date: ${escapeHtml(current.preview.modificationDate || "(none)")}
Original date text: ${escapeHtml(current.preview.originalDateText || "(none)")}
Category: ${escapeHtml(current.preview.category || "(none)")}</pre>`;
        $("#right").innerHTML = `<pre>Title evidence
${escapeHtml((current.preview.titleEvidence || []).join("\n") || "(none)")}

Metadata evidence
${escapeHtml((current.preview.metadataEvidence || []).join("\n") || "(none)")}

Source: ${escapeHtml(current.row.source_path)}
Fingerprint: ${escapeHtml(current.row.source_hash)}
Status: ${escapeHtml(current.preview.sourceStatus)}</pre>`;
    } else {
        $("#left").innerHTML = `<pre>${escapeHtml(current.row.source_path)}</pre>`;
        $("#right").innerHTML = `<pre>Fingerprint: ${escapeHtml(current.row.source_hash)}
Status: ${escapeHtml(current.preview.sourceStatus)}</pre>`;
    }
}

function renderedMarkdownDocument(html) {
    return `<!doctype html><html><head><meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src 'none'; script-src 'none'; style-src 'unsafe-inline'">
        <style>body{font:16px/1.55 Georgia,serif;margin:16px;color:#111}a{color:#0645ad}pre{white-space:pre-wrap}</style>
        </head><body>${html}</body></html>`;
}

function renderedDocument(html) {
    return `<!doctype html><html><head><meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src 'none'; script-src 'none'; style-src 'unsafe-inline'">
        <style>body{font:16px/1.55 Georgia,serif;margin:16px;color:#111}a{color:#0645ad}</style>
        </head><body>${html}</body></html>`;
}

function fill(record) {
    document.querySelectorAll("input[type=radio]").forEach(input => { input.checked = false; });
    $("#notes").value = "";
    if (!record) return;

    for (const field of judgmentFields) {
        const value = record[jsonFieldNames[field]];
        if (value !== null && value !== undefined) {
            const input = document.querySelector(
                `input[name="${field}"][value="${CSS.escape(String(value))}"]`
            );
            if (input) input.checked = true;
        }
    }
    if (record.extractorClassificationCorrect !== null &&
        record.extractorClassificationCorrect !== undefined) {
        const value = String(record.extractor_classification_correct);
        const input = document.querySelector(
            `input[name="extractorClassificationCorrect"][value="${value}"]`
        );
        if (input) input.checked = true;
    }
    $("#notes").value = record.review_notes || "";
}

function buildRecord() {
    if (!current) return null;
    const record = {
        stable_sample_id: current.stableSampleId,
        source_path: current.row.source_path,
        source_fingerprint: current.row.source_hash,
        extraction_confidence: current.row.existing_confidence,
        extraction_disposition: current.row.existing_disposition,
        review_notes: $("#notes").value,
        skipped: false
    };
    for (const field of judgmentFields) {
        record[jsonFieldNames[field]] =
            document.querySelector(`input[name="${field}"]:checked`)?.value || null;
    }
    const classification = document.querySelector(
        'input[name="extractorClassificationCorrect"]:checked'
    );
    record.extractor_classification_correct = classification
        ? classification.value === "true"
        : null;
    return record;
}

async function saveReview(advance) {
    const record = buildRecord();
    if (!record) return false;
    const response = await fetch(`/api/reviews/${record.stable_sample_id}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(record)
    });
    if (!response.ok) {
        const error = await response.json();
        alert(error.error || "Could not save review.");
        return false;
    }

    dirty = false;
    if (advance && index < items.length - 1) {
        await loadSample(index + 1);
    } else {
        await loadState();
    }
    return true;
}

async function skipSample() {
    const record = buildRecord();
    if (!record) return;
    record.skipped = true;
    record.overallVerdict = "Unsure";
    const response = await fetch(`/api/reviews/${record.stable_sample_id}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(record)
    });
    if (response.ok && index < items.length - 1) {
        dirty = false;
        await loadSample(index + 1);
    }
}

function escapeHtml(value) {
    return String(value ?? "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
}

function escapeAttribute(value) {
    return escapeHtml(value).replace(/`/g, "&#96;");
}

function updateProgress() {
    if (!state) return;
    $("#progress").textContent = `Reviewed ${state.progress.reviewed} / ${state.progress.tuningTotal} |
        Remaining ${state.progress.remaining} | Accepted ${state.progress.accepted} |
        Unacceptable ${state.progress.unacceptable} | Unsure ${state.progress.unsure}`;
}

document.querySelectorAll(".tabs button").forEach(button => {
    button.addEventListener("click", () => {
        document.querySelectorAll(".tabs button").forEach(tab => tab.classList.remove("active"));
        button.classList.add("active");
        setView(button.dataset.view);
    });
});
$("#save").addEventListener("click", () => saveReview(false));
$("#saveNext").addEventListener("click", () => saveReview(true));
$("#prev").addEventListener("click", () => { if (index > 0) loadSample(index - 1); });
$("#next").addEventListener("click", () => { if (index < items.length - 1) loadSample(index + 1); });
$("#skip").addEventListener("click", skipSample);
$("#theme").addEventListener("click", () => {
    document.body.dataset.theme = document.body.dataset.theme === "dark" ? "light" : "dark";
});
$("#filter").addEventListener("change", () => {
    index = -1;
    dirty = false;
    loadState();
});
window.addEventListener("beforeunload", event => {
    if (dirty) {
        event.preventDefault();
        event.returnValue = "";
    }
});

initForm();
loadState();
