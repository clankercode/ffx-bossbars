// Lane killfloat (Max 2026-11-30): "it should show a bigger flashier animation if we overkill". The overkill float's
// look, pure: every value is a function of ms since the kill landed (kt), so 30, 60 and 120 fps draw the same picture.
// Drawn by McpOsd.HpBars.cs over the HP count, in the boss bar's own Herald style (Barlow numbers, Cinzel tag, gold
// rules): the number stamps in large (a punch past its size, settling), white-hot then the style's gradient, a soft
// flash behind it, a burst of embers/rays from its centre, a short decaying shake and an "OVERKILL" tag over it.
// Three looks for Max's pick (gallery question killfloat_overkill); F7 hpbars.overkill_style 0..3 chooses one.
//
// fix1, Max's answer (2026-11-30): none of A/B/C as is; the default is D "Crimson Radiance", a mix of Radiant (C) and
// Crimson Shatter (B): a crimson number a little larger than before, and the OVERKILL word as its own actor
// (HpOverkillWord): it spawns where the tag sat (just above the number), then rises SLOWER than the number while it
// scales up and blurs a little, so it ends BEHIND the number (drawn beneath it) at about the number's size or a bit
// bigger; it outlives the number; in the second half of its life its letter spacing widens; its fade-out goes with a
// growing blur; its colour moves from gold to orange. A/B/C stay behind the setting. HpOverkillLayout holds the
// geometry the draw uses, so a pure test pins its extent in the OSD safe area (review r1 N3).
//
// fix2, Max's round-2 notes (2026-11-30): the word moves on one smooth curve (an exponential ease-out from its spawn to
// the number's final centre, never back down, no overshoot), every animated value is drawn sub-pixel (HpGlyphPlace),
// its spacing widens from the start slowly then faster until it is gone, its blur is ~10x fix1's, its last 520 ms
// evaporate it (waver, blur, fade), and the number holds twice a normal float (HpOverkillWordStyle, D).
//
// fix3, Max's round-3 notes (2026-11-30): the spacing widens from the kill at a constant ~5% of its late rate and
// accelerates (C1) where it did; it is in em of the word's growing size, so the widening shows while the word grows.
// The blur is gone ("looks a bit tacky (looks much better on 'FINAL FORM')"): a tight FINAL FORM-like trace stays, and
// the word burns away letter by letter on the boss title's burn (HpPhase.burn, burn_rgb, ember) in its last 840 ms.

namespace Xertrov.BossBars;

using System.Numerics;

/// <summary>
///     The overkill look. Times ms from the kill; distances design units (1080p px). <c>scale_peak</c> the punch,
///     <c>scale_rest</c> where it settles (relative to the count's size), over <c>stamp_ms</c>; <c>rise</c> how far it
///     floats after the stamp; <c>flash_*</c> the white-hot fill and the bloom behind it; <c>shake_px</c> the decaying
///     shake of the number and tag; <c>burst</c> particles flying <c>burst_r</c> out (<c>rays</c>: thin streaks, else
///     embers); <c>ring</c> an expanding ring; the tag's text and colour.
/// </summary>
public sealed record HpOverkillStyle(string key, string label, double dur_ms, float fade_out_from, float rise,
                                     double stamp_ms, float scale_peak, float scale_rest,
                                     uint top, uint bottom, uint glow, uint hot,
                                     double flash_ms, float bloom_r,
                                     float shake_px, double shake_ms,
                                     int burst, float burst_r, double burst_ms, bool rays, uint burst_rgb,
                                     bool ring, string tag, uint tag_rgb, float tag_px,
                                     HpOverkillWordStyle? word = null) {
    /// <summary>How long the whole look lasts (the word may outlive the number).</summary>
    public double total_ms => word is { } w ? Math.Max(dur_ms, w.dur_ms) : dur_ms;

    /// <summary>The number's scale at <paramref name="kt"/>: 0.85 -> peak (ease-out over 40% of the stamp) -> rest
    ///     (ease-in-out over the rest of it).</summary>
    public float scale_at(double kt) {
        double up = stamp_ms * 0.4;
        if (kt < up) { return 0.85f + (scale_peak - 0.85f) * HpPhase.ease_out(kt / up); }
        return scale_peak + (scale_rest - scale_peak) * HpPhase.smooth((kt - up) / (stamp_ms - up));
    }

    /// <summary>How white-hot the number is (1 at the kill, 0 after flash_ms; ease-out).</summary>
    public float heat(double kt) => 1 - HpPhase.ease_out(kt / flash_ms);

    /// <summary>The bloom behind the number: alpha 0..1 (up fast, then down over 3 x flash_ms) and its radius factor.</summary>
    public (float a, float r) bloom(double kt) {
        if (kt < 0) { return (0, 0); }
        float up = HpPhase.smooth(kt / 60), down = 1 - HpPhase.smooth((kt - 60) / (flash_ms * 3));
        return (up * down, 0.6f + 0.4f * HpPhase.ease_out(kt / (flash_ms * 2)));
    }

    /// <summary>The shake offset (design units): a damped oscillation, x and y at different rates, 0 after shake_ms.</summary>
    public (float dx, float dy) shake(double kt) {
        if (shake_px <= 0 || kt < 0 || kt >= shake_ms) { return (0, 0); }
        float k = 1 - (float)(kt / shake_ms);
        float amp = shake_px * k * k;
        return (amp * MathF.Sin((float)(kt * 0.11)), amp * 0.6f * MathF.Sin((float)(kt * 0.083 + 1.3)));
    }

    /// <summary>Burst particle <paramref name="i"/> at <paramref name="kt"/>: offset from the number's centre (design
    ///     units), size and alpha; a = 0 when done. Angles and speeds are fixed per index (no random).</summary>
    public HpBurst particle(int i, double kt) {
        if (i < 0 || i >= burst || kt < 0 || kt >= burst_ms) { return default; }
        float u = (float)(kt / burst_ms);
        // golden-angle spread, a little jitter by index; biased upward (the count sits on the blade)
        float ang = i * 2.39996f + 0.37f * MathF.Sin(i * 12.9898f);
        float sp = 0.55f + 0.45f * Fract(MathF.Sin(i * 78.233f) * 43758.547f);
        float d = burst_r * sp * HpPhase.ease_out(u);
        float x = MathF.Cos(ang) * d * 1.6f, y = MathF.Sin(ang) * d * 0.75f - 6 * u;
        float a = (1 - HpPhase.smooth((u - 0.35f) / 0.65f)) * HpPhase.smooth(u / 0.06f);
        float r = (rays ? 1.1f : 1.6f + 1.2f * (1 - sp)) * (1 - 0.5f * u);
        return new HpBurst(x, y, r, a, ang, d);
    }

    /// <summary>The ring: radius factor 0..1 and alpha (0 when off or done).</summary>
    public (float r, float a) ring_at(double kt) {
        if (!ring || kt < 0 || kt >= 420) { return (0, 0); }
        float u = (float)(kt / 420);
        return (HpPhase.ease_out(u), 0.7f * (1 - u) * (1 - u));
    }

    /// <summary>The tag's alpha and its letter spread (1 = at rest; it strikes in from 1.6 over 220 ms after a 40 ms delay).</summary>
    public (float a, float spread) tag_at(double kt) {
        float u = HpPhase.ease_out((kt - 40) / 220);
        return (HpPhase.smooth((kt - 40) / 120), 1 + 0.6f * (1 - u));
    }

    private static float Fract(float v) => v - MathF.Floor(v);
}

/// <summary>
///     The OVERKILL word as its own actor (look D; fix1, Max; curves reworked in fix2 from Max's round-2 notes). Times ms
///     from the kill, sizes CSS px at 1080p, distances design units. Every curve is smooth and monotonic where it moves
///     one way (no step, no overshoot, no integer anywhere; the draw places it at sub-pixel positions):
///     <list type="bullet">
///     <item>Position: its caps' centre glides from its spawn (just over the number, where the classic tag sat) to the
///       number's final centre on an exponential ease-out, <c>g = 1 - exp(-kt / tau_ms)</c>: it starts at about the
///       number's own rise speed, then slows and approaches its final y asymptotically. It never goes back down.</item>
///     <item>Size: <c>px_from</c> to <c>px_to</c> on the same kind of curve (<c>tau_px_ms</c>).</item>
///     <item>Letter spacing (fix3, Max's round 3): in em of the word's current size (it grows <c>px_from</c> to
///       <c>px_to</c>; a fixed gap in design units read as tightening while it grew). From the kill it widens at a
///       constant background rate <c>ls_v0</c> (em/s, about 5% of the late rate); from <c>ls_acc_from</c> the rate
///       accelerates (smoothstep: no kink, C1) to <c>ls_v1</c> by <c>ls_acc_to</c> and keeps it until the word is gone.</item>
///     <item>Halo (design units): a tight soft trace like the FINAL FORM watermark's (copies on two rings, low alpha),
///       0 at the spawn, up to <c>halo_max</c> as it settles. fix2's wide haze is gone (Max: "tacky").</item>
///     <item>Burn (the last <c>fade_ms</c>, the boss title's own BURN_SPAN + BURN_LEN): the letters burn out left to
///       right on <see cref="HpPhase.burn"/> (orange, dark ember, rising, embers off them), the whole word's opacity
///       falls by <c>burn_dim</c>, spacing still widening.</item>
///     </list>
///     Its colour eases from <c>rgb_from</c> (gold) to <c>rgb_to</c> (orange); <c>behind_a</c> is its alpha once it
///     sits behind the number.
/// </summary>
public sealed record HpOverkillWordStyle(double dur_ms, double tau_ms, float px_from, float px_to, double tau_px_ms,
                                         float ls_em, float ls_v0, float ls_v1, double ls_acc_from, double ls_acc_to,
                                         float halo_max, double fade_ms, float burn_dim,
                                         float behind_a, uint rgb_from, uint rgb_to) {
    /// <summary>When the burn starts (ms from the kill).</summary>
    public double fade_from => dur_ms - fade_ms;

    /// <summary>How far the word has glided from its spawn to its final place (0..1, exponential ease-out).</summary>
    public float approach(double kt) => kt <= 0 ? 0 : (float)(1 - Math.Exp(-kt / tau_ms));

    /// <summary>The letter spacing added by <paramref name="kt"/> (em): the integral of a speed that is
    ///     <c>ls_v0</c>, eases (smoothstep) up to <c>ls_v1</c> over ls_acc_from..ls_acc_to, then stays there.</summary>
    public float widen(double kt) {
        if (kt <= 0) { return 0; }
        double s = kt / 1000, a0 = ls_acc_from / 1000, w = (ls_acc_to - ls_acc_from) / 1000;
        double x = Math.Clamp((s - a0) / w, 0, 1);
        // the smoothstep's integral over [0, x] is x^3 - x^4 / 2 (in units of w); past the window it adds w / 2
        double extra = w * (x * x * x - x * x * x * x / 2) + Math.Max(0, s - a0 - w);
        return (float)(ls_v0 * s + (ls_v1 - ls_v0) * extra);
    }

    /// <summary>The spacing's speed (em/s) at <paramref name="kt"/>: never decreasing, C1 (smoothstep ramp).</summary>
    public float widen_speed(double kt) =>
        ls_v0 + (ls_v1 - ls_v0) * HpPhase.smooth((kt - ls_acc_from) / (ls_acc_to - ls_acc_from));

    /// <summary>The word at <paramref name="kt"/>.</summary>
    public HpOverkillWord at(double kt) {
        if (kt < 0 || kt >= dur_ms) { return default; }
        float g = approach(kt);
        float a_in = HpPhase.smooth((kt - 20) / 140);
        float a = a_in * (1 - burn_dim * HpPhase.smooth((kt - fade_from) / fade_ms)) * (1 + (behind_a - 1) * g);
        float px = px_from + (px_to - px_from) * (float)(1 - Math.Exp(-kt / tau_px_ms));
        float em = ls_em + widen(kt);
        float t = HpPhase.smooth(kt / (dur_ms * 0.8));
        return new HpOverkillWord(a, g, px, em * px, halo_max * g * g, t, lerp(rgb_from, rgb_to, t), em);
    }

    /// <summary>Glyph <paramref name="i"/> of <paramref name="n"/> at <paramref name="kt"/>: whole until the burn,
    ///     then the boss title's burn (<see cref="HpPhase.burn"/>, shared: same stagger, per-glyph length, rise and heat).</summary>
    public HpGlyph glyph(int i, int n, double kt) => HpPhase.burn(i, n, kt - fade_from);

    private static uint lerp(uint x, uint y, float t) {
        uint ch(int sh) => (uint)Math.Clamp(MathF.Round(((x >> sh) & 0xFF) + (((y >> sh) & 0xFF) - (float)((x >> sh) & 0xFF)) * t), 0, 255) << sh;
        return ch(16) | ch(8) | ch(0);
    }
}

/// <summary>The word now: alpha, travel 0..1 (spawn -> behind the number), size (CSS px at 1080p), letter spacing
///     (design units; <c>ls_em</c> the same in em of <c>px</c>), the halo's reach (design units), colour progress and
///     colour.</summary>
public readonly record struct HpOverkillWord(float a, float travel, float px, float ls, float halo, float colour_t, uint rgb,
                                             float ls_em = 0);

/// <summary>
///     One glyph placed at an exact sub-pixel position and scale (lane killfloat fix2, Max: "never round any of the
///     pos/scale/kerning values"). ImGui truncates text positions and rounds font sizes, so the draw puts the glyph
///     at the whole pixel <c>o0</c> at a fixed font size, then <see cref="apply"/> moves each vertex it added: the
///     fraction back on and the size as a scale about the glyph's origin (the hpfloat approach: floor + vertex shift,
///     scale by vertex; the backend's bilinear atlas sampling then moves it smoothly).
/// </summary>
public readonly record struct HpGlyphPlace(Vector2 o0, Vector2 at_, float scale) {
    public static HpGlyphPlace at(Vector2 exact, float scale) => new(new(MathF.Floor(exact.X), MathF.Floor(exact.Y)), exact, scale);
    public Vector2 apply(Vector2 v) => at_ + (v - o0) * scale;
}

/// <summary>A box in pixels.</summary>
public readonly record struct HpBox(float x0, float y0, float x1, float y1) {
    public static readonly HpBox Empty = new(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
    public bool empty => x1 < x0;
    public HpBox union(HpBox o) => o.empty ? this : empty ? o
        : new(MathF.Min(x0, o.x0), MathF.Min(y0, o.y0), MathF.Max(x1, o.x1), MathF.Max(y1, o.y1));
}

/// <summary>
///     Where the overkill float's parts go (pixels), the one source for the draw (McpOsd.HpBars.cs overkill_float) and
///     the safe-area test. In: the count's right edge <c>rx</c>, the label's top <c>ltop</c> (the count's top plus its
///     rise), <c>base_off</c> (baseline - top at rest), the number's ImGui size <c>nsz</c> and measured width
///     <c>lw</c>, the label's scale and the OSD scale <c>s</c>.
/// </summary>
public readonly record struct HpOverkillLayout(float ox, float oy, float ax, float ay, float h, float cx, float cy) {
    /// <summary>Cinzel's cap height per em (CSS px): the word is centred on its caps.</summary>
    public const float WORD_CAP = 0.70f;

    public static HpOverkillLayout at(HpOverkillStyle st, double kt, float rx, float ltop, float base_off, float nsz,
                                      float lw, float scale, float s) {
        (float sx, float sy) = st.shake(kt);
        float ox = sx * s, oy = sy * s;
        float ax = rx + ox, ay = ltop + base_off + oy;
        float h = nsz * scale;
        return new HpOverkillLayout(ox, oy, ax, ay, h, ax - lw * scale / 2, ay - h * 0.42f);
    }

    /// <summary>The classic tag's (and the word's spawn) baseline: 3 design units over the number's top.</summary>
    public float tag_base(float s) => ay - h - 3 * s;

    /// <summary>The word's caps centre (y, pixels) for <paramref name="w"/> (fix2, Max: one smooth curve, never back
    ///     down): in screen terms, from its spawn (3 design units over the number's top as it stamps in, where the
    ///     classic tag sat) to the number's final centre (risen by the look's <c>rise</c>, at rest scale), along
    ///     <c>w.travel</c> (the exponential ease-out). It does not follow the number's per-frame rise or shake, so its
    ///     own curve is the whole motion. <paramref name="rest_top"/>: the count's top at rest (no rise).</summary>
    public static float word_centre(HpOverkillStyle st, HpOverkillWord w, float rest_top, float base_off, float nsz, float s) {
        float ay0 = rest_top + base_off, px0 = (st.word?.px_from ?? st.tag_px) * s;
        float spawn = ay0 - nsz * st.scale_at(0) - 3 * s - px0 * WORD_CAP / 2;
        float end = ay0 - st.rise * s - nsz * st.scale_rest * 0.42f;
        return spawn + (end - spawn) * w.travel;
    }

    /// <summary>The word's centre x (pixels): the number's centre at rest, fixed, so neither the stamp's scale nor the
    ///     shake moves it (fix2: its motion is its own curve only).</summary>
    public static float word_cx(HpOverkillStyle st, float rx, float lw) => rx - lw * st.scale_rest / 2;

    /// <summary>The word's baseline for caps of <paramref name="px_px"/> pixels centred on <paramref name="centre"/>.</summary>
    public static float word_base(float centre, float px_px) => centre + px_px * WORD_CAP / 2;

    /// <summary>How far (design units) the burn's embers rise over the word's baseline (HpPhase.ember: 5 + up to 52),
    ///     their glow (3.2 x up to 3 units) and their side drift (9).</summary>
    public const float EMBER_RISE = 57, EMBER_GLOW = 9.6f, EMBER_DRIFT = 9;

    /// <summary>The box the number's glyphs (and glow) fill.</summary>
    public HpBox number(float lw, float scale, float glow) =>
        new(ax - lw * scale - glow, ay - h - glow, ax + glow, ay + h * 0.25f + glow);

    /// <summary>The whole look's extent at <paramref name="kt"/> (pixels): the number, the word or tag (with its blur
    ///     and shadow), the burst, the ring. <paramref name="word_em"/>: the word's advance sum per CSS px of Cinzel at
    ///     0 spacing (the caller measures it; the test passes an upper estimate); <paramref name="number_a"/>: the
    ///     number's alpha (0: not drawn).</summary>
    public static HpBox extent(HpOverkillStyle st, double kt, float rx, float ltop, float rest_top, float base_off, float nsz,
                               float lw, float scale, float number_a, float s, float word_em, float px_floor = 10) {
        HpOverkillLayout L = at(st, kt, rx, ltop, base_off, nsz, lw, scale, s);
        HpBox b = HpBox.Empty;
        if (number_a > 0.002f) { b = b.union(L.number(lw, scale, 3.2f * s * scale)); }
        Vector2 c = new(L.cx, L.cy);
        for (int i = 0; i < st.burst; i++) {
            HpBurst p = st.particle(i, kt);
            if (p.a <= 0.004f) { continue; }
            float r = MathF.Max(p.r * 2.6f, 16) * s;
            b = b.union(new HpBox(c.X + p.x * s - r, c.Y + p.y * s - r, c.X + p.x * s + r, c.Y + p.y * s + r));
        }
        (float rr, float ra) = st.ring_at(kt);
        if (ra > 0.004f) {
            float rxr = (lw * scale / 2 + 10 * s) + st.bloom_r * 1.3f * s * rr, ryr = L.h * 0.55f + st.bloom_r * 0.5f * s * rr;
            b = b.union(new HpBox(c.X - rxr - 2 * s, c.Y - ryr - 2 * s, c.X + rxr + 2 * s, c.Y + ryr + 2 * s));
        }
        if (st.word is { } ws) {
            HpOverkillWord w = ws.at(kt);
            if (w.a > 0.004f) {
                float px = MathF.Max(px_floor, w.px * s);
                float tw = word_em * px + w.ls * s * (st.tag.Length - 1);
                // the halo and the outline (2 units), both sides; the burn's rise (3 units)
                float pad = (w.halo + 2) * s;
                float wc = word_centre(st, w, rest_top, base_off, nsz, s), half = px * WORD_CAP / 2;
                float wx = word_cx(st, rx, lw);
                b = b.union(new HpBox(wx - tw / 2 - pad, wc - half - 3 * s - pad, wx + tw / 2 + pad, wc + half + px * 0.1f + pad));
                // the burn's embers off the baseline
                if (kt >= ws.fade_from) {
                    float bl = word_base(wc, px), e = (EMBER_DRIFT + EMBER_GLOW) * s;
                    b = b.union(new HpBox(wx - tw / 2 - e, bl - (EMBER_RISE + EMBER_GLOW) * s, wx + tw / 2 + e, bl + EMBER_GLOW * s));
                }
            }
        }
        else {
            (float tga, float spread) = st.tag_at(kt);
            if (tga > 0.004f) {
                float px = MathF.Max(px_floor, st.tag_px * s);
                float tw = word_em * px + 3.2f * s * spread * (st.tag.Length - 1);
                float tb = L.tag_base(s);
                b = b.union(new HpBox(c.X - tw / 2 + L.ox * 0.5f - s, tb - px - s, c.X + tw / 2 + L.ox * 0.5f + s, tb + px * 0.3f + s));
            }
        }
        return b;
    }
}

/// <summary>One burst particle: offset (x, y), radius, alpha, its angle and distance travelled (for rays).</summary>
public readonly record struct HpBurst(float x, float y, float r, float a, float ang, float dist);

/// <summary>The F7 choice hpbars.overkill_style, in <see cref="HpOverkillStyles.All"/>'s order (D, A, B, C). The member
///     names are saved in players' settings: do not rename them.</summary>
public enum OverkillLook { CrimsonRadiance, GildedBreak, CrimsonShatter, Radiant }

public static class HpOverkillStyles {
    /// <summary>A "Gilded Break" (default): FFX's gold. Stamps to 1.6x, settles at 1.38x, white-hot to gold, a warm
    ///     bloom, 18 embers, a 3 px shake, a gold ring and a Cinzel "OVERKILL" tag.</summary>
    public static readonly HpOverkillStyle A = new("A", "Gilded Break", dur_ms: 1700, fade_out_from: 0.62f, rise: 26,
        stamp_ms: 260, scale_peak: 1.6f, scale_rest: 1.38f,
        top: 0xFFF6D8, bottom: 0xF3B53A, glow: 0xFF9A2A, hot: 0xFFFFFF,
        flash_ms: 180, bloom_r: 46,
        shake_px: 3f, shake_ms: 260,
        burst: 18, burst_r: 60, burst_ms: 700, rays: false, burst_rgb: 0xFFD27A,
        ring: true, tag: "OVERKILL", tag_rgb: 0xFFDF8A, tag_px: 13);

    /// <summary>B "Crimson Shatter": the final-form crimson. Bigger punch (1.75x), red-white hot, a harder 5 px shake,
    ///     24 sharp rays, no ring.</summary>
    public static readonly HpOverkillStyle B = new("B", "Crimson Shatter", dur_ms: 1700, fade_out_from: 0.62f, rise: 22,
        stamp_ms: 220, scale_peak: 1.75f, scale_rest: 1.42f,
        top: 0xFFE4DC, bottom: 0xE0304E, glow: 0xFF2A3A, hot: 0xFFFFFF,
        flash_ms: 140, bloom_r: 52,
        shake_px: 5f, shake_ms: 320,
        burst: 24, burst_r: 74, burst_ms: 520, rays: true, burst_rgb: 0xFF8A86,
        ring: false, tag: "OVERKILL", tag_rgb: 0xFF9C86, tag_px: 13);

    /// <summary>C "Radiant": restrained. 1.45x with no shake, white to pale gold, a wide soft bloom and a ring, a few
    ///     slow embers, the tag.</summary>
    public static readonly HpOverkillStyle C = new("C", "Radiant", dur_ms: 1900, fade_out_from: 0.6f, rise: 32,
        stamp_ms: 320, scale_peak: 1.45f, scale_rest: 1.32f,
        top: 0xFFFFFF, bottom: 0xFFDF8A, glow: 0xFFE7A0, hot: 0xFFFFFF,
        flash_ms: 240, bloom_r: 64,
        shake_px: 0f, shake_ms: 0,
        burst: 10, burst_r: 44, burst_ms: 900, rays: false, burst_rgb: 0xFFF0C0,
        ring: true, tag: "OVERKILL", tag_rgb: 0xFFF0C0, tag_px: 13);

    /// <summary>D "Crimson Radiance" (default, fix1: Max's mix of Radiant and Crimson Shatter): B's crimson number,
    ///     stamped larger (1.8x, settling at 1.52x), C's wide soft bloom and ring, warm rays, a light 3 px shake; the
    ///     OVERKILL word spawns over the number in gold, glides up slower and grows to about the number's size, ends
    ///     behind it, widens and turns orange, and outlives the number, evaporating at the end. fix2 (Max's round 2):
    ///     the number holds about twice a normal float's life (2 x 1,050 ms); the word's curves are smooth (an
    ///     exponential glide, spacing that widens slowly from the start and speeds up late). fix3 (Max's round 3): the
    ///     spacing (in em) widens from the kill at 5% of the late rate, then accelerates where it did; the haze is gone
    ///     (a FINAL FORM-like trace stays) and the word burns out on the boss title's burn in its last 840 ms.</summary>
    public static readonly HpOverkillStyle D = new("D", "Crimson Radiance", dur_ms: NUMBER_HOLD * 1050, fade_out_from: 0.66f,
        rise: 36, stamp_ms: 240, scale_peak: 1.8f, scale_rest: 1.52f,
        top: 0xFFE4DC, bottom: 0xE0304E, glow: 0xFF2A3A, hot: 0xFFFFFF,
        flash_ms: 200, bloom_r: 58,
        shake_px: 3f, shake_ms: 280,
        burst: 18, burst_r: 56, burst_ms: 620, rays: true, burst_rgb: 0xFFB48A,
        ring: true, tag: "OVERKILL", tag_rgb: 0xFFD98A, tag_px: 15,
        // spacing: fix2's start gap 3.2 units at 15 px = 0.213 em; its late 20 units/s at 30 px = 0.667 em/s; the
        // background 5% of that. The burn is the title's (420 + 420 ms); the word lives 320 ms longer than fix2's so the
        // burn starts where fix2's fade did (2,580 ms) and the spacing is at full speed before it.
        word: new HpOverkillWordStyle(dur_ms: 2580 + HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN, tau_ms: 420,
            px_from: 15, px_to: 30, tau_px_ms: 480,
            ls_em: 0.213f, ls_v0: 0.0333f, ls_v1: 0.667f, ls_acc_from: 1500, ls_acc_to: 2400,
            halo_max: 4.4f, fade_ms: HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN, burn_dim: 0.35f,
            behind_a: 0.78f, rgb_from: 0xFFD98A, rgb_to: 0xFF9A2A));

    /// <summary>Look D's number holds this many times a normal damage float's life (Max, fix2: "about 2x").</summary>
    public const double NUMBER_HOLD = 2;

    public static readonly HpOverkillStyle Default = D;

    /// <summary>Every look, in setting order (0 D, 1 A, 2 B, 3 C).</summary>
    public static readonly HpOverkillStyle[] All = [D, A, B, C];

    /// <summary>The style for F7 hpbars.overkill_style (0 D the default, 1 A, 2 B, 3 C; anything else D).</summary>
    public static HpOverkillStyle of(int i) => i is >= 0 and < 4 ? All[i] : D;

    /// <summary>The style for FF33_HPBAR_OVERKILL (A/B/C/D, case-insensitive), else null.</summary>
    public static HpOverkillStyle? parse(string? v) => v?.Trim().ToUpperInvariant() switch {
        "A" => A, "B" => B, "C" => C, "D" => D, _ => null,
    };
    public const string ENV = "FF33_HPBAR_OVERKILL";
}
