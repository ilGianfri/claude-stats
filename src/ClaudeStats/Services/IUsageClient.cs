using ClaudeStats.Models;

namespace ClaudeStats.Services;

/// <summary>
/// Reads the current subscription usage/limit snapshot.
/// </summary>
public interface IUsageClient
{
    /// <summary>Reads the current usage snapshot.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The current usage snapshot.</returns>
    /// <exception cref="UsageUnavailableException">Thrown when a reading cannot be produced.</exception>
    Task<UsageSnapshot> GetUsageAsync(CancellationToken ct);
}
