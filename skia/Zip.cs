using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices.JavaScript;

public static partial class ZipExports
{
    // Round-trips data through ZipArchive (System.IO.Compression.Native, zlib-ng). SkiaSharp reorders
    // libSkiaSharp.a in the native link (dotnet/runtime#109289); this checks that zlib still works.
    [JSExport]
    public static string ZipRoundtrip()
    {
        byte[] data = Enumerable.Range(0, 100_000).Select(i => (byte)(i % 251)).ToArray();
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        using (var s = zip.CreateEntry("a.bin", CompressionLevel.Optimal).Open())
            s.Write(data);
        ms.Position = 0;
        using var read = new ZipArchive(ms, ZipArchiveMode.Read);
        using var rs = read.GetEntry("a.bin")!.Open();
        var outMs = new MemoryStream();
        rs.CopyTo(outMs);
        return $"zip={ms.Length} roundtrip={(outMs.ToArray().SequenceEqual(data) ? "equal" : "DIFFERENT")}";
    }
}
