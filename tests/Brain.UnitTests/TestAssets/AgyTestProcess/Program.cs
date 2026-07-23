using System.Diagnostics;

if (args is ["--version"] or ["version"])
{
    Console.WriteLine("agy-test 1.0.0");
    return;
}

if (args is ["models"])
{
    if (Environment.GetEnvironmentVariable("AGY_TEST_MODEL_MODE") == "hang")
    {
        var marker = Environment.GetEnvironmentVariable("AGY_TEST_MARKER") ?? Path.Combine(Path.GetTempPath(), "agy-test-orphan.txt");
        using var modelProbeChild = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            ArgumentList = { "child", marker }
        })!;
        Console.WriteLine("probe-started");
        Console.Error.WriteLine("probe-stderr");
        await modelProbeChild.WaitForExitAsync();
        return;
    }

    Console.WriteLine("gemini-3.6-flash-high");
    return;
}

if (args is ["child", var markerPath])
{
    await Task.Delay(TimeSpan.FromSeconds(2));
    await File.WriteAllTextAsync(markerPath, "child survived");
    return;
}

var markerArgument = Array.IndexOf(args, "--prompt") + 1;
if (markerArgument <= 0 || markerArgument >= args.Length)
{
    return;
}

using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
{
    UseShellExecute = false,
    ArgumentList = { "child", args[markerArgument] }
})!;

await child.WaitForExitAsync();
