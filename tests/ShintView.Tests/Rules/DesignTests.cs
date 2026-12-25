using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.Tests.Rules;

public sealed class DesignTests
{
    private static readonly Snapping Free = new(0, 1);

    private static readonly WidgetDesign Page = new WidgetDesign { Width = 200, Height = 100 }
        .Add(new WidgetBlock { Kind = BlockKind.Bar, Area = new BlockArea(20, 20, 80, 8) })
        .Add(new WidgetBlock { Kind = BlockKind.Words, Text = "Salut", Area = new BlockArea(20, 60, 60, 20) });

    [Theory]
    [InlineData(-500, -500, 0, 0)]
    [InlineData(500, 500, 120, 92)]
    public void ABlockNeverLeavesTheWidget(double x, double y, double left, double top)
    {
        var moved = Page.Move(Page.Blocks[0], x, y, Free).Design;
        Assert.Equal(new BlockArea(left, top, 80, 8), moved.Blocks[0].Area);
        Assert.True(moved.IsValid);
    }

    [Theory]
    [InlineData(false, false, -900, -900)]
    [InlineData(true, true, 900, 900)]
    [InlineData(false, false, 900, 900)]
    [InlineData(true, true, -900, -900)]
    public void AStretchedBlockStaysInsideAndCanStillBeCaught(bool fromLeft, bool fromTop, double x, double y)
    {
        var words = Page.Blocks[1];
        var stretched = Page.Stretch(words, fromLeft, fromTop, x, y, Free).Design;
        Assert.True(stretched.IsValid);
        Assert.InRange(stretched.Blocks[1].Area.Width, words.MinimumSide, Page.Width);
        Assert.InRange(stretched.Blocks[1].Area.Height, words.MinimumSide, Page.Height);
    }

    [Fact]
    public void ATinyBlockIsCaughtAroundItsEdges()
    {
        Assert.Equal(1, Page.At(50, 32, 28)?.Id);
        Assert.Null(Page.At(50, 45, 28));
    }

    [Fact]
    public void EdgesAlignWithTheOtherBlocksAndShowAGuide()
    {
        var (design, guides) = Page.Move(Page.Blocks[1], 23, 60, new Snapping(4, 4));
        Assert.Equal(20, design.Blocks[1].Area.X);
        Assert.Contains(new Guide(IsVertical: true, 20), guides);
    }

    [Fact]
    public void ASmallerWidgetKeepsItsBlocksInside()
    {
        var small = Page.Resize(1, 1);
        Assert.Equal((WidgetDesign.MinimumWidth, WidgetDesign.MinimumHeight), (small.Width, small.Height));
        Assert.True(small.IsValid);
    }

    [Fact]
    public void ThirtyBlocksIsTheLimit()
    {
        var full = Enumerable.Range(0, 40).Aggregate(Page, (design, _) => design.Add(new WidgetBlock { Area = new BlockArea(0, 0, 20, 20) }));
        Assert.Equal(WidgetDesign.MaximumBlocks, full.Blocks.Count);
        Assert.True(full.IsValid);
        Assert.False((full with { Blocks = [.. full.Blocks, full.Blocks[0] with { Id = 99 }] }).IsValid);
    }

    [Fact]
    public void LayersMoveAndShapesArriveBehind()
    {
        var design = Page.Add(new WidgetBlock { Kind = BlockKind.Shape, Area = new BlockArea(0, 0, 200, 100) });
        Assert.Equal([3, 1, 2], design.Blocks.Select(block => block.Id));
        Assert.Equal([1, 2, 3], design.Reorder(3, 9).Blocks.Select(block => block.Id));
    }

    [Fact]
    public void AnExportedWidgetComesBackIdentical()
    {
        var style = new WidgetStyle
        {
            Model = WidgetModel.Created,
            Background = "#112233",
            Rounding = 14,
            Opacity = 0.8,
            Design = Page.Add(new WidgetBlock
            {
                Kind = BlockKind.Ring,
                Measure = Measure.Disk,
                FollowsState = true,
                Opacity = 0.4,
                Color = "#ABCDEF",
                Area = new BlockArea(120, 10, 64, 64),
            }),
        };
        var copy = DesignFile.Read(DesignFile.Write(style));
        Assert.NotNull(copy);
        Assert.True(style.LooksLike(copy));
        Assert.Equal(DesignFile.Write(style), DesignFile.Write(copy));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"version\":99,\"widget\":{}}")]
    [InlineData("{\"version\":1,\"widget\":{\"model\":\"normal\"}}")]
    [InlineData("{\"version\":1,\"widget\":{\"model\":\"created\",\"script\":\"calc.exe\"}}")]
    public void AnythingElseIsRefused(string text) => Assert.Null(DesignFile.Read(text));
}
