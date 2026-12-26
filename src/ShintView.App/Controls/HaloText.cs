using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace ShintView.App.Controls;

public sealed class HaloText : TextBlock
{
    static HaloText()
    {
        AffectsRender<HaloText>(Halo.IsShownProperty);
        ClipToBoundsProperty.OverrideDefaultValue<HaloText>(false);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        if (Halo.Around(this, Foreground) is { } around)
        {
            var y = origin.Y;
            foreach (var line in TextLayout.TextLines)
            {
                var x = origin.X + line.Start;
                foreach (var run in line.TextRuns.OfType<ShapedTextRun>())
                {
                    using (context.PushTransform(Matrix.CreateTranslation(x, y + line.Baseline - run.Baseline)))
                    {
                        Halo.DrawLetters(context, run.GlyphRun.BuildGeometry(), around);
                    }

                    x += run.Size.Width;
                }

                y += line.Height;
            }
        }

        base.RenderTextLayout(context, origin);
    }
}
