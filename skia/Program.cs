using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using SkiaSharp;

Console.WriteLine($"skia: {Exports.Describe()}; {ZipExports.ZipRoundtrip()}");
return 0;

public static partial class Exports
{
    static byte[] RenderPng(out SKColor center)
    {
        using var bitmap = new SKBitmap(64, 64);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.OrangeRed, IsAntialias = true })
        {
            canvas.Clear(SKColors.White);
            canvas.DrawCircle(32, 32, 24, paint);
        }
        center = bitmap.GetPixel(32, 32);
        using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    // Draws a circle into a 64x64 SKBitmap and encodes it as PNG.
    [JSExport]
    public static string Describe()
    {
        byte[] png = RenderPng(out SKColor center);
        return $"{RuntimeInformation.FrameworkDescription}; SkiaSharp 64x64 center={center} png={png.Length} bytes";
    }

    [JSExport]
    public static string RenderPngBase64() => Convert.ToBase64String(RenderPng(out _));
}
