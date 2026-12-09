using System.Text.Json;

namespace ProjectWall.Core.Watchdog;

public sealed class CrashLoopGuard
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(15);
    private const int MaxCrashesInWindow = 2;

    private readonly string _stateFilePath;

    public CrashLoopGuard(string logsDir)
    {
        _stateFilePath = Path.Combine(logsDir, "crash_state.json");
    }

    public bool RecordStartupAndCheckSafeMode(DateTimeOffset? nowOverride = null)
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var state = LoadState();

        // Keep only unclosed startup timestamps within the 15-second crash-loop window.
        var recentUnclosed = state.RecentUncleanStarts
            .Where(t => now - t <= Window)
            .ToList();

        var triggerSafeMode = recentUnclosed.Count >= MaxCrashesInWindow;
        recentUnclosed.Add(now);

        SaveState(new CrashState(recentUnclosed));
        return triggerSafeMode;
    }

    public void MarkCleanExit()
    {
        SaveState(new CrashState([]));
    }

    private CrashState LoadState()
    {
        try
        {
            if (!File.Exists(_stateFilePath))
                return new CrashState([]);

            var json = File.ReadAllText(_stateFilePath);
            return JsonSerializer.Deserialize<CrashState>(json) ?? new CrashState([]);
        }
        catch
        {
            return new CrashState([]);
        }
    }

    private void SaveState(CrashState state)
    {
        try
        {
            var dir = Path.GetDirectoryName(_stateFilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var tmp = _stateFilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(state));
            File.Move(tmp, _stateFilePath, overwrite: true);
        }
        catch
        {
            // Crash state persistence must never itself crash the renderer.
        }
    }

    private sealed record CrashState(List<DateTimeOffset> RecentUncleanStarts);
}
