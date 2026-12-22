using RigVitals.Models;

namespace RigVitals.Tests;

public class FpsTrackingPolicyTests
{
    [Theory]
    [InlineData("game", "game")]
    [InlineData("game.exe", "game")]
    [InlineData("GAME.EXE", "GAME")]
    [InlineData("  game.exe  ", "game")]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void Normalize_TrimsAndStripsExeSuffix(string? input, string expected)
        => Assert.Equal(expected, FpsTrackingPolicy.Normalize(input));

    [Theory]
    [InlineData("explorer")]
    [InlineData("explorer.exe")]
    [InlineData("EXPLORER.EXE")]
    [InlineData("dwm")]
    [InlineData("taskmgr")]
    [InlineData("searchhost")]
    [InlineData("startmenuexperiencehost")]
    [InlineData("shellexperiencehost")]
    [InlineData("applicationframehost")]
    [InlineData("lockapp")]
    public void IsIgnored_RejectsShellProcesses(string name)
        => Assert.True(FpsTrackingPolicy.IsIgnored(name));

    [Theory]
    [InlineData("game")]
    [InlineData("game.exe")]
    [InlineData(null)]
    public void IsIgnored_AcceptsGameProcesses(string? name)
        => Assert.False(FpsTrackingPolicy.IsIgnored(name));

    [Fact]
    public void ShouldTrack_RejectsNullPid()
        => Assert.False(FpsTrackingPolicy.ShouldTrack(0, 42, "game"));

    [Fact]
    public void ShouldTrack_RejectsOwnProcess()
        => Assert.False(FpsTrackingPolicy.ShouldTrack(42, 42, "rigvitals"));

    [Fact]
    public void ShouldTrack_RejectsIgnoredProcesses()
        => Assert.False(FpsTrackingPolicy.ShouldTrack(7, 42, "explorer.exe"));

    [Fact]
    public void ShouldTrack_AcceptsForegroundGame()
        => Assert.True(FpsTrackingPolicy.ShouldTrack(7, 42, "game.exe"));
}