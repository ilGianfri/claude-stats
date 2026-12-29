using System.Text.Json.Serialization;

namespace ClaudeStats.Json;

/// <summary>What a scoped limit applies to (a model or a surface).</summary>
public sealed class UsageScopeItemDto
{
    /// <summary>Human-readable name (e.g. "Fable").</summary>
    [JsonPropertyName("display_name")]
    public string? DisplayName { get; set; }
}

/// <summary>Scope of a limit entry.</summary>
public sealed class UsageScopeDto
{
    /// <summary>Model the limit is scoped to, if any.</summary>
    [JsonPropertyName("model")]
    public UsageScopeItemDto? Model { get; set; }

    /// <summary>Surface the limit is scoped to, if any.</summary>
    [JsonPropertyName("surface")]
    public UsageScopeItemDto? Surface { get; set; }
}

/// <summary>Wire model for an entry in the <c>limits[]</c> array.</summary>
public sealed class UsageLimitDto
{
    /// <summary>Limit kind (e.g. "session", "weekly_all", "weekly_scoped").</summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    /// <summary>Percentage 0–100.</summary>
    [JsonPropertyName("percent")]
    public double? Percent { get; set; }

    /// <summary>Reset time (ISO 8601).</summary>
    [JsonPropertyName("resets_at")]
    public DateTimeOffset? ResetsAt { get; set; }

    /// <summary>Scope of the limit (present for scoped limits).</summary>
    [JsonPropertyName("scope")]
    public UsageScopeDto? Scope { get; set; }
}

/// <summary>The plan's limits inside a usage report.</summary>
public sealed class UsageRateLimitsDto
{
    /// <summary>The limits, or null when there is nothing to report.</summary>
    [JsonPropertyName("limits")]
    public List<UsageLimitDto>? Limits { get; set; }
}

/// <summary>
/// Wire model for the <c>usage_report</c> of Claude Code's <c>/usage</c> command (SDKUsageReport in
/// the Agent SDK reference, marked experimental). Unknown members are ignored.
/// </summary>
public sealed class UsageReportDto
{
    /// <summary>The plan's limits, or null when Claude Code could not read them.</summary>
    [JsonPropertyName("rate_limits")]
    public UsageRateLimitsDto? RateLimits { get; set; }
}
