using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;

Console.WriteLine($"jslib: {Exports.Run()}");
return 0;

public static partial class Exports
{
    // native_answer() (native/answer.c) returns js_answer() + 1; js_answer() comes from answer.lib.js.
    [JSExport]
    public static string Run() => $"{RuntimeInformation.FrameworkDescription}; native_answer()={Native.native_answer()}";
}

internal static partial class Native
{
    [LibraryImport("answer")]
    internal static partial int native_answer();
}
