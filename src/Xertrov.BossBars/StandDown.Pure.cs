// When xertrov.bossbars stands down: ff33.control compiles the same bars (Shared/) into its own DLL and draws them
// itself, so with it in the load order this mod hooks and draws nothing (BossBarsModule.init).

namespace Xertrov.BossBars;

public static class StandDown {
    /// <summary>The mod that hosts the same bars itself (its manifest id).</summary>
    public const string FF33_CONTROL_ID = "ff33.control";

    /// <summary>The mod ids loaded this session include ff33.control (ids compare without case).</summary>
    public static bool ff33_loaded(IEnumerable<string?> mod_ids) =>
        mod_ids.Any(id => string.Equals(id?.Trim(), FF33_CONTROL_ID, StringComparison.OrdinalIgnoreCase));
}
