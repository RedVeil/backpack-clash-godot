using System.Text;
using BackpackClash.UI;
using Xunit;
using Xunit.Abstractions;

namespace BackpackClash.Simulation.Tests;

public sealed class CityBuilderUiLayoutTests
{
    private static int _godotProjectBuilt;
    private readonly ITestOutputHelper _output;

    public CityBuilderUiLayoutTests(ITestOutputHelper output) => _output = output;
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1600, 900)]
    [InlineData(1920, 1080)]
    public void ValidationViewports_MatchResponsivenessTargets(int width, int height)
    {
        Assert.Contains(CityBuilderUiLayout.ValidationViewports, size => size.X == width && size.Y == height);
    }

    [Fact]
    public void LayoutConstants_MatchCityBuilderSpec()
    {
        Assert.Equal(48, CityBuilderUiLayout.HudHeightPx);
        Assert.Equal(52f, CityBuilderUiLayout.ShopPreviewSize);
        Assert.True(CityBuilderUiLayout.ShopButtonMinWidth >= 132f);
        Assert.True(CityBuilderUiLayout.ShopButtonMinHeight >= 52f);
        Assert.Equal(28f, CityBuilderUiLayout.ShopIconSize);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1600, 900)]
    [InlineData(1920, 1080)]
    public void GodotHeadlessLayoutCheck_WhenGodotAvailable_ExitsZero(int width, int height)
    {
        var godot = ResolveGodotExecutable();
        if (godot is null)
        {
            _output.WriteLine(
                "Visual layout validation unavailable: Godot mono binary not found. Set GODOT_BIN.");
            return;
        }

        var projectDir = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "backpack-clash"));

        if (Interlocked.Exchange(ref _godotProjectBuilt, 1) == 0)
            BuildGodotProject(projectDir);

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = godot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("--path");
        psi.ArgumentList.Add(projectDir);
        psi.ArgumentList.Add("--headless");
        psi.ArgumentList.Add("--resolution");
        psi.ArgumentList.Add($"{width}x{height}");
        psi.ArgumentList.Add("res://scenes/UiLayoutCheck.tscn");
        psi.Environment[CityBuilderUiLayoutCheck.ViewportEnv] = $"{width}x{height}";
        if (width == 1280 && height == 720)
        {
            var shotDir = Path.Combine(projectDir, ".layout-screenshots");
            psi.Environment[CityBuilderUiLayoutCheck.ScreenshotEnv] =
                Path.Combine(shotDir, "city-builder-1280x720.png");
        }

        using var process = System.Diagnostics.Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start Godot layout check.");

        var (output, error) = CollectProcessOutput(process, TimeSpan.FromSeconds(45));

        Assert.True(
            process.HasExited && process.ExitCode == 0,
            $"Godot layout check failed at {width}x{height} (exit {process.ExitCode}).\nstdout:\n{output}\nstderr:\n{error}");
        Assert.Contains("Layout check passed", output);
    }

    private static (string stdout, string stderr) CollectProcessOutput(
        System.Diagnostics.Process process,
        TimeSpan timeout)
    {
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null) stdout.AppendLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null) stderr.AppendLine(e.Data);
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best effort if the process already exited.
            }
        }

        process.WaitForExit();
        return (stdout.ToString(), stderr.ToString());
    }

    private static void BuildGodotProject(string projectDir)
    {
        var dotnet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        if (!File.Exists(dotnet)) return;

        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = dotnet,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("build");
        start.ArgumentList.Add(Path.Combine(projectDir, "BackpackClash.csproj"));
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("Debug");
        start.ArgumentList.Add("/p:GodotProjectDir");
        start.ArgumentList.Add(projectDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);

        using var build = System.Diagnostics.Process.Start(start);
        if (build is null) return;
        _ = CollectProcessOutput(build, TimeSpan.FromMinutes(2));
    }

    private static string? ResolveGodotExecutable()
    {
        var fromEnv = Environment.GetEnvironmentVariable("GODOT_BIN");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv))
            return Path.GetFullPath(fromEnv);

        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "Godot_v4.6-stable_mono_win64",
            "Godot_v4.6-stable_mono_win64",
            "Godot_v4.6-stable_mono_win64_console.exe");
        return File.Exists(downloads) ? downloads : null;
    }
}