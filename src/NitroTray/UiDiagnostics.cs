using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NitroTray;

// Ferramenta de diagnóstico temporária: --dump-ui grava a árvore visual e um PNG.
internal static class UiDiagnostics
{
    public static void Dump(Window window, string basePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture,
            $"Janela: {window.ActualWidth}x{window.ActualHeight} visível={window.IsVisible} estado={window.WindowState}");
        Walk(window, window, sb, 0);
        File.WriteAllText(basePath + ".txt", sb.ToString(), Encoding.UTF8);
        Render(window, basePath + ".png");
    }

    private static void Walk(DependencyObject parent, Window window, StringBuilder sb, int depth)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            string? info = Describe(child);

            if (info is not null)
            {
                string rect = "?";
                try
                {
                    if (child is Visual visual && child is UIElement element && visual.IsDescendantOf(window))
                    {
                        Point p = visual.TransformToAncestor(window).Transform(new Point(0, 0));
                        rect = string.Format(CultureInfo.InvariantCulture, "{0:F0},{1:F0} {2:F0}x{3:F0}",
                            p.X, p.Y, element.RenderSize.Width, element.RenderSize.Height);
                    }
                }
                catch
                {
                    // ignora
                }

                bool visible = child is UIElement u && u.IsVisible;
                sb.Append(new string(' ', depth * 2))
                  .Append(rect)
                  .Append(visible ? "  [vis] " : "  [hid] ")
                  .AppendLine(info);
            }

            Walk(child, window, sb, depth + (info is null ? 0 : 1));
        }
    }

    private static string? Describe(DependencyObject node)
    {
        switch (node)
        {
            case TextBlock tb when !string.IsNullOrEmpty(tb.Text):
                return $"TextBlock \"{tb.Text}\" fg={BrushName(tb.Foreground)} {tb.FontSize:F1}px";
            case Button b when b.Content is string s:
                return $"Button \"{s}\"";
            case ListBox lb:
                return $"ListBox itens={lb.Items.Count} sel={lb.SelectedIndex}";
            case ListBoxItem li:
                return $"  ListBoxItem \"{AsString(li.Content)}\" sel={li.IsSelected}";
            case ProgressBar pb:
                return $"ProgressBar value={pb.Value:F0}/{pb.Maximum:F0}";
            case Slider sl:
                return $"Slider value={sl.Value:F0} min={sl.Minimum:F0} max={sl.Maximum:F0}";
            case Border bd when bd.Visibility == Visibility.Collapsed:
                return null;
            default:
                return null;
        }
    }

    private static string AsString(object? content)
        => content switch
        {
            null => string.Empty,
            string s => s,
            TextBlock tb => tb.Text,
            _ => content.GetType().Name,
        };

    private static string BrushName(Brush brush)
        => brush is SolidColorBrush scb ? scb.Color.ToString() : brush?.GetType().Name ?? "null";

    private static void Render(Window window, string path)
    {
        try
        {
            int w = (int)Math.Ceiling(window.ActualWidth);
            int h = (int)Math.Ceiling(window.ActualHeight);
            if (w <= 0 || h <= 0)
                return;

            var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }
        catch
        {
            // diagnóstico best-effort
        }
    }
}
