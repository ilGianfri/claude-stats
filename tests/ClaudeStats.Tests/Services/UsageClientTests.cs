using System.ComponentModel;
using System.Runtime.CompilerServices;
using ClaudeStats.Models;
using ClaudeStats.Services;
using ClaudeStats.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClaudeStats.Tests.Services;

/// <summary>Unit tests for <see cref="UsageClient"/>.</summary>
public sealed class UsageClientTests
{
    private const string Init = """{"type":"system","subtype":"init"}""";
    private const string Result = """{"type":"result","subtype":"success"}""";

    private readonly FakeClock _clock = new();

    private UsageClient CreateClient(params string[] lines) => CreateClient(new FakeCli { Lines = lines });

    private UsageClient CreateClient(FakeCli cli) => new(cli, _clock, NullLogger<UsageClient>.Instance);

    private static string Report(string rateLimits) =>
        """{"type":"assistant","message":{},"usage_report":{"session":{},"rate_limits":""" + rateLimits + "}}";

    private static Task<UsageUnavailableException> AssertUnavailable(UsageClient client) =>
        Assert.ThrowsAsync<UsageUnavailableException>(() => client.GetUsageAsync(CancellationToken.None));

    [Fact]
    public async Task GetUsageAsync_MapsLimits_AndPicksMostConstraining()
    {
        UsageClient client = CreateClient(Init, "not json", Report("""
            {"limits":[
              {"kind":"session","group":"session","percent":40,"severity":"normal","resets_at":"2026-07-05T02:19:59.734086+00:00","scope":null,"is_active":true},
              {"kind":"weekly_all","group":"weekly","percent":20.5,"severity":"normal","resets_at":"2026-07-10T13:59:59+00:00","scope":null,"is_active":false},
              {"kind":"weekly_scoped","group":"weekly","percent":28,"severity":"normal","resets_at":"2026-07-10T13:59:59+00:00","scope":{"model":{"display_name":"Fable"}},"is_active":false},
              {"kind":"weekly_scoped","group":"weekly","percent":5,"severity":"normal","resets_at":"2026-07-10T13:59:59+00:00","scope":{"model":null,"surface":{"display_name":"Cowork"}},"is_active":false}],
             "extra_usage":null}
            """), Result);

        UsageSnapshot snapshot = await client.GetUsageAsync(CancellationToken.None);

        Assert.Equal(["5-hour", "Weekly", "Weekly (Fable)", "Weekly (Cowork)"], snapshot.Windows.Select(w => w.DisplayName));
        Assert.Equal(20.5, snapshot.Windows[1].Percent, 3);
        Assert.Equal(DateTimeOffset.Parse("2026-07-05T02:19:59.734086+00:00"), snapshot.Windows[0].ResetsAt);
        Assert.Equal("5-hour", snapshot.MostConstraining!.DisplayName);
        Assert.Equal(_clock.Now, snapshot.CapturedAt);
    }

    [Fact]
    public async Task GetUsageAsync_SkipsLimits_WithNullReset()
    {
        UsageClient client = CreateClient(Report("""
            {"limits":[{"kind":"session","percent":0,"resets_at":null},
                       {"kind":"weekly_all","percent":3,"resets_at":"2026-07-10T13:59:59+00:00"}]}
            """));

        UsageSnapshot snapshot = await client.GetUsageAsync(CancellationToken.None);

        Assert.Equal(WindowKind.Weekly, Assert.Single(snapshot.Windows).Kind);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"limits":null}""")]
    [InlineData("""{"limits":[]}""")]
    [InlineData("""{"limits":"changed"}""")]
    public async Task GetUsageAsync_Throws_Transient_WhenReportHasNoUsableLimits(string rateLimits)
    {
        UsageUnavailableException ex = await AssertUnavailable(CreateClient(Report(rateLimits), Result));

        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task GetUsageAsync_Throws_Hard_WhenResultComesWithoutReport()
    {
        UsageUnavailableException ex = await AssertUnavailable(CreateClient(Init, Result));

        Assert.False(ex.IsTransient);
        Assert.Contains("not signed in", ex.Reason);
    }

    [Fact]
    public async Task GetUsageAsync_Throws_Hard_WhenProgramIsMissing()
    {
        UsageUnavailableException ex = await AssertUnavailable(CreateClient(new FakeCli { Program = null }));

        Assert.False(ex.IsTransient);
    }

    [Fact]
    public async Task GetUsageAsync_Throws_Transient_WhenProgramClosesEarly()
    {
        UsageUnavailableException ex = await AssertUnavailable(CreateClient(Init));

        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task GetUsageAsync_Throws_Transient_WhenProgramCannotStart()
    {
        UsageUnavailableException ex = await AssertUnavailable(
            CreateClient(new FakeCli { Failure = new Win32Exception(5) }));

        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task GetUsageAsync_PropagatesCancellation()
    {
        using CancellationTokenSource cts = new();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateClient(Init).GetUsageAsync(cts.Token));
    }

    private sealed class FakeCli : IClaudeCli
    {
        public string? Program { get; init; } = @"C:\claude.exe";

        public string[] Lines { get; init; } = [];

        public Exception? Failure { get; init; }

        public string? FindProgram() => Program;

        public async IAsyncEnumerable<string> RunUsageAsync(
            string program, [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            if (Failure is not null)
            {
                throw Failure;
            }

            foreach (string line in Lines)
            {
                ct.ThrowIfCancellationRequested();
                yield return line;
            }
        }
    }
}
