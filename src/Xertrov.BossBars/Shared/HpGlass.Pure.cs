// Lane bossbar3 (Max 2026-11-30): "the 'empty' part of the health bar could we try making that semi-transparent like
// glass, with a blur to whatever's behind it but still somewhat visible. Make this configurable with a setting (default
// to glass, but can toggle back to polished-black). Could even have an option to tint the bg with the boss's color."
//
// The pure half of the boss bar's glass track. The game side (HpGlass.cs) copies the backbuffer region under the blade
// into a small texture with a mip chain (CopySubresourceRegion + GenerateMips: the GPU's box filter, no shaders), then
// McpOsd.HpBars.cs draws a coarse mip of it inside the blade as TAPS bilinear samples a fraction of a texel apart, each
// blended with a constant blend factor (the backbuffer's alpha is not colour, so the taps must not use it), and lays a
// darkening wash, an optional boss tint and a frost sheen over it. This file decides: the setting (F7 + env), the copied
// region, the mip level for the scale, the tap offsets and blend factors, and the wash colours.

namespace Xertrov.BossBars;

public enum HpTrackStyle : byte { Glass, Black }

/// <summary>The copied backbuffer region, in backbuffer pixels (x, y, w, h); empty when w or h is 0.</summary>
public readonly record struct HpGlassRegion(int x, int y, int w, int h) {
    public bool empty => w <= 0 || h <= 0;
}

public static class HpGlass {
    public const string ENV_STYLE = "FF33_HPBAR_TRACK", ENV_TINT = "FF33_HPBAR_TRACK_TINT";

    /// <summary>"glass" or "black" (any case, trimmed); null for anything else (the F7 setting decides then).</summary>
    public static HpTrackStyle? parse_style(string? s) => s?.Trim().ToLowerInvariant() switch {
        "glass" => HpTrackStyle.Glass,
        "black" or "polished-black" or "polished_black" => HpTrackStyle.Black,
        _ => null,
    };

    /// <summary>"1/0", "on/off", "true/false", "yes/no" (any case); null for anything else.</summary>
    public static bool? parse_bool(string? s) => s?.Trim().ToLowerInvariant() switch {
        "1" or "on" or "true" or "yes" => true,
        "0" or "off" or "false" or "no" => false,
        _ => null,
    };

    /// <summary>The env value wins when it parses (a launch can force a look); otherwise the F7 toggle
    ///     (hpbars.track_glass, default on).</summary>
    public static HpTrackStyle style(HpTrackStyle? env, bool setting_glass) =>
        env ?? (setting_glass ? HpTrackStyle.Glass : HpTrackStyle.Black);

    public static bool tint(bool? env, bool setting_tint) => env ?? setting_tint;

    // ---- blur ----
    /// <summary>The blur's target width at scale 1 (1080p), in pixels: about half the blade's height, so the scene
    ///     behind stays readable as shapes and light, not detail.</summary>
    public const float BLUR_PX = 8;
    public const int MIN_LEVEL = 1, MAX_LEVEL = 3, MIP_LEVELS = MAX_LEVEL + 1;

    /// <summary>The mip level drawn at scale <paramref name="s"/>: a level-L texel is 2^L px, and the taps (half a texel
    ///     either side) widen the box to about 2^(L+1), so L = round(log2(BLUR_PX * s) - 1), clamped to 1..3
    ///     (720p 1, 1080p 2, 1260p 2).</summary>
    public static int level(float s) {
        float v = MathF.Log2(MathF.Max(0.01f, BLUR_PX * s)) - 1;
        return Math.Clamp((int)MathF.Round(v), MIN_LEVEL, MAX_LEVEL);
    }

    /// <summary>The region to copy: the blade's bounds (<paramref name="x0"/>..<paramref name="y1"/>, ImGui units = the
    ///     backbuffer's pixels) grown by two level-<paramref name="lvl"/> texels so the outer taps sample the scene, not
    ///     the texture's unwritten edge; cut to the backbuffer.</summary>
    public static HpGlassRegion region(float x0, float y0, float x1, float y1, int lvl, int back_w, int back_h) {
        if (back_w <= 0 || back_h <= 0 || !(x1 > x0) || !(y1 > y0)) { return default; }
        int pad = 2 << lvl;
        int ax = Math.Clamp((int)MathF.Floor(x0) - pad, 0, back_w), ay = Math.Clamp((int)MathF.Floor(y0) - pad, 0, back_h);
        int bx = Math.Clamp((int)MathF.Ceiling(x1) + pad, 0, back_w), by = Math.Clamp((int)MathF.Ceiling(y1) + pad, 0, back_h);
        if (!(bx > ax && by > ay)) { return default; }
        // w and h up to a multiple of 2^lvl, so the last level-lvl texel of a mip never averages in texels beyond the
        // copy (stale content of an earlier, larger region); where the backbuffer ends first, the region stays cut to it
        int m = (1 << lvl) - 1;
        int w = bx - ax, h = by - ay, rw = (w + m) & ~m, rh = (h + m) & ~m;
        return new HpGlassRegion(ax, ay, ax + rw <= back_w ? rw : w, ay + rh <= back_h ? rh : h);
    }

    // ---- when the blur is off ----
    /// <summary>Whether a change of the off reason (<paramref name="prev"/> to <paramref name="next"/>) is worth a log
    ///     line: a new non-empty reason, once; going back to "" (working) and repeats are silent.</summary>
    public static bool should_log_off(string prev, string next) => next.Length > 0 && next != prev;

    public const int RETRY_MAX_MS = 30_000;

    /// <summary>The wait before the next try after <paramref name="fails"/> failures in a row (0: now): 1 s, 2 s, 4 s
    ///     ... capped at RETRY_MAX_MS, so a backbuffer that cannot be copied (MSAA, GetBuffer failing) is not asked
    ///     every frame.</summary>
    public static int retry_delay_ms(int fails) =>
        fails <= 0 ? 0 : fails > 5 ? RETRY_MAX_MS : Math.Min(RETRY_MAX_MS, 1000 << (fails - 1));

    /// <summary>The "HP bar glass cost" log runs only when FF33_HPBAR_GLASS_COST is set (not 0/off/empty): it is the
    ///     lane's measuring tool, not something every install logs every 10 s.</summary>
    public const string ENV_COST = "FF33_HPBAR_GLASS_COST";

    public static bool cost_log(string? env) => parse_bool(env) ?? false;

    /// <summary>The wash's alpha: the glass's own with the blur, at least FALLBACK_WASH_A without it.</summary>
    public static float wash_alpha(bool blur, float wash_a) => blur ? wash_a : MathF.Max(wash_a, FALLBACK_WASH_A);

    /// <summary>The scratch texture's size for a region: rounded up (256 wide, 64 tall steps) so a bar that slides or
    ///     a scale change does not re-create it every frame, and every mip down to MAX_LEVEL halves exactly.</summary>
    public static (int w, int h) texture_size(int rw, int rh) => (round_up(Math.Max(rw, 1), 256), round_up(Math.Max(rh, 1), 64));

    /// <summary>Whether a texture of (<paramref name="tw"/>, <paramref name="th"/>) holds the region.</summary>
    public static bool fits(int tw, int th, int rw, int rh) => tw >= rw && th >= rh;

    private static int round_up(int v, int step) => (v + step - 1) / step * step;

    public const int TAPS = 4;

    /// <summary>Tap <paramref name="k"/>'s offset in level-L texels: the four corners at half a texel, so bilinear
    ///     filtering spreads each over a 2x2 texel tent.</summary>
    public static (float dx, float dy) tap(int k) => (k & 1) == 0 ? ((k & 2) == 0 ? (-0.5f, -0.5f) : (-0.5f, 0.5f))
                                                                 : ((k & 2) == 0 ? (0.5f, -0.5f) : (0.5f, 0.5f));

    /// <summary>Tap <paramref name="k"/>'s blend factor (src*f + dst*(1-f)) so the TAPS taps end up equal-weighted at
    ///     <paramref name="a"/>/TAPS each and the scene under them at 1-a: f_k = (a/n) / (1 - (n-1-k) a/n). At a = 1:
    ///     1, 1/2, 1/3, 1/4 (a running average); a is the bar's fade.</summary>
    public static float factor(int k, float a) {
        a = Math.Clamp(a, 0, 1);
        float w = a / TAPS, rest = 1 - (TAPS - 1 - k) * w;
        return rest <= 1e-6f ? 1 : Math.Clamp(w / rest, 0, 1);
    }

    /// <summary>A backbuffer pixel's UV in the scratch texture (the region sits at its top-left), shifted by a tap's
    ///     offset (<paramref name="dx"/>, <paramref name="dy"/>) in level-<paramref name="lvl"/> texels.</summary>
    public static (float u, float v) uv(float x, float y, HpGlassRegion r, int tw, int th, int lvl, float dx = 0, float dy = 0) {
        float t = 1 << lvl;
        return ((x - r.x + dx * t) / tw, (y - r.y + dy * t) / th);
    }

    // ---- the glass's look over the blur (0xRRGGBB + alpha) ----
    /// <summary>The wash over the blurred scene: the polished-black track's colour at WASH_A (the bar must read as a
    ///     gauge over a bright sky), or with the tint on, that colour mixed toward the form's theme mid.</summary>
    public const float WASH_A = 0.48f, TINT_MIX = 0.42f, TINT_A = 0.52f;
    public const uint TRACK = 0x05070B;

    public static (uint rgb, float a) wash(bool tinted, uint theme_mid) =>
        tinted ? (HpPhase.mix(TRACK, theme_mid, TINT_MIX), TINT_A) : (TRACK, WASH_A);

    /// <summary>The frost: a pale sheen down from the top edge (to FROST_MID of the height) and a soft shade up from
    ///     the bottom, the two stops of a lit pane.</summary>
    public const float FROST_TOP_A = 0.16f, FROST_MID = 0.5f, SHADE_BOTTOM_A = 0.30f;
    public const uint FROST = 0xDDE6FF;

    /// <summary>The fallback when the blur is not available (no device, a multisampled or unknown backbuffer format):
    ///     the same wash and frost over the unblurred scene, a little denser so the bar still reads.</summary>
    public const float FALLBACK_WASH_A = 0.62f;
}
