// The boss HP bar's feed (game thread): HpBarsModel (HpBars.Pure.cs) from the enemy actors. The renderer draws from
// osd_hp_bars().
//
// Per update (tick_pre, on PreUpdate): the host's battle edges arrive first (battle_start / battle_end / drop: ff33
// drains its event ring into them, xertrov.bossbars derives them from g_BtlStatus and Fahrenheit's events), then in a
// running battle (battle_state 1/2) the enemy actors are read at most every READ_MS: every enemy slot 20-27 until a bar
// is latched (a Yu Pagoda first, then names decoded only for the actors listed for this fight), after that only the
// latched slots (a latched boss is still read the frame it dies and leaves the battle, lane killfloat). MsSubHP's
// shown damage numbers on enemy slots are summed into the model (on_damage) so a kill floats the game's own number,
// and those that hit the party score their attacker (on_party_damage, lane multiboss). The bar is for viewers: HP and
// max HP are read as they are (no Scan/Sensor gate) and drawn only, never handed to anything else. Nothing here throws
// out.

using Fahrenheit.FFX;
using Fahrenheit.FFX.Battle;
using static Xertrov.BossBars.BarGame;

namespace Xertrov.BossBars;

public sealed unsafe partial class BarFeed {
    private readonly HpBarsModel _hpbars = new();
    private bool _hpbars_started, _hpbars_error_logged;
    private double _hpbars_next_ms;
    private readonly HpBarActor[] _hpbars_actors = new HpBarActor[8];
    private HpBarsData? _hpbars_data;
    private const double HPBARS_READ_MS = 100;

    /// <summary>The bars to draw (render thread; null = none).</summary>
    public HpBarsData? osd_hp_bars() => Volatile.Read(ref _hpbars_data);

    /// <summary>A battle starts (the battle's id, 0 when unknown): a fresh bar.</summary>
    public void battle_start(int scene) {
        _hpbars.battle_start(scene);
        fiend_new_battle();
        _hpbars_next_ms = 0;
        _hpbars_threat.step("battle_start", now_ms);
    }

    /// <summary>The battle ended (won, fled or lost): the bar fades out.</summary>
    public void battle_end() => _hpbars.battle_end();

    /// <summary>A load or the title: nothing carries over.</summary>
    public void drop() { _hpbars.drop(); fiend_new_battle(); }

    /// <summary>An action was used (its command id) or a turn started: the Delta Attack window (HpThreatFeed).</summary>
    public void threat_step(string type, double t, int cmd = -1) => _hpbars_threat.step(type, t, cmd: cmd);

    /// <summary>A shown damage number on the party (<paramref name="attacker"/>: the slot that dealt it, -1 none;
    ///     <paramref name="cmd"/>: optional hit-time command id from the attacker's Chr+0xF5C): the R7 score of the
    ///     co-boss that dealt it (lane multiboss).</summary>
    public void on_party_damage(double t, int amount, int attacker, int cmd = -1) {
        if (!_hpbars.open) { return; }
        if (_hpbars_threat.step("damage", t, "party", amount, attacker, cmd) is { } hit) { _hpbars.dealt(hit.slot, hit.amount, hit.joint); }
    }

    /// <summary>Per update (PreUpdate, game thread), after the host's edges.</summary>
    public void tick_pre() {
        try {
            _host.drain_edges(this);
            int bs = battle_state();
            if (!_hpbars_started) {
                _hpbars_started = true;
                // the mod came up mid-battle: the battle's id is read here, where the edge carries it
                if (bs is 1 or 2 && !_hpbars.open) { _hpbars.battle_start(battle_scene_now() ?? 0); }
            }
            if (bs is 1 or 2 && _hpbars.open) { _host.drain_threat(this); }   // lane multiboss: R7's shown damage
            if (bs is 1 or 2 && _hpbars.open && now_ms >= _hpbars_next_ms) {
                _hpbars_next_ms = now_ms + HPBARS_READ_MS;
                hpbars_read();
            }
            Volatile.Write(ref _hpbars_data, _hpbars.data);
            _hpbars_error_logged = false;
        }
        catch (Exception e) {
            if (!_hpbars_error_logged) {
                _hpbars_error_logged = true;
                _logger.Error($"hp bars: {e.Message} (further errors not logged until one pass succeeds)");
            }
        }
    }

    private void hpbars_read() {
        Chr* chrs = Globals.Battle.player_characters;
        if (chrs == null) { return; }
        bool latched = _hpbars.main_slot >= 0;
        HpBarsData? d = _hpbars.data;
        // before the latch: the inside-Sin cue first (a Yu Pagoda among the enemies), so only actors listed for THIS
        // fight are read and get their names decoded (review r1 N3: Isaaru's / Belgemine's aeons, listed inside Sin
        // only, were decoded every 100 ms for their whole fight)
        bool sin = false;
        if (!latched) {
            for (int i = 20; i <= 27 && i < BTL_ACTOR_COUNT; i++) {
                Chr* c = chrs + i;
                if (c->in_battle != 0 && is_enemy(c, i) && HpBarIds.is_pagoda(c->chr_id)) { sin = true; break; }
            }
        }
        if (latched) { sin = _hpbars.inside_sin; }
        int n = 0;
        for (int i = 20; i <= 27 && i < BTL_ACTOR_COUNT; i++) {
            Chr* c = chrs + i;
            // lane multiboss: after the latch a rank-1 actor not yet on the bars is still read (Anima joins when Seymour
            // summons her); its name is decoded then, once
            bool joiner = false;
            if (latched && !hpbars_watched(d, i)) {
                if (c->in_battle == 0 || !is_enemy(c, i) || c->stat_cursor == 0 || c->ram.hp <= 0
                    || !HpBarsModel.co_candidate(new HpBarActor(i, c->chr_id, c->ram.hp, c->ram.max_hp, null), sin)) { continue; }
                joiner = true;
            }
            // lane killfloat: a killed boss leaves the battle (in_battle 0, stat_death set) in the same read as its HP
            // reaches 0 (live, Yunalesca's last form), so a latched slot is still read once it is dead: the bar sees
            // the 0 and floats the kill. A latched slot neither in battle nor dead is gone (present = false), as before.
            bool dead_here = latched && c->stat_death != 0 && c->ram.hp <= 0;
            if ((c->in_battle == 0 && !dead_here) || !is_enemy(c, i)) { continue; }
            int id = c->chr_id;
            if (!latched && !HpBarIds.listed(id, sin)) { continue; }
            string? name = latched && !joiner ? null : decode_name(c->ram.name);
            // the game's overkill (fix1, Max; research/ffx/2026-11-30-overkill-flag.md): its flag Chr+0xF5F, read
            // through the same readable check as ActFeedback/StatusWatch (N1), and its own compare as a fallback: the
            // threshold counter Chr+0xF60 spent (<= 0) with a threshold Chr+0x5A4 and no g_BtlNoOverkill
            bool ok = overkill_flagged(c);
            bool spent = false;
            if (latched) {
                var g = new BarMem();
                // the threshold is Fahrenheit's ChrRam.overkill_threshold (ram + 0x64 = Chr+0x5A4); the counter has no field
                int counter = (int)g.u32((nint)c + CHR_OVERKILL_HP), threshold = c->ram.overkill_threshold;
                bool off = g.u8((nint)FhUtil.ptr_at<byte>(OFF_NO_OVERKILL)) != 0;
                spent = threshold > 0 && counter <= 0 && !off;   // an unreadable word reads 0: no threshold, no overkill
            }
            // lane multiboss: the game's cursor flag (Chr+0xDD9, as the battle readout's targetable): a co-boss hidden
            // until summoned (Anima) is not latched as one until it turns targetable
            _hpbars_actors[n++] = new HpBarActor(i, id, c->ram.hp, c->ram.max_hp, name, ok, spent, c->stat_cursor != 0);
            if (n == _hpbars_actors.Length) { break; }
        }
        _hpbars.update(_hpbars_actors.AsSpan(0, n), sin, now_ms);
    }

    // ---- lane multiboss: the R7 score (shown damage each co-boss dealt the party) ----
    // From the host's damage numbers with the attacker read at hook time (Chr+0xDED) and Delta Attack's command id
    // (HpJoint): either action_used's command id (ff33.control) or a host without action events passing the hit-time
    // command id via on_party_damage's cmd (read by the standalone from Chr+0xF5C). Its hits are split over the
    // living co-bosses. Visual only: the score feeds the bar.
    private readonly HpThreatFeed _hpbars_threat = new();

    // fix1: the overkill counter Chr+0xF60 (MsCalcCommand resets it to the threshold per command; AfterDamageProcess
    // takes each HP hit off it) and g_BtlNoOverkill (Fahrenheit's battle debug flag never_overkill): BarGame

    /// <summary>Lane killfloat: a damage number the game showed (MsSubHP with flags bit 0, game thread): the bar's kill
    ///     carries it.</summary>
    public void on_damage(int slot, int amount) {
        if (!_hpbars.open || slot is < 20 or > 27) { return; }
        _hpbars.damage(slot, amount);
        if (amount > 0 && fiend_bars_enabled) {
            int i = slot - 20;
            _fiend_damage[i] = (int)Math.Min(int.MaxValue, (long)_fiend_damage[i] + amount);
        }
    }

    private static bool hpbars_watched(HpBarsData? d, int slot) {
        if (d == null) { return false; }
        if (d.main.slot == slot) { return true; }
        foreach (HpBarData c in d.co) { if (c.slot == slot) { return true; } }
        foreach (HpBarData h in d.helpers) { if (h.slot == slot) { return true; } }
        return false;
    }
}
