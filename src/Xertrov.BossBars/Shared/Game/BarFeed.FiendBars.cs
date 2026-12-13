// Stream-only actor projection snapshots. Game memory is read only on the game thread, after the native update.
using System.Diagnostics;
using Fahrenheit.FFX;
using Fahrenheit.FFX.Battle;
using static Xertrov.BossBars.BarGame;

namespace Xertrov.BossBars;

internal readonly record struct FiendBattle(int epoch, bool active, bool menu, bool help);

public sealed unsafe partial class BarFeed {
    private readonly object _fiend_lock = new();
    private readonly FiendBarActor[] _fiend_published = new FiendBarActor[FiendBars.SLOT_COUNT];
    private readonly int[] _fiend_damage = new int[FiendBars.SLOT_COUNT];
    private readonly string?[] _fiend_names = new string?[FiendBars.SLOT_COUNT];
    private readonly int[] _fiend_ids = new int[FiendBars.SLOT_COUNT];
    private FiendBattle _fiend_battle;
    private int _fiend_epoch;
    private bool fiend_bars_enabled => _host.renderer?.fiends_enabled ?? false;

    internal FiendBattle osd_fiend_actors(Span<FiendBarActor> dst) {
        lock (_fiend_lock) {
            _fiend_published.AsSpan().CopyTo(dst);
            return _fiend_battle;
        }
    }

    private void fiend_new_battle() {
        _fiend_epoch++;
        Array.Clear(_fiend_damage);
        Array.Clear(_fiend_names);
        Array.Clear(_fiend_ids);
        lock (_fiend_lock) { Array.Clear(_fiend_published); _fiend_battle = new(_fiend_epoch, false, false, false); }
    }

    /// <summary>Per update (PostUpdate, game thread): the fiend plates' snapshot.</summary>
    public void tick_post() {
        if (!fiend_bars_enabled) {
            if (_fiend_battle.active) { fiend_new_battle(); }
            return;
        }
        try { fiend_read(); }
        catch (Exception e) {
            if (_fiend_battle.active) { _logger.Error($"fiend bars: {e.Message}"); }
            fiend_new_battle();
        }
    }

    public static double fiend_clock_ms() => Stopwatch.GetTimestamp() * (1000d / Stopwatch.Frequency);

    private void fiend_read() {
        double sample_ms = fiend_clock_ms();
        int bs = battle_state();
        Chr* actors = bs is 1 or 2 ? Globals.Battle.player_characters : null;
        (bool menu, uint targets) = actors != null ? battle_targets() : (false, 0u);
        bool help = actors != null && battle_help_band_up();
        bool sin = _hpbars.inside_sin;
        if (actors != null && !sin) {
            for (int i = 20; i < 28; i++) {
                if (actors[i].in_battle != 0 && HpBarIds.is_pagoda(actors[i].chr_id)) { sin = true; break; }
            }
        }
        // The actor table is owned by this game-thread update and already read directly here.
        // Capture lethal flags before locking publication; do not construct a per-KO GuardedMem.
        uint overkills = 0;
        if (actors != null) {
            for (int i = 0; i < FiendBars.SLOT_COUNT; i++) {
                Chr* c = actors + i + 20;
                if (c->ram.hp <= 0 && (_fiend_damage[i] > 0 || c->stat_death != 0)
                    && ((byte*)c)[CHR_OVERKILL] != 0) {
                    overkills |= 1u << i;
                }
            }
        }
        lock (_fiend_lock) {
            for (int i = 0; i < _fiend_published.Length; i++) {
                FiendBarActor old = _fiend_published[i];
                int hit = _fiend_damage[i];
                _fiend_damage[i] = 0;
                if (actors == null) { _fiend_published[i] = old with { live = false, target = false }; continue; }
                int slot = i + 20;
                Chr* c = actors + slot;
                byte* raw = (byte*)c;
                int id = c->chr_id, hp = c->ram.hp, max = c->ram.max_hp;
                bool in_battle = c->in_battle != 0, shown = raw[CHR_SHOWN] != 0;
                bool present = in_battle && shown;
                if (HpBarIds.listed(id, sin) || hpbars_watched(_hpbars.data, slot) || !is_enemy(c, slot)
                    || (present && hp > 0 && c->stat_cursor == 0)) {
                    _fiend_published[i] = default;
                    continue;
                }
                bool live = FiendBars.eligible(true, present, c->stat_cursor != 0, false, hp, max);
                FiendProjection? projection = FiendBars.project(shown, *(int*)(raw + FIEND_HEAD_X),
                    *(int*)(raw + CHR_NUMBER_Y), *(int*)(raw + CHR_TARGET_X), *(int*)(raw + CHR_COUNTER_Y), sample_ms);
                if (!live) {
                    bool killed = old.live && old.data?.monster_id == id && hp <= 0 && (hit > 0 || c->stat_death != 0);
                    _fiend_published[i] = old.ended(id, killed, hit, (overkills & (1u << i)) != 0, projection);
                    continue;
                }
                if (_fiend_ids[i] != id || _fiend_names[i] == null) {
                    _fiend_names[i] = decode_name(c->ram.name);
                    _fiend_ids[i] = id;
                }
                _fiend_published[i] = FiendBarActor.alive(old, _fiend_names[i]!, id, hp, max,
                    (targets & (1u << slot)) != 0, projection!.Value);
            }
            _fiend_battle = new(_fiend_epoch, actors != null, menu, help);
        }
    }
}
