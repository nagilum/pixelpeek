namespace PixelPeekTests;

/// <summary>
/// Tests for <see cref="Program.GetProgramUsage"/>.
/// </summary>
public sealed class ProgramUsageTests
{
    [Fact]
    public void Usage_ShowsTheVersion()
    {
        Assert.Contains($"PixelPeek v{Program.Version}", Program.GetProgramUsage());
    }

    [Theory]
    [InlineData("-f, --fade")]
    [InlineData("-fs, --fullscreen")]
    [InlineData("-i, --interval")]
    [InlineData("-s, --shuffle")]
    [InlineData("-r, --recursive")]
    [InlineData("-p, --pattern")]
    public void Usage_DocumentsEveryOption(string flags)
    {
        Assert.Contains(flags, Program.GetProgramUsage());
    }

    [Fact]
    public void Usage_DocumentedFlags_AreAllAcceptedByTheParser()
    {
        // Catches the usage text and the parser drifting apart, e.g. a flag renamed in only one of them.
        var flags = System.Text.RegularExpressions.Regex.Matches(Program.GetProgramUsage(), @"(?<=\s|,\s)--?[a-z]+\b")
            .Select(m => m.Value)
            .Distinct()
            .ToList();

        Assert.Equal(12, flags.Count);

        using var dir = new TempDirectory();

        foreach (var flag in flags)
        {
            var options = new ProgramOptions();
            var args = flag is "-f" or "--fade" or "-i" or "--interval" ? new[] { dir.FullName, flag, "100" }
                : flag is "-p" or "--pattern" ? [dir.FullName, flag, "*.jpg"]
                : [dir.FullName, flag];

            // An unknown flag would be treated as a path and throw "folder does not exist".
            var ex = Record.Exception(() => Program.TryParseCmdArgs(args, options));

            Assert.True(ex is null, $"{flag}: {ex?.Message}");
        }
    }
}
