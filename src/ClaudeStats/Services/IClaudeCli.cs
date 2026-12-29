namespace ClaudeStats.Services;

/// <summary>
/// The Claude Code program installed on this PC. It uses its own sign-in: this app never reads,
/// refreshes, or stores the credentials.
/// </summary>
public interface IClaudeCli
{
    /// <summary>Finds the Claude Code executable.</summary>
    /// <returns>The full path, or <see langword="null"/> when it is not installed.</returns>
    string? FindProgram();

    /// <summary>
    /// Runs the <c>/usage</c> command, which does not call the model and so does not consume the plan.
    /// The process is closed when the enumeration ends, is abandoned, or is canceled.
    /// </summary>
    /// <param name="program">Path returned by <see cref="FindProgram"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The output, one JSON message per line.</returns>
    IAsyncEnumerable<string> RunUsageAsync(string program, CancellationToken ct);
}
