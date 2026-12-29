using ClaudeStats.Configuration;
using Xunit;

namespace ClaudeStats.Tests.Configuration;

/// <summary>Unit tests for <see cref="AppSettings"/>.</summary>
public sealed class AppSettingsTests
{
    [Theory]
    [InlineData(300, 300)]
    [InlineData(600, 600)]
    [InlineData(60, 300)]   // the former default, saved by earlier versions
    [InlineData(0, 300)]
    public void RefreshInterval_IsFlooredAt300Seconds(int configured, int expectedSeconds)
    {
        AppSettings settings = new() { RefreshIntervalSeconds = configured };
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), settings.RefreshInterval);
    }

    [Fact]
    public void Defaults_AreSensible()
    {
        AppSettings settings = new();
        Assert.Equal(300, settings.RefreshIntervalSeconds);
        Assert.False(settings.LaunchAtStartup);
        Assert.Equal(80, settings.WarningThresholdPercent);
    }
}
