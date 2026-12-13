// Lane bossodbar (Max 2026-12-02): the boss's Overdrive gauge as a slim bar under the epic boss bar's HP blade.
//
// Data: lane bossod's reading (EnemyOd.cs: Chr+0x5BC / +0x5BD and the MsGetChrLimitBarFlag inputs) feeds EnemyOdBar on
// the game thread; the render thread reads one packed int per enemy slot. Show-when: the bar exists while the game
// would show its own enemy limit bar (EnemyOd.shown). Once seen it stays through the script's camera moves (the game
// hides its bar then; ours keeps the last value, so the helper row under it does not jump each camera cut) and through
// the boss's death (the bars fade out together). The script clearing the bar flag (property 137) or a new battle
// removes it. Visual only (Max: HP/boss/OD bars are stream visuals): nothing here reaches MCP, readouts or events.
//
// Lane bossodbar2 (review r1): the rules the draw code kept to itself are pure and tested here. HpOdHold says which
// gauge a bar draws and whether its OD row is open (live, ending, cleared while living); HpOdOpen snaps on a fight's
// first frame after its reset; the full gauge's halo (HpOdLayout.halo) never crosses the bars' next edge above or
// below it; HpOdColours.look is one frame's fill and glow colours.
//
// Colours: FFX's own gauge (TOBtlDrawStatusLimitGauge 0x008960e0, the drawer of the party's and the enemies' Overdrive
// bars; research/ffx/2026-12-01-boss-overdrive-gauge.md "Vanilla colours"): a black frame, a 26,26,26 track at half
// alpha, the fill a left-to-right gradient 255,210,0 -> 255,138,0 across the filled part, solid 255,83,0 when full with
// a glow sprite pulsing at alpha 96 + 32 cos(3 t) / 128.

using System.Numerics;

namespace Xertrov.BossBars;

/// <summary>One boss's gauge for the bar. <c>has</c> false: no bar. Whether the game shows its own bar right now (a
///     camera move hides it, the boss is dead or gone) is not part of it: the bar keeps the last value either way, so
///     the draw never needed it (lane bossodbar2 N1: the packed <c>shown</c> bit had no reader).</summary>
public readonly record struct OdGauge(int charge, int max) {
    public bool has => max >= 1;
    public bool full => max >= 1 && charge >= max;
    public float frac => max < 1 ? 0 : Math.Clamp(charge / (float)max, 0f, 1f);

    /// <summary>One int for the render thread (0: none): bit 24 set, max and charge in the low bytes.</summary>
    public int pack() => !has ? 0 : 1 << 24 | Math.Clamp(max, 1, 255) << 8 | Math.Clamp(charge, 0, 255);

    public static OdGauge unpack(int v) => (v & 1 << 24) == 0 ? default : new OdGauge(v & 0xFF, (v >> 8) & 0xFF);
}

/// <summary>
///     The bar's gauge per enemy slot (EnemyOd.SLOT_FIRST..SLOT_LAST), written on the game thread each update, read on
///     the render thread (one int per slot, no tearing). Rules: shown (EnemyOd.shown) latches the value; a boss whose
///     bar flag is set but whose bar the game hides now (the cam flag or the other gate inputs), or a boss dead or out
///     of the battle, keeps the last value; the bar flag cleared on a living actor in the battle removes it (the
///     script took the gauge away). <see cref="arm"/> (a new battle, a load, the title; BattleStartEdge) clears every slot.
/// </summary>
public sealed class EnemyOdBar {
    private const int N = EnemyOd.SLOT_LAST - EnemyOd.SLOT_FIRST + 1;
    private readonly int[] _v = new int[N];

    public void arm() { for (int i = 0; i < N; i++) { Volatile.Write(ref _v[i], 0); } }

    public OdGauge get(int slot) =>
        slot is < EnemyOd.SLOT_FIRST or > EnemyOd.SLOT_LAST ? default : OdGauge.unpack(Volatile.Read(ref _v[slot - EnemyOd.SLOT_FIRST]));

    /// <summary>One update's reading of <paramref name="slot"/>; returns what the bar now holds.</summary>
    public OdGauge step(int slot, EnemyOdRaw r) {
        if (slot is < EnemyOd.SLOT_FIRST or > EnemyOd.SLOT_LAST) { return default; }
        ref int cell = ref _v[slot - EnemyOd.SLOT_FIRST];
        OdGauge was = OdGauge.unpack(Volatile.Read(ref cell));
        OdGauge now;
        if (EnemyOd.shown(r)) { now = new OdGauge(Math.Clamp(r.charge, 0, 255), Math.Clamp(r.max, 1, 255)); }
        else if (!r.in_battle || r.dead || (r.bar_flag && r.max >= 1)) { now = was; }   // hidden, dead or gone: the last value stays
        else { now = default; }   // alive, in the battle, and the script cleared the bar (or its max): gone
        Volatile.Write(ref cell, now.pack());
        return now;
    }
}

/// <summary>What one bar's OD row shows this frame: the gauge to draw (<c>has</c> false: nothing) and whether the row
///     is wanted open.</summary>
public readonly record struct HpOdHoldFrame(OdGauge gauge, bool open);

/// <summary>
///     The keep-last-gauge rule of one bar's OD row (render thread; one per boss). <see cref="update"/> takes the game
///     side's gauge this frame and whether the bars' model still publishes a fight. A gauge the game side has is drawn
///     as it is and its row is open. Without one, while the fight is published (the script took the bar off a living
///     boss): the row closes, and the last gauge keeps drawing while it eases shut instead of popping off. Ending (the
///     model has nothing: a load, the title, the bars switched off, a new fight before its first read): the last gauge
///     stays and the row keeps the state it was last left in. Open, so the OD bar fades out with the HP bar; closed, it
///     stays closed for that fade (review r1 L1: the row a clear had shut opened again while the HP bars went out).
/// </summary>
public sealed class HpOdHold {
    private OdGauge _last;
    private bool _open;   // the row's wanted state; kept as long as the model has nothing

    /// <summary>A new fight, or the bar's boss changed: nothing is held.</summary>
    public void reset() { _last = default; _open = false; }

    public HpOdHoldFrame update(OdGauge live, bool live_bars) {
        if (live.has) { _last = live; _open = true; }
        else if (live_bars) { _open = false; }
        return new(_last, _open);
    }
}

/// <summary>
///     The OD bar's geometry in design units (1080p pixels, times the bars' scale), from the main plate's top-left: a
///     hexagon of the HP blade's family (the same slant, tip / half-height = HpHerald.TIP / 8), inset by the blade's tip
///     at each end, under the blade's notch ticks (blade bottom 93, ticks to 101). Helpers: when the OD row is open the
///     helper row moves down as it opens (Max: the helpers must not collide with the OD bar). Lane multiboss (Max
///     2026-12-02): helper plates have no OD line (only the Magus Sisters ever had a helper gauge, and they are co-bosses
///     now; research/ffx/2026-12-01-boss-overdrive-gauge.md); a co-boss keeps its own line (HpMultiLayout).
/// </summary>
public static class HpOdLayout {
    public const float Y0 = 105, H = 6, TIP = 6, FRAME = 1;
    public const float BOTTOM = Y0 + H + FRAME;

    /// <summary>The OD bar's inner rect (the fill's span) for the main plate <paramref name="main"/> (pixels).</summary>
    public static ChatRect rect(ChatRect main, float s) =>
        new(main.x0 + HpHerald.TIP * s, main.y0 + Y0 * s, main.x1 - HpHerald.TIP * s, main.y0 + (Y0 + H) * s);

    /// <summary>The frame's extra height below the main plate as it opens (design units).</summary>
    public static float extra_h(float open) => (BOTTOM - HpBarLayout.H) * Math.Clamp(open, 0, 1);

    // ---- the full gauge's glow (lane bossodbar2, review r1 N3: the halo never crosses the bars' next edge) ----
    /// <summary>The halo's reach beyond the frame where nothing is near (design units): three stacked rings, a third
    ///     each. Sideways (past the bar's points, inside the plate) it always reaches this far.</summary>
    public const float HALO = 4.8f;
    /// <summary>The clear space kept between the halo and the edge it stops at.</summary>
    public const float HALO_GAP = 1;

    /// <summary>The halo's reach up and down beyond the frame (pixels): at most HALO x s, and never across the bars'
    ///     next edge above (<paramref name="above_y"/>) or below (<paramref name="below_y"/>), HALO_GAP x s clear of it
    ///     (NaN: no edge within reach). <paramref name="top"/> and <paramref name="bottom"/> are the frame's own edges.</summary>
    public static (float up, float down) halo_reach(float top, float bottom, float above_y, float below_y, float s) {
        float full = HALO * s;
        float up = float.IsNaN(above_y) ? full : Math.Clamp(top - above_y - HALO_GAP * s, 0, full);
        float down = float.IsNaN(below_y) ? full : Math.Clamp(below_y - bottom - HALO_GAP * s, 0, full);
        return (up, down);
    }

    /// <summary>The OD bar's outline in <paramref name="o"/> (6 points, HpHerald.blade's order) grown <paramref name="up"/>
    ///     above, <paramref name="down"/> below and <paramref name="side"/> at its points (pixels): with the three equal
    ///     it is HpHerald.blade's grown blade. The points take the larger of up and down, so a halo kept off the rows
    ///     above and below it still spreads past the bar's ends.</summary>
    public static void halo(Span<Vector2> o, float x0, float x1, float y0, float y1, float t, float up, float down, float side) {
        float m = (y0 + y1) / 2, gt = side * 4 / 3;
        o[0] = new(x0 - gt, m);
        o[1] = new(x0 + t - up / 3, y0 - up);
        o[2] = new(x1 - t + up / 3, y0 - up);
        o[3] = new(x1 + gt, m);
        o[4] = new(x1 - t + down / 3, y1 + down);
        o[5] = new(x0 + t - down / 3, y1 + down);
    }

    /// <summary>The main bar's OD halo's edges (pixels): the notch ticks' bottom above; below, the nearest of the
    ///     helper plates' rim (<paramref name="p"/> places the row under the plate, pushed clear of the OD
    ///     bar; in a co-boss fight it slides to <paramref name="mp"/>'s centred row as the co-boss row opens,
    ///     <paramref name="co_open"/> 0..1) and, where there is one, the co-boss row's top; else none (NaN).</summary>
    public static (float above, float below) main_room(HpBarPlace p, HpMultiPlace mp, int helpers, int co, float co_open, float s) =>
        main_room(p, mp, helpers, co, co_open, mp.co.y0, s);

    /// <summary>As above with the co-boss row's top as drawn this frame (<paramref name="co_top"/>; HpMultiLayout.co_top:
    ///     a primary swap draws a changing plate's incoming copy above the row, drifting down into place).</summary>
    public static (float above, float below) main_room(HpBarPlace p, HpMultiPlace mp, int helpers, int co, float co_open, float co_top, float s) {
        float below = float.NaN;
        if (helpers > 0) {
            float hy = p.helpers.y0 + (mp.helpers.y0 - p.helpers.y0) * Math.Clamp(co_open, 0, 1);
            below = hy + HpHerald.HELPER_RIM_TOP * s;
        }
        if (co > 0 && co_open > 0 && (float.IsNaN(below) || co_top < below)) { below = co_top; }
        return (p.main.y0 + HpHerald.NOTCH_BOTTOM * s, below);
    }
}

/// <summary>FFX's own Overdrive gauge colours (0xRRGGBB; TOBtlDrawStatusLimitGauge 0x008960e0's vertex colours, PS2
///     alpha 0x80 = 1).</summary>
public static class HpOdColours {
    /// <summary>The frame: 0x80000000, opaque black, 2 PS2 units round the gauge.</summary>
    public const uint FRAME = 0x000000;
    /// <summary>The empty track: 0x401a1a1a (26,26,26 at alpha .5; over the black frame it reads 13,13,13 live).</summary>
    public const uint TRACK = 0x1A1A1A;
    public const float TRACK_A = 0.5f;
    /// <summary>The filling gauge: 0x8000d2ff at its left end to 0x80008aff at the fill's right end.</summary>
    public const uint FILL_LEFT = 0xFFD200, FILL_RIGHT = 0xFF8A00;
    /// <summary>The full gauge: 0x800053ff, solid.</summary>
    public const uint FULL = 0xFF5300;

    /// <summary>The full gauge's glow (0.5..1): the game's alpha round(96 + 32 cos(3 t)) / 128, t its app time in
    ///     seconds (here the render clock, ms).</summary>
    public static float glow(double now_ms) => (float)((96 + 32 * Math.Cos(3 * now_ms / 1000)) / 128);

    /// <summary>One frame's fill and glow colours: the fill's left and right ends and the halo's strength (0: no
    ///     halo). With <paramref name="mix"/> 0 (not full, or not drawn full yet) it is the vanilla gradient and no
    ///     glow; as the full colour comes in both ends turn the vanilla full colour and the glow's pulse fades in with it.</summary>
    public static OdLook look(float mix, double now_ms) {
        if (mix <= 0) { return new(FILL_LEFT, FILL_RIGHT, 0); }
        return new(HpPhase.mix(FILL_LEFT, FULL, mix), HpPhase.mix(FILL_RIGHT, FULL, mix), glow(now_ms) * mix);
    }
}

/// <summary>What HpOdColours.look says for one frame: the fill's left and right colours (0xRRGGBB) and the halo's
///     strength.</summary>
public readonly record struct OdLook(uint left, uint right, float glow);

/// <summary>The OD fill's animation (render clock): the first value shows at once; a change eases out from what is
///     drawn (RISE_MS up, FALL_MS down: a spend drains, it does not jump), a new target mid-ease starts from the drawn
///     value. <see cref="full_mix"/>: the full colour comes in over FULL_MS once the drawn fill reaches the end.</summary>
public sealed class HpOdAnim {
    public const double RISE_MS = 600, FALL_MS = 700, FULL_MS = 250;
    private bool _seen;
    private float _from, _target;
    private double _start, _dur, _full_since = double.NaN;

    public void reset() { _seen = false; _full_since = double.NaN; }

    public float update(float target, double now) {
        target = Math.Clamp(target, 0f, 1f);
        if (!_seen) {
            _seen = true;
            _from = _target = target;
            _dur = 0;
        }
        else if (target != _target) {
            _from = fill(now);
            _start = now;
            _dur = target > _from ? RISE_MS : FALL_MS;
            _target = target;
        }
        return fill(now);
    }

    public float fill(double now) {
        if (_dur <= 0) { return _target; }
        double p = (now - _start) / _dur;
        if (p >= 1) { _dur = 0; return _target; }
        double e = 1 - Math.Pow(1 - Math.Max(0, p), 3);
        return (float)(_from + (_target - _from) * e);
    }

    /// <summary>0..1, how far the fill has turned the full colour (0 while it is not full or not drawn full yet).</summary>
    public float full_mix(bool full, double now) {
        if (!full || !_seen || fill(now) < 0.999f) { _full_since = double.NaN; return 0; }
        if (double.IsNaN(_full_since)) { _full_since = now; }
        return (float)Math.Clamp((now - _full_since) / FULL_MS, 0, 1);
    }
}

/// <summary>One bar's OD row open factor (0..1, render clock): eases over OPEN_MS (smoothstep) as the bar appears or
///     goes, so the helper row slides instead of jumping. The first update after <see cref="reset"/> (a new fight:
///     nothing of it is on screen yet) goes straight to the wanted value.</summary>
public sealed class HpOdOpen {
    public const double OPEN_MS = 250;
    private double _p, _last = double.NaN;
    private bool _snap = true;   // set by reset: the next update goes straight to its value

    public void reset() { _p = 0; _last = double.NaN; _snap = true; }

    public float update(bool want, double now) {
        double dt = double.IsNaN(_last) ? 0 : Math.Max(0, now - _last);
        _last = now;
        _p = _snap ? (want ? 1 : 0) : Math.Clamp(_p + (want ? dt : -dt) / OPEN_MS, 0, 1);
        _snap = false;
        return ease((float)_p);
    }

    public static float ease(float p) { p = Math.Clamp(p, 0f, 1f); return p * p * (3 - 2 * p); }
}
