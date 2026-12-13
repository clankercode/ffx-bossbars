// Lane bossod: the enemy Overdrive gauge inputs the boss bar needs (the game's own show rule) and the battle start
// edge. ff33.control adds the enemy_od event and readout row in its own EnemyOd partial.

namespace Xertrov.BossBars;

/// <summary>One enemy actor's gauge bytes as read from the game (game side: EnemyOd.cs). <paramref name="present"/>
///     is Chr+0x15 non-zero and <paramref name="scale_nonzero"/> is f32 Chr+0x40 != 0 (MsGetChrLimitBarFlag's unnamed
///     inputs).</summary>
public readonly record struct EnemyOdRaw(bool in_battle, bool dead, int charge, int max, bool bar_flag, bool bar_cam,
                                         bool present, bool scale_nonzero);

public static partial class EnemyOd {
    /// <summary>The game shows this actor's bar: in the battle, alive, both bar flags set, the two unnamed gate
    ///     inputs set and a max of at least 1.</summary>
    public static bool shown(EnemyOdRaw r) =>
        r.in_battle && !r.dead && r.bar_flag && r.bar_cam && r.present && r.scale_nonzero && r.max >= 1;

    /// <summary>The enemy slots the watcher and the readout both cover (fix1 N2: one range). These are the
    ///     monster slots; see research/ffx/2026-11-27-target-all.md.</summary>
    public const int SLOT_FIRST = 20, SLOT_LAST = 27;
}

/// <summary>
///     When the enemy OD watchers (EnemyOdBar, EnemyOdWatch) start a battle over (lane bossodbar2, review r1 N2): on
///     g_BtlStatus's 0 -&gt; non-zero edge (the battle loads), and when the fight states (1, 2) are entered from any
///     other state, so a battle that never read 0 still starts clean. Inside a fight 1 &lt;-&gt; 2 is nothing; the end
///     (0x17..) and the return to 0 do not arm, so a dead boss's gauge stays for the bars' fade.
/// </summary>
public sealed class BattleStartEdge {
    private int _last = -1;

    /// <summary>g_BtlStatus this update; true when a battle starts on it.</summary>
    public bool step(int battle_state) {
        bool start = battle_state != 0 && (_last == 0 || (battle_state is 1 or 2 && _last is not (1 or 2)));
        _last = battle_state;
        return start;
    }
}
