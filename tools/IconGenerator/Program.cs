using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

// Output path relative to this tool's location
var outputPath = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..",
    "Lueftungstool", "Lueftungstool.Wpf", "Assets", "Icons", "AppIcon.ico"));

Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

// App primary blue: #1A3A6B
var bgColor = Color.FromRgb(0x1A, 0x3A, 0x6B);
var fgColor = Color.White;

int[] sizes = [256, 48, 32, 16];
var pngChunks = new List<byte[]>();

// Find a system font that renders "V" well
var fontCollection = new FontCollection();
FontFamily fontFamily;

// Try common bold fonts available on Linux/Windows
string[] candidates = ["Arial", "DejaVu Sans", "Liberation Sans", "FreeSans", "Helvetica", "Ubuntu"];
fontFamily = default;
foreach (var name in candidates)
{
    if (SystemFonts.TryGet(name, out fontFamily))
        break;
}

// Fallback: use any available system font
if (fontFamily.Name is null or "")
    fontFamily = SystemFonts.Families.First();

Console.WriteLine($"Using font: {fontFamily.Name}");

foreach (var size in sizes)
{
    using var image = new Image<Rgba32>(size, size);

    image.Mutate(ctx =>
    {
        // Fill background
        ctx.Fill(bgColor);

        // Draw "V" — font size ~62% of icon size, bold
        float fontSize = size * 0.62f;
        var font = fontFamily.CreateFont(fontSize, FontStyle.Bold);

        var textOptions = new RichTextOptions(font)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Origin = new System.Numerics.Vector2(size / 2f, size / 2f),
        };

        ctx.DrawText(textOptions, "V", fgColor);
    });

    using var ms = new MemoryStream();
    image.Save(ms, new PngEncoder());
    pngChunks.Add(ms.ToArray());

    Console.WriteLine($"  Rendered {size}x{size}");
}

// Build ICO binary (PNG-embedded format, Vista+)
// ICO header: 6 bytes
// Directory entries: 16 bytes each
// Then PNG data

using var ico = new MemoryStream();
using var writer = new BinaryWriter(ico);

int count = sizes.Length;
int headerSize = 6;
int dirEntrySize = 16;
int dataOffset = headerSize + dirEntrySize * count;

// ICO header
writer.Write((short)0);      // reserved
writer.Write((short)1);      // type: 1 = ICO
writer.Write((short)count);  // image count

// Calculate offsets
int currentOffset = dataOffset;
for (int i = 0; i < count; i++)
{
    int sz = sizes[i];
    byte w = sz >= 256 ? (byte)0 : (byte)sz;  // 0 means 256 in ICO spec
    byte h = sz >= 256 ? (byte)0 : (byte)sz;

    writer.Write(w);            // width
    writer.Write(h);            // height
    writer.Write((byte)0);      // color count (0 = no palette)
    writer.Write((byte)0);      // reserved
    writer.Write((short)1);     // color planes
    writer.Write((short)32);    // bits per pixel
    writer.Write(pngChunks[i].Length);  // data size
    writer.Write(currentOffset);        // data offset

    currentOffset += pngChunks[i].Length;
}

// Write PNG data
foreach (var chunk in pngChunks)
    writer.Write(chunk);

writer.Flush();
File.WriteAllBytes(outputPath, ico.ToArray());

Console.WriteLine($"\nWrote: {outputPath} ({ico.Length:N0} bytes)");
