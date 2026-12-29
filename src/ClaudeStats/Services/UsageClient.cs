using System.ComponentModel;
using System.IO;
using System.Text.Json;
using ClaudeStats.Json;
using ClaudeStats.Models;
using Microsoft.Extensions.Logging;

namespace ClaudeStats.Services;

/// <summary>
/// Reads the current usage snapshot from the <c>/usage</c> command of the installed Claude Code, and
/// isolates all knowledge of its output format.
/// </summary>
public sealed class UsageClient : IUsageClient
{
    /// <summary>Longest time to wait for Claude Code to answer.</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(30);

    private readonly IClaudeCli _cli;
    private readonly IClock _clock;
    private readonly ILogger<UsageClient> _logger;

    // A manual refresh during a poll waits instead of starting a second process alongside it.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Initializes the usage client.</summary>
    /// <param name="cli">The installed Claude Code.</param>
    /// <param name="clock">Clock for capture timestamps.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public UsageClient(IClaudeCli cli, IClock clock, ILogger<UsageClient> logger)
    {
        _cli = cli;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<UsageSnapshot> GetUsageAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(ReadTimeout);
            // Finding, starting and closing the program block, so keep them off the UI thread.
            return await Task.Run(() => ReadAsync(timeout.Token), timeout.Token);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Claude Code did not answer within {Timeout}.", ReadTimeout);
            throw new UsageUnavailableException("Timed out waiting for Claude Code.", isTransient: true, ex);
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Claude Code could not be run.");
            throw new UsageUnavailableException("Could not run Claude Code.", isTransient: true, ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Runs the command and reads its messages up to the usage report.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The usage snapshot.</returns>
    private async Task<UsageSnapshot> ReadAsync(CancellationToken ct)
    {
        string program = _cli.FindProgram()
            ?? throw new UsageUnavailableException("Claude Code was not found on this PC.", isTransient: false);

        await foreach (string line in _cli.RunUsageAsync(program, ct))
        {
            using JsonDocument? message = TryParse(line);
            if (message is null)
            {
                continue;
            }

            JsonElement root = message.RootElement;
            if (root.TryGetProperty("usage_report", out JsonElement report)
                && report.ValueKind == JsonValueKind.Object)
            {
                return CreateSnapshot(report);
            }

            // The report comes before the result, and only with the sign-in of a plan. Otherwise the
            // command succeeds without it, and does not say why.
            if (root.TryGetProperty("type", out JsonElement type)
                && type.ValueKind == JsonValueKind.String
                && type.ValueEquals("result"))
            {
                throw new UsageUnavailableException(
                    "Claude Code is not signed in with a Claude plan. See Settings for how to sign in.",
                    isTransient: false);
            }
        }

        _logger.LogWarning("Claude Code closed without a result.");
        throw new UsageUnavailableException("Claude Code closed without an answer.", isTransient: true);
    }

    /// <summary>Converts a usage report into a snapshot.</summary>
    /// <param name="report">The <c>usage_report</c> object.</param>
    /// <returns>The snapshot.</returns>
    private UsageSnapshot CreateSnapshot(JsonElement report)
    {
        UsageReportDto? dto;
        try
        {
            dto = report.Deserialize(AppJsonContext.Default.UsageReportDto);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning("Unexpected usage report format at {Path}.", ex.Path);
            throw new UsageUnavailableException("Unexpected usage report format.", isTransient: true, ex);
        }

        if (dto?.RateLimits?.Limits is not { } limits)
        {
            throw new UsageUnavailableException("Claude Code could not read the limits.", isTransient: true);
        }

        IReadOnlyList<LimitWindow> windows = MapWindows(limits);
        if (windows.Count == 0)
        {
            throw new UsageUnavailableException("No usage data returned.", isTransient: true);
        }

        return new UsageSnapshot { Windows = windows, CapturedAt = _clock.Now };
    }

    /// <summary>Parses a line of output, ignoring anything that is not a JSON object.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The document, or null.</returns>
    private static JsonDocument? TryParse(string line)
    {
        try
        {
            JsonDocument document = JsonDocument.Parse(line);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                return document;
            }

            document.Dispose();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Maps the reported limits to domain windows, skipping incomplete ones.</summary>
    /// <param name="limits">The reported limits.</param>
    /// <returns>The parsed windows (possibly empty).</returns>
    private static IReadOnlyList<LimitWindow> MapWindows(List<UsageLimitDto> limits)
    {
        List<LimitWindow> windows = [];
        foreach (UsageLimitDto limit in limits)
        {
            if (limit.Percent is not { } percent || limit.ResetsAt is not { } resetsAt)
            {
                continue;
            }

            (WindowKind kind, string label) = DescribeLimit(limit);
            windows.Add(new LimitWindow
            {
                Kind = kind,
                Label = label,
                Utilization = percent / 100.0,
                ResetsAt = resetsAt.ToLocalTime(),
            });
        }

        return windows;
    }

    /// <summary>Derives a window kind and dynamic display label from a limits[] entry.</summary>
    /// <param name="limit">The limit entry.</param>
    /// <returns>The mapped kind and a human-readable label.</returns>
    private static (WindowKind Kind, string Label) DescribeLimit(UsageLimitDto limit)
    {
        string? scopeName = limit.Scope?.Model?.DisplayName ?? limit.Scope?.Surface?.DisplayName;
        return limit.Kind switch
        {
            "session" => (WindowKind.FiveHour, "5-hour"),
            "weekly_all" => (WindowKind.Weekly, "Weekly"),
            "weekly_opus" => (WindowKind.WeeklyOpus, "Weekly (Opus)"),
            "weekly_scoped" => (WindowKind.Unknown,
                scopeName is { Length: > 0 } ? $"Weekly ({scopeName})" : "Weekly (scoped)"),
            _ => (WindowKind.Unknown, scopeName is { Length: > 0 } ? scopeName : Prettify(limit.Kind)),
        };
    }

    /// <summary>Turns a snake_case kind into a title-cased label (e.g. "weekly_all" → "Weekly All").</summary>
    /// <param name="kind">The raw kind string.</param>
    /// <returns>A human-readable label.</returns>
    private static string Prettify(string? kind)
    {
        if (string.IsNullOrEmpty(kind))
        {
            return "Other";
        }

        IEnumerable<string> words = kind.Split('_')
            .Where(part => part.Length > 0)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]);
        return string.Join(' ', words);
    }
}
