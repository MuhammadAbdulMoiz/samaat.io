using System.Runtime.InteropServices;
using Samaat.UI.Solids;

// Draws pieces with the app's own painter, for stills.py: Draw <pixels> then for each picture: <shape file> <look> <piece> <degrees> <out>
// What comes out is rows of premultiplied pixels (blue, green, red, alpha) of the picture's frame.
var frame = int.Parse(args[0]);
foreach (var ask in args.Skip(1).Chunk(5))
{
    var painter = new SolidPiece(ask[0], ask[1] == "-" ? "" : ask[1], ask[2]).Build() ?? throw new InvalidOperationException($"{ask[0]} can't be built");
    var (width, height, left, top) = painter.Canvas(frame);
    var pixels = new uint[width * height];
    painter.Paint(pixels, frame, float.Parse(ask[3], System.Globalization.CultureInfo.InvariantCulture), 3);
    using var file = File.Create(ask[4]);
    for (var y = top; y < top + frame; y++)
    {
        file.Write(MemoryMarshal.AsBytes(pixels.AsSpan((y * width) + left, frame)));
    }
}
