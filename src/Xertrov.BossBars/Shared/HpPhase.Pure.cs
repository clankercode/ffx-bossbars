// Lane bosstitles (Max 2026-11-29): the Herald bar's animated phase transition (gallery epic-bossbar, trans.html).
// Pure half: the timeline, per-glyph burn and strike, the gems' ash and ignition, the flare along the rules, the
// refill sweep's glow, the shards thrown off the blade at 0 HP and the embers off the burning epithet. Every value is
// a function of the render clock (deterministic, testable); the shard and ember tables are fixed (seeded like
// HpSparks), so sampling allocates nothing. The draw is in McpOsd.HpBars.cs.
//
// Max 2026-11-29 on the mock ("more EPIC: slower, bigger effects, the bar slowly climbs back up, a colour per phase
// growing more aggressive, a movement effect when it reaches full"): the timeline below is ~3.3 s, the refill climbs
// over 1.7 s, each form has its own fill palette (HpPhase.fill), and at full a surge runs along the blade (a white
// shine sweeping left to right, the rim pulsing out, a short punch shake of the whole plate).
//
// Timeline, ms from the form change (the model's new max HP; the new numbers show at once, nothing is held back):
//   0..BURN_SPAN+BURN_LEN      the old epithet burns out left to right (orange, then ember red, rising, embers off it)
//   0..ASH_MS                  the spent gem flashes white, then cools to ash
//   IGNITE_AT..+IGNITE_MS      the next gem ignites (a swell and an expanding ring)
//   STRIKE_AT..+SPAN+LEN       the new epithet strikes in from the centre out (white-gold, settling to its colour)
//   FLARE_AT..+FLARE_MS        a gold flare runs out along the rules (crimson spreads behind it onto the final form)
//   HpBarAnim.REFILL_DELAY_MS..+REFILL_MS   the blade refills from empty with a bright sweep head
//   SURGE_AT..+SURGE_MS        at full: shine sweep, rim pulse, punch shake
// And from the moment the main bar reaches 0 HP: the track flashes and SHARD_COUNT shards fly off the blade.

namespace Xertrov.BossBars;

/// <summary>One glyph's look this frame: alpha 0..1, vertical offset (design units, negative is up), heat 0..1
///     (burn: 0 its colour .. 1 dark ember; strike: 1 white-gold .. 0 its colour).</summary>
public readonly record struct HpGlyph(float a, float dy, float heat);

/// <summary>One shard this frame: centre (pixels), size, rotation (radians), alpha, hot (pale) or warm (orange).</summary>
public readonly record struct HpShard(float x, float y, float r, float rot, float a, bool hot);

public static class HpPhaseTimes {
    public const double BURN_SPAN = 420, BURN_LEN = 420;
    public const double ASH_MS = 700, ASH_FLASH = 0.3;
    public const double IGNITE_AT = 560, IGNITE_MS = 700;
    public const double STRIKE_AT = 820, STRIKE_SPAN = 380, STRIKE_LEN = 320;
    public const double FLARE_AT = 820, FLARE_MS = 900, FLARE_FADE = 220;
    public const double SWEEP_FADE = 200;
    public const double DEATH_FLASH_MS = 520;
    /// <summary>The surge at full (Max: "when it reaches full there's a movement effect").</summary>
    public static double SURGE_AT => HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS;
    public const double SURGE_MS = 620, SHAKE_MS = 260, SHAKE_PX = 3.5;
    /// <summary>The whole transition: past this the bar draws as before.</summary>
    public static double END => Math.Max(SURGE_AT + SURGE_MS, FLARE_AT + FLARE_MS + FLARE_FADE);
    public const int SHARD_COUNT = 30, EMBER_COUNT = 34, FLARE_SPARKS = 16;
}

/// <summary>
///     One main bar's phase transition (render thread). <see cref="update"/> sees each frame's record: a higher stage
///     than the last one seen starts a transition (keeping the old epithet to burn out); the HP reaching 0 starts the
///     shatter. The first record seen and a new battle start nothing.
/// </summary>
public sealed class HpPhase {
    private int _stage = -1, _from, _to;
    private int _hp = -1;
    private float _frac, _zero_frac;
    private double _start = double.NegativeInfinity, _zero = double.NegativeInfinity;

    public void reset() {
        _stage = -1;
        _hp = -1;
        _start = _zero = double.NegativeInfinity;
    }

    /// <summary>True on the frame a transition starts (the caller keeps the old epithet then).</summary>
    public bool update(HpBarData d, double now) {
        bool started = false;
        if (_stage >= 0 && d.stage > _stage) {
            _from = _stage;
            _to = d.stage;
            _start = now;
            started = true;
            // the game sets the new form's max HP within the killing act, so the 0 HP between is often never seen
            // (live loop 1): shatter at the change from the last fill seen, unless a 0 just started one
            if (!(now - _zero < SHATTER_MS)) { _zero = now; _zero_frac = _frac; }
        }
        if (_hp > 0 && d.hp <= 0) { _zero = now; _zero_frac = _frac; }
        if (d.hp > 0 && d.max_hp > 0) { _frac = Math.Clamp(d.hp / (float)d.max_hp, 0f, 1f); }
        _stage = d.stage;
        _hp = d.hp;
        return started;
    }

    public int from => _from;

    /// <summary>The bar's fill just before it reached 0 (where the shards fly from).</summary>
    public float zero_frac => _zero_frac;
    public int to => _to;

    /// <summary>Ms since the form change (negative infinity: none yet).</summary>
    public double since(double now) => now - _start;

    /// <summary>Ms since the bar reached 0 HP.</summary>
    public double since_zero(double now) => now - _zero;

    /// <summary>A transition is running (draw its extras).</summary>
    public bool active(double now) => since(now) is var t && t >= 0 && t < HpPhaseTimes.END;

    public bool shattering(double now) => since_zero(now) is var t && t >= 0 && t < HpPhase.SHATTER_MS;

    public const double SHATTER_MS = 1200;

    /// <summary>The surge at full, t ms after the change: shine head along the blade 0..1 (NaN: none), rim pulse
    ///     0..1 (out and back), and the plate's shake offset (design units, x and y; a decaying punch).</summary>
    public static (float shine, float pulse, float dx, float dy) surge(double t) {
        double u = t - HpPhaseTimes.SURGE_AT;
        if (u < 0 || u >= HpPhaseTimes.SURGE_MS) { return (float.NaN, 0, 0, 0); }
        float p = (float)(u / HpPhaseTimes.SURGE_MS);
        float shine = ease_out(u / (HpPhaseTimes.SURGE_MS * 0.7));
        float pulse = MathF.Sin(MathF.PI * p) * (1 - p);
        float dx = 0, dy = 0;
        if (u < HpPhaseTimes.SHAKE_MS) {
            float k = (float)(1 - u / HpPhaseTimes.SHAKE_MS), w = (float)(u / 1000 * MathF.Tau * 22);
            dx = (float)HpPhaseTimes.SHAKE_PX * k * k * MathF.Sin(w);
            dy = (float)HpPhaseTimes.SHAKE_PX * 0.5f * k * k * MathF.Cos(w * 1.3f);
        }
        return (shine >= 1 && p > 0.7f ? float.NaN : shine, pulse, dx, dy);
    }

    /// <summary>The fill's palette (top, mid, bottom; 0xRRGGBB) on form <paramref name="stage"/> of
    ///     <paramref name="stages"/> while HP is in the normal tier (Max: "color it differently for each phase too, as it
    ///     grows more extreme and aggressive"; then "the full-HP colour should be thematic per boss"): the boss's theme
    ///     (HpTheme.FORMS) for its forms before the last, blood crimson on the final form; bosses without a theme use
    ///     jade then violet. On the final form the low-HP tiers deepen the crimson instead (see
    ///     <see cref="tier_fill"/>); every other form's warm low-HP tiers still win (readability first).</summary>
    public static (uint top, uint mid, uint bottom) fill(int stage, int stages, int monster_id = 0) {
        if (stages > 1 && stage >= stages) { return HpTheme.BLOOD; }
        var forms = HpTheme.forms(monster_id);
        return forms[Math.Clamp(stage - 1, 0, forms.Length - 1)];
    }

    /// <summary>The fill's palette by tier (lane bossbar3a, Max 2026-11-30: "final form bar starts red, but then goes
    ///     orange below 50%. It should stay the same or go a deeper red (and then even deeper still for critical)"):
    ///     on a boss's final form (<c>stages &gt; 1 &amp;&amp; stage &gt;= stages</c>) the low-HP tiers no longer go warm —
    ///     Normal is the BLOOD theme, then Wounded, Low and Critical each deepen the crimson (Critical deepest, same
    ///     red hue family, pale-ish top so the bar still reads as lit); Critical keeps its pulse; Dead keeps today's
    ///     critical colours. Every other form is today's result: Normal the form's theme (see <see cref="fill"/>),
    ///     Dead/Wounded/Low/Critical the warm tiers (readability first).</summary>
    public static (uint top, uint mid, uint bottom) tier_fill(HpTier tier, int stage, int stages, int monster_id = 0) {
        if (stages > 1 && stage >= stages) {
            return tier switch {
                HpTier.Normal => HpTheme.BLOOD,
                HpTier.Wounded => (0xE8788C, 0xB01634, 0x520412),
                HpTier.Low => (0xC85E74, 0x880E28, 0x3A020C),
                HpTier.Critical => (0x9A4056, 0x600A1E, 0x240206),
                _ => HpBarColours.fill(HpTier.Critical),   // Dead: as today, everywhere
            };
        }
        return tier == HpTier.Normal ? fill(stage, stages, monster_id)
                                     : HpBarColours.fill(tier == HpTier.Dead ? HpTier.Critical : tier);
    }

    /// <summary>The form gem's colours (lane hpfloat, Max 2026-11-29: "tinted the same as the full healthbar ... it'll
    ///     help bring it all together"): (light, mid, dark, rim) from form <paramref name="stage"/>'s full-HP fill, never
    ///     the warm low-HP tiers (the gem stays the boss's colour). The mid and dark stops are lifted toward white until
    ///     their luma reaches GEM_MID_LUMA / GEM_DARK_LUMA, so a deep theme (Yunalesca's deep violet) still reads on the
    ///     dark seat. <c>rim</c>: a sealed gem's outline, the seat's steel tinted toward the form's mid colour.</summary>
    public static (uint light, uint mid, uint dark, uint rim) gem(int stage, int stages, int monster_id = 0) {
        (uint top, uint mid, uint bottom) = fill(stage, stages, monster_id);
        uint m = lift(mid, GEM_MID_LUMA);
        return (lift(top, GEM_LIGHT_LUMA), m, lift(bottom, GEM_DARK_LUMA), mix(GEM_SEALED_RIM, m, GEM_RIM_TINT));
    }

    public const float GEM_LIGHT_LUMA = 170, GEM_MID_LUMA = 105, GEM_DARK_LUMA = 52, GEM_RIM_TINT = 0.55f;
    public const uint GEM_SEALED_RIM = 0x9AA0C4;

    /// <summary>Rec. 709 luma of 0xRRGGBB, 0..255.</summary>
    public static float luma(uint c) => 0.2126f * ((c >> 16) & 0xFF) + 0.7152f * ((c >> 8) & 0xFF) + 0.0722f * (c & 0xFF);

    /// <summary><paramref name="a"/> mixed toward <paramref name="b"/> by t (0..1), per channel, rounded.</summary>
    public static uint mix(uint a, uint b, float t) {
        uint ch(int sh) {
            float x = ((a >> sh) & 0xFF) + ((((b >> sh) & 0xFF) - (float)((a >> sh) & 0xFF)) * t);
            return (uint)Math.Clamp((int)MathF.Round(x), 0, 255) << sh;
        }
        return ch(16) | ch(8) | ch(0);
    }

    /// <summary><paramref name="c"/> mixed toward white just enough that its luma reaches <paramref name="min"/>
    ///     (luma is linear in the mix, so one step solves it).</summary>
    public static uint lift(uint c, float min) {
        float l = luma(c);
        if (l >= min) { return c; }
        float t = (min - l) / (255 - l);
        uint r = mix(c, 0xFFFFFF, t);
        return luma(r) >= min ? r : mix(c, 0xFFFFFF, Math.Min(1, t + 0.01f));
    }

    // ---- easing ----
    public static float clamp01(double x) => (float)Math.Clamp(x, 0, 1);
    public static float smooth(double p) { float x = clamp01(p); return x * x * (3 - 2 * x); }
    public static float ease_out(double p) { float x = clamp01(p); return 1 - (1 - x) * (1 - x) * (1 - x); }

    /// <summary>Old glyph <paramref name="i"/> of <paramref name="n"/> burning out <paramref name="t"/> ms after the
    ///     change: left to right over BURN_SPAN, each over BURN_LEN; rises 3 units as it goes.</summary>
    public static HpGlyph burn(int i, int n, double t) {
        double p = (t - (n > 0 ? (double)i / n : 0) * HpPhaseTimes.BURN_SPAN) / HpPhaseTimes.BURN_LEN;
        float q = clamp01(p);
        return new HpGlyph(1 - smooth(p), -3 * q, q);
    }

    /// <summary>A burning glyph's colour at heat <paramref name="heat"/> (0..1): its own <paramref name="rgb"/> to
    ///     orange BURN_HOT by BURN_HOT_AT, then to dark ember BURN_ASH (the title's epithet and, lane killfloat fix3, the
    ///     OVERKILL word).</summary>
    public static uint burn_rgb(uint rgb, float heat) =>
        heat < BURN_HOT_AT ? mix(rgb, BURN_HOT, heat / BURN_HOT_AT) : mix(BURN_HOT, BURN_ASH, (heat - BURN_HOT_AT) / (1 - BURN_HOT_AT));

    public const uint BURN_HOT = 0xFF8A2A, BURN_ASH = 0x5A1A08;
    public const float BURN_HOT_AT = 0.45f;

    /// <summary>New glyph <paramref name="i"/> of <paramref name="n"/> striking in: from the centre out over
    ///     STRIKE_SPAN, each over STRIKE_LEN; drops 2 units into place; white-gold heat cooling over 1.8 x STRIKE_LEN.</summary>
    public static HpGlyph strike(int i, int n, double t) {
        double half = Math.Max(1, (n - 1) / 2.0), d = Math.Abs(i - (n - 1) / 2.0) / half;
        double t0 = t - HpPhaseTimes.STRIKE_AT - d * HpPhaseTimes.STRIKE_SPAN;
        float p = smooth(t0 / HpPhaseTimes.STRIKE_LEN);
        return new HpGlyph(p, 2 * (1 - p), 1 - clamp01(t0 / (HpPhaseTimes.STRIKE_LEN * 1.8)));
    }

    /// <summary>The old epithet is fully gone.</summary>
    public static bool burnt(double t) => t >= HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN;

    /// <summary>The spent gem: 0..ASH_FLASH a white flash swelling (returns flash 0..1, ash 0), then ash with a fading
    ///     glow (flash 0, ash 0..1).</summary>
    public static (float flash, float ash) spend(double t) {
        float p = clamp01(t / HpPhaseTimes.ASH_MS);
        return p < HpPhaseTimes.ASH_FLASH ? ((float)(p / HpPhaseTimes.ASH_FLASH), 0f)
                                          : (0f, (float)((p - HpPhaseTimes.ASH_FLASH) / (1 - HpPhaseTimes.ASH_FLASH)));
    }

    /// <summary>The next gem igniting: progress 0..1 (0: still sealed), its radius scale (a swell up to 1.55 that
    ///     settles to 1) and the ring's radius (design units) and alpha.</summary>
    public static (float p, float scale, float ring_r, float ring_a) ignite(double t) {
        float p = clamp01((t - HpPhaseTimes.IGNITE_AT) / HpPhaseTimes.IGNITE_MS);
        float scale = 1 + 0.55f * MathF.Sin(MathF.PI * Math.Min(1, p * 1.4f)) * (1 - p);
        return (p, scale, 6 + 34 * ease_out(p), p > 0 ? 1 - p : 0);
    }

    /// <summary>The flare along the rules: its head as a fraction of the rule (inner end 0, outer 1) and its alpha
    ///     (1 while running, fading over FLARE_FADE after).</summary>
    public static (float head, float a) flare(double t) {
        double p = (t - HpPhaseTimes.FLARE_AT) / HpPhaseTimes.FLARE_MS;
        if (p < 0) { return (0, 0); }
        float fade = 1 - smooth((t - HpPhaseTimes.FLARE_AT - HpPhaseTimes.FLARE_MS) / HpPhaseTimes.FLARE_FADE);
        return (ease_out(p), fade);
    }

    /// <summary>The refill sweep's glow: 0 before the refill starts, 1 while it runs, fading over SWEEP_FADE after.</summary>
    public static float sweep(double t) {
        double a = HpBarAnim.REFILL_DELAY_MS, b = a + HpBarAnim.REFILL_MS;
        if (t < a) { return 0; }
        return t < b ? 1 : 1 - smooth((t - b) / HpPhaseTimes.SWEEP_FADE);
    }

    /// <summary>The 0-HP flash over the emptied track: alpha 0..0.5.</summary>
    public static float death_flash(double tz) => tz < 0 || tz >= HpPhaseTimes.DEATH_FLASH_MS ? 0 : 0.5f * (float)(1 - tz / HpPhaseTimes.DEATH_FLASH_MS);

    // ---- fixed tables (seeded like HpSparks: x16807 mod 2^31-1) ----
    private static readonly float[] SH_U = new float[HpPhaseTimes.SHARD_COUNT], SH_VX = new float[HpPhaseTimes.SHARD_COUNT],
                                    SH_VY = new float[HpPhaseTimes.SHARD_COUNT], SH_SPIN = new float[HpPhaseTimes.SHARD_COUNT],
                                    SH_SZ = new float[HpPhaseTimes.SHARD_COUNT], SH_LIFE = new float[HpPhaseTimes.SHARD_COUNT];
    private static readonly bool[] SH_HOT = new bool[HpPhaseTimes.SHARD_COUNT];
    private static readonly float[] EM_U = new float[HpPhaseTimes.EMBER_COUNT], EM_D0 = new float[HpPhaseTimes.EMBER_COUNT],
                                    EM_LIFE = new float[HpPhaseTimes.EMBER_COUNT], EM_RISE = new float[HpPhaseTimes.EMBER_COUNT],
                                    EM_DR = new float[HpPhaseTimes.EMBER_COUNT], EM_R = new float[HpPhaseTimes.EMBER_COUNT];
    private static readonly float[] FL_U = new float[HpPhaseTimes.FLARE_SPARKS], FL_LIFE = new float[HpPhaseTimes.FLARE_SPARKS],
                                    FL_RISE = new float[HpPhaseTimes.FLARE_SPARKS], FL_R = new float[HpPhaseTimes.FLARE_SPARKS];

    static HpPhase() {
        long seed = 11;
        float rnd() { seed = seed * 16807 % 2147483647; return seed / 2147483647f; }
        for (int i = 0; i < HpPhaseTimes.SHARD_COUNT; i++) {
            SH_U[i] = rnd(); SH_VX[i] = (rnd() - 0.5f) * 150; SH_VY[i] = -60 - 110 * rnd(); SH_SPIN[i] = (rnd() - 0.5f) * 900;
            SH_SZ[i] = 4 + 7 * rnd(); SH_LIFE[i] = 600 + 500 * rnd(); SH_HOT[i] = rnd() > 0.4f;
        }
        seed = 23;
        for (int i = 0; i < HpPhaseTimes.EMBER_COUNT; i++) {
            EM_U[i] = rnd(); EM_D0[i] = rnd() * 140; EM_LIFE[i] = 600 + 500 * rnd(); EM_RISE[i] = 22 + 30 * rnd();
            EM_DR[i] = (rnd() - 0.5f) * 18; EM_R[i] = 1.0f + 2.0f * rnd();
        }
        seed = 31;
        for (int i = 0; i < HpPhaseTimes.FLARE_SPARKS; i++) {
            FL_U[i] = rnd(); FL_LIFE[i] = 380 + 320 * rnd(); FL_RISE[i] = 8 + 16 * rnd(); FL_R[i] = 0.8f + 1.6f * rnd();
        }
    }

    /// <summary>Shard <paramref name="k"/> <paramref name="tz"/> ms after 0 HP, thrown from the blade's left part
    ///     (x0 + TIP .. x0 + TIP + spread) at height ym; gravity pulls it down. Alpha 0: not shown.</summary>
    public static HpShard shard(int k, double tz, float x0, float spread, float ym, float s) {
        double age = tz - SH_U[k] * 90;
        if (age < 0 || age > SH_LIFE[k]) { return default; }
        float p = (float)(age / SH_LIFE[k]), sec = (float)(age / 1000);
        float x = x0 + SH_U[k] * spread + SH_VX[k] * sec * s, y = ym + (SH_VY[k] * sec + 300 * sec * sec) * s;
        return new HpShard(x, y, SH_SZ[k] * (1 - 0.4f * p) * s, SH_SPIN[k] * sec * MathF.PI / 180, (1 - p) * (1 - p), SH_HOT[k]);
    }

    /// <summary>Ember <paramref name="k"/> off the burning epithet (x0..x0+w, baseline-ish y), t ms after the change.</summary>
    public static HpSpark ember(int k, double t, float x0, float w, float y, float s) {
        double age = t - EM_U[k] * HpPhaseTimes.BURN_SPAN - EM_D0[k];
        if (age < 0 || age > EM_LIFE[k]) { return default; }
        float p = (float)(age / EM_LIFE[k]);
        return new HpSpark(x0 + EM_U[k] * w + EM_DR[k] * p * s, y - (5 + EM_RISE[k] * p) * s, EM_R[k] * s,
                           Math.Min(1, p * 6) * (1 - p), EM_U[k] > 0.5f);
    }

    /// <summary>Spark <paramref name="k"/> shed along a rule from <paramref name="xa"/> (inner) to <paramref name="xb"/>
    ///     (outer) at height y, t ms after the change; each is born where the head passes.</summary>
    public static HpSpark flare_spark(int k, double t, float xa, float xb, float y, float s) {
        double born = HpPhaseTimes.FLARE_AT + FL_U[k] * HpPhaseTimes.FLARE_MS * 0.9, age = t - born;
        if (age < 0 || age > FL_LIFE[k]) { return default; }
        float p = (float)(age / FL_LIFE[k]);
        float x = xa + (xb - xa) * ease_out((born - HpPhaseTimes.FLARE_AT) / HpPhaseTimes.FLARE_MS);
        return new HpSpark(x, y - (2 + FL_RISE[k] * p) * s, FL_R[k] * s, (1 - p) * 0.9f, true);
    }
}

/// <summary>Per-boss bar themes (lane bosstitles, Max 2026-11-29): the full-HP colour of each form before the last,
///     growing more extreme form to form; every multi-form boss ends in BLOOD. Lane bosscolors (Max 2026-12-04: "make sure
///     that all the bosses have appropriate colors set"): every main and co-boss bar has a row, each drawn from the
///     boss's own look and kept clear of BLOOD, the warm low-HP tiers and (bosscolors2) the jade of the helper plates
///     beside it; each Dark Aeon is a darker take on its aeon (HpThemeTests). A palette is (light top, mid, deep
///     bottom); the newer ones are the mid in OKLCH with the top +0.21 L at half chroma, hue +3, and the bottom at
///     0.6 L, 0.8 chroma, hue -3 (chroma gamut-clamped); notes/bosscolors2/tools/gen_cs.py prints them from spec.py.
///     Helper plates use the tier colours, never these. Why each colour: notes/bosstitles/impl.md (the first nine),
///     notes/bosscolors/impl.md and notes/bosscolors2/impl.md.</summary>
public static class HpTheme {
    public static readonly (uint top, uint mid, uint bottom) JADE = (0x9AF5C8, 0x3CC489, 0x1F8A5B);
    public static readonly (uint top, uint mid, uint bottom) VIOLET = (0xD9B8FF, 0x9B5CF0, 0x4A1F9A);
    public static readonly (uint top, uint mid, uint bottom) BLOOD = (0xFF8FA0, 0xD81E3C, 0x6A0618);

    private static readonly (uint, uint, uint)
        ORCHID =               (0xE2B4FF, 0xA85CEC, 0x4E1C86),        // Yunalesca 1
        DEEP_VIOLET =          (0xB4A0FF, 0x6236E8, 0x220E80),        // Yunalesca 2
        SAPPHIRE =             (0xB0D8FF, 0x3C8CF0, 0x123E8A),        // Braska's Final Aeon 1
        ABYSS =                (0x96F2E6, 0x1FB2A4, 0x0A5652),        // Sin, its parts and the ferry fin
        ABYSS_HOT =            (0xB4FFEE, 0x10D8B4, 0x005E4C),        // Overdrive Sin
        AZURE =                (0xCDEFFF, 0x4FB4F0, 0x175A90),        // Seymour Omnis
        PYREFLY =              (0xCED8FF, 0x7C8AF2, 0x2C3488),        // the aeons in Sin
        ROSE =                 (0xFFB6E2, 0xDE56B2, 0x781A5C),        // Mindy (all three sister fights)
        NIGHT =                (0xE6A0FF, 0xB02CE0, 0x480A6E),        // Yu Yevon
        INDIGO_TIDE =          (0xBEBAEE, 0x7971D0, 0x363176),        // Tros
        MOSS =                 (0xB1D7AE, 0x5B9C4D, 0x234E0C),        // Sinspawn Geneaux
        SLATE_HIDE =           (0xB3CEEA, 0x588EC0, 0x184567),        // Chocobo Eater
        VERDIGRIS =            (0xABDACC, 0x3EA085, 0x00503C),        // Geosgaeno
        MACHINA_TEAL =         (0xA7D7E2, 0x2A9CAE, 0x004D55),        // Oblitzerator
        SONAR_CYAN =           (0xB9EAFE, 0x3DADCF, 0x005669),        // Extractor
        RONSO_BLUE =           (0xB9CFF4, 0x618DCE, 0x204471),        // Kimahri
        JELLY_LILAC =          (0xE1C1E7, 0xAA74BB, 0x563266),        // Sinspawn Echuilles
        CARAPACE_MAUVE =       (0xD0AFC9, 0x9C6496, 0x502A4F),        // Klikk
        DREAM_BLUE =           (0xA2BDE3, 0x467CC0, 0x093B6A),        // Sinspawn Ammes
        SPAWN_WINE =           (0xD2A5BF, 0xA2568A, 0x542048),        // Sinspawn Gui
        WYRM_VIOLET =          (0xD1BCF2, 0x956ED2, 0x482E77),        // Evrae
        GRAVE_TEAL =           (0xABD9CF, 0x3E9F8C, 0x005041),        // Evrae Altana
        GLACIER =              (0xBBE9FF, 0x42ACD2, 0x00566C),        // Spherimorph
        MACHINA_SLATE =        (0xB9C7E9, 0x6985C0, 0x293F68),        // Crawler
        CERULEAN =             (0xAAD6E7, 0x349AB6, 0x004C5B),        // Seymour
        CHAINED_WINE =         (0xD8A2BD, 0xAB4E88, 0x5A1847),        // Anima (Seymour's), Anima (Belgemine's)
        LAVENDER =             (0xCCCCF9, 0x8485D6, 0x3B3E77),        // Seymour Natus
        KEEPER_STEEL =         (0xC4C3E5, 0x7E7FBB, 0x393B66),        // Sanctuary Keeper
        KEEPER_INDIGO =        (0xABAFE5, 0x6267CA, 0x282C73),        // Spectral Keeper
        MANE_OLIVE =           (0xCDDFB5, 0x87A14D, 0x414F07),        // Biran Ronso
        RONSO_TEAL =           (0xA7D8DF, 0x289DA9, 0x004D52),        // Yenke Ronso
        FLUX_VIOLET =          (0xC2A2DC, 0x8B50BE, 0x451A6D),        // Seymour Flux
        BLOOM_MAGENTA =        (0xE1AED5, 0xB25AA7, 0x5D1F5B),        // Lord Ochu
        HIGHWAY_STEEL =        (0xA7CEE2, 0x3D91B3, 0x00475C),        // Tanker
        FROST_HIDE =           (0xB5D1ED, 0x5792C2, 0x164868),        // Wendigo
        SAGE_STONE =           (0xB9DECF, 0x5CA385, 0x1E523B),        // Defender X
        CORE_CYAN =            (0xC0F6FF, 0x2CC3D2, 0x006167),        // Ultima Weapon
        OMEGA_IRIS =           (0xB5ADD9, 0x7466B5, 0x352C65),        // Omega Weapon
        IRON_IRIS =            (0xC0CCF7, 0x7087D5, 0x2C4076),        // Cindy (Sin's), Cindy (Belgemine's)
        MANTIS_TEAL =          (0xAFE6EB, 0x20ACB3, 0x005557),        // Sandy (Sin's), Sandy (Belgemine's)
        WING_VIOLET =          (0xD5BBEC, 0x9B6DC8, 0x4D2D70),        // Valefor / Pterya
        HELLFIRE =             (0xEFB2D4, 0xC459A1, 0x681C56),        // Ifrit / Grothia
        SPARK_LILAC =          (0xDFDDFF, 0x9693E6, 0x454580),        // Ixion
        GLACIER_PERIWINKLE =   (0xD5E0FF, 0x7E9CE3, 0x334B7D),        // Shiva
        SKYDRAGON_BLUE =       (0xA2BCE7, 0x467AC6, 0x09396E),        // Bahamut / Spathi
        ROBE_PLUM =            (0xD0ADD1, 0x9B60A4, 0x4F2659),        // Yojimbo
        BLIGHT_GREEN =         (0xA7CCAF, 0x4E925A, 0x19491E),        // Dark Valefor
        CINDER_PLUM =          (0xC29EBB, 0x8F538A, 0x492049),        // Dark Ifrit
        STORM_VIOLET =         (0xBDB3E2, 0x7D6AC0, 0x3A2E6C),        // Dark Ixion
        BLACK_ICE =            (0xADDFE4, 0x30A4AC, 0x005154),        // Dark Shiva
        VOID_SAPPHIRE =        (0x85A4CC, 0x1E65AA, 0x002F55),        // Dark Bahamut
        GRAVE_MOSS =           (0xB6C8A7, 0x708B4B, 0x344411),        // Dark Anima
        MIDNIGHT_PLUM =        (0xAC97C0, 0x734F99, 0x371E55),        // Dark Yojimbo
        DEEP_IRIS =            (0xB7ABE2, 0x7860C4, 0x372770),        // Dark Cindy
        DEEP_MANTIS =          (0x9BC3C9, 0x328891, 0x004347),        // Dark Sandy
        DUSK_ROSE =            (0xE2A6C7, 0xB74D94, 0x61144F),        // Dark Mindy
        PENANCE_MULBERRY =     (0xD3A3C5, 0xA45196, 0x551B51),        // Penance
        SHELL_LILAC =          (0xDBC5E4, 0xA07BB6, 0x503762),        // Neslug
        ECLIPSE_INDIGO =       (0xA5ADDF, 0x5B67C2, 0x232D6E),        // Nemesis
        DUSK_MAUVE =           (0xD7B6CA, 0xA36B93, 0x542E4C),        // Catastrophe
        OLIVE_PLATE =          (0xCAD7B2, 0x87984F, 0x424A0F),        // Earth Eater
        PLUM_STEEL =           (0xBFB4D8, 0x806DAF, 0x3C3060),        // Ultima Buster
        ARCANE_ORB =           (0xE2BEF3, 0xAC6CD1, 0x572B76),        // Greater Sphere
        STAR_STEEL =           (0xC1D6F3, 0x6B95C8, 0x27496C),        // Th'uban
        VENOM_LIME =           (0xD6EFBC, 0x8CB147, 0x445700),        // Shinryu
        CRYSTAL_BLUE =         (0xC1DFF8, 0x62A0CA, 0x1C4F6C),        // Tanket
        FUCHSIA =              (0xF6AED1, 0xCE4F9D, 0x6F1054),        // Vidatu
        WOLF_WINE =            (0xD8A7BB, 0xAB5781, 0x5A1F42),        // Fenrir
        FLAN_INDIGO =          (0xB3B7E3, 0x6A72C0, 0x2C346B),        // Jumbo Flan
        SPOT_AZURE =           (0xACD4F0, 0x3D96C6, 0x004A67),        // Ornitholestes
        PLUME_SKY =            (0xC3E8FC, 0x5DAACB, 0x13556B),        // Pteryx
        STING_LIME =           (0xD8F3BC, 0x8DB541, 0x455900),        // Hornet
        EYE_CYAN =             (0xB5E4F1, 0x3EA8BE, 0x005460),        // One-Eye
        NIGHT_PLUME =          (0xC2A7DB, 0x8959BA, 0x432169),        // Stratoavis
        SHEEN_TEAL =           (0xA7D1CE, 0x3E9790, 0x004B45),        // Abyss Worm
        BRUTE_BLUE =           (0xA8C2EE, 0x4C80CD, 0x0E3D72),        // Juggernaut
        DRAKE_ROSE =           (0xF4BBD3, 0xC8659B, 0x6B2551),        // Fafnir
        MIASMA_GREEN =         (0xA3CCB7, 0x42926B, 0x0A492B),        // Malboro Menace
        AMETHYST =             (0xCAAEDA, 0x9262B3, 0x482863),        // Kottos
        VOID_MAGENTA =         (0xD5B2DF, 0xA063B8, 0x512766),        // Nega Elemental
        MAUVE_HIDE =           (0xDBB3CD, 0xAA6598, 0x582950),        // Catoblepas
        HEX_VIOLET =           (0xBEA9DE, 0x835CBE, 0x3F246C),        // Chimerageist
        WHISKER_AQUA =         (0xB3E6E6, 0x39ABAA, 0x005553),        // Coeurlregina
        IRON_NAVY =            (0xA7B3DA, 0x5971B5, 0x203464),        // Ironclad
        SERPENT_JADE =         (0x9FC6AE, 0x438C60, 0x0F4624),        // Jormungand
        ABADDON_BLUE =         (0x9DB2D6, 0x4772B1, 0x103561),        // Abaddon
        FUSE_MAGENTA =         (0xF4B8E3, 0xC75EB6, 0x691F64),        // Bomb King
        CACTUS_GREEN =         (0xCCF6C1, 0x74BA4E, 0x335D00),        // Cactuar King
        BARROW_TEAL =          (0xA2CBC5, 0x3B9184, 0x00483E),        // Vorban
        SPROUT_MINT =          (0xC0EDDB, 0x5AB290, 0x165A40),        // Sleep Sprout
        TONBERRY_GREEN =       (0xB0DBB6, 0x52A15A, 0x1A5119),        // Don Tonberry
        BLADE_VIOLET =         (0xBBB5D9, 0x7A6FB1, 0x383261);        // Espada

    private static readonly (uint, uint, uint)[] DEFAULT = [JADE, VIOLET];
    private static readonly Dictionary<int, (uint, uint, uint)[]> FORMS = new() {
        // early story
        [101] = [INDIGO_TIDE], [102] = [MOSS], [104] = [SLATE_HIDE], [109] = [VERDIGRIS], [110] = [MACHINA_TEAL],
        [111] = [SONAR_CYAN], [112] = [RONSO_BLUE], [113] = [ABYSS], [114] = [JELLY_LILAC], [158] = [CARAPACE_MAUVE],
        // mid story
        [159] = [DREAM_BLUE], [117] = [SPAWN_WINE], [119] = [WYRM_VIOLET], [120] = [GRAVE_TEAL], [121] = [GLACIER],
        [122] = [MACHINA_SLATE], [124] = [CERULEAN], [125] = [CHAINED_WINE], [126] = [LAVENDER],
        [128] = [KEEPER_STEEL],
        // late story and optional
        [129] = [KEEPER_INDIGO], [134] = [MANE_OLIVE], [135] = [RONSO_TEAL], [142] = [FLUX_VIOLET],
        [153] = [BLOOM_MAGENTA], [170] = [HIGHWAY_STEEL], [212] = [FROST_HIDE], [229] = [SAGE_STONE],
        [99] = [CORE_CYAN], [100] = [OMEGA_IRIS],
        // final story (bosstitles); the Magus Sisters are Cindy iris, Sandy mantis teal, Mindy rose in all three fights
        [130] = [ORCHID, DEEP_VIOLET], [131] = [AZURE], [132] = [SAPPHIRE], [136] = [ABYSS], [137] = [ABYSS],
        [138] = [ABYSS], [140] = [ABYSS_HOT], [163] = [PYREFLY], [164] = [PYREFLY], [165] = [PYREFLY],
        [166] = [PYREFLY], [167] = [PYREFLY], [168] = [PYREFLY], [169] = [PYREFLY], [176] = [NIGHT],
        [178] = [IRON_IRIS], [179] = [MANTIS_TEAL], [180] = [ROSE],
        // rival summoners' aeons (one id per aeon, whoever summons it; kernel m289 Sandy, m290 Cindy)
        [254] = [WING_VIOLET], [265] = [CHAINED_WINE], [284] = [HELLFIRE], [285] = [SPARK_LILAC],
        [286] = [GLACIER_PERIWINKLE], [287] = [SKYDRAGON_BLUE], [288] = [ROBE_PLUM], [289] = [MANTIS_TEAL],
        [290] = [IRON_IRIS], [291] = [ROSE],
        // Dark Aeons (a darker take on the aeon, or the Dark model's own look: Dark Valefor and Dark Anima are green-grey) and Penance
        [334] = [BLIGHT_GREEN], [335] = [CINDER_PLUM], [336] = [STORM_VIOLET], [337] = [BLACK_ICE],
        [338] = [VOID_SAPPHIRE], [339] = [GRAVE_MOSS], [340] = [MIDNIGHT_PLUM], [341] = [DEEP_IRIS],
        [342] = [DEEP_MANTIS], [343] = [DUSK_ROSE], [344] = [PENANCE_MULBERRY],
        // Monster Arena
        [105] = [SHELL_LILAC], [276] = [ECLIPSE_INDIGO], [277] = [DUSK_MAUVE], [279] = [OLIVE_PLATE],
        [280] = [PLUM_STEEL], [281] = [ARCANE_ORB], [282] = [STAR_STEEL], [283] = [VENOM_LIME],
        [292] = [CRYSTAL_BLUE], [293] = [FUCHSIA], [294] = [WOLF_WINE], [295] = [FLAN_INDIGO], [296] = [SPOT_AZURE],
        [297] = [PLUME_SKY], [298] = [STING_LIME], [299] = [EYE_CYAN], [300] = [NIGHT_PLUME], [301] = [SHEEN_TEAL],
        [302] = [BRUTE_BLUE], [303] = [DRAKE_ROSE], [304] = [MIASMA_GREEN], [305] = [AMETHYST],
        [306] = [VOID_MAGENTA], [307] = [MAUVE_HIDE], [308] = [HEX_VIOLET], [309] = [WHISKER_AQUA],
        [310] = [IRON_NAVY], [311] = [SERPENT_JADE], [312] = [ABADDON_BLUE], [313] = [FUSE_MAGENTA],
        [314] = [CACTUS_GREEN], [315] = [BARROW_TEAL], [316] = [SPROUT_MINT], [317] = [TONBERRY_GREEN],
        [318] = [BLADE_VIOLET],
    };

    /// <summary>The boss's palettes for its forms before the last (the last of these repeats for any further
    ///     form); jade then violet for a boss without a theme.</summary>
    ///     Ids are the game's monster ids (0x1000 + the m-number, as in HpHerald.TITLES); a bare m-number also works.
    public static (uint top, uint mid, uint bottom)[] forms(int monster_id) =>
        FORMS.TryGetValue(monster_id & 0x0FFF, out var f) && monster_id is >= 0 and < 0x2000 ? f : DEFAULT;

    public static bool themed(int monster_id) => monster_id is >= 0 and < 0x2000 && FORMS.ContainsKey(monster_id & 0x0FFF);

    /// <summary>Every theme row (m-number, its forms' palettes), for the tests.</summary>
    public static IEnumerable<(int id, (uint top, uint mid, uint bottom)[] forms)> all() => FORMS.Select(kv => (kv.Key, kv.Value));
}
