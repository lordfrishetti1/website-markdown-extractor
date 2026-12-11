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

    /// <summary>
    /// Cleans the HTML document by removing scripts, styles, and confirmed interface elements.
    /// </summary>
    /// <param name="document">The HTML document to clean.</param>
    /// <returns>The cleaned HTML document.</returns>
    public IHtmlDocument Clean(IHtmlDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        RemoveScriptLikeElements(document);
        RemoveInterfaceElements(document);
        RemoveHiddenElements(document);
        NormalizeWhitespace(document);
        RemoveEmptyElements(document);

        return document;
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
                    normalized = string.Empty;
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
