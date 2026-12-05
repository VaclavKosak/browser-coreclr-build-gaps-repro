using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

string thread;
try
{
    new Thread(() => { }).Start();
    thread = "started";
}
catch (Exception e)
{
    thread = e.GetType().FullName!;
}

// wwwroot/main.js copies this line to the page.
Console.WriteLine(
    $"ignored-props: {RuntimeInformation.FrameworkDescription}" +
    $" | RuntimeFeature.IsMultithreadingSupported={RuntimeFeature.IsMultithreadingSupported}" +
    $" | Environment.ProcessorCount={Environment.ProcessorCount}" +
    $" | new Thread(...).Start(): {thread}");
return 0;
