using System.IO;
using ClaudeStats.Services;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ClaudeStats.Tests.Services;

/// <summary>Unit tests for <see cref="FileLoggerProvider"/>.</summary>
public sealed class FileLoggerProviderTests
{
    [Fact]
    public void WritesEntryToDailyFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "claudestats-logtest-" + Guid.NewGuid().ToString("N"));
        try
        {
            using FileLoggerProvider provider = new(LogLevel.Information, dir);
            ILogger logger = provider.CreateLogger("ClaudeStats.Test");
            logger.LogWarning("Something failed: {Reason}", "timeout");

            Assert.True(File.Exists(provider.CurrentLogFilePath));
            string contents = File.ReadAllText(provider.CurrentLogFilePath);
            Assert.Contains("[WARN ]", contents);
            Assert.Contains("ClaudeStats.Test", contents);
            Assert.Contains("Something failed: timeout", contents);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void RespectsMinimumLevel()
    {
        string dir = Path.Combine(Path.GetTempPath(), "claudestats-logtest-" + Guid.NewGuid().ToString("N"));
        try
        {
            using FileLoggerProvider provider = new(LogLevel.Warning, dir);
            ILogger logger = provider.CreateLogger("ClaudeStats.Test");
            logger.LogInformation("this should be filtered out");

            Assert.False(File.Exists(provider.CurrentLogFilePath));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
