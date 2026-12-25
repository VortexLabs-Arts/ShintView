using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.Tests.Rules;

public sealed class DesignTests
{
    private static readonly WidgetDesign Page = new WidgetDesign()
        .Add(Catalogue.Create(PieceValue.Processor, PieceLook.ThinBar))!
        .Add(Catalogue.Create(PieceValue.Memory, PieceLook.Ring))!
        .Add(Catalogue.Create(PieceValue.Clock, PieceLook.Time))!;

    public static TheoryData<PieceValue, PieceLook> Pieces =>
    [
        .. from value in Enum.GetValues<PieceValue>()
           from look in Catalogue.LooksOf(value)
           select new TheoryDataRow<PieceValue, PieceLook>(value, look),
    ];

    [Fact]
    public void TheCatalogueHasTheChoiceThatWasAsked()
    {
        Assert.All(
            [PieceValue.Processor, PieceValue.Memory, PieceValue.Graphics, PieceValue.Disk], value => Assert.True(Catalogue.LooksOf(value).Count >= 8));
        Assert.All(
            [PieceValue.Network, PieceValue.Clock, PieceValue.Program], value => Assert.InRange(Catalogue.LooksOf(value).Count, 3, 4));
        Assert.Equal(5, Catalogue.LooksOf(PieceValue.Decoration).Count);
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void EveryPieceArrivesValidAndGoesAnywhere(PieceValue value, PieceLook look)
    {
        var piece = Catalogue.Create(value, look);
        Assert.Equal(piece, piece.Fit());
        Assert.True(new WidgetDesign().Add(piece)!.IsValid);
        foreach (var other in Enum.GetValues<PieceValue>())
        {
            Assert.True(new WidgetDesign().Add(piece.With(other))!.IsValid);
        }

        foreach (var other in Catalogue.LooksOf(value))
        {
            Assert.True(new WidgetDesign().Add(piece.With(other))!.IsValid);
        }
    }

    [Theory]
    [InlineData(-9)]
    [InlineData(0)]
    [InlineData(999)]
    public void ASizeAlwaysStaysInsideItsLimits(int size)
    {
        foreach (var piece in Page.Pieces)
        {
            var changed = Page.Replace(piece with { Columns = size, Rows = size })!;
            Assert.True(changed.IsValid);
            var columns = Catalogue.ColumnsOf(piece);
            Assert.InRange(changed.Find(piece.Id)!.Columns, columns.Minimum, columns.Maximum);
        }
    }

    [Fact]
    public void AMovedPiecePushesTheOthersInsteadOfCoveringThem()
    {
        foreach (var piece in Page.Pieces)
        {
            for (var row = -4; row < 24; row += 2)
            {
                for (var column = -4; column < 20; column += 2)
                {
                    var placement = Page.Move(piece, column, row);
                    Assert.NotNull(placement);
                    Assert.True(placement.Design.IsValid);
                    Assert.Equal(3, placement.Design.Pieces.Count);
                }
            }
        }
    }

    [Fact]
    public void TwoPiecesOfTheSameSizeTradePlaces()
    {
        var design = new WidgetDesign()
            .Add(Catalogue.Create(PieceValue.Processor, PieceLook.ThinBar))!
            .Add(Catalogue.Create(PieceValue.Memory, PieceLook.ThinBar))!;
        var (top, bottom) = (design.Pieces[0], design.Pieces[1]);
        var moved = design.Move(top, bottom.Column, bottom.Row)!.Design;
        Assert.Equal((bottom.Row, top.Row), (moved.Pieces[0].Row, moved.Pieces[1].Row));
    }

    [Fact]
    public void TheWidgetFollowsItsPieces()
    {
        var alone = Page.Remove(1).Remove(2);
        Assert.True(alone.IsValid);
        Assert.Equal((alone.Pieces[0].Columns, alone.Pieces[0].Rows), (alone.Columns, alone.Rows));
    }

    [Fact]
    public void TidyingLeavesNoOverlapAndLosesNothing()
    {
        var messy = Page.Move(Page.Pieces[0], 14, 12)!.Design;
        var tidy = messy.Tidy();
        Assert.True(tidy.IsValid);
        Assert.Equal(messy.Pieces.Select(piece => piece.Id), tidy.Pieces.Select(piece => piece.Id));
        Assert.True(tidy.Columns * tidy.Rows <= messy.Columns * messy.Rows);
        Assert.True(tidy.LooksLike(tidy.Tidy()));
    }

    [Fact]
    public void ThirtyPiecesIsTheLimit()
    {
        var full = Page;
        while (full.Add(Catalogue.Create(PieceValue.Decoration, PieceLook.Icon)) is { } more)
        {
            full = more;
        }

        Assert.Equal(WidgetDesign.MaximumPieces, full.Pieces.Count);
        Assert.True(full.IsValid);
        Assert.False((full with { Pieces = [.. full.Pieces, full.Pieces[0] with { Id = 99, Row = full.Rows }] }).IsValid);
    }

    [Fact]
    public void ABrokenWidgetIsNeverAccepted()
    {
        var piece = Page.Pieces[0];
        WidgetPiece[] broken =
        [
            piece with { Columns = 1 },
            piece with { Rows = 40 },
            piece with { Column = -1 },
            piece with { Look = PieceLook.Dial },
            piece with { Text = new string('m', 80) },
            piece with { Letters = "red" },
            piece with { Column = Page.Pieces[1].Column, Row = Page.Pieces[1].Row },
        ];
        Assert.All(broken, one => Assert.False((Page with { Pieces = [one, .. Page.Pieces.Skip(1)] }).IsValid));
    }

    [Fact]
    public void LevelsStayInOrder()
    {
        var limits = LevelLimits.Usual.With(AlertLevel.Watch, 99).With(AlertLevel.Critical, 1).With(AlertLevel.High, 50);
        Assert.True(limits.Watch < limits.High && limits.High < limits.Critical);
        Assert.Equal(AlertLevel.Critical, limits.LevelOf(limits.Critical));
        Assert.Equal(AlertLevel.Calm, limits.LevelOf(limits.Watch - 0.1));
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
            Design = Page with
            {
                States = new WidgetStates { High = "#ABCDEF", Limits = new LevelLimits(20, 40, 60) },
                Pieces = [.. Page.Pieces.Select(piece => piece with { Drawing = "#445566", Font = "Arial" })],
            },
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
