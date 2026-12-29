using System.Text.Json;
using System.Text.Json.Serialization;
using ClaudeStats.Configuration;

namespace ClaudeStats.Json;

/// <summary>
/// System.Text.Json source-generation context for all serialized types in the app.
/// DTOs use explicit <see cref="JsonPropertyNameAttribute"/> where their wire names differ
/// (the usage report of Claude Code uses snake_case).
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(UsageReportDto))]
[JsonSerializable(typeof(TranscriptRecordDto))]
[JsonSerializable(typeof(GitHubReleaseDto))]
public partial class AppJsonContext : JsonSerializerContext
{
}
