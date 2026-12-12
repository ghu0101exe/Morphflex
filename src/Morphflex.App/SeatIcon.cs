using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

internal static class SeatIcon
{
    private const int ImportLimit = 1024 * 1024;
    private static readonly int[] Sizes = [16, 24, 32, 48, 64, 128, 256];

    public static BitmapSource Import(string path)
    {
        var ext = Path.GetExtension(path);
        if (!ext.Equals(".png", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".ico", StringComparison.OrdinalIgnoreCase))
            throw new InputException("Choose a PNG or ICO file.");
        var bytes = ReadBounded(path);
        if (IsPng(bytes)) CheckPng(bytes);
        else CheckIco(bytes);
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var decoded = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var source = decoded.Frames.OrderByDescending(x => x.PixelWidth).First();
            if (source.PixelWidth is < 1 or > 512 || source.PixelHeight is < 1 or > 512)
                throw new InputException("Use an image no larger than 512 by 512 pixels.");
            var normalized = Render(256, context => DrawImage(context, source, new Rect(0, 0, 256, 256)));
            normalized.Freeze();
            return normalized;
        }
        catch (Exception error) when (error is NotSupportedException or FileFormatException or InvalidOperationException)
        {
            throw new InputException("Windows could not read this icon.");
        }
    }

    public static string StoreImport(RuntimePaths paths, Guid seat, BitmapSource image)
    {
        var bytes = Png(image);
        var key = Convert.ToHexString(SHA256.HashData(bytes));
        var file = Path.Combine(paths.SeatDirectory(seat, "icons"), key + ".png");
        if (!File.Exists(file)) RuntimePaths.Atomic(file, bytes);
        return key;
    }

    public static BitmapSource? Load(RuntimePaths paths, Seat seat)
    {
        var key = seat.Appearance?.IconKey;
        if (key is null || key.Length != 64 || !key.All(char.IsAsciiHexDigit)) return null;
        var file = paths.At("seats", seat.Id.ToString("N"), "icons", key + ".png");
        try
        {
            var bytes = ReadBounded(file);
            if (!StringComparer.OrdinalIgnoreCase.Equals(Convert.ToHexString(SHA256.HashData(bytes)), key)) return null;
            using var stream = new MemoryStream(bytes, writable: false);
            return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        catch (Exception error) when (error is IOException or InputException or UnauthorizedAccessException or FileFormatException)
        {
            return null;
        }
    }

    private static byte[] ReadBounded(string file)
    {
        RuntimePaths.Inspect(file);
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length is < 8 or > ImportLimit) throw new InputException("Choose an image under 1 MiB.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static bool IsPng(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

    private static void CheckPng(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 24 || !bytes[12..16].SequenceEqual("IHDR"u8) ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]) is < 1 or > 512 ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes[20..]) is < 1 or > 512)
            throw new InputException("Use a valid PNG no larger than 512 by 512 pixels.");
    }

    private static void CheckIco(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 6 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != 0x00010000)
            throw new InputException("Choose a valid PNG or ICO file.");
        int frames = BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]);
        int directoryEnd = 6 + frames * 16;
        if (frames is < 1 or > 16 || directoryEnd > bytes.Length) throw new InputException("The ICO directory is invalid.");
        for (int i = 0; i < frames; i++)
        {
            var entry = bytes[(6 + i * 16)..];
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            if (offset < directoryEnd || offset > bytes.Length || size < 24 || size > bytes.Length - offset)
                throw new InputException("An ICO frame is invalid.");
            var data = bytes.Slice((int)offset, (int)size);
            if (IsPng(data)) CheckPng(data);
            else if (BinaryPrimitives.ReadUInt32LittleEndian(data) < 40 ||
                BinaryPrimitives.ReadInt32LittleEndian(data[4..]) is < 1 or > 256 ||
                BinaryPrimitives.ReadInt32LittleEndian(data[8..]) is < 2 or > 512)
                throw new InputException("An ICO frame has unsupported dimensions.");
        }
    }

    public static ImageSource Preview(Seat seat, BitmapSource? imported, int size = 48)
    {
        return Render(size, context =>
        {
            var appearance = seat.Appearance;
            var badgeColor = ColorValue(seat.BadgeColor, Color.FromRgb(249, 115, 22));
            var accent = new SolidColorBrush(ColorValue(appearance?.Accent, Color.FromRgb(25, 29, 37)));
            var border = appearance?.Border is { } value ? new Pen(new SolidColorBrush(ColorValue(value, badgeColor)), Math.Max(1, size / 14d)) : null;
            var bounds = new Rect(1, 1, size - 2, size - 2);
            context.DrawRoundedRectangle(accent, border, bounds, size / 8d, size / 8d);

            bool showBadge = appearance?.ShowBadge == true && !string.IsNullOrWhiteSpace(seat.Badge);
            var mark = showBadge ? new Rect(size * .18, size * .10, size * .64, size * .58) :
                new Rect(size * .16, size * .16, size * .68, size * .68);
            if (imported is not null) DrawImage(context, imported, mark);
            else if (Application.Current.TryFindResource("Provider." + seat.Provider) is Geometry geometry)
            {
                var box = geometry.Bounds;
                var scale = Math.Min(mark.Width / box.Width, mark.Height / box.Height);
                context.PushTransform(new TranslateTransform(mark.X + (mark.Width - box.Width * scale) / 2,
                    mark.Y + (mark.Height - box.Height * scale) / 2));
                context.PushTransform(new ScaleTransform(scale, scale));
                context.PushTransform(new TranslateTransform(-box.X, -box.Y));
                context.DrawGeometry(Brushes.White, null, geometry);
                context.Pop();
                context.Pop();
                context.Pop();
            }
            else DrawLabel(context, seat.Provider == "xai" ? "xAI" : seat.Badge, mark, Brushes.White);

            if (showBadge)
            {
                var chip = new Rect(size * .1, size * .66, size * .8, size * .28);
                context.DrawRoundedRectangle(new SolidColorBrush(badgeColor), null, chip, size / 10d, size / 10d);
                var ink = badgeColor.R * .213 + badgeColor.G * .715 + badgeColor.B * .072 > 140 ? Brushes.Black : Brushes.White;
                DrawLabel(context, seat.Badge, chip, ink);
            }
        });
    }

    private static Color ColorValue(string? text, Color fallback)
    {
        return text is { Length: 7 } && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb)
            ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) : fallback;
    }

    private static void DrawImage(DrawingContext context, BitmapSource source, Rect box)
    {
        double scale = Math.Min(box.Width / source.PixelWidth, box.Height / source.PixelHeight);
        double width = source.PixelWidth * scale, height = source.PixelHeight * scale;
        context.DrawImage(source, new Rect(box.Left + (box.Width - width) / 2, box.Top + (box.Height - height) / 2, width, height));
    }

    private static void DrawLabel(DrawingContext context, string label, Rect box, Brush ink)
    {
        if (string.IsNullOrWhiteSpace(label)) return;
        var text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI Semibold"), Math.Max(1, Math.Min(box.Height * .73, box.Width / label.Length * 1.1)), ink, 1);
        context.DrawText(text, new Point(box.Left + (box.Width - text.Width) / 2, box.Top + (box.Height - text.Height) / 2));
    }

    private static BitmapSource Render(int size, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen()) draw(context);
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static byte[] Png(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    public static string Write(RuntimePaths paths, Seat seat)
    {
        var imported = Load(paths, seat);
        var frames = Sizes.Select(size => Png((BitmapSource)Preview(seat, imported, size))).ToArray();
        using var ico = new MemoryStream();
        using var writer = new BinaryWriter(ico);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)Sizes.Length);
        int offset = 6 + 16 * Sizes.Length;
        for (int i = 0; i < Sizes.Length; i++)
        {
            var dimension = (byte)(Sizes[i] % 256);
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
        var file = Path.Combine(paths.SeatDirectory(seat.Id, "icons"), "Seat.ico");
        RuntimePaths.Atomic(file, ico.ToArray());
        return file;
    }
}
