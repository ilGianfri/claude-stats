# Contract (consumed): Claude Code `/usage` command

**Status**: `SDKUsageReport` in the [Agent SDK reference](https://code.claude.com/docs/en/agent-sdk/typescript),
marked experimental. Behind `IClaudeCli` (process) and `IUsageClient` (format).

## Command

```
claude.exe -p /usage --output-format stream-json --verbose --safe-mode --no-session-persistence --tools ""
```

- Does not call the model, so it does not consume the plan.
- Claude Code uses and refreshes its own sign-in; this app never touches the credentials.
- Standard input is closed at once; the working directory is the temp folder; 30 s timeout.
- The output can contain account details: never log it.

## Output

One JSON message per line. The report is a member of an assistant message, before the `result` message:

```jsonc
{ "type": "assistant", "usage_report": { "rate_limits": { "limits": [
  { "kind": "session", "percent": 40, "resets_at": "ISO 8601 | null", "severity": "normal",
    "scope": { "model": { "display_name": "…" }, "surface": null } } ] } } }
```

| Condition | Behavior |
|-----------|----------|
| Program not found | Unavailable |
| `result` without a report (signed out, API key, old version): the command still succeeds | Unavailable, sign-in required |
| `rate_limits` or `limits` null, no usable rows, unknown format | Stale, retry with back-off |
| Timeout, early exit, cannot start | Stale, retry with back-off |
