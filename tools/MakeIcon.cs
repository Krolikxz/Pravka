using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class MakeIcon
{
    private static byte[] Frame(int size, bool paused)
    {
        using (var large = new Bitmap(256, 256))
        using (var g = Graphics.FromImage(large))
        using (var tile = new GraphicsPath())
        using (var bubble = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            tile.AddArc(4, 4, 116, 116, 180, 90);
            tile.AddArc(136, 4, 116, 116, 270, 90);
            tile.AddArc(136, 136, 116, 116, 0, 90);
            tile.AddArc(4, 136, 116, 116, 90, 90);
            tile.CloseFigure();
            using (var paint = new LinearGradientBrush(new Rectangle(0, 0, 256, 256),
                paused ? Color.FromArgb(142, 152, 174) : Color.FromArgb(29, 151, 255),
                paused ? Color.FromArgb(64, 74, 94) : Color.FromArgb(74, 53, 225), 50f))
                g.FillPath(paint, tile);
            bubble.AddArc(40, 48, 82, 82, 180, 90);
            bubble.AddArc(134, 48, 82, 82, 270, 90);
            bubble.AddArc(134, 104, 82, 82, 0, 90);
            bubble.AddLine(115, 186, 73, 215);
            bubble.AddLine(73, 215, 73, 185);
            bubble.AddArc(40, 104, 82, 82, 105, 75);
            bubble.CloseFigure();
            g.FillPath(Brushes.White, bubble);
            using (var pen = new Pen(paused ? Color.SlateGray : Color.FromArgb(52, 94, 237), 24))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (paused)
                {
                    g.DrawLine(pen, 105, 90, 105, 144);
                    g.DrawLine(pen, 151, 90, 151, 144);
                }
                else g.DrawLines(pen, new[] { new Point(87, 116), new Point(115, 144), new Point(171, 90) });
            }
            using (var small = new Bitmap(size, size))
            using (var output = Graphics.FromImage(small))
            using (var stream = new MemoryStream())
            {
                output.InterpolationMode = InterpolationMode.HighQualityBicubic;
                output.PixelOffsetMode = PixelOffsetMode.Half;
                output.DrawImage(large, 0, 0, size, size);
                small.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }
    }

    private static void Main()
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        foreach (bool paused in new[] { false, true })
        using (var file = new BinaryWriter(File.Create(paused ? "obj/Paused.ico" : "obj/Pravka.ico")))
        {
            file.Write((short)0);
            file.Write((short)1);
            file.Write((short)sizes.Length);
            byte[][] frames = new byte[sizes.Length][];
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                frames[i] = Frame(sizes[i], paused);
                file.Write((byte)sizes[i]);
                file.Write((byte)sizes[i]);
                file.Write((short)0);
                file.Write((short)1);
                file.Write((short)32);
                file.Write(frames[i].Length);
                file.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var frame in frames) file.Write(frame);
        }
    }
}
