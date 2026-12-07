param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot "..\assets")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$code = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

public static class IconArt
{
    private static readonly Color Blue = Color.FromArgb(37, 99, 235);
    private static readonly Color BlueDark = Color.FromArgb(29, 78, 216);
    private static readonly Color Orange = Color.FromArgb(234, 88, 12);
    private static readonly Color OrangeDark = Color.FromArgb(194, 65, 12);
    private static readonly Color White = Color.White;

    public static void Generate(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

        WriteIco(Path.Combine(outputDirectory, "app.ico"), sizes, DrawApp);
        WriteIco(Path.Combine(outputDirectory, "tray-jp.ico"), sizes, (g, s) => DrawLabel(g, s, "JP", Blue, BlueDark));
        WriteIco(Path.Combine(outputDirectory, "tray-us.ico"), sizes, (g, s) => DrawLabel(g, s, "US", Orange, OrangeDark));
    }

    private static void DrawApp(Graphics g, int size)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var path = RoundedRect(new RectangleF(0.5f, 0.5f, size - 1f, size - 1f), size * 0.22f))
        using (var brush = new LinearGradientBrush(
            new RectangleF(0, 0, size, size), Blue, BlueDark, 45f))
        {
            g.FillPath(brush, path);
        }

        float left = size * 0.16f;
        float top = size * 0.30f;
        float width = size * 0.68f;
        float height = size * 0.40f;
        float radius = Math.Max(1.5f, size * 0.07f);
        float penWidth = Math.Max(1.1f, size * 0.055f);

        using (var body = RoundedRect(new RectangleF(left, top, width, height), radius))
        using (var pen = new Pen(White, penWidth))
        {
            g.DrawPath(pen, body);
        }

        int columns = 4;
        int rows = 2;
        float innerLeft = left + width * 0.15f;
        float innerTop = top + height * 0.22f;
        float innerWidth = width * 0.70f;
        float innerHeight = height * 0.48f;
        float gapX = innerWidth / (columns * 1.8f);
        float keyW = (innerWidth - gapX * (columns - 1)) / columns;
        float gapY = innerHeight * 0.22f;
        float keyH = (innerHeight - gapY) / rows;

        using (var keyBrush = new SolidBrush(Color.FromArgb(190, White)))
        {
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    var key = new RectangleF(
                        innerLeft + col * (keyW + gapX),
                        innerTop + row * (keyH + gapY),
                        keyW, keyH);
                    g.FillRectangle(keyBrush, key);
                }
            }
        }

        if (size >= 32)
        {
            using (var accent = new SolidBrush(Color.FromArgb(255, 251, 146, 60)))
            {
                float spaceW = width * 0.38f;
                float spaceH = Math.Max(1.5f, height * 0.10f);
                g.FillRectangle(accent,
                    left + (width - spaceW) / 2f,
                    top + height * 0.78f,
                    spaceW, spaceH);
            }
        }
    }

    private static void DrawLabel(Graphics g, int size, string text, Color top, Color bottom)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var path = RoundedRect(new RectangleF(0.5f, 0.5f, size - 1f, size - 1f), size * 0.24f))
        using (var brush = new LinearGradientBrush(
            new RectangleF(0, 0, size, size), top, bottom, 55f))
        {
            g.FillPath(brush, path);
        }

        float fontSize = size * 0.43f;
        using (var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        using (var textBrush = new SolidBrush(White))
        {
            g.DrawString(text, font, textBrush, new RectangleF(0, -size * 0.02f, size, size), format);
        }
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        var arc = new RectangleF(rect.X, rect.Y, diameter, diameter);
        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = rect.X;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void WriteIco(string path, int[] sizes, Action<Graphics, int> draw)
    {
        var images = new List<byte[]>();
        foreach (int size in sizes)
        {
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Transparent);
                    draw(g, size);
                }
                images.Add(EncodeDib(bitmap));
            }
        }

        using (var stream = File.Create(path))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)sizes.Length);

            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(images[i].Length);
                writer.Write(offset);
                offset += images[i].Length;
            }

            foreach (byte[] image in images)
                writer.Write(image);
        }
    }

    private static byte[] EncodeDib(Bitmap bitmap)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        int rowBytes = width * 4;
        int maskRowBytes = ((width + 31) / 32) * 4;
        int imageSize = rowBytes * height + maskRowBytes * height;

        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);
            writer.Write(width);
            writer.Write(height * 2);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(0);
            writer.Write(imageSize);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);

            BitmapData data = bitmap.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[rowBytes];
                for (int y = height - 1; y >= 0; y--)
                {
                    IntPtr pointer = data.Scan0 + y * data.Stride;
                    Marshal.Copy(pointer, row, 0, rowBytes);
                    writer.Write(row);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            var mask = new byte[maskRowBytes];
            for (int y = 0; y < height; y++)
                writer.Write(mask);

            writer.Flush();
            return stream.ToArray();
        }
    }
}
'@

Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
[System.IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
[IconArt]::Generate($OutputDirectory)
Write-Host "Icons written to $OutputDirectory"
