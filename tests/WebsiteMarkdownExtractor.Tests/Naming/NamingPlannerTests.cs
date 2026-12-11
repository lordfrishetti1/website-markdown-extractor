using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using WebsiteMarkdownExtractor.Naming;
using Xunit;

namespace WebsiteMarkdownExtractor.Tests.Naming;

public class NamingPlannerTests
{
    private readonly CollisionDetector _detector = new();
    private readonly FilenameSanitizer _sanitizer = new();
    private readonly CollisionResolver _resolver;
    private readonly NamingPlanner _planner;

    public NamingPlannerTests()
    {
        _resolver = new CollisionResolver(_detector, _sanitizer);
        _planner = new NamingPlanner(_detector, _resolver);
    }

    // ============================================================================
    // Test: Basic Naming (No Collisions)
    // ============================================================================

    [Fact]
    public void CreateNamingPlan_NoCollisions_AssignsCleanTitles()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "about.html",
                Title = "About Us",
                SanitizedBaseName = "About Us",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "contact.html",
                Title = "Contact",
                SanitizedBaseName = "Contact",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            }
        };

        // Act
        var plan = _planner.CreateNamingPlan("example.com", entries);

        // Assert
        Assert.True(plan.IsValid);
        Assert.Empty(plan.CollisionGroups);
        Assert.Equal("About Us", plan.GetEntry("about.html")?.FinalBaseName);
        Assert.Equal("Contact", plan.GetEntry("contact.html")?.FinalBaseName);
    }

    // ============================================================================
    // Test: Case-Insensitive Collision Detection
    // ============================================================================

    [Fact]
    public void DetectCollisions_CaseOnlyDifferences_DetectsCollision()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "intro1.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "intro2.html",
                Title = "introduction",
                SanitizedBaseName = "introduction",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            }
        };

        // Act
        var collisions = _detector.DetectCollisions(entries);

        // Assert
        Assert.Single(collisions);
        Assert.Equal(2, collisions[0].Entries.Count);
    }

    // ============================================================================
    // Test: Unicode Normalization Collisions
    // ============================================================================

    [Fact]
    public void DetectCollisions_UnicodeNormalization_DetectsCollision()
    {
        // Arrange
        // café (NFC: c + a + f + e + ́) vs café (NFD: c + a + f + e + combining acute)
        var nfc = "café"; // NFC form
        var nfd = "café"; // Could be NFD form (we'll normalize both)
        
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "page1.html",
                Title = "Café",
                SanitizedBaseName = nfc,
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "page2.html",
                Title = "Café",
                SanitizedBaseName = nfd,
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            }
        };

        // Act
        var collisions = _detector.DetectCollisions(entries);

        // Assert
        // This should detect as collision if both normalize to same form
        if (nfc.Normalize(NormalizationForm.FormC) == nfd.Normalize(NormalizationForm.FormC))
        {
            Assert.Single(collisions);
        }
    }

    // ============================================================================
    // Test: Identical Titles Collision
    // ============================================================================

    [Fact]
    public void DetectCollisions_IdenticalTitles_DetectsCollision()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "articles/introduction.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string> { "articles" }.AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "sermons/introduction.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string> { "sermons" }.AsReadOnly()
            }
        };

        // Act
        var collisions = _detector.DetectCollisions(entries);

        // Assert
        Assert.Single(collisions);
        Assert.Equal(2, collisions[0].Entries.Count);
        Assert.Contains("identical sanitized filenames", collisions[0].Reason);
    }

    // ============================================================================
    // Test: Collision Resolution with Meaningful Paths
    // ============================================================================

    [Fact]
    public void ResolveCollisionGroup_UseMeaningfulPaths_ResolvesWithDisambiguation()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "articles/introduction.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string> { "articles" }.AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "sermons/introduction.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string> { "sermons" }.AsReadOnly()
            }
        };

        var group = new CollisionGroup
        {
            GroupId = "collision_0",
            Entries = entries.AsReadOnly(),
            SharedFileName = "introduction",
            IsNewCollision = true,
            Reason = "identical titles"
        };

        // Act
        _resolver.ResolveCollisionGroup(group);

        // Assert
        Assert.NotNull(entries[0].FinalBaseName);
        Assert.NotNull(entries[1].FinalBaseName);
        Assert.NotEqual(entries[0].FinalBaseName, entries[1].FinalBaseName);
        // At least one should have the meaningful path component
        var hasArticles = entries.Any(e => e.FinalBaseName?.Contains("articles", StringComparison.OrdinalIgnoreCase) == true);
        var hasSermons = entries.Any(e => e.FinalBaseName?.Contains("sermons", StringComparison.OrdinalIgnoreCase) == true);
        Assert.True(hasArticles || hasSermons, "At least one entry should have its meaningful path component in the name");
    }

    // ============================================================================
    // Test: Established Name Stability
    // ============================================================================

    [Fact]
    public void CreateNamingPlan_WithEstablishedNames_PreservesNames()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "articles/introduction.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string>().AsReadOnly(),
                HasEstablishedName = true,
                EstablishedBaseName = "Introduction - Articles"
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "sermons/introduction.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            }
        };

        // Act
        var plan = _planner.CreateNamingPlan("example.com", entries);

        // Assert
        Assert.True(plan.IsValid);
        var article = plan.GetEntry("articles/introduction.html");
        var sermon = plan.GetEntry("sermons/introduction.html");
        
        Assert.NotNull(article);
        Assert.NotNull(sermon);
        Assert.Equal("Introduction - Articles", article.FinalBaseName);
        // Sermon should get a different name
        Assert.NotNull(sermon.FinalBaseName);
        Assert.NotEqual("Introduction", sermon.FinalBaseName);
    }

    // ============================================================================
    // Test: Deterministic Suffix Fallback
    // ============================================================================

    [Fact]
    public void ComputeDeterministicSuffix_SameIdentity_ReturnsSameSuffix()
    {
        // Arrange
        const string site = "example.com";
        const string html = "page.html";

        // Act
        var suffix1 = _detector.ComputeDeterministicSuffix(site, html);
        var suffix2 = _detector.ComputeDeterministicSuffix(site, html);

        // Assert
        Assert.Equal(suffix1, suffix2);
        Assert.NotEmpty(suffix1);
        // Should be hex (8 chars from 4 bytes)
        Assert.Matches("^[0-9a-f]{8}$", suffix1);
    }

    [Fact]
    public void ComputeDeterministicSuffix_DifferentIdentity_ReturnsDifferentSuffix()
    {
        // Arrange
        const string site = "example.com";

        // Act
        var suffix1 = _detector.ComputeDeterministicSuffix(site, "page1.html");
        var suffix2 = _detector.ComputeDeterministicSuffix(site, "page2.html");

        // Assert
        Assert.NotEqual(suffix1, suffix2);
    }

    // ============================================================================
    // Test: Meaningful Path Component Extraction
    // ============================================================================

    [Fact]
    public void ExtractMeaningfulPathComponents_ComplexPath_ExtractsCorrectComponents()
    {
        // Arrange
        const string path = "archive/1998/articles/introduction.html";

        // Act
        var components = _detector.ExtractMeaningfulPathComponents(path);

        // Assert
        Assert.NotEmpty(components);
        // Should include "1998", "articles", "introduction" but exclude "archive"
        var componentTexts = components.Select(c => c.Component).ToList();
        Assert.Contains("1998", componentTexts);
        Assert.Contains("articles", componentTexts);
        Assert.Contains("introduction", componentTexts);
    }

    [Fact]
    public void ExtractMeaningfulPathComponents_FilteredGenericTerms_ExcludesCommonDirs()
    {
        // Arrange
        const string path = "archive/assets/static/page.html";

        // Act
        var components = _detector.ExtractMeaningfulPathComponents(path);

        // Assert
        var componentTexts = components.Select(c => c.Component).ToList();
        // "assets" and "static" are generic, so shouldn't be included
        // "archive" is also generic
        // Should only have "page"
        Assert.DoesNotContain("assets", componentTexts);
        Assert.DoesNotContain("static", componentTexts);
    }

    // ============================================================================
    // Test: Multiple Collisions
    // ============================================================================

    [Fact]
    public void DetectCollisions_MultipleCollisionGroups_DetectsAll()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "intro1.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "intro2.html",
                Title = "Introduction",
                SanitizedBaseName = "Introduction",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "about1.html",
                Title = "About",
                SanitizedBaseName = "About",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            },
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "about2.html",
                Title = "About",
                SanitizedBaseName = "About",
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            }
        };

        // Act
        var collisions = _detector.DetectCollisions(entries);

        // Assert
        Assert.Equal(2, collisions.Count);
    }

    // ============================================================================
    // Test: Empty Title Handling
    // ============================================================================

    [Fact]
    public void CreateNamingPlan_EmptyTitle_UsesDefault()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "example.com",
                SourceHtml = "page.html",
                Title = "",
                SanitizedBaseName = "document",  // FilenameSanitizer's default
                MeaningfulPathComponents = new List<string>().AsReadOnly()
            }
        };

        // Act
        var plan = _planner.CreateNamingPlan("example.com", entries);

        // Assert
        Assert.True(plan.IsValid);
        Assert.Equal("document", plan.AllEntries[0].FinalBaseName);
    }

    // ============================================================================
    // Test: Deterministic Ordering
    // ============================================================================

    [Fact]
    public void CreateNamingPlan_DifferentInputOrder_ProducesSamePlan()
    {
        // Arrange
        var entries1 = new List<PageNamingEntry>
        {
            CreateEntry("example.com", "z-page.html", "About"),
            CreateEntry("example.com", "a-page.html", "About")
        };

        var entries2 = new List<PageNamingEntry>
        {
            CreateEntry("example.com", "a-page.html", "About"),
            CreateEntry("example.com", "z-page.html", "About")
        };

        // Act
        var plan1 = _planner.CreateNamingPlan("example.com", entries1);
        var plan2 = _planner.CreateNamingPlan("example.com", entries2);

        // Assert
        // The order should be the same regardless of input order
        var aPage1 = plan1.GetEntry("a-page.html");
        var aPage2 = plan2.GetEntry("a-page.html");
        
        var zPage1 = plan1.GetEntry("z-page.html");
        var zPage2 = plan2.GetEntry("z-page.html");

        Assert.Equal(aPage1?.FinalBaseName, aPage2?.FinalBaseName);
        Assert.Equal(zPage1?.FinalBaseName, zPage2?.FinalBaseName);
    }

    // ============================================================================
    // Test: Plan Validation
    // ============================================================================

    [Fact]
    public void CreateNamingPlan_ValidPlan_PassesValidation()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            CreateEntry("example.com", "page1.html", "Page One"),
            CreateEntry("example.com", "page2.html", "Page Two")
        };

        // Act
        var plan = _planner.CreateNamingPlan("example.com", entries);

        // Assert
        Assert.True(plan.IsValid);
        Assert.Empty(plan.ValidationErrors);
    }

    // ============================================================================
    // Test: Real-World Scenario - Blog Archive
    // ============================================================================

    [Fact]
    public void CreateNamingPlan_BlogArchive_HandlesProperly()
    {
        // Arrange
        var entries = new List<PageNamingEntry>
        {
            new()
            {
                SourceSite = "blog.example.com",
                SourceHtml = "2020/01/introduction.html",
                Title = "An Introduction",
                SanitizedBaseName = "An Introduction",
                MeaningfulPathComponents = new List<string> { "2020", "01" }.AsReadOnly()
            },
            new()
            {
                SourceSite = "blog.example.com",
                SourceHtml = "2021/01/introduction.html",
                Title = "An Introduction",
                SanitizedBaseName = "An Introduction",
                MeaningfulPathComponents = new List<string> { "2021", "01" }.AsReadOnly()
            }
        };

        // Act
        var plan = _planner.CreateNamingPlan("blog.example.com", entries);

        // Assert
        Assert.True(plan.IsValid);
        Assert.Single(plan.CollisionGroups);
        
        var entry2020 = plan.GetEntry("2020/01/introduction.html");
        var entry2021 = plan.GetEntry("2021/01/introduction.html");
        
        Assert.NotNull(entry2020);
        Assert.NotNull(entry2021);
        Assert.NotEqual(entry2020.FinalBaseName, entry2021.FinalBaseName);
        // Both should have different names (at least one should include year)
        var has2020 = entry2020.FinalBaseName?.Contains("2020") == true;
        var has2021 = entry2021.FinalBaseName?.Contains("2021") == true;
        // At least one should disambiguate with year
        Assert.True(has2020 || has2021);
    }

    // ============================================================================
    // Helper Methods
    // ============================================================================

    private static PageNamingEntry CreateEntry(string site, string sourceHtml, string title)
    {
        return new()
        {
            SourceSite = site,
            SourceHtml = sourceHtml,
            Title = title,
            SanitizedBaseName = title,
            MeaningfulPathComponents = new List<string>().AsReadOnly()
        };
    }
}
