using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace ClaudeStats.Services;

/// <summary>
/// Finds and runs Claude Code. Its output can contain account details, so it is never logged.
/// </summary>
public sealed class ClaudeCli : IClaudeCli
{
    private const string FileName = "claude.exe";

    // Without the user's hooks, plugins and MCP servers, and without leaving a session behind.
    private static readonly string[] UsageArguments =
    [
        "-p", "/usage", "--output-format", "stream-json", "--verbose",
        "--safe-mode", "--no-session-persistence", "--tools", "",
    ];

    private static readonly string[] EditorFolders = [".vscode", ".vscode-insiders", ".cursor", ".windsurf"];

    private static readonly TimeSpan ExitTime = TimeSpan.FromSeconds(3);

    /// <inheritdoc />
    public string? FindProgram()
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string native = Path.Combine(user, ".local", "bin", FileName);

        return FindInPath()
            ?? (File.Exists(native) ? native : null)
            ?? FindNewest(Path.Combine(roaming, "npm", "node_modules", "@anthropic-ai"), "claude-code*")
            ?? EditorFolders
                .Select(editor => FindNewest(Path.Combine(user, editor, "extensions"), "anthropic.claude-code-*"))
                .FirstOrDefault(path => path is not null)
            // The copy that the Claude desktop app keeps, one folder per version.
            ?? FindNewest(Path.Combine(roaming, "Claude", "claude-code"), "*");
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<string> RunUsageAsync(
        string program, [EnumeratorCancellation] CancellationToken ct)
    {
        ProcessStartInfo start = new(program, UsageArguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            // Not a project of the user, whose files Claude Code would read.
            WorkingDirectory = Path.GetTempPath(),
        };

        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException("Claude Code did not start.");
        try
        {
            // Drained and discarded: a full pipe would block the program.
            process.ErrorDataReceived += static (_, _) => { };
            process.BeginErrorReadLine();
            // Otherwise it would wait for more of the prompt.
            process.StandardInput.Close();

            while (await process.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
            {
                yield return line;
            }
        }
        finally
        {
            Close(process, ct.IsCancellationRequested ? TimeSpan.Zero : ExitTime);
        }
    }

    /// <summary>Waits briefly for the process to exit on its own, then terminates it.</summary>
    /// <param name="process">The process to close.</param>
    /// <param name="wait">How long to wait before terminating it.</param>
    private static void Close(Process process, TimeSpan wait)
    {
        try
        {
            if (!process.WaitForExit(wait))
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It ended in the meantime.
        }
    }

    /// <summary>Looks in PATH, for the .exe only: npm's .cmd shim would need a shell.</summary>
    /// <returns>The full path, or null.</returns>
    private static string? FindInPath() =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, FileName))
            .FirstOrDefault(File.Exists);

    /// <summary>Finds the program in the most recent matching folder (usually one per version).</summary>
    /// <param name="parent">Folder that contains the version folders.</param>
    /// <param name="folderPattern">Pattern of the version folders.</param>
    /// <returns>The full path, or null.</returns>
    private static string? FindNewest(string parent, string folderPattern)
    {
        try
        {
            DirectoryInfo folder = new(parent);
            if (!folder.Exists)
            {
                return null;
            }

            EnumerationOptions options = new()
            {
                RecurseSubdirectories = true,
                MaxRecursionDepth = 6,
                IgnoreInaccessible = true,
            };
            return folder.EnumerateDirectories(folderPattern)
                .OrderByDescending(version => version.LastWriteTimeUtc)
                .Select(version => version.EnumerateFiles(FileName, options).FirstOrDefault()?.FullName)
                .FirstOrDefault(path => path is not null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
