// Lane multiboss (Max 2026-12-02, notes/multiboss/design.md; gallery ~/served-html/ff33/multiboss): co-boss fights on
// the epic boss bar. Pure half:
//   HpPrimary   which co-boss the big bar shows (R7 "biggest threat, damped": the living co-boss that has dealt the most
//               shown damage to the party takes over once it leads the current one by LEAD and the current one has held
//               HOLD_MS; the primary's KO promotes the top scorer at once; ties keep the current one)
//   HpJoint     the joint moves whose damage is split over the living co-bosses (Delta Attack)
//   HpSwap      the swap and KO-promotion motion on the render clock (sequential fades, the promotion's sweep)
//   HpMultiLayout  layout C's co-boss row and centred helpers, layout D's equal blades (design units, 1080p px)
//   (the fights' group titles are HpHerald's table: HpGroup in HpHerald.Pure.cs)
// Visual only (Max: HP/boss/OD bars are stream visuals): nothing here reaches MCP, readouts or events.

namespace Xertrov.BossBars;

/// <summary>
///     The R7 primary rule (Max's pick, round 2). Indices are into main + co (HpBarsData.boss). Start of battle: index 0
///     (slot order: Mindy, Biran, Seymour), held until a lead is clear. A candidate is a living co-boss; the top scorer
///     takes over when its score exceeds the current primary's x LEAD and the primary has held at least HOLD_MS. The
///     primary's KO promotes the top living scorer at once (ties: the lowest index). AoE hits and the party's
///     targeting never move it (only the damage each co-boss dealt counts).
/// </summary>
public sealed class HpPrimary {
    public const double LEAD = 1.25, HOLD_MS = 6000;
    private int _index;
    private double _since;

    public int index => _index;

    /// <summary>When the current primary took the bar (ms).</summary>
    public double since => _since;

    public void reset(double now) { _index = 0; _since = now; }

    /// <summary>A co-boss joined at index <paramref name="k"/> (main + co order): later indices move up one.</summary>
    public void inserted(int k) { if (_index >= k) { _index++; } }

    /// <summary>One read: the scores and alive flags of main + co; returns the primary (it changed when it differs
    ///     from the last).</summary>
    public int step(ReadOnlySpan<double> score, ReadOnlySpan<bool> alive, double now) {
        int n = Math.Min(score.Length, alive.Length);
        if (n == 0) { return _index; }
        if (_index >= n) { _index = 0; }
        int top = -1;
        for (int i = 0; i < n; i++) {
            if (!alive[i]) { continue; }
            if (top < 0 || score[i] > score[top]) { top = i; }
        }
        if (top < 0) { return _index; }   // all down: the last primary stays (its KO shows)
        if (!alive[_index]) {
            // the KO promotes at once, no hold
            _index = top;
            _since = now;
            return _index;
        }
        // ties keep the current primary (a top that only equals it never takes over)
        if (top != _index && score[top] > score[_index] * LEAD && now - _since >= HOLD_MS) {
            _index = top;
            _since = now;
        }
        return _index;
    }

    /// <summary>The co-boss row at the start: every co-boss (indices 1..n) in slot order.</summary>
    public static int[] initial_row(int co) {
        int[] r = new int[Math.Max(0, co)];
        for (int i = 0; i < r.Length; i++) { r[i] = i + 1; }
        return r;
    }

    /// <summary>The row after the primary moved from <paramref name="was"/> to <paramref name="now"/>: the outgoing
    ///     primary takes the incoming one's plate (nothing slides across the screen).</summary>
    public static int[] swap_row(int[] row, int was, int now) {
        int[] r = (int[])row.Clone();
        for (int i = 0; i < r.Length; i++) {
            if (r[i] == now) { r[i] = was; return r; }
        }
        return r;
    }
}

/// <summary>
///     The joint moves (Delta Attack): the sisters' shared Overdrive. Its damage is credited to each living co-boss
///     equally (design.md R7). Command ids are a kernel table in the top nibble (4 monmagic1, 6 monmagic2; MsGetComData
///     0x0079a4b0, research/ffx/2026-11-23-venom-effect-fps.md) and the record index below: "Delta Attack" is monmagic1
///     records 221 and 262 and monmagic2 record 230 (`ffx kernel export monmagic1|monmagic2`, the player's install,
///     2026-12-02 [verified, data]; which record each sister group casts is not needed). The action_used event carries
///     the command id (TurnLog.cs, MsParseCommand's Chr+0x...).
/// </summary>
public static class HpJoint {
    public const int DELTA_1A = 0x4000 + 221, DELTA_1B = 0x4000 + 262, DELTA_2 = 0x6000 + 230;

    public static bool is_joint(int cmd) => cmd is DELTA_1A or DELTA_1B or DELTA_2;
}

/// <summary>Consumes ordered battle events for the visual threat score. Only an attributed, shown monster hit
///     that damages the party scores; Delta Attack can share the credit until the next action or turn.
///     <para>Lane bossodbar2 (multiboss review r2 N4): "the next action" is any action_used, a party member's
///     included, and the rule stays. Closing on the acting side alone may not be enough: action_used is pushed on
///     the sign window's open edge with a readable title (TurnLog.cs), and turn_start when a sampled, valid
///     g_BtlTurnActor change is seen (ControlModule.cs), so a party counter landing inside a Delta cast could shut
///     the window through turn_start as well, if the counter also shows up as such a change. That has not been
///     observed: no capture shows a counter inside a cast at all (notes/multiboss/fix1-live-events.json,
///     fix1b-delta-live.txt: nothing between the Delta action and its hits). Change it on a capture that shows
///     one, for both events at once.</para></summary>
public sealed class HpThreatFeed {
    // The next action/turn normally closes the window. This cap only guards against a missing boundary.
    // A live Dark Magus cast delivered hits as late as 57 s after its action event.
    private const double JOINT_SAFETY_MS = 90_000;
    private double _joint_until = double.NegativeInfinity;

    public (int slot, int amount, bool joint)? step(string? type, double now, string? side = null, int amount = 0,
                                                   int attacker = -1, int cmd = -1) {
        switch (type) {
            case "action_used": _joint_until = HpJoint.is_joint(cmd) ? now + JOINT_SAFETY_MS : double.NegativeInfinity; break;
            case "battle_start": case "turn_start": _joint_until = double.NegativeInfinity; break;
            case "damage" when side == "party" && amount > 0 && attacker is >= 20 and <= 27:
                return (attacker, amount, now < _joint_until || HpJoint.is_joint(cmd));
        }
        return null;
    }
}

/// <summary>What a swap shows this frame: the outgoing content's alpha and vertical drift (design units), the
///     incoming one's, the fill crossfade (0 old .. 1 new) and the incoming fill's sweep (1: its full value; a promotion
///     sweeps it up from empty).</summary>
public readonly record struct HpSwapFrame(float out_a, float out_dy, float in_a, float in_dy, float mix, float sweep) {
    public static readonly HpSwapFrame Still = new(0, 0, 1, 0, 1, 1);
    public bool running => out_a > 0.001f || in_a < 0.999f || mix < 0.999f || sweep < 0.999f;
}

/// <summary>
///     The primary's change on the render clock (design.md "Swaps (C)"): the main bar's content (name, numbers, OD)
///     fades out over the first 45 % and in over the last 45 % of SWAP_MS with a DRIFT-unit drift, the fill crossfades;
///     the row's plate does the same sequential fade. A KO promotion: the outgoing primary's KO plays on the main bar
///     for at least KO_HOLD_MS first (its float and shatter), then the hand-off runs over PROMO_MS with the incoming fill
///     sweeping up from empty. Layout D's lit blade crossfades over LIGHT_MS.
/// </summary>
public sealed class HpSwap {
    public const double SWAP_MS = 400, PROMO_MS = 900, KO_HOLD_MS = 800, LIGHT_MS = 300;
    public const float OUT_END = 0.45f, IN_START = 0.55f, DRIFT = 6;
    private double _start = double.NegativeInfinity;
    private bool _promo;
    private double _hold;
    private int _from = -1, _to = -1;

    public int from => _from;
    public int to => _to;
    public bool promo => _promo;

    public void reset() { _start = double.NegativeInfinity; _from = _to = -1; _promo = false; _hold = 0; }

    /// <summary>The primary changed from <paramref name="from"/> to <paramref name="to"/>; <paramref name="promo"/>: the
    ///     outgoing primary is down (a KO hand-off). <paramref name="remaining"/> is the outgoing float time in ms.</summary>
    public void start(int from, int to, bool promo, double now, double remaining = 0) {
        _from = from;
        _to = to;
        _promo = promo;
        _hold = promo ? Math.Max(KO_HOLD_MS, remaining) : 0;
        _start = now;
    }

    /// <summary>The content shown in the main bar's place now: the outgoing primary until the promotion's KO hold
    ///     ends (then the incoming one), else the incoming one (both are drawn while <see cref="frame"/> runs).</summary>
    public double total => _promo ? _hold + PROMO_MS : SWAP_MS;

    public bool active(double now) => now - _start >= 0 && now - _start < total;

    /// <summary>The swap's progress 0..1 (the promotion's KO hold counts as 0).</summary>
    public float progress(double now) {
        double t = now - _start;
        if (t < 0) { return 1; }
        if (_promo) { t -= _hold; if (t < 0) { return 0; } return (float)Math.Clamp(t / PROMO_MS, 0, 1); }
        return (float)Math.Clamp(t / SWAP_MS, 0, 1);
    }

    public HpSwapFrame frame(double now) {
        if (!active(now)) { return HpSwapFrame.Still; }
        float p = progress(now);
        float oa = 1 - HpPhase.smooth(p / OUT_END), ia = HpPhase.smooth((p - IN_START) / (1 - IN_START));
        float ody = DRIFT * HpPhase.smooth(p / OUT_END), idy = -DRIFT * (1 - ia);
        float mix = HpPhase.smooth(p);
        // the promotion: the incoming fill sweeps up from empty over the hand-off's last 70 % (ease-out)
        float sweep = _promo ? HpPhase.ease_out((p - 0.3) / 0.7) : 1;
        return new HpSwapFrame(oa, ody, ia, idy, mix, sweep);
    }

    /// <summary>Layout D: how lit blade <paramref name="i"/> is (0..1): the primary's lights up over LIGHT_MS while
    ///     the last one's goes out (no KO hold: a KO greys the blade in place).</summary>
    public float light(int i, int primary, double now) {
        double t = now - _start;
        float p = t < 0 ? 1 : (float)Math.Clamp(t / LIGHT_MS, 0, 1);
        float e = HpPhase.smooth(p);
        if (i == primary) { return _to == primary && i != _from ? e : 1; }
        if (i == _from && _to == primary) { return 1 - e; }
        return 0;
    }
}

/// <summary>Layout C or D (F7 hpbars.multiboss_layout: C "Lead + row" is LeadRow, D "Peers" is Peers). The member names
///     are saved in players' settings: do not rename them.</summary>
public enum HpMultiStyle : byte { LeadRow, Peers }

/// <summary>Where the bars go in a co-boss fight (pixels). <c>main</c>: the big plate (layout C's Herald bar or layout
///     D's header and blades); <c>co</c>: the co-boss row (C; empty in D); <c>helpers</c>: the helper row, centred.</summary>
public readonly record struct HpMultiPlace(ChatRect main, ChatRect co, ChatRect helpers, float scale, float helper_w, int co_n,
                                           int helper_n);

/// <summary>
///     The co-boss layouts in design units (1080p px, x the bars' scale s), from the main plate (HpBarLayout's place):
///     C (default): the Herald bar unchanged; the co-boss row CO_TOP under it (pushed by the OD row like the helpers),
///     plates half the blade's width ((W - CO_GAP) / 2, CO_GAP apart; one plate centred), CO_H tall; the helpers centred
///     CO_HELPER_GAP under the row. D: the header (group title + subtitle) and one equal blade per co-boss side by side
///     ((W - (n-1) D_GAP) / n), names and HP above, OD lines under; helpers centred under it. Never sized by max HP.
/// </summary>
public static class HpMultiLayout {
    // ---- C: the co-boss row ----
    public const float CO_TOP = 8, CO_H = 50, CO_GAP = 16, CO_HELPER_GAP = 10;
    // the co plate's insides (from its top-left): the slant, the gem, name and numbers, the blade, the OD line
    public const float CO_SLANT = 9, CO_INSET = 16, CO_GEM_X = 20, CO_GEM_Y = 13, CO_GEM_R = 5, CO_NAME_X = 31,
                       CO_TEXT_BASE = 20, CO_NAME_PX = 17, CO_NAME_LS = 2, CO_HP_PX = 19, CO_MAX_PX = 13,
                       CO_BLADE_Y0 = 26, CO_BLADE_H = 10, CO_TIP = 8, CO_RIM = 2.5f, CO_OD_Y0 = 41, CO_OD_H = 4, CO_OD_TIP = 4,
                       CO_OD_FRAME = 0.85f, CO_NAME_GAP = 10;

    // ---- D: peers ----
    public const float D_GAP = 22, D_LABEL_BASE = 82, D_BLADE_Y0 = 89, D_BLADE_Y1 = 103, D_TIP = 12, D_RIM = 3,
                       D_GEM_Y = 76, D_GEM_R = 5, D_NAME_PX = 17, D_NAME_LS = 2, D_HP_PX = 19, D_MAX_PX = 13,
                       D_OD_Y0 = 111, D_OD_H = 5, D_OD_TIP = 5, D_TITLE_PX = 34, D_TITLE_LS = 3.4f;
    /// <summary>D's plate (header + blades + their rims) and the gap to the helpers.</summary>
    public const float D_H = D_BLADE_Y1 + D_RIM, D_HELPER_GAP = 8;

    // Preserve C's original OD push and the settled fallback when there is no co-boss row.
    private const float C_OD_PUSH = 9, C_FALLBACK_HELPER_TOP = 3;
    public static float c_push(float od) => C_OD_PUSH * Math.Clamp(od, 0, 1);
    private static float c_helper_offset(float od) => C_FALLBACK_HELPER_TOP + c_push(od);

    /// <summary>D's OD lines under the blades: the extra height below D_H when open.</summary>
    public static float d_od_extra(float od) => Math.Max(0, D_OD_Y0 + D_OD_H + HpOdLayout.FRAME - D_H) * Math.Clamp(od, 0, 1);

    /// <summary>The bars' height below the main plate's H (design units), for the obstacle test: C's co row and the
    ///     helpers under it, or D's taller plate and the helpers; with <paramref name="od"/> open.</summary>
    public static float extra_h(HpMultiStyle st, int co, int helpers, float od) {
        if (st == HpMultiStyle.Peers) {
            return D_H - HpBarLayout.H + d_od_extra(od) + (helpers > 0 ? D_HELPER_GAP + HpBarLayout.HELPER_H : 0);
        }
        float h = c_push(od) + (co > 0 ? CO_TOP + CO_H : 0);
        if (helpers > 0) { h += (co > 0 ? CO_HELPER_GAP : C_FALLBACK_HELPER_TOP) + HpBarLayout.HELPER_H; }
        return h;
    }

    /// <summary>The co-boss fight's rects for the main plate at <paramref name="main"/> (placed or eased).</summary>
    public static HpMultiPlace at(HpMultiStyle st, float s, ChatRect main, int co, int helpers, float od) {
        float pw = main.x1 - main.x0, cx = (main.x0 + main.x1) / 2;
        ChatRect co_r = default;
        float below;
        if (st == HpMultiStyle.Peers) {
            below = main.y0 + (D_H + d_od_extra(od)) * s + (helpers > 0 ? D_HELPER_GAP * s : 0);
        }
        else if (co > 0) {
            float y0 = main.y1 + (CO_TOP + c_push(od)) * s;
            co_r = new ChatRect(main.x0, y0, main.x1, y0 + CO_H * s);
            below = co_r.y1 + (helpers > 0 ? CO_HELPER_GAP * s : 0);
        }
        else { below = main.y1 + c_helper_offset(od) * s; }
        // helpers: centred (the swappable plate's size contract: HELPER_W x HELPER_H, HELPER_GAP apart), shrunk to fit
        float hw = helpers <= 0 ? 0 : Math.Min(HpBarLayout.HELPER_W * s, (pw - (helpers - 1) * HpBarLayout.HELPER_GAP * s) / helpers);
        float row = helpers <= 0 ? 0 : helpers * hw + (helpers - 1) * HpBarLayout.HELPER_GAP * s;
        var hr = new ChatRect(cx - row / 2, below, cx + row / 2, below + (helpers > 0 ? HpBarLayout.HELPER_H * s : 0));
        return new HpMultiPlace(main, co_r, hr, s, hw, co, helpers);
    }

    /// <summary>C: co plate <paramref name="i"/> of the row (half the blade's width; one plate centred).</summary>
    public static ChatRect co_plate(HpMultiPlace p, int i) {
        float s = p.scale, w = (p.co.x1 - p.co.x0 - CO_GAP * s) / 2;
        if (p.co_n <= 1) {
            float cx = (p.co.x0 + p.co.x1) / 2;
            return new ChatRect(cx - w / 2, p.co.y0, cx + w / 2, p.co.y1);
        }
        // 2 plates: the ends; 3 (a fourth co-boss: none in the game) share the width the same way
        int n = p.co_n;
        float wn = (p.co.x1 - p.co.x0 - (n - 1) * CO_GAP * s) / n;
        if (n == 2) { wn = w; }
        float x0 = p.co.x0 + i * (wn + CO_GAP * s);
        return new ChatRect(x0, p.co.y0, x0 + wn, p.co.y1);
    }

    /// <summary>A co plate's OD line halo's edges (pixels; lane bossodbar2): its own blade's rim above (the plate's top
    ///     is <paramref name="y0"/>), the plate's end below (<paramref name="y1"/>).</summary>
    public static (float above, float below) co_room(float y0, float y1, float s) =>
        (y0 + (CO_BLADE_Y0 + CO_BLADE_H + CO_RIM) * s, y1);

    /// <summary>C: the co-boss row's top as drawn this frame (pixels; lane bossodbar2 fix1, review r1 N1). At rest the
    ///     row's own top (<paramref name="co_y0"/>). While a plate of the row changes occupant in a primary swap
    ///     (<paramref name="changing"/>; draw_co draws its outgoing boss drifting down and its incoming one), the incoming
    ///     copy is drawn <see cref="HpSwapFrame.in_dy"/> design units above that top, drifting down into place, at alpha
    ///     <paramref name="a"/> x in_a: once that is over the draw's own floor (0.002) the copy's top is the row's, rounded
    ///     as the draw rounds it, and never below the row's own top.</summary>
    public static float co_top(float co_y0, float s, bool changing, HpSwapFrame fr, float a) =>
        changing && a * fr.in_a > 0.002f ? MathF.Min(co_y0, MathF.Round(co_y0 + fr.in_dy * s)) : co_y0;

    /// <summary>Layout D's OD line halo's edges (pixels): the blades' rim under the header (<paramref name="box"/> is
    ///     the main plate); below, the helper plates' rim where the helper row is, else none (NaN).</summary>
    public static (float above, float below) d_room(ChatRect box, ChatRect helpers, float s) =>
        (box.y0 + (D_BLADE_Y1 + D_RIM) * s,
         helpers.y1 > helpers.y0 ? helpers.y0 + (HpHerald.HELPER_BAR_Y0 - HpHerald.HELPER_RIM) * s : float.NaN);

    /// <summary>Helper plate <paramref name="i"/> of the centred row.</summary>
    public static ChatRect helper(HpMultiPlace p, int i) {
        float x0 = p.helpers.x0 + i * (p.helper_w + HpBarLayout.HELPER_GAP * p.scale);
        return new ChatRect(x0, p.helpers.y0, x0 + p.helper_w, p.helpers.y1);
    }

    /// <summary>D: blade <paramref name="i"/> of <paramref name="n"/> (x0, x1 in pixels): equal widths, D_GAP apart,
    ///     across the main plate's blade span.</summary>
    public static (float x0, float x1) d_blade(ChatRect main, int i, int n, float s) {
        float w = (main.x1 - main.x0 - (n - 1) * D_GAP * s) / Math.Max(1, n);
        float x0 = main.x0 + i * (w + D_GAP * s);
        return (x0, x0 + w);
    }
}
