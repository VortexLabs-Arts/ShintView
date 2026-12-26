namespace ShintView.Core.Widgets;

public sealed record Placement(WidgetDesign Design, int ShiftRight, int ShiftDown);

public static class PieceEditing
{
    private const int UsualColumns = 16;

    public static WidgetDesign? Add(this WidgetDesign design, WidgetPiece piece)
    {
        if (design.IsFull)
        {
            return null;
        }

        var added = piece.Fit() with { Id = design.Pieces.Select(other => other.Id).DefaultIfEmpty().Max() + 1 };
        var usual = design.Pieces.Count == 0 ? added.Columns : Math.Max(UsualColumns, Math.Max(design.Columns, added.Columns));
        return FreePlace(design, added, usual) ?? FreePlace(design, added, WidgetDesign.MaximumColumns);
    }

    public static WidgetDesign Remove(this WidgetDesign design, int id) =>
        Gather(design, [.. design.Pieces.Where(piece => piece.Id != id)]).Design;

    public static WidgetDesign? Replace(this WidgetDesign design, WidgetPiece piece) => MakeRoom(design, piece.Fit())?.Design;

    public static Placement? Move(this WidgetDesign design, WidgetPiece piece, int column, int row)
    {
        var moved = piece with
        {
            Column = Math.Clamp(column, -piece.Columns, design.Columns),
            Row = Math.Clamp(row, -piece.Rows, design.Rows),
        };
        var covered = design.Pieces.Where(other => other.Id != piece.Id && other.Touches(moved)).ToArray();
        if (covered is [var only])
        {
            var swapped = only with { Column = piece.Column, Row = piece.Row };
            var others = design.Pieces.Where(other => other.Id != piece.Id && other.Id != only.Id);
            if (!swapped.Touches(moved) && !others.Any(swapped.Touches))
            {
                return Finish(design, [.. design.Pieces.Select(other => other.Id == piece.Id ? moved : other.Id == only.Id ? swapped : other)]);
            }
        }

        return MakeRoom(design, moved);
    }

    public static WidgetDesign Tidy(this WidgetDesign design)
    {
        if (design.Pieces.Count == 0)
        {
            return design;
        }

        var pieces = design.Pieces.OrderBy(piece => piece.Row).ThenBy(piece => piece.Column).ToArray();
        var narrowest = pieces.Max(piece => piece.Columns);
        var best = Enumerable.Range(narrowest, WidgetDesign.MaximumColumns - narrowest + 1)
            .Select(columns => Shelve(pieces, columns))
            .Append(Compact(pieces))
            .Where(shelved => shelved.Max(piece => piece.Bottom) <= WidgetDesign.MaximumRows)
            .MinBy(shelved => Clutter(shelved) * (1 + (0.6 * Math.Abs(Math.Log((double)shelved.Max(piece => piece.Right) / design.Columns)))));
        return best is null ? design : Gather(design, [.. design.Pieces.Select(piece => best.First(other => other.Id == piece.Id))]).Design;
    }

    private static List<WidgetPiece> Compact(WidgetPiece[] pieces)
    {
        List<WidgetPiece> placed = [.. pieces];
        for (var hasMoved = true; hasMoved;)
        {
            hasMoved = false;
            for (var index = 0; index < placed.Count; index++)
            {
                hasMoved |= Slide(index, piece => piece with { Row = piece.Row - 1 });
                hasMoved |= Slide(index, piece => piece with { Column = piece.Column - 1 });
            }
        }

        return placed;

        bool Slide(int index, Func<WidgetPiece, WidgetPiece> step)
        {
            var start = placed[index];
            while (step(placed[index]) is { Column: >= 0, Row: >= 0 } next && !placed.Any(other => other.Id != next.Id && other.Touches(next)))
            {
                placed[index] = next;
            }

            return placed[index] != start;
        }
    }

    private static WidgetDesign? FreePlace(WidgetDesign design, WidgetPiece piece, int columns)
    {
        for (var row = 0; row + piece.Rows <= WidgetDesign.MaximumRows; row++)
        {
            for (var column = 0; column + piece.Columns <= columns; column++)
            {
                var placed = piece with { Column = column, Row = row };
                if (!design.Pieces.Any(placed.Touches))
                {
                    return design with { Pieces = [.. design.Pieces, placed] };
                }
            }
        }

        return null;
    }

    private static Placement? MakeRoom(WidgetDesign design, WidgetPiece settled)
    {
        List<WidgetPiece> placed = [settled];
        foreach (var other in design.Pieces.Where(piece => piece.Id != settled.Id).OrderBy(piece => piece.Row).ThenBy(piece => piece.Column))
        {
            var piece = other;
            while (placed.FirstOrDefault(piece.Touches) is { } obstacle)
            {
                var across = (obstacle.Right - piece.Column) * Catalogue.CellWidth;
                var under = (obstacle.Bottom - piece.Row) * Catalogue.CellHeight;
                piece = across < under && obstacle.Right + piece.Columns <= WidgetDesign.MaximumColumns
                    ? piece with { Column = obstacle.Right }
                    : piece with { Row = obstacle.Bottom };
            }

            placed.Add(piece);
        }

        return Finish(design, [.. design.Pieces.Select(piece => placed.First(other => other.Id == piece.Id))]);
    }

    private static Placement? Finish(WidgetDesign design, WidgetPiece[] pieces)
    {
        var placement = Gather(design, pieces);
        return placement.Design.Columns <= WidgetDesign.MaximumColumns && placement.Design.Rows <= WidgetDesign.MaximumRows ? placement : null;
    }

    private static Placement Gather(WidgetDesign design, WidgetPiece[] pieces)
    {
        var column = pieces.Select(piece => piece.Column).DefaultIfEmpty().Min();
        var row = pieces.Select(piece => piece.Row).DefaultIfEmpty().Min();
        return new Placement(
            design with { Pieces = [.. pieces.Select(piece => piece with { Column = piece.Column - column, Row = piece.Row - row })] },
            -column,
            -row);
    }

    private static List<WidgetPiece> Shelve(WidgetPiece[] pieces, int columns)
    {
        var placed = new List<WidgetPiece>();
        var shelf = new List<List<WidgetPiece>>();
        var top = 0;
        foreach (var piece in pieces)
        {
            if (shelf.Count > 0)
            {
                var height = shelf[0].Sum(other => other.Rows);
                var stack = shelf[^1];
                var width = stack[0].Columns;
                if (shelf.Count > 1 && stack.Sum(other => other.Rows) + piece.Rows <= height && Widened(piece, width) is { } narrow)
                {
                    stack.Add(narrow);
                    continue;
                }

                if (piece.Rows <= height && shelf.Sum(other => other[0].Columns) + piece.Columns <= columns)
                {
                    shelf.Add([piece]);
                    continue;
                }

                top = Close(shelf, columns, top, placed);
                shelf.Clear();
            }

            shelf.Add([piece]);
        }

        Close(shelf, columns, top, placed);
        return placed;
    }

    private static int Close(List<List<WidgetPiece>> shelf, int columns, int top, List<WidgetPiece> placed)
    {
        for (var spare = columns - shelf.Sum(stack => stack[0].Columns); spare > 0; spare--)
        {
            var index = Enumerable.Range(0, shelf.Count)
                .Where(at => shelf[at].All(piece => Widened(piece, piece.Columns + 1) is not null))
                .OrderBy(at => shelf[at][0].Columns)
                .FirstOrDefault(-1);
            if (index < 0)
            {
                break;
            }

            shelf[index] = [.. shelf[index].Select(piece => Widened(piece, piece.Columns + 1)!)];
        }

        var height = shelf.Max(stack => stack.Sum(piece => piece.Rows));
        var left = 0;
        foreach (var stack in shelf)
        {
            var row = top + ((height - stack.Sum(piece => piece.Rows)) / 2);
            foreach (var piece in stack)
            {
                placed.Add(piece with { Column = left, Row = row });
                row += piece.Rows;
            }

            left += stack[0].Columns;
        }

        return top + height;
    }

    private static WidgetPiece? Widened(WidgetPiece piece, int columns)
    {
        var span = Catalogue.ColumnsOf(piece);
        return columns == piece.Columns || (Catalogue.Stretches(piece.Look) && columns >= span.Minimum && columns <= span.Maximum)
            ? piece with { Columns = columns }
            : null;
    }

    private static double Clutter(List<WidgetPiece> pieces)
    {
        const double widest = 3.2;
        const double tallest = 0.7;
        var width = pieces.Max(piece => piece.Right) * Catalogue.CellWidth;
        var height = pieces.Max(piece => piece.Bottom) * Catalogue.CellHeight;
        var used = pieces.Sum(piece => piece.Columns * Catalogue.CellWidth * piece.Rows * Catalogue.CellHeight);
        var stretched = Math.Max(1, Math.Max(width / height / widest, tallest / (width / height)));
        return width * height / used * stretched;
    }
}
