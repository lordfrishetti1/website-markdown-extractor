using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Html;

public sealed class QuestionnaireContentReconstructionResult
{
    internal IElement SourceTable { get; }
    internal IReadOnlyList<QuestionnaireContentBlock> Blocks { get; }

    public int QuestionCount { get; }
    public int ChoiceCount { get; }
    public string Markdown { get; }

    internal QuestionnaireContentReconstructionResult(
        IElement sourceTable,
        IReadOnlyList<QuestionnaireContentBlock> blocks,
        int questionCount,
        int choiceCount)
    {
        SourceTable = sourceTable;
        Blocks = blocks;
        QuestionCount = questionCount;
        ChoiceCount = choiceCount;
        Markdown = BuildMarkdown(blocks);
    }

    private static string BuildMarkdown(IReadOnlyList<QuestionnaireContentBlock> blocks)
    {
        var lines = new List<string>();
        var hasCurrentQuestion = false;
        foreach (var block in blocks)
        {
            if (block.Kind == QuestionnaireContentBlockKind.Choice && hasCurrentQuestion)
            {
                var choice = string.IsNullOrWhiteSpace(block.Marker)
                    ? block.Text
                    : $"{block.Marker}. {block.Text}";
                lines.Add($"- {choice}");
                continue;
            }

            if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[^1]))
            {
                lines.Add(string.Empty);
            }

            lines.Add(block.Text);
            hasCurrentQuestion = block.Kind == QuestionnaireContentBlockKind.Question;
        }

        return string.Join("\n", lines).Trim();
    }
}

internal enum QuestionnaireContentBlockKind
{
    Paragraph,
    Question,
    Choice
}

internal sealed record QuestionnaireContentBlock(
    QuestionnaireContentBlockKind Kind,
    string Text,
    string? Marker = null);

public sealed class QuestionnaireContentReconstructionService
{
    private static readonly Regex NumberedQuestionPattern = new(
        @"^\s*(?:(?:\d{1,3}[.)]?)|(?:question|q)\s*\d{1,3}[.:)]?)\s+\S",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex ChoiceMarkerPattern = new(
        @"^[A-Z0-9]{1,3}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly string[] NonContentSelectors =
    {
        "script", "style", "noscript", "template", "iframe", "object", "embed",
        "input", "textarea", "select", "button"
    };

    public QuestionnaireContentReconstructionResult? Reconstruct(IHtmlDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var candidates = document.QuerySelectorAll("table")
            .Select(table => TryReconstructTable(table))
            .Where(result => result is not null)
            .Cast<QuestionnaireContentReconstructionResult>()
            .OrderByDescending(result => result.QuestionCount)
            .ThenByDescending(result => result.ChoiceCount)
            .ToArray();

        if (candidates.Length == 0 ||
            candidates.Length > 1 &&
            candidates[0].QuestionCount == candidates[1].QuestionCount &&
            candidates[0].ChoiceCount == candidates[1].ChoiceCount)
        {
            return null;
        }

        return candidates[0];
    }

    public bool ReplaceQuestionnaireTable(
        IHtmlDocument document,
        QuestionnaireContentReconstructionResult reconstruction)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(reconstruction);

        var table = reconstruction.SourceTable;
        var parent = table.Parent;
        if (parent is null || !ReferenceEquals(table.Owner, document))
        {
            return false;
        }

        var replacement = document.CreateElement("div");
        replacement.ClassName = "questionnaire-content";
        IElement? currentQuestion = null;
        IElement? currentChoices = null;
        foreach (var block in reconstruction.Blocks)
        {
            if (block.Kind == QuestionnaireContentBlockKind.Choice && currentQuestion is not null)
            {
                if (currentChoices is null)
                {
                    currentChoices = document.CreateElement("ul");
                    currentQuestion.AppendChild(currentChoices);
                }

                var item = document.CreateElement("li");
                item.TextContent = string.IsNullOrWhiteSpace(block.Marker)
                    ? block.Text
                    : $"{block.Marker}. {block.Text}";
                currentChoices.AppendChild(item);
                continue;
            }

            var paragraph = document.CreateElement("p");
            paragraph.TextContent = block.Text;
            replacement.AppendChild(paragraph);
            currentQuestion = block.Kind == QuestionnaireContentBlockKind.Question
                ? paragraph
                : null;
            currentChoices = null;
        }

        parent.ReplaceChild(replacement, table);
        UnwrapQuestionnaireForms(replacement);
        return true;
    }

    private static QuestionnaireContentReconstructionResult? TryReconstructTable(IElement table)
    {
        var rows = table.QuerySelectorAll("tr")
            .Where(row => ReferenceEquals(row.Closest("table"), table))
            .Select(AnalyzeRow)
            .ToArray();
        if (rows.Length == 0)
        {
            return null;
        }

        var blocks = new List<QuestionnaireContentBlock>();
        var questionChoiceCounts = new List<int>();
        var currentQuestionIndex = -1;
        foreach (var row in rows)
        {
            if (row.IsQuestion)
            {
                blocks.Add(new QuestionnaireContentBlock(
                    QuestionnaireContentBlockKind.Question,
                    row.Text));
                questionChoiceCounts.Add(0);
                currentQuestionIndex = questionChoiceCounts.Count - 1;
            }
            else if (row.IsChoice)
            {
                if (currentQuestionIndex >= 0)
                {
                    blocks.Add(new QuestionnaireContentBlock(
                        QuestionnaireContentBlockKind.Choice,
                        row.ChoiceText,
                        row.Marker));
                    questionChoiceCounts[currentQuestionIndex]++;
                }
                else if (!string.IsNullOrWhiteSpace(row.ChoiceText))
                {
                    blocks.Add(new QuestionnaireContentBlock(
                        QuestionnaireContentBlockKind.Paragraph,
                        row.ChoiceText));
                }
            }
            else if (!string.IsNullOrWhiteSpace(row.Text))
            {
                blocks.Add(new QuestionnaireContentBlock(
                    QuestionnaireContentBlockKind.Paragraph,
                    row.Text));
                currentQuestionIndex = -1;
            }
        }

        var questionCount = questionChoiceCounts.Count(count => count > 0);
        var choiceCount = questionChoiceCounts.Sum();
        if (questionCount < 2 || choiceCount < 2)
        {
            return null;
        }

        return new QuestionnaireContentReconstructionResult(
            table,
            blocks,
            questionCount,
            choiceCount);
    }

    private static QuestionnaireRow AnalyzeRow(IElement row)
    {
        var text = ExtractStaticText(row);
        var radioOrCheckbox = row.QuerySelectorAll("input")
            .Any(input => IsInputType(input, "radio") || IsInputType(input, "checkbox"));
        var selectOptions = row.QuerySelectorAll("select option")
            .Select(option => NormalizeText(option.TextContent))
            .Where(value => value.Length > 0)
            .ToArray();
        var choiceButton = row.QuerySelectorAll("input[type='button']")
            .Select(input => NormalizeText(input.GetAttribute("value")))
            .FirstOrDefault(value => value.Length > 0 && !IsActionLabel(value));
        var buttonText = row.QuerySelectorAll("button")
            .Where(button => string.Equals(
                button.GetAttribute("type"),
                "button",
                StringComparison.OrdinalIgnoreCase))
            .Select(button => NormalizeText(button.TextContent))
            .FirstOrDefault(value => value.Length > 0 && !IsActionLabel(value));
        var marker = row.QuerySelectorAll("input[type='button']")
            .Select(input => NormalizeText(input.GetAttribute("value")))
            .FirstOrDefault(value => ChoiceMarkerPattern.IsMatch(value));
        var hasChoiceControl = radioOrCheckbox ||
                               selectOptions.Length > 0 ||
                               choiceButton is not null ||
                               buttonText is not null;
        var isQuestion = !hasChoiceControl &&
                         (NumberedQuestionPattern.IsMatch(text) || text.Contains('?'));

        var choiceText = text;
        if (choiceText.Length == 0)
        {
            choiceText = GetAssociatedLabelText(row);
        }

        if (choiceText.Length == 0 && selectOptions.Length > 0)
        {
            choiceText = string.Join(" / ", selectOptions);
        }

        if (choiceText.Length == 0 && choiceButton is not null &&
            !ChoiceMarkerPattern.IsMatch(choiceButton))
        {
            choiceText = choiceButton;
        }
        else if (choiceButton is not null &&
                 !ChoiceMarkerPattern.IsMatch(choiceButton) &&
                 !choiceText.StartsWith(choiceButton, StringComparison.OrdinalIgnoreCase))
        {
            choiceText = $"{choiceButton} {choiceText}".Trim();
        }

        if (choiceText.Length == 0 && buttonText is not null)
        {
            choiceText = buttonText;
        }

        if (choiceText.Length == 0)
        {
            choiceText = row.QuerySelectorAll("input")
                .Where(input => IsInputType(input, "radio") || IsInputType(input, "checkbox"))
                .Select(input => NormalizeText(input.GetAttribute("value")))
                .FirstOrDefault(value => value.Length > 0) ?? "";
        }

        return new QuestionnaireRow(
            text,
            choiceText,
            marker,
            isQuestion,
            hasChoiceControl && choiceText.Length > 0);
    }

    private static string ExtractStaticText(IElement row)
    {
        var clone = (IElement)row.Clone(deep: true);
        foreach (var element in clone.QuerySelectorAll(string.Join(",", NonContentSelectors)).ToArray())
        {
            element.Parent?.RemoveChild(element);
        }

        foreach (var element in clone.QuerySelectorAll("*").ToArray())
        {
            foreach (var attribute in element.Attributes
                         .Where(attribute => attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                         .ToArray())
            {
                element.RemoveAttribute(attribute.Name);
            }
        }

        return NormalizeText(clone.TextContent);
    }

    private static string GetAssociatedLabelText(IElement row)
    {
        var labels = row.QuerySelectorAll("label")
            .Select(label => ExtractStaticText(label))
            .Where(value => value.Length > 0)
            .ToArray();
        return string.Join(" ", labels).Trim();
    }

    private static bool IsInputType(IElement input, string type) =>
        string.Equals(input.GetAttribute("type"), type, StringComparison.OrdinalIgnoreCase);

    private static bool IsActionLabel(string value)
    {
        var normalized = value.Trim();
        return new[]
        {
            "submit", "reset", "check", "send", "save", "continue", "next", "previous",
            "back", "home", "print", "clear", "start", "finish"
        }.Any(action => normalized.Equals(action, StringComparison.OrdinalIgnoreCase) ||
                        normalized.StartsWith(action + " ", StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeText(string? value) =>
        Regex.Replace(value ?? "", @"\s+", " ", RegexOptions.CultureInvariant).Trim();

    private static void UnwrapQuestionnaireForms(IElement replacement)
    {
        for (var form = replacement.ParentElement?.Closest("form");
             form is not null;
             form = replacement.ParentElement?.Closest("form"))
        {
            var formParent = form.Parent;
            if (formParent is null)
            {
                return;
            }

            foreach (var control in form.QuerySelectorAll("input, textarea, select, button").ToArray())
            {
                control.Parent?.RemoveChild(control);
            }

            foreach (var child in form.ChildNodes.ToArray())
            {
                formParent.InsertBefore(child, form);
            }

            formParent.RemoveChild(form);
        }
    }

    private sealed record QuestionnaireRow(
        string Text,
        string ChoiceText,
        string? Marker,
        bool IsQuestion,
        bool IsChoice);
}
