// Lane hpfloat (Max 2026-11-29): the boss bar's damage float. Max: "when damage is done to the boss (eg 959 damage),
// can we have "-959" float up from the existing HP as it transitions to the new number ... -959 floats up and like
// reveals 1033 below it ... a silky smooth animation".
//
// Pure half (render clock, ms): a hit spawns a delta label exactly over the HP count (same font, size and right edge);
// the label fades in over FADE_IN while the count fades out under it (a crossfade, no pop), then rises and fades out.
// The count eases from the number shown to the new HP under it and shows again as the label lifts off it (the count's
// alpha is 1 minus how much the newest label still covers it). Everything is a function of the clock and the values
// seen, so 30, 60 and 120 fps draw the same picture at the same time; nothing allocates per frame.
//
// Several hits in a row (multi-hit, Quick Hit, overdrives): a hit within MERGE_MS of the newest label's last hit (and
// of the same sign) adds into it ("-959" grows to "-1,918"), so a 4-hit combo reads as one number that grows; a later
// hit starts a new label that pushes the older ones up (each newer label lifts the older ones by `push`, eased); at most
// MAX_LIVE labels are in flight, a fourth fades the oldest out over RETIRE_MS (no pop). A merge renews the label: its
// hold, fade and end run from its LAST hit (the rise from its birth), so a long chain (an overdrive, 8 hits 140 ms
// apart) stays one fully visible total that reads for the whole hold after the last hit (fix1, r1 L1). MERGE_MS is
// shorter than the hold, so a merge always lands on a label at full alpha (never on a fading one: no pop back).
//
// The draw (r1 M1): ImGui truncates text positions (IM_TRUNC in ImFont::RenderText) and rounds font sizes, so passing
// a fractional y does not move the glyphs by a fraction. `place` gives the whole-pixel y to draw at (truncation is
// then a no-op) and the transform for the vertices just drawn: the fractional rise put back, and the swell as a scale
// about the baseline's right end at the count's own font size (no 1 px size jump). With the D3D11 backend's bilinear
// atlas sampling this moves the label smoothly by fractions of a pixel.
//
// Rules: no label for the first value, a new form (a new max HP), or while the form climb owns the number (`suppress`:
// HpBarAnim.form_rising, its delay included). A heal shows "+N" (mint). Stream OSD only; never an MCP readout.
//
// The killing blow (lane killfloat, Max 2026-11-30): the bar's HpKill (HpBars.Pure.cs) carries each kill once (a new
// seq): the HP left before it, the game's own damage number on that read (MsSubHP) and the game's overkill flag. The
// kill always floats, the game's number when it was seen (-9,999 on 300 left), else the HP removed; it replaces the
// HP delta of that change, and on a form change (where the game wrote the next form's HP in the same act, so no 0 was
// ever seen) it floats even though a new max HP otherwise shows nothing. A plain kill floats in the normal look; the
// game's own overkill (its flag or its threshold counter, fix1) floats in the overkill look (HpOverkill.Pure.cs:
// bigger, a gold/white flash, a burst, a short shake and an "OVERKILL" tag). A kill within MERGE_MS of a chain's label
// merges into it and promotes it (a 4-hit chain that kills reads as one total, flashing as the kill lands).
// `remaining` says how long labels still read, so the bar's end fade (HpBarFade) waits for the killing float.

namespace Xertrov.BossBars;

/// <summary>The float's look. Distances in design units (1080p px), times ms. <c>count_ms</c>: the count eases
///     (ease-out cubic) to the new HP.</summary>
public sealed record HpFloatStyle(float rise, double dur_ms, double fade_in_ms, float fade_out_from,
                                  float scale_peak, float glow, double count_ms, float push,
                                  double push_ms, uint dmg_top, uint dmg_bottom, uint dmg_glow, float glow_r);

public static class HpFloatStyles {
    /// <summary>A "Lift" (Max's pick from the gallery's A/B/C): a medium rise with a soft ember glow; the count eases
    ///     quickly under the label.</summary>
    public static readonly HpFloatStyle A = new(rise: 30, dur_ms: 1050, fade_in_ms: 80, fade_out_from: 0.5f,
        scale_peak: 1.06f, glow: 0.55f, count_ms: 450, push: 20, push_ms: 240,
        dmg_top: 0xFFE8BC, dmg_bottom: 0xFF8A3C, dmg_glow: 0xFF6A1E, glow_r: 2.4f);
}

/// <summary>One label this frame: the signed delta, its rise (design units, negative is up, includes the push from
///     newer labels), alpha 0..1, scale (1 = the count's size, about the right end of the baseline) and glow 0..1.</summary>
/// <summary><c>kind</c> (lane killfloat): 0 a hit or heal, 1 a plain kill, 2 an overkill; <c>kt</c> ms since the
///     kill landed on this label (0 for kind 0).</summary>
public readonly record struct HpFloatLabel(int value, float dy, float a, float scale, float glow, byte kind = 0, float kt = 0);

/// <summary>Where the draw puts a label (r1 M1): draw it at the whole pixel <c>y0</c> (ImGui truncates text positions),
///     then <see cref="apply"/> each vertex it added: the fraction <c>fy</c> goes back on, then the swell scales it
///     about the anchor (<c>ax</c>, <c>ay</c>, the baseline's right end, exact coordinates).</summary>
/// <summary><c>fx</c> (lane killfloat fix2): a fractional x the caller drew without (the overkill's shake), put back
///     on the vertices like <c>fy</c>.</summary>
public readonly record struct HpFloatPlace(float y0, float fy, float ax, float ay, float scale, float fx = 0) {
    public System.Numerics.Vector2 apply(System.Numerics.Vector2 p) {
        float x = p.X + fx, y = p.Y + fy;
        return new(ax + (x - ax) * scale, ay + (y - ay) * scale);
    }
}

public sealed class HpFloat {
    public const int SLOTS = 4, MAX_LIVE = 3;
    public const double MERGE_MS = 150, RETIRE_MS = 140;
    /// <summary>How far (design units) a label must rise to uncover the count fully (about the digits' height).</summary>
    public const float COVER_H = 24, REVEAL_FROM = 12;
    public const uint HEAL = HpBarColours.LEAD;

    public const byte HIT = 0, KILL = 1, OVERKILL = 2;

    private struct Slot {
        public double born, last, retire, kill_at;
        public int value;
        public byte kind;
        public bool used;
    }

    private readonly Slot[] _s = new Slot[SLOTS];
    private bool _seen, _was_suppressed;
    private int _max, _hp, _shown, _from, _to, _kill_seq;
    private double _count_start = double.NegativeInfinity;

    public HpFloatStyle style { get; set; } = HpFloatStyles.A;

    /// <summary>The overkill look (lane killfloat; F7 hpbars.overkill_style).</summary>
    public HpOverkillStyle overkill { get; set; } = HpOverkillStyles.Default;

    /// <summary>Only kills float (a helper plate, fix1 L1): hits and heals change the count without a label.</summary>
    public bool kills_only { get; init; }

    public void reset() {
        _seen = false;
        _was_suppressed = false;
        _count_start = double.NegativeInfinity;
        for (int i = 0; i < SLOTS; i++) { _s[i] = default; }
    }

    /// <summary>Feeds this frame's HP. <paramref name="suppress"/>: a form climb owns the number (no label, no ease).
    ///     <paramref name="kill"/>: the bar's last kill (a new seq floats it once; lane killfloat).
    ///     <paramref name="show_kill"/>: this surface owns the float. Other surfaces still consume the seq, so
    ///     changing a boss's plate never replays a kill.</summary>
    public void update(int hp, int max_hp, bool suppress, double now, HpKill kill = default, bool show_kill = true) {
        bool first = !_seen;
        bool killed = !first && kill.seq != _kill_seq && kill.seq > 0;
        _kill_seq = kill.seq;
        if (first || max_hp != _max) {
            // the first value or a new form: no delta (the form change's own animation runs); labels in flight go on.
            // A kill that brought the new form (the game wrote its HP within the killing act) still floats.
            _seen = true;
            _max = max_hp;
            _hp = _from = _to = _shown = hp;
            _count_start = double.NegativeInfinity;
            _was_suppressed = suppress;
            if (killed && show_kill) { spawn_kill(kill, now); }
            return;
        }
        if (hp == _hp) {
            _was_suppressed = suppress;
            if (killed && show_kill) { spawn_kill(kill, now); }
            return;
        }
        // what the viewer saw before this change: the climb's count-up while one ran, else our count
        int before = _was_suppressed ? _shown : count(now);
        int delta = hp - (_was_suppressed ? before : _hp);
        _hp = hp;
        _was_suppressed = suppress;
        if (suppress) {
            _from = _to = hp;
            _count_start = double.NegativeInfinity;
            if (killed && show_kill) { spawn_kill(kill, now); }
            return;
        }
        _from = before;
        _to = hp;
        _count_start = now;
        if (killed) { if (show_kill) { spawn_kill(kill, now); } return; }
        if (delta == 0 || kills_only) { return; }
        spawn(delta, now, HIT);
    }

    private void spawn_kill(HpKill k, double now) =>
        spawn(-Math.Max(1, k.shown), now, k.overkill ? OVERKILL : KILL);

    /// <summary>Ms until every label has finished (0: none in flight). The bar's end fade waits for it.</summary>
    public double remaining(double now) {
        double r = 0;
        for (int i = 0; i < SLOTS; i++) {
            if (!live(i, now)) { continue; }
            Slot s = _s[i];
            double end = s.last + life(s);
            if (!double.IsPositiveInfinity(s.retire)) { end = Math.Min(end, s.retire + RETIRE_MS); }
            r = Math.Max(r, end - now);
        }
        return r;
    }

    private double dur(in Slot s) => s.kind == OVERKILL ? Math.Max(style.dur_ms, overkill.dur_ms) : style.dur_ms;

    // how long the slot lives: an overkill's word (look D) may outlive its number (fix1, Max)
    private double life(in Slot s) => s.kind == OVERKILL ? Math.Max(dur(s), overkill.total_ms) : dur(s);

    /// <summary>The number the draw showed this frame (the climb's count-up while one runs): a hit right after the
    ///     climb then eases from it, with no jump.</summary>
    public void shown(int v) => _shown = v;

    private void spawn(int delta, double now, byte kind) {
        int newest = -1;
        for (int i = 0; i < SLOTS; i++) {
            if (live(i, now) && double.IsPositiveInfinity(_s[i].retire) && (newest < 0 || _s[i].born > _s[newest].born)) { newest = i; }
        }
        if (newest >= 0 && now - _s[newest].last <= MERGE_MS && Math.Sign(_s[newest].value) == Math.Sign(delta)
            && _s[newest].kind == HIT) {
            // a chain's next hit adds in; the kill that ends a chain promotes its label (one total, flashing as it lands)
            _s[newest].value += delta;
            _s[newest].last = now;
            if (kind != HIT) { _s[newest].kind = kind; _s[newest].kill_at = now; }
            return;
        }
        // at most MAX_LIVE in flight: the oldest one still flying fades out
        int flying = 0, oldest = -1;
        for (int i = 0; i < SLOTS; i++) {
            if (!live(i, now) || !double.IsPositiveInfinity(_s[i].retire)) { continue; }
            flying++;
            if (oldest < 0 || _s[i].born < _s[oldest].born) { oldest = i; }
        }
        if (flying >= MAX_LIVE && oldest >= 0) { _s[oldest].retire = now; }
        // a free slot, else the retiring one furthest gone, else the oldest
        int pick = -1;
        for (int i = 0; i < SLOTS && pick < 0; i++) { if (!live(i, now)) { pick = i; } }
        if (pick < 0) {
            for (int i = 0; i < SLOTS; i++) {
                if (!double.IsPositiveInfinity(_s[i].retire) && (pick < 0 || _s[i].retire < _s[pick].retire)) { pick = i; }
            }
        }
        if (pick < 0) {
            for (int i = 0; i < SLOTS; i++) { if (pick < 0 || _s[i].born < _s[pick].born) { pick = i; } }
        }
        _s[pick] = new Slot { born = now, last = now, retire = double.PositiveInfinity, value = delta, used = true,
                              kind = kind, kill_at = kind != HIT ? now : double.NaN };
    }

    private bool live(int i, double now) {
        Slot s = _s[i];
        return s.used && now - s.last < life(s) && now - s.born >= 0 && now - s.retire < RETIRE_MS;
    }

    /// <summary>The count drawn now: from the number shown at the hit to the new HP (ease-out).</summary>
    public int count(double now) {
        double t = now - _count_start;
        if (double.IsNegativeInfinity(_count_start) || t >= style.count_ms) { return _to; }
        if (t <= 0) { return _from; }
        double e = 1 - Math.Pow(1 - t / style.count_ms, 3);
        return (int)Math.Round(_from + (_to - _from) * e);
    }

    /// <summary>The count's alpha: 1 minus how much a live label still covers it. A label covers it by its alpha
    ///     until it has risen REVEAL_FROM units, then less and less until COVER_H (smoothstep), so the two numbers
    ///     never show half over each other a few pixels apart (they crossfade in place, then the label lifts off).</summary>
    public float count_alpha(double now) {
        float cover = 0;
        for (int i = 0; i < SLOTS; i++) {
            if (!label(i, now, out HpFloatLabel l)) { continue; }
            cover = MathF.Max(cover, l.a * (1 - HpPhase.smooth((-l.dy - REVEAL_FROM) / (COVER_H - REVEAL_FROM))));
        }
        return 1 - cover;
    }

    /// <summary>Label <paramref name="i"/> (0..SLOTS-1) now, false when that slot draws nothing.</summary>
    public bool label(int i, double now, out HpFloatLabel l) {
        l = default;
        if (!live(i, now)) { return false; }
        HpFloatStyle st = style;
        Slot s = _s[i];
        double age = now - s.born;
        double p = age / st.dur_ms;
        // the hold and fade run from the last hit (a merge renews the label); for a single hit last == born
        double d = dur(s);
        double pf = (now - s.last) / d;
        float fo = s.kind == OVERKILL ? overkill.fade_out_from : st.fade_out_from;
        float a = HpPhase.smooth(age / st.fade_in_ms) * (1 - HpPhase.smooth(Math.Min(1, (pf - fo) / (1 - fo))));
        if (pf >= 1) { a = 0; }   // past the number's own life (an overkill's word may still be up)
        if (!double.IsPositiveInfinity(s.retire)) { a *= 1 - HpPhase.smooth((now - s.retire) / RETIRE_MS); }
        // ease-out, started from rest over the fade-in (no jolt): the label leaves the count gently, then glides up
        float dy = -st.rise * HpPhase.ease_out(p) * HpPhase.smooth(age / (st.fade_in_ms * 1.5));
        float kt = s.kind == HIT ? 0 : (float)Math.Max(0, now - s.kill_at);
        if (s.kind == OVERKILL) {
            // the overkill rises on its own (slower, further) curve from the kill, after a short stamp in place
            dy = -overkill.rise * HpPhase.ease_out((kt - overkill.stamp_ms) / (d - overkill.stamp_ms))
                 * HpPhase.smooth(age / (st.fade_in_ms * 1.5));
        }
        // newer labels push this one up, each eased in over push_ms
        for (int j = 0; j < SLOTS; j++) {
            if (j == i || !live(j, now) || _s[j].born <= s.born) { continue; }
            dy -= st.push * HpPhase.ease_out((now - _s[j].born) / st.push_ms);
        }
        float scale = 1 + (st.scale_peak - 1) * HpPhase.ease_out(p / 0.35);
        float glow = st.glow * a;
        if (s.kind == OVERKILL) { scale = overkill.scale_at(kt); glow = a; }
        l = new HpFloatLabel(s.value, dy, a, scale, glow, s.kind, kt);
        // an overkill label stays while its word reads, even with the number gone (a == 0)
        return a > 0.002f || (s.kind == OVERKILL && overkill.word is { } w && w.at(kt).a > 0.002f);
    }

    /// <summary>The label's text: "-959", "+1,200" (N0, invariant) into <paramref name="buf"/>, no allocation.</summary>
    public static int format(int value, Span<byte> buf) {
        if (buf.Length < 2) { return 0; }
        buf[0] = value < 0 ? (byte)'-' : (byte)'+';
        int n = HpBarText.format_n0(Math.Abs(value), buf[1..]);
        return n > 0 ? n + 1 : 0;
    }

    /// <summary>The draw placement for a label whose exact top is <paramref name="top"/>, swelled by
    ///     <paramref name="scale"/> about (<paramref name="ax"/>, <paramref name="ay"/>).</summary>
    public static HpFloatPlace place(float top, float ax, float ay, float scale, float fx = 0) {
        float y0 = MathF.Floor(top);
        return new HpFloatPlace(y0, top - y0, ax, ay, scale, fx);
    }

    /// <summary>The label's colours (top, bottom, glow): the style's damage tint, or the mint lead's colour on a heal.</summary>
    public (uint top, uint bottom, uint glow) colours(int value) =>
        value > 0 ? (0xD8FFF2u, HEAL, 0x18B48Au) : (style.dmg_top, style.dmg_bottom, style.dmg_glow);

    /// <summary>The label's colours by its kind: an overkill takes the overkill look's.</summary>
    public (uint top, uint bottom, uint glow) colours(in HpFloatLabel l) =>
        l.kind == OVERKILL ? (overkill.top, overkill.bottom, overkill.glow) : colours(l.value);
}
