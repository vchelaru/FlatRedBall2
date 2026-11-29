using System.IO;
using System.Linq;
using AnimationEditor.Core.Tokens;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class DesignTokenFileTests
{
    private static DesignTokenFile Parse(string json) => DesignTokenFile.Parse(json, @"C:\proj\Boss.tokens.json");

    [Fact]
    public void Parse_NestedGroups_FlattensToDottedPathsWithInheritedType()
    {
        var file = Parse("""
            {
              "Shubby": {
                "$type": "number",
                "Eye": {
                  "SpreadRight": { "$value": 24, "$description": "Star offset" },
                  "SpreadLeft": { "$value": -24 }
                }
              }
            }
            """);

        file.NumberTokens.Select(t => t.Path).ShouldBe(["Shubby.Eye.SpreadRight", "Shubby.Eye.SpreadLeft"]);
        var right = file.NumberTokens[0];
        right.Value.ShouldBe(24);
        right.Description.ShouldBe("Star offset");
    }

    [Fact]
    public void Resolve_AliasChain_FollowsToTheValue()
    {
        var file = Parse("""
            {
              "Base": { "$type": "number", "$value": 8 },
              "Mid": { "$value": "{Base}" },
              "Top": { "$value": "{Mid}" }
            }
            """);

        var resolved = file.Resolve("Top");

        resolved.Error.ShouldBeNull();
        resolved.Number.ShouldBe(8);
        // The type comes from the alias target, since neither Top nor Mid declares one.
        resolved.Type.ShouldBe("number");
    }

    [Fact]
    public void Resolve_CircularAlias_ReportsCircularAlias()
    {
        var file = Parse("""
            { "$type": "number", "A": { "$value": "{B}" }, "B": { "$value": "{A}" } }
            """);

        file.Resolve("A").Error!.Kind.ShouldBe(TokenErrorKind.CircularAlias);
        file.NumberTokens.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_AliasToMissingToken_ReportsMissingToken()
    {
        var file = Parse("""
            { "$type": "number", "A": { "$value": "{Nope.Gone}" } }
            """);

        var error = file.Resolve("A").Error!;

        error.Kind.ShouldBe(TokenErrorKind.MissingToken);
        error.Message.ShouldContain("Nope.Gone");
    }

    [Fact]
    public void Resolve_UnknownPath_ReportsMissingToken()
    {
        var file = Parse("""{ "A": { "$type": "number", "$value": 1 } }""");

        file.Resolve("B").Error!.Kind.ShouldBe(TokenErrorKind.MissingToken);
    }

    [Fact]
    public void Resolve_ColorToken_ReadButNotANumber()
    {
        var file = Parse("""
            { "Red": { "$type": "color", "$value": { "colorSpace": "srgb", "components": [1, 0, 0] } } }
            """);

        file.Tokens.Single().Path.ShouldBe("Red");
        file.Resolve("Red").Error!.Kind.ShouldBe(TokenErrorKind.NotANumber);
        file.NumberTokens.ShouldBeEmpty();
    }

    [Fact]
    public void Parse_ExtensionsAndUnknownMembers_AreIgnored()
    {
        var file = Parse("""
            {
              "$extensions": { "com.example": { "x": 1 } },
              "$schema": "https://example.com/schema.json",
              "Size": { "$type": "number", "$value": 3, "$extensions": { "a": "b" }, "$deprecated": true }
            }
            """);

        file.NumberTokens.Single().Value.ShouldBe(3);
    }

    [Fact]
    public void Parse_RootToken_IsAddressedWithDollarRoot()
    {
        var file = Parse("""
            { "Spacing": { "$type": "number", "$root": { "$value": 4 }, "Large": { "$value": 16 } } }
            """);

        file.Resolve("Spacing.$root").Number.ShouldBe(4);
        file.Resolve("Spacing.Large").Number.ShouldBe(16);
    }

    [Fact]
    public void Resolve_JsonPointerRef_FollowsToTheValue()
    {
        var file = Parse("""
            { "$type": "number", "Base": { "$value": 5 }, "Copy": { "$value": { "$ref": "#/Base/$value" } } }
            """);

        file.Resolve("Copy").Number.ShouldBe(5);
    }

    [Fact]
    public void Parse_Extends_InheritsTokensAndLocalOverrides()
    {
        var file = Parse("""
            {
              "$type": "number",
              "Small": { "Pad": { "$value": 2 }, "Gap": { "$value": 1 } },
              "Large": { "$extends": "{Small}", "Pad": { "$value": 8 } }
            }
            """);

        file.Resolve("Large.Pad").Number.ShouldBe(8);
        file.Resolve("Large.Gap").Number.ShouldBe(1);
    }

    [Fact]
    public void Parse_TokenWithChildren_IsInvalid()
    {
        var file = Parse("""
            { "A": { "$type": "number", "$value": 1, "B": { "$value": 2 } } }
            """);

        file.Resolve("A").Error!.Kind.ShouldBe(TokenErrorKind.InvalidToken);
    }

    [Fact]
    public void Parse_NotJson_ThrowsInvalidData()
    {
        Should.Throw<InvalidDataException>(() => Parse("{ not json"));
    }
}
