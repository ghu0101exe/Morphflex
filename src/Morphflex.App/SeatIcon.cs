using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

internal static class SeatIcon
{
    public static string Write(RuntimePaths paths, Seat seat)
    {
        var color = (Color)ColorConverter.ConvertFromString(seat.BadgeColor);
        var ink = color.R * 0.213 + color.G * 0.715 + color.B * 0.072 > 140 ? Brushes.Black : Brushes.White;
        var logo = new BitmapImage(new Uri("pack://application:,,,/Brand.png"));
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        var frames = new List<byte[]>();
        foreach (var size in sizes)
        {
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(18, 21, 30)), null,
                    new Rect(0, 0, size, size), size * .15, size * .15);
                var badge = new Rect(1, size * .59, size - 2, size * .4);
                if (size >= 24) dc.DrawImage(logo, new Rect(size * .16, 0, size * .68, size * .68));
                else badge = new Rect(0, 2, size, size - 4);
                dc.DrawRoundedRectangle(new SolidColorBrush(color), null, badge, size * .10, size * .10);
                var text = new FormattedText(seat.Badge, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"), Math.Min(badge.Height * .75, badge.Width / seat.Badge.Length * 1.25), ink, 1);
                dc.DrawText(text, new Point((size - text.Width) / 2, badge.Top + (badge.Height - text.Height) / 2));
            }
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var png = new MemoryStream();
            encoder.Save(png);
            frames.Add(png.ToArray());
        }
        using var ico = new MemoryStream();
        using var writer = new BinaryWriter(ico);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            var dimension = (byte)(sizes[i] % 256);
            writer.Write(dimension);
            writer.Write(dimension);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(frames[i].Length);
            writer.Write(offset);
            offset += frames[i].Length;
        }
        foreach (var frame in frames) writer.Write(frame);
        paths.SeatDirectory(seat.Id, "icons");
        var file = paths.At("seats", seat.Id.ToString("N"), "icons", "Seat.ico");
        RuntimePaths.Atomic(file, ico.ToArray());
        return file;
    }
}
