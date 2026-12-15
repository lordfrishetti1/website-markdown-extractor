using WebsiteMarkdownExtractor.Naming;

namespace WebsiteMarkdownExtractor.Tests.Naming;

public class FilenameSanitizerTests
{
    private readonly FilenameSanitizer _sanitizer = new();

    #region Basic Sanitization Tests

    [Fact]
    public void SanitizeFilename_ValidTitle_ReturnsWithExtension()
    {
        var result = _sanitizer.SanitizeFilename("Hello World");
        
        Assert.Equal("Hello World.md", result);
    }

    [Fact]
    public void SanitizeFilename_ValidTitleCustomExtension_ReturnsWithCustomExtension()
    {
        var result = _sanitizer.SanitizeFilename("My Document", "txt");
        
        Assert.Equal("My Document.txt", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithLeadingDot_AddsExtensionCorrectly()
    {
        var result = _sanitizer.SanitizeFilename("My Document", ".md");
        
        Assert.Equal("My Document.md", result);
    }

    #endregion

    #region Forbidden Characters Tests

    [Fact]
    public void SanitizeFilename_TitleWithColon_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("What Must I Do: Faith");
        
        Assert.Equal("What Must I Do- Faith.md", result);
        Assert.DoesNotContain(":", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithQuestion_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("Is this a question?");
        
        Assert.Equal("Is this a question-.md", result);
        Assert.DoesNotContain("?", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithForwardSlash_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("Part 1 / Part 2");
        
        Assert.Equal("Part 1 - Part 2.md", result);
        Assert.DoesNotContain("/", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithBackslash_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("Path\\to\\file");
        
        Assert.Equal("Path-to-file.md", result);
        Assert.DoesNotContain("\\", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithPipe_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("Option 1 | Option 2");
        
        Assert.Equal("Option 1 - Option 2.md", result);
        Assert.DoesNotContain("|", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithAsterisk_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("Important * Critical");
        
        Assert.Equal("Important - Critical.md", result);
        Assert.DoesNotContain("*", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithQuote_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("He said \"Hello\"");
        
        Assert.Equal("He said -Hello-.md", result);
        Assert.DoesNotContain("\"", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithAngleBrackets_ReplacesWithHyphen()
    {
        var result = _sanitizer.SanitizeFilename("<Start> and <End>");
        
        Assert.Equal("-Start- and -End-.md", result);
        Assert.DoesNotContain("<", result);
        Assert.DoesNotContain(">", result);
    }

    [Fact]
    public void SanitizeFilename_TitleWithMultipleForbiddenChars_ReplacesAllDeterministically()
    {
        var result = _sanitizer.SanitizeFilename("What Must I Do: Faith, Repentance, and Baptism?");
        
        Assert.Equal("What Must I Do- Faith, Repentance, and Baptism-.md", result);
        Assert.DoesNotContain(":", result);
        Assert.DoesNotContain("?", result);
    }

    [Fact]
    public void SanitizeFilename_ConsecutiveForbiddenChars_CollapsesConsecutiveHyphens()
    {
        var result = _sanitizer.SanitizeFilename("Part1::Part2");
        
        // Multiple consecutive forbidden chars should become single hyphen
        Assert.Equal("Part1-Part2.md", result);
    }

    #endregion

    #region Reserved Names Tests

    [Theory]
    [InlineData("CON")]
    [InlineData("PRN")]
    [InlineData("AUX")]
    [InlineData("NUL")]
    public void SanitizeFilename_ReservedName_AppendsDocSuffix(string reserved)
    {
        var result = _sanitizer.SanitizeFilename(reserved);
        
        Assert.Equal($"{reserved}_doc.md", result);
    }

    [Theory]
    [InlineData("COM1")]
    [InlineData("COM5")]
    [InlineData("COM9")]
    public void SanitizeFilename_ReservedComName_AppendsDocSuffix(string reserved)
    {
        var result = _sanitizer.SanitizeFilename(reserved);
        
        Assert.Equal($"{reserved}_doc.md", result);
    }

    [Theory]
    [InlineData("LPT1")]
    [InlineData("LPT5")]
    [InlineData("LPT9")]
    public void SanitizeFilename_ReservedLptName_AppendsDocSuffix(string reserved)
    {
        var result = _sanitizer.SanitizeFilename(reserved);
        
        Assert.Equal($"{reserved}_doc.md", result);
    }

    [Fact]
    public void SanitizeFilename_ReservedNameCaseInsensitive_AppendsDocSuffix()
    {
        var result = _sanitizer.SanitizeFilename("con");
        
        Assert.Equal("con_doc.md", result);
    }

    [Fact]
    public void SanitizeFilename_ReservedNameMixedCase_AppendsDocSuffix()
    {
        var result = _sanitizer.SanitizeFilename("CoN");
        
        Assert.Equal("CoN_doc.md", result);
    }

    [Fact]
    public void SanitizeFilename_ReservedNameWithExtension_DoesNotConfuseExtension()
    {
        var result = _sanitizer.SanitizeFilename("CON", "txt");
        
        Assert.Equal("CON_doc.txt", result);
    }

    #endregion

    #region Trailing Periods and Spaces Tests

    [Fact]
    public void SanitizeFilename_TitleEndingWithPeriod_RemovesPeriod()
    {
        var result = _sanitizer.SanitizeFilename("My Document.");
        
        Assert.Equal("My Document.md", result);
        // Should not have double periods
        Assert.DoesNotContain("..", result);
    }

    [Fact]
    public void SanitizeFilename_TitleEndingWithSpace_RemovesSpace()
    {
        var result = _sanitizer.SanitizeFilename("My Document ");
        
        Assert.Equal("My Document.md", result);
    }

    [Fact]
    public void SanitizeFilename_TitleEndingWithMultiplePeriods_RemovesAll()
    {
        var result = _sanitizer.SanitizeFilename("My Document...");
        
        Assert.Equal("My Document.md", result);
    }

    [Fact]
    public void SanitizeFilename_TitleEndingWithMixedPeriodsAndSpaces_RemovesAll()
    {
        var result = _sanitizer.SanitizeFilename("My Document . . ");
        
        Assert.Equal("My Document.md", result);
    }

    #endregion

    #region Empty and Punctuation-Only Tests

    [Fact]
    public void SanitizeFilename_EmptyTitle_ReturnsDocument()
    {
        var result = _sanitizer.SanitizeFilename("");
        
        Assert.Equal("document.md", result);
    }

    [Fact]
    public void SanitizeFilename_WhitespaceOnlyTitle_ReturnsDocument()
    {
        var result = _sanitizer.SanitizeFilename("   ");
        
        Assert.Equal("document.md", result);
    }

    [Fact]
    public void SanitizeFilename_PunctuationOnlyTitle_ReturnsDocument()
    {
        var result = _sanitizer.SanitizeFilename("!@#$%");
        
        Assert.Equal("document.md", result);
    }

    [Fact]
    public void SanitizeFilename_ForbiddenCharsOnlyTitle_ReturnsDocument()
    {
        var result = _sanitizer.SanitizeFilename(":<>|?*");
        
        Assert.Equal("document.md", result);
    }

    #endregion

    #region Whitespace Normalization Tests

    [Fact]
    public void SanitizeFilename_MultipleConsecutiveSpaces_CollapsesToSingle()
    {
        var result = _sanitizer.SanitizeFilename("My    Document");
        
        Assert.Equal("My Document.md", result);
    }

    [Fact]
    public void SanitizeFilename_MixedWhitespace_NormalizesCorrectly()
    {
        var result = _sanitizer.SanitizeFilename("My\t\n  Document");
        
        Assert.Equal("My Document.md", result);
    }

    [Fact]
    public void SanitizeFilename_LeadingAndTrailingWhitespace_RemovesCorrectly()
    {
        var result = _sanitizer.SanitizeFilename("  My Document  ");
        
        Assert.Equal("My Document.md", result);
    }

    #endregion

    #region Unicode Normalization Tests

    [Fact]
    public void SanitizeFilename_UnicodeCharacters_PreservesInNormalizedForm()
    {
        var result = _sanitizer.SanitizeFilename("Café");
        
        // Should be sanitized to a valid filename without control chars
        Assert.NotEmpty(result);
        Assert.EndsWith(".md", result);
    }

    [Fact]
    public void SanitizeFilename_ControlCharacters_Removes()
    {
        // U+0000 (NULL) and other control characters should be removed
        var result = _sanitizer.SanitizeFilename("My\u0000Document\u0001Test");
        
        Assert.Equal("MyDocumentTest.md", result);
    }

    #endregion

    #region Length Limits Tests

    [Fact]
    public void SanitizeFilename_VeryLongTitle_TruncatesToMaxLength()
    {
        var longTitle = new string('A', 300);
        var result = _sanitizer.SanitizeFilename(longTitle);
        
        // Should be truncated and have .md extension
        Assert.True(result.Length < longTitle.Length);
        Assert.EndsWith(".md", result);
    }

    [Fact]
    public void SanitizeFilename_LongTitleTruncatesAtWordBoundary()
    {
        var longTitle = "This is a very long title that should be truncated at a word boundary " + new string('A', 150);
        var result = _sanitizer.SanitizeFilename(longTitle);
        
        // Should end with .md, not in middle of word
        Assert.EndsWith(".md", result);
        Assert.True(result.Length <= 210); // 200 max + ".md"
    }

    #endregion

    #region Determinism Tests

    [Fact]
    public void SanitizeFilename_SameInput_ProducesSameOutput()
    {
        var input = "What Must I Do: Faith, Repentance, and Baptism?";
        var result1 = _sanitizer.SanitizeFilename(input);
        var result2 = _sanitizer.SanitizeFilename(input);
        
        Assert.Equal(result1, result2);
    }

    [Fact]
    public void SanitizeFilename_MultipleSpecialChars_DeterministicReplacement()
    {
        var input = "Test<Case>With|Multiple?Chars*And:More";
        var result1 = _sanitizer.SanitizeFilename(input);
        var result2 = _sanitizer.SanitizeFilename(input);
        
        Assert.Equal(result1, result2);
        Assert.DoesNotContain("<", result1);
        Assert.DoesNotContain(">", result1);
        Assert.DoesNotContain("|", result1);
        Assert.DoesNotContain("?", result1);
        Assert.DoesNotContain("*", result1);
        Assert.DoesNotContain(":", result1);
    }

    #endregion

    #region IsSafeFilename Validation Tests

    [Fact]
    public void IsSafeFilename_ValidFilename_ReturnsTrue()
    {
        Assert.True(FilenameSanitizer.IsSafeFilename("document.md"));
    }

    [Fact]
    public void IsSafeFilename_FilenameSanitizedByMethod_ReturnsTrue()
    {
        var sanitized = _sanitizer.SanitizeFilename("What Must I Do: Faith?");
        
        Assert.True(FilenameSanitizer.IsSafeFilename(sanitized));
    }

    [Fact]
    public void IsSafeFilename_FilenamWithForbiddenChar_ReturnsFalse()
    {
        Assert.False(FilenameSanitizer.IsSafeFilename("document:file.md"));
    }

    [Fact]
    public void IsSafeFilename_FilenamWithReservedName_ReturnsFalse()
    {
        Assert.False(FilenameSanitizer.IsSafeFilename("CON.md"));
    }

    [Fact]
    public void IsSafeFilename_FilenamWithDoubleExtension_ReturnsFalse()
    {
        // "document..md" is unsafe because it ends with a period
        Assert.False(FilenameSanitizer.IsSafeFilename("document..md"));
    }

    [Fact]
    public void IsSafeFilename_EmptyFilename_ReturnsFalse()
    {
        Assert.False(FilenameSanitizer.IsSafeFilename(""));
    }

    #endregion

    #region Real-World Examples Tests

    [Fact]
    public void SanitizeFilename_RealWorldExample1_SpecificationExample()
    {
        // From specification: "What Must I Do: Faith, Repentance, and Baptism?"
        var result = _sanitizer.SanitizeFilename("What Must I Do: Faith, Repentance, and Baptism?");
        
        // Should be safe and readable
        Assert.True(FilenameSanitizer.IsSafeFilename(result));
        Assert.Contains("What Must I Do", result);
        Assert.Contains("Faith", result);
    }

    [Fact]
    public void SanitizeFilename_RealWorldExample2_MvcIndex()
    {
        var result = _sanitizer.SanitizeFilename("index");
        
        // Even "index" should be safe
        Assert.True(FilenameSanitizer.IsSafeFilename(result));
    }

    [Fact]
    public void SanitizeFilename_RealWorldExample3_UnicodeTitle()
    {
        var result = _sanitizer.SanitizeFilename("Résumé and Café");
        
        Assert.True(FilenameSanitizer.IsSafeFilename(result));
    }

    [Fact]
    public void SanitizeFilename_RealWorldExample4_PathLikeName()
    {
        var result = _sanitizer.SanitizeFilename("C:\\Users\\Name\\Desktop\\File");
        
        Assert.True(FilenameSanitizer.IsSafeFilename(result));
        Assert.DoesNotContain("\\", result);
        Assert.DoesNotContain(":", result);
    }

    #endregion

    [Fact]
    public void SanitizeFilename_TitleAlreadyEndingInMdProducesExactlyOneExtension()
    {
        var result = _sanitizer.SanitizeFilename("HANDLING DEBT - 032700-a.md");

        Assert.EndsWith(".md", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(".md.md", result, StringComparison.OrdinalIgnoreCase);
        Assert.True(FilenameSanitizer.IsSafeFilename(result));
    }

    [Fact]
    public void EnsureMarkdownExtension_NormalizesBaseAndExistingExtension()
    {
        Assert.Equal("Page.md", FilenameSanitizer.EnsureMarkdownExtension("Page"));
        Assert.Equal("Page.md", FilenameSanitizer.EnsureMarkdownExtension("Page.md"));
        Assert.Equal("Page.md", FilenameSanitizer.EnsureMarkdownExtension("Page.MD"));
        Assert.Equal("document.md", FilenameSanitizer.EnsureMarkdownExtension(" "));
    }
}
