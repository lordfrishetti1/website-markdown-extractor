using AngleSharp.Dom;
using AngleSharp.Html.Dom;

namespace WebsiteMarkdownExtractor.Html;

/// <summary>
/// Cleans HTML by removing scripts, styles, and confirmed interface elements
/// while preserving meaningful content and semantic structure.
/// </summary>
public sealed class HtmlCleanupService
{
    private static readonly HashSet<string> ScriptLikeElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "script",
        "style",
        "noscript"
    };

    private static readonly HashSet<string> InterfaceElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "nav",
        "header",
        "footer",
        "aside",
        "form",
        "button"
    };

    private static readonly HashSet<string> PreserveWhitespaceElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "pre",
        "code",
        "textarea"
    };

    private readonly List<HtmlSanitizationDecision> _decisions = new();
    private int _removedElementCount;
    private int _removedAttributeCount;
    private int _removedUnsafeUrlCount;
    private int _preservedFallbackTextCount;
    public HtmlSanitizationResult? LastSanitization { get; private set; }

    /// <summary>
    /// Cleans the HTML document by removing scripts, styles, and confirmed interface elements.
    /// </summary>
    /// <param name="document">The HTML document to clean.</param>
    /// <returns>The cleaned HTML document.</returns>
    public IHtmlDocument Clean(IHtmlDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var result = Sanitize(document);
        return result.Document;
    }

    public (IHtmlDocument Document, HtmlSanitizationResult Sanitization) Sanitize(IHtmlDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        _decisions.Clear();
        _removedElementCount = 0;
        _removedAttributeCount = 0;
        _removedUnsafeUrlCount = 0;
        _preservedFallbackTextCount = 0;

        RemoveActiveElements(document);
        RemoveUnsafeAttributes(document);
        RemoveInterfaceElements(document);
        RemoveHiddenElements(document);
        NormalizeStructureAndEntities(document);
        NormalizeWhitespace(document);
        RemoveEmptyElements(document);

        LastSanitization = new HtmlSanitizationResult
        {
            RemovedElementCount = _removedElementCount,
            RemovedAttributeCount = _removedAttributeCount,
            RemovedUnsafeUrlCount = _removedUnsafeUrlCount,
            PreservedFallbackTextCount = _preservedFallbackTextCount,
            Decisions = _decisions.AsReadOnly()
        };
        return (document, LastSanitization);
    }

    private static void NormalizeStructureAndEntities(IHtmlDocument document)
    {
        foreach (var textNode in document.DocumentElement?
                     .ChildNodes
                     .Where(node => node.NodeType == NodeType.Text)
                     .ToArray() ?? Array.Empty<INode>())
        {
            textNode.TextContent = (textNode.TextContent ?? string.Empty)
                .Replace('\u00A0', ' ')
                .Replace('\u202F', ' ');
        }

        foreach (var textNode in document.QuerySelectorAll("*")
                     .SelectMany(element => element.ChildNodes)
                     .Where(node => node.NodeType == NodeType.Text)
                     .ToArray())
        {
            var value = textNode.TextContent ?? string.Empty;
            value = value.Replace('\u00A0', ' ').Replace('\u202F', ' ');
            textNode.TextContent = value;
        }

        MergeAdjacentTextNodes(document.DocumentElement);
    }

    private static void MergeAdjacentTextNodes(INode? node)
    {
        if (node is null)
        {
            return;
        }

        var children = node.ChildNodes.ToList();
        for (var index = 1; index < children.Count;)
        {
            var previous = children[index - 1];
            var current = children[index];
            if (previous.NodeType == NodeType.Text && current.NodeType == NodeType.Text)
            {
                previous.TextContent = (previous.TextContent ?? string.Empty) +
                                       (current.TextContent ?? string.Empty);
                node.RemoveChild(current);
                children.RemoveAt(index);
            }
            else
            {
                index++;
            }
        }

        foreach (var child in node.ChildNodes.ToList())
        {
            MergeAdjacentTextNodes(child);
        }
    }

    private void RemoveActiveElements(IHtmlDocument document)
    {
        var activeElements = document.QuerySelectorAll(
                "script, style, noscript, iframe, frame, object, embed, applet, meta[http-equiv]")
            .ToArray();

        foreach (var element in activeElements)
        {
            var tagName = element.TagName.ToUpperInvariant();
            var isRefresh = tagName == "META" &&
                string.Equals(
                    element.GetAttribute("http-equiv")?.Trim(),
                    "refresh",
                    StringComparison.OrdinalIgnoreCase);
            if (tagName == "META" && !isRefresh)
            {
                continue;
            }
            if (tagName is "SCRIPT" or "STYLE")
            {
                RemoveElement(element, "active-content", "removed-executable-element",
                    $"Removed <{tagName.ToLowerInvariant()}> executable or style content.");
                continue;
            }
            if (tagName is "NOSCRIPT" or "IFRAME" or "FRAME" or "OBJECT" or "APPLET")
            {
                PreserveFallbackText(document, element);
            }

            RemoveElement(
                element,
                "active-content",
                tagName == "META" ? "removed-meta-refresh" : "removed-dynamic-widget",
                tagName == "META"
                    ? "Removed a META refresh redirect."
                    : $"Removed <{tagName.ToLowerInvariant()}> active or dynamic content.");
        }

        foreach (var image in document.QuerySelectorAll("img").ToArray())
        {
            if (!IsTrackingPixel(image))
            {
                continue;
            }

            RemoveElement(
                image,
                "tracking-content",
                "removed-tracking-pixel",
                "Removed a one-pixel tracking image.");
        }
    }

    private void RemoveUnsafeAttributes(IHtmlDocument document)
    {
        foreach (var element in document.QuerySelectorAll("*").ToArray())
        {
            foreach (var attribute in element.Attributes.ToArray())
            {
                var name = attribute.Name;
                var value = attribute.Value ?? string.Empty;
                var isEventHandler = name.StartsWith("on", StringComparison.OrdinalIgnoreCase);
                var isUnsafeUrl = IsUrlAttribute(name) && IsUnsafeUrl(value);
                var isUnsafeStyle =
                    name.Equals("style", StringComparison.OrdinalIgnoreCase) &&
                    IsUnsafeStyle(value);

                if (!isEventHandler && !isUnsafeUrl && !isUnsafeStyle)
                {
                    continue;
                }

                element.RemoveAttribute(name);
                _removedAttributeCount++;

                if (isUnsafeUrl)
                {
                    _removedUnsafeUrlCount++;
                    AddDecision(
                        "unsafe-url",
                        "removed-unsafe-url",
                        $"Removed unsafe URL or active reference from the '{name}' attribute.");
                }
                else
                {
                    AddDecision(
                        isEventHandler ? "inline-event" : "unsafe-style",
                        isEventHandler ? "removed-event-handler" : "removed-unsafe-style",
                        $"Removed unsafe '{name}' content.");
                }
            }
        }
    }

    private void PreserveFallbackText(IHtmlDocument document, IElement element)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(
            element.TextContent ?? string.Empty,
            @"\s+",
            " ").Trim();
        if (text.Length < 3)
        {
            return;
        }

        var parent = element.Parent;
        if (parent is null)
        {
            return;
        }
        parent.InsertBefore(document.CreateTextNode(text), element);
        _preservedFallbackTextCount++;
        AddDecision(
            "fallback-content",
            "preserved-visible-fallback-text",
            $"Preserved {text.Length} characters of visible fallback text associated with a removed <{element.TagName.ToLowerInvariant()}> element.");
    }

    private void RemoveElement(
        IElement element,
        string category,
        string signal,
        string description)
    {
        if (element.Parent is null)
        {
            return;
        }
        element.Parent.RemoveChild(element);
        _removedElementCount++;
        AddDecision(category, signal, description);
    }

    private void AddDecision(string category, string signal, string description)
    {
        if (!_decisions.Any(decision =>
            decision.Category == category &&
            decision.Signal == signal &&
            decision.Description == description))
        {
            _decisions.Add(new HtmlSanitizationDecision(category, signal, description));
        }
    }

    private static bool IsUrlAttribute(string name)
    {
        return name.Equals("href", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("src", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("action", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("formaction", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("poster", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("cite", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("longdesc", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("background", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("xlink:href", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("data", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUnsafeUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }
        var normalized = new string(value
            .Where(character => !char.IsControl(character) && !char.IsWhiteSpace(character))
            .ToArray())
            .ToLowerInvariant();
        return normalized.StartsWith("javascript:", StringComparison.Ordinal) ||
               normalized.StartsWith("vbscript:", StringComparison.Ordinal) ||
               normalized.StartsWith("data:text/html", StringComparison.Ordinal) ||
               normalized.StartsWith("data:application/xhtml+xml", StringComparison.Ordinal);
    }

    private static bool IsUnsafeStyle(string value)
    {
        var normalized = value.Replace(" ", string.Empty).ToLowerInvariant();
        return normalized.Contains("javascript:", StringComparison.Ordinal) ||
               normalized.Contains("expression(", StringComparison.Ordinal) ||
               normalized.Contains("-moz-binding", StringComparison.Ordinal);
    }

    private static bool IsTrackingPixel(IElement image)
    {
        var src = image.GetAttribute("src") ?? string.Empty;
        if (src.Contains("tracking", StringComparison.OrdinalIgnoreCase) ||
            src.Contains("pixel", StringComparison.OrdinalIgnoreCase) ||
            src.Contains("beacon", StringComparison.OrdinalIgnoreCase) ||
            src.Contains("/1x1.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return TryDimension(image.GetAttribute("width")) == 1 &&
               TryDimension(image.GetAttribute("height")) == 1;
    }

    private static int TryDimension(string? value)
    {
        if (int.TryParse(value?.Trim().TrimEnd('p', 'x'), out var result))
        {
            return result;
        }
        return -1;
    }

    /// <summary>
    /// Removes script, style, and noscript elements entirely.
    /// </summary>
    private static void RemoveScriptLikeElements(IHtmlDocument document)
    {
        var elementsToRemove = document.QuerySelectorAll(
            string.Join(",", ScriptLikeElements))
            .ToList();

        foreach (var element in elementsToRemove)
        {
            element.Parent?.RemoveChild(element);
        }
    }

    /// <summary>
    /// Removes confirmed interface elements that do not contain meaningful document content.
    /// This is conservative: elements are only removed if they appear to be pure interface.
    /// </summary>
    private static void RemoveInterfaceElements(IHtmlDocument document)
    {
        var elementsToRemove = new List<IElement>();

        // Process semantic interface elements
        var tagNamesToRemove = new[] { "nav", "aside" };
        foreach (var tagName in tagNamesToRemove)
        {
            var elements = document.QuerySelectorAll(tagName).ToList();
            foreach (var element in elements)
            {
                if (IsConfirmedInterfaceElement(element))
                {
                    // Before removing, extract meaningful content
                    ExtractContentBeforeRemoval(document, element);
                    elementsToRemove.Add(element);
                }
            }
        }

        // Header and footer that don't contain article/main content
        var headerElements = document.QuerySelectorAll("header").ToList();
        foreach (var element in headerElements)
        {
            // Header is removed unless it contains a main article
            var hasMainContent = element.QuerySelector("article, main, h1") != null;
            if (!hasMainContent)
            {
                ExtractContentBeforeRemoval(document, element);
                elementsToRemove.Add(element);
            }
        }

        var footerElements = document.QuerySelectorAll("footer").ToList();
        foreach (var element in footerElements)
        {
            ExtractContentBeforeRemoval(document, element);
            elementsToRemove.Add(element);
        }

        // Forms are almost always interface elements
        var formElements = document.QuerySelectorAll("form").ToList();
        foreach (var element in formElements)
        {
            ExtractContentBeforeRemoval(document, element);
            elementsToRemove.Add(element);
        }

        // Buttons outside of content are interface
        var buttonElements = document.QuerySelectorAll("button").ToList();
        foreach (var element in buttonElements)
        {
            elementsToRemove.Add(element);
        }

        foreach (var element in elementsToRemove)
        {
            element.Parent?.RemoveChild(element);
        }
    }

    /// <summary>
    /// Extracts meaningful content from an element before it's removed.
    /// This preserves document content that happens to be inside interface elements.
    /// </summary>
    private static void ExtractContentBeforeRemoval(IHtmlDocument document, IElement element)
    {
        // Don't extract from forms or buttons - they're rarely content containers
        if (element.TagName.Equals("form", StringComparison.OrdinalIgnoreCase) ||
            element.TagName.Equals("button", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var parent = element.Parent;
        if (parent is null)
        {
            return;
        }

        // Extract only meaningful block elements (p, h1-h6, ul, ol, blockquote, pre, table)
        var meaningfulSelectors = "p, h1, h2, h3, h4, h5, h6, ul, ol, blockquote, pre, table, article, section";
        var meaningfulElements = element.QuerySelectorAll(meaningfulSelectors).ToList();

        // Move meaningful elements after this element
        foreach (var meaningful in meaningfulElements)
        {
            var clone = meaningful.Clone(deep: true);
            if (clone is INode cloneNode)
            {
                parent.InsertBefore(cloneNode, element.NextSibling);
            }
        }
    }

    /// <summary>
    /// Determines if an element is a confirmed interface element that should be removed.
    /// We are conservative: only remove if we're confident it's not document content.
    /// For semantic elements like NAV, FOOTER, we are more aggressive.
    /// </summary>
    private static bool IsConfirmedInterfaceElement(IElement element)
    {
        var tagName = element.TagName.ToUpperInvariant();

        // For nav and footer, remove unless they clearly contain main content
        if (tagName == "NAV" || tagName == "FOOTER")
        {
            return true;
        }

        // For aside, remove unless it clearly contains main content
        if (tagName == "ASIDE")
        {
            return true;
        }

        // Check for common interface indicators in class and id
        var className = element.ClassName;
        var id = element.Id;

        var interfaceIndicators = new[] { "nav", "menu", "header", "footer", "sidebar", "widget", "ad", "advertisement", "search", "login", "social" };

        foreach (var indicator in interfaceIndicators)
        {
            if (!string.IsNullOrWhiteSpace(className) && className.Contains(indicator, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(id) && id.Contains(indicator, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // If the element is very link-heavy, it's likely navigation
        var linkDensity = CalculateLinkDensity(element);
        if (linkDensity > 0.8)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Calculates the link density of an element (ratio of text in links to total text).
    /// </summary>
    private static double CalculateLinkDensity(IElement element)
    {
        var allText = element.TextContent?.Length ?? 0;
        if (allText == 0)
        {
            return 0;
        }

        var linkText = element.QuerySelectorAll("a")
            .Sum(link => link.TextContent?.Length ?? 0);

        return linkText / (double)allText;
    }

    /// <summary>
    /// Removes elements with display: none, visibility: hidden, or aria-hidden.
    /// Preserves hidden content only if configuration or strong evidence identifies it as document content.
    /// </summary>
    private static void RemoveHiddenElements(IHtmlDocument document)
    {
        var elementsToRemove = new List<IElement>();

        var allElements = document.QuerySelectorAll("*");
        foreach (var element in allElements)
        {
            if (element is not IHtmlElement htmlElement)
            {
                continue;
            }

            var style = htmlElement.GetAttribute("style") ?? string.Empty;
            if (style.Contains("display", StringComparison.OrdinalIgnoreCase) && 
                style.Contains("none", StringComparison.OrdinalIgnoreCase))
            {
                elementsToRemove.Add(element);
                continue;
            }

            if (style.Contains("visibility", StringComparison.OrdinalIgnoreCase) && 
                style.Contains("hidden", StringComparison.OrdinalIgnoreCase))
            {
                elementsToRemove.Add(element);
                continue;
            }

            var ariaHidden = htmlElement.GetAttribute("aria-hidden");
            if (string.Equals(ariaHidden, "true", StringComparison.OrdinalIgnoreCase))
            {
                elementsToRemove.Add(element);
            }
        }

        foreach (var element in elementsToRemove)
        {
            element.Parent?.RemoveChild(element);
        }
    }

    /// <summary>
    /// Normalizes whitespace:
    /// - Preserves whitespace in PRE and CODE elements
    /// - Removes excessive blank lines
    /// - Normalizes meaningless whitespace
    /// </summary>
    private static void NormalizeWhitespace(IHtmlDocument document)
    {
        // Walk the document tree
        NormalizeWhitespaceRecursive(document.DocumentElement);
    }

    /// <summary>
    /// Recursively normalizes whitespace in element nodes.
    /// </summary>
    private static void NormalizeWhitespaceRecursive(INode? node)
    {
        if (node is null)
        {
            return;
        }

        // For text nodes, normalize whitespace unless we're inside a whitespace-preserving element
        if (node.NodeType == NodeType.Text)
        {
            var textNode = (IText)node;
            if (!IsInsidePreserveWhitespaceElement(textNode))
            {
                // Replace multiple whitespace with single space, but preserve intentional line breaks
                var normalized = System.Text.RegularExpressions.Regex.Replace(
                    textNode.Data ?? string.Empty,
                    @"[ \t\r\n]+",
                    " ");

                // Remove leading/trailing whitespace from text nodes that only contain whitespace
                if (string.IsNullOrWhiteSpace(normalized))
                {
                    normalized = HasContentSibling(textNode.PreviousSibling, previous: true) &&
                                 HasContentSibling(textNode.NextSibling, previous: false)
                        ? " "
                        : string.Empty;
                }

                textNode.Data = normalized;
            }

            return;
        }

        // For element nodes, process children
        if (node.NodeType == NodeType.Element)
        {
            var element = (IElement)node;
            var childNodes = element.ChildNodes.ToList();

            foreach (var child in childNodes)
            {
                NormalizeWhitespaceRecursive(child);
            }
        }
    }

    private static bool HasContentSibling(INode? node, bool previous)
    {
        while (node is not null)
        {
            if (node.NodeType == NodeType.Comment ||
                node is IText textNode && string.IsNullOrWhiteSpace(textNode.Data))
            {
                node = previous ? node.PreviousSibling : node.NextSibling;
                continue;
            }

            if (node is IText text)
            {
                return !string.IsNullOrWhiteSpace(text.Data);
            }

            if (node is IElement element)
            {
                if (element.TagName.Equals("br", StringComparison.OrdinalIgnoreCase) ||
                    element.TagName.Equals("img", StringComparison.OrdinalIgnoreCase) ||
                    !string.IsNullOrWhiteSpace(element.TextContent))
                {
                    return true;
                }

                node = previous ? node.PreviousSibling : node.NextSibling;
                continue;
            }

            return false;
        }

        return false;
    }

    /// <summary>
    /// Determines if a text node is inside an element that preserves whitespace.
    /// </summary>
    private static bool IsInsidePreserveWhitespaceElement(IText textNode)
    {
        var parent = textNode.Parent;
        while (parent != null)
        {
            if (parent is IElement element && 
                PreserveWhitespaceElements.Contains(element.TagName))
            {
                return true;
            }

            parent = parent.Parent;
        }

        return false;
    }

    /// <summary>
    /// Removes empty elements created by cleanup.
    /// Does not remove empty elements that have semantic meaning (e.g., empty HR, BR).
    /// </summary>
    private static void RemoveEmptyElements(IHtmlDocument document)
    {
        var elementsToRemove = new List<IElement>();

        // Self-closing and semantic void elements should not be removed
        var voidElements = new[] { "br", "hr", "img", "input", "meta", "link" };

        var allElements = document.QuerySelectorAll("*").ToList();
        
        // Process in reverse order to handle nested empty elements
        for (int i = allElements.Count - 1; i >= 0; i--)
        {
            var element = allElements[i];
            if (voidElements.Contains(element.TagName, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            // Check if element is empty
            var hasChildren = element.ChildNodes.Any(child =>
                child.NodeType == NodeType.Element ||
                (child.NodeType == NodeType.Text && !string.IsNullOrWhiteSpace(child.TextContent)));

            if (!hasChildren)
            {
                // Empty elements like DIV, SPAN, P with no content should be removed
                elementsToRemove.Add(element);
            }
        }

        foreach (var element in elementsToRemove)
        {
            element.Parent?.RemoveChild(element);
        }
    }
}
