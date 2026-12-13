// The bars' game-side half (game thread): the boss bar model (BarFeed.HpBars.cs), the fiend plates' snapshot
// (BarFeed.FiendBars.cs), the boss Overdrive gauges (below) and the native-OD filter hooks (BarFeed.NativeOd.cs). The host
// owns the events: it calls tick_pre on PreUpdate and tick_post on PostUpdate, passes MsSubHP's shown numbers to
// on_damage / on_party_damage, and hands its battle edges over through IBarFeedHost.drain_edges.

using Fahrenheit.FFX;
using Fahrenheit.FFX.Battle;
using static Xertrov.BossBars.BarGame;

namespace Xertrov.BossBars;

public sealed unsafe partial class BarFeed {
    private readonly IBarFeedHost _host;
    private readonly FhLogger _logger;

    public BarFeed(IBarFeedHost host, FhLogger logger) {
        _host = host;
        _logger = logger;
    }

    private double now_ms => _host.now_ms;

    // ---- the boss Overdrive gauge per enemy slot (lane bossodbar; HpOd.Pure.cs). Render thread reads osd_od ----
    /// <summary>The gauges the boss bar draws. ff33 steps them from its enemy_od watcher; xertrov.bossbars from od_tick.</summary>
    public readonly EnemyOdBar od_bar = new();
    private readonly BattleStartEdge _od_start = new();

    /// <summary>The OD gauge the boss bar draws for <paramref name="slot"/> (render thread). Visual only.</summary>
    public OdGauge osd_od(int slot) => od_bar.get(slot);

    /// <summary>One enemy actor's gauge bytes and bar flags from the live Chr record (MsGetChrLimitBarFlag's inputs,
    ///     research/ffx/2026-12-01-boss-overdrive-gauge.md in ff33).</summary>
    public static EnemyOdRaw enemy_od_raw(Chr* c, int slot) {
        byte* chr = (byte*)c;
        return new(c->in_battle != 0 && is_enemy(c, slot), c->stat_death != 0,
            c->ram.limit_charge, c->ram.limit_charge_max,
            c->ram.stat_limit_bar_flag, c->ram.stat_limit_bar_flag_cam != 0,
            chr[CHR_OD_PRESENT] != 0, *(float*)(chr + CHR_OD_SCALE) != 0f);
    }

    /// <summary>Steps the gauges from the enemy actors (a host without its own OD watcher calls this on PreUpdate).</summary>
    public void od_tick() {
        int bs = battle_state();
        if (_od_start.step(bs)) { od_bar.arm(); }
        if (bs is not (1 or 2)) { return; }
        Chr* chrs = Globals.Battle.player_characters;
        if (chrs == null) { return; }
        for (int i = EnemyOd.SLOT_FIRST; i <= EnemyOd.SLOT_LAST && i < BTL_ACTOR_COUNT; i++) {
            od_bar.step(i, enemy_od_raw(chrs + i, i));
        }
    }
}
