using CuriosityGenerator;

namespace Generator.Tests;

public class HelperTests
{
    [Theory]
    [InlineData("ActionClass", "Action Class")]
    [InlineData("ClinicalConcept", "Clinical Concept")]
    [InlineData("Medicine", "Medicine")]
    [InlineData("HTTPClient", "HTTP Client")]
    public void SplitPascalCase_SplitsCorrectly(string input, string expected)
    {
        Assert.Equal(expected, CuriosityGenerator.Generator.SplitPascalCase(input));
    }

    [Theory]
    [InlineData("ActionClass", "action-class")]
    [InlineData("ClinicalConcept", "clinical-concept")]
    [InlineData("Medicine", "medicine")]
    public void ToKebabCase_ConvertsCorrectly(string input, string expected)
    {
        Assert.Equal(expected, CuriosityGenerator.Generator.ToKebabCase(input));
    }

    [Theory]
    [InlineData("Medicine", "Medicines")]
    [InlineData("Class", "Classes")]
    [InlineData("Category", "Categories")]
    [InlineData("Box", "Boxes")]
    [InlineData("Key", "Keys")]
    public void Pluralise_PluralisesCorrectly(string input, string expected)
    {
        Assert.Equal(expected, CuriosityGenerator.Generator.Pluralise(input));
    }

    [Theory]
    [InlineData("My Project", "MyProject")]
    [InlineData("hello-world", "HelloWorld")]
    [InlineData("one.two.three", "OneTwoThree")]
    public void ToIdentifier_ConvertsCorrectly(string input, string expected)
    {
        Assert.Equal(expected, CuriosityGenerator.Generator.ToIdentifier(input));
    }
}

public class GeneratePreviewTests
{
    private static NodeConfig MakeNode(bool? generatePreview = null) => new NodeConfig
    {
        Name = "TestNode",
        KeyField = "Id",
        Properties = [new PropertyConfig { Name = "Name", Type = "string" }],
        GeneratePreview = generatePreview,
    };

    [Fact]
    public void Default_GeneratePreview_IsTrue_WhenOmitted()
    {
        var node = MakeNode(generatePreview: null);
        Assert.True(CuriosityGenerator.Generator.GetGeneratePreview(node));
    }

    [Fact]
    public void GeneratePreview_True_RendersFullPreview()
    {
        var node = MakeNode(generatePreview: true);
        var edges = new List<EdgeConfig>();
        var allNodes = new List<NodeConfig> { node };

        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", node, 0, edges, allNodes);

        Assert.Contains("CreateView(node, state)", output);
        // PreviewAsync should return body with CreateView
        Assert.Contains("CardContent(Header(this, node), CreateView(node, state))", output);
    }

    [Fact]
    public void GeneratePreview_False_RendersNullBody()
    {
        var node = MakeNode(generatePreview: false);
        var edges = new List<EdgeConfig>();
        var allNodes = new List<NodeConfig> { node };

        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", node, 0, edges, allNodes);

        // PreviewAsync should return null body
        Assert.Contains("CardContent(Header(this, node), null)", output);
    }

    [Fact]
    public void BackwardCompat_NoGeneratePreview_BehavesLikeTrue()
    {
        var node = MakeNode(generatePreview: null);
        var edges = new List<EdgeConfig>();
        var allNodes = new List<NodeConfig> { node };

        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", node, 0, edges, allNodes);

        Assert.Contains("CardContent(Header(this, node), CreateView(node, state))", output);
    }
}

public class RendererGenerationTests
{
    [Fact]
    public void Renderer_HasOverviewAndGraphTabs()
    {
        var node = new NodeConfig
        {
            Name = "Widget",
            KeyField = "Id",
            Properties = [new PropertyConfig { Name = "Title", Type = "string" }],
        };
        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", node, 0, [], [node]);

        Assert.Contains("PivotTitle(\"Overview\")", output);
        Assert.Contains("PivotTitle(\"Graph\")", output);
        Assert.Contains("RenderOverview", output);
        Assert.Contains("RenderGraph", output);
    }

    [Fact]
    public void Renderer_GeneratesEdgeTabs()
    {
        var widget = new NodeConfig { Name = "Widget", KeyField = "Id", Properties = [new PropertyConfig { Name = "Name", Type = "string" }] };
        var part   = new NodeConfig { Name = "Part",   KeyField = "Id", Properties = [new PropertyConfig { Name = "Name", Type = "string" }] };
        var edge   = new EdgeConfig { FromNode = "Widget", ToNode = "Part", Name = "HasPart", HasMany = true };

        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", widget, 0, [edge], [widget, part]);

        Assert.Contains("PivotTitle(\"Has Part\")", output);
        Assert.Contains("RenderHasPart", output);
        Assert.Contains("E.HasPart", output);
        Assert.Contains("N.Part.Type", output);
    }

    [Fact]
    public void Renderer_UsesCustomColorAndIcon()
    {
        var node = new NodeConfig
        {
            Name = "Widget",
            KeyField = "Id",
            Properties = [new PropertyConfig { Name = "Name", Type = "string" }],
            Color = "#ff0000",
            Icon = "Star",
        };
        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", node, 0, [], [node]);

        Assert.Contains("\"#ff0000\"", output);
        Assert.Contains("UIcons.Star", output);
    }

    [Fact]
    public void Renderer_UsesDefaultColorFromPalette()
    {
        var node = new NodeConfig
        {
            Name = "Widget",
            KeyField = "Id",
            Properties = [new PropertyConfig { Name = "Name", Type = "string" }],
        };
        var output = CuriosityGenerator.Generator.FrontEndRenderer("Test", node, 0, [], [node]);

        Assert.Contains("\"#2d7dd2\"", output); // First color in palette
        Assert.Contains("UIcons.Document", output); // Default icon
    }
}

public class FrontEndSchemaTests
{
    [Fact]
    public void FrontEndSchema_IncludesEdgeConstants()
    {
        var edges = new List<EdgeConfig>
        {
            new() { Name = "HasPart", FromNode = "Widget", ToNode = "Part" },
            new() { Name = "IsPartOf", FromNode = "Part", ToNode = "Widget" },
        };

        var output = CuriosityGenerator.Generator.FrontEndSchema("Test", edges);

        Assert.Contains("public static class E", output);
        Assert.Contains("HasPart", output);
        Assert.Contains("IsPartOf", output);
    }

    [Fact]
    public void FrontEndSchema_NoEdges_SkipsEClass()
    {
        var output = CuriosityGenerator.Generator.FrontEndSchema("Test", []);

        Assert.DoesNotContain("class E", output);
    }
}

public class ListViewTests
{
    [Fact]
    public void ListView_GeneratesCorrectRouteAndType()
    {
        var node = new NodeConfig
        {
            Name = "ActionClass",
            KeyField = "Id",
            Properties = [new PropertyConfig { Name = "Name", Type = "string" }],
        };

        var output = CuriosityGenerator.Generator.FrontEndListView("Test", node, 0);

        Assert.Contains("ActionClassesView", output);
        Assert.Contains("#/action-classes", output);
        Assert.Contains("N.ActionClass.Type", output);
        Assert.Contains("\"Action Classes\"", output);
    }
}

public class AppGenerationTests
{
    [Fact]
    public void App_RegistersRoutesForAllNodes()
    {
        var nodes = new List<NodeConfig>
        {
            new() { Name = "Medicine", KeyField = "Id", Properties = [] },
            new() { Name = "ActionClass", KeyField = "Id", Properties = [] },
        };

        var output = CuriosityGenerator.Generator.App("Test", "MyWorkspace", nodes);

        Assert.Contains("Router.Register(\"#/medicines\"", output);
        Assert.Contains("Router.Register(\"#/action-classes\"", output);
        Assert.Contains("MedicinesView", output);
        Assert.Contains("ActionClassesView", output);
    }

    [Fact]
    public void App_GeneratesSidebar_OnlyForSidebarNodes()
    {
        var nodes = new List<NodeConfig>
        {
            new() { Name = "Medicine", KeyField = "Id", Properties = [], Sidebar = true, Icon = "Pills" },
            new() { Name = "ActionClass", KeyField = "Id", Properties = [], Sidebar = false },
        };

        var output = CuriosityGenerator.Generator.App("Test", "MyWorkspace", nodes);

        Assert.Contains("SidebarButton", output);
        Assert.Contains("UIcons.Pills", output);
        Assert.Contains("Medicines", output);
        Assert.DoesNotContain("action-class", output.Split("SidebarButton").Last());
    }

    [Fact]
    public void App_NoSidebar_WhenNoSidebarNodes()
    {
        var nodes = new List<NodeConfig>
        {
            new() { Name = "Medicine", KeyField = "Id", Properties = [] },
        };

        var output = CuriosityGenerator.Generator.App("Test", "MyWorkspace", nodes);

        Assert.DoesNotContain("SidebarButton", output);
    }
}
