using System.Numerics;

namespace Xertrov.BossBars;

// These enums are F7 choices, and their member names are saved in players' settings: do not rename them.
public enum FiendOverlap { Stack, Fade }
public enum FiendHud { MoveUp, Fade, Hide }
public enum FiendTheme { Ink, Tile, Numbers, Bare }

internal struct FiendExpansion {
    private double? _last;
    private float _value;
    public float update(bool full, double now) {
        float target = full ? 1 : 0;
        _value = _last is double last ? _value + (target - _value) * FiendBars.ease(now - last) : target;
        _last = now;
        return _value;
    }
}

internal readonly record struct FiendProjection(bool on_screen, int x, int y, int depth, double ms = 0);
internal readonly record struct FiendPlateData(string name, int monster_id, int hp, int max_hp, HpKill kill = default) {
    public bool dead => hp <= 0;
}

internal readonly record struct FiendBarActor(FiendPlateData? data, bool live, bool target, FiendProjection projection,
                                             FiendSample sample) {
    public bool on_screen => projection.on_screen;
    public int x => projection.x;
    public int depth => projection.depth;

    public static FiendBarActor alive(FiendBarActor old, string name, int id, int hp, int max, bool target,
                                     FiendProjection projection) {
        var actor = new FiendBarActor(new FiendPlateData(name, id, hp, max), true, target, old.projection, old.sample);
        if (!old.live || old.data?.monster_id != id) { actor = actor with { projection = default }; }
        return actor.project(projection);
    }

    public FiendBarActor ended(int id, bool killed, int hit, bool overkill, FiendProjection? projection = null) {
        if (data is not { } hp || hp.monster_id != id) { return default; }
        if (live && killed) { hp = hp with { hp = 0, kill = new(hp.kill.seq + 1, hp.hp, hit, overkill) }; }
        var actor = this with { data = hp, live = false, target = false };
        return projection is { } next ? actor.project(next) : actor;
    }

    private FiendBarActor project(FiendProjection next) {
        FiendSample history = sample;
        if (!on_screen || !next.on_screen) { history.invalidate(); }
        if (next.on_screen) { history.push(new(next.x, next.y), next.ms); }
        return this with { projection = next, sample = history };
    }
}

internal sealed class FiendHpText {
    private readonly byte[] _hp = new byte[16];
    public ReadOnlySpan<byte> format(int hp, int max, bool numbers) =>
        _hp.AsSpan(0, numbers && max > 0 ? HpBarText.format_n0(hp, _hp) : 0);
}

// an F7 choice too: its member names are saved in players' settings, do not rename them
public enum FiendVisibility { Always, AfterHitOrTarget, TargetedOnly }

/// <summary>Last two game projections, in the game's 512 x 416 coordinate system.</summary>
internal struct FiendSample {
    private Vector2 _prev, _cur;
    private double _stamp, _interval;
    private bool _valid;

    public int cut { get; private set; }

    public void invalidate() => _valid = false;

    public void push(Vector2 point, double now) {
        if (_valid && now == _stamp && _cur == point) { return; }
        Vector2 delta = (point - _cur) / new Vector2(512, 416);
        double dt = now - _stamp;
        bool snap = !_valid || dt <= 0 || dt > 100 || delta.LengthSquared() > 0.25f * 0.25f;
        if (snap) { cut++; }
        _prev = snap ? point : _cur;
        _interval = Math.Clamp(dt, 8, 50);
        _stamp = now;
        _cur = point;
        _valid = true;
    }

    public readonly Vector2 at(double now) => !_valid ? default :
        Vector2.Lerp(_prev, _cur, (float)Math.Clamp((now - _stamp) / _interval, 0, 1));
}

internal struct FiendSeen {
    private int? _hp;
    private bool _revealed;

    public void observe(int hp, bool target) {
        _revealed |= target || (_hp is int last && hp < last);
        _hp = hp;
    }

    public readonly bool visible(FiendVisibility mode, bool target) => mode switch {
        FiendVisibility.AfterHitOrTarget => _revealed,
        FiendVisibility.TargetedOnly => target,
        _ => true,
    };
}

internal readonly record struct FiendPlate(int slot, Vector2 head, float width, float height, int depth);
internal readonly record struct FiendPlacement(int slot, ChatRect rect, float alpha = 1);
internal readonly record struct FiendNameFit(float x_scale, float spacing, float size_scale, bool ellipsis);

internal readonly record struct FiendOffset(float offset, bool placed);

internal static partial class FiendBars {
    public const int GAP_DEFAULT = 8, GAP_MAX = 64, COMPACT_DEFAULT = 4, SLOT_COUNT = 8;
    public const float WIDTH = 200, HEIGHT = 26, COMPACT_WIDTH = 112, COMPACT_HEIGHT = 26;

    public static bool eligible(bool enemy, bool shown, bool targetable, bool boss, int hp, int max_hp) =>
        enemy && shown && targetable && !boss && hp > 0 && max_hp > 0;

    public static float ease(double ms) => 1 - MathF.Exp(-.018f * (float)Math.Max(0, ms));

    // The full labels rise and fade together. The compact number is a separate, centered layer.
    public static (float alpha, float y, float compact_alpha) focus_text(float full) =>
        (full, (1 - full) * 4, 1 - full);

    public static bool compact(int living, int threshold) => threshold > 0 && living >= threshold;

    public static bool on_screen(int x, int y, int tx) => tx != -512 && x is >= 0 and <= 512 && y is >= 0 and <= 416;

    public static int place(Span<FiendPlate> bars, ReadOnlySpan<ChatRect> hud, Span<FiendPlacement> placed,
                            float width, float height, float gap, float inset, FiendOverlap overlap = FiendOverlap.Stack,
                            FiendHud hud_mode = FiendHud.MoveUp, float hud_fade = .4f, ChatRect? boss = null) {
        return place_frame(bars, hud, placed, width, height, gap, inset, overlap, hud_mode, hud_fade, boss, [], 1);
    }

    // CHR_SHOWN gates the native projector; an unshown actor has no new sample.
    public static FiendProjection? project(bool shown, int x, int y, int tx, int depth, double ms) =>
        shown ? new(on_screen(x, y, tx), x, y, depth, ms) : null;

    public static int place_frame(Span<FiendPlate> bars, ReadOnlySpan<ChatRect> hud, Span<FiendPlacement> output,
                                  float width, float height, float gap, float inset, FiendOverlap overlap, FiendHud hud_mode,
                                  float hud_fade, ChatRect? boss, ReadOnlySpan<FiendOffset> previous, float motion) {
        // Stable front-to-back order, with ties in slot order. At most eight inputs.
        for (int k = 1; k < bars.Length; k++) {
            FiendPlate b = bars[k];
            int i = k;
            while (i > 0 && (b.depth > bars[i - 1].depth || (b.depth == bars[i - 1].depth && b.slot < bars[i - 1].slot))) {
                bars[i] = bars[i - 1];
                i--;
            }
            bars[i] = b;
        }
        int n = place_pass(bars, hud, output, width, height, gap, inset, overlap, hud_mode, hud_fade,
                           boss, previous, motion, out uint blocked);
        if (blocked == 0 || previous.IsEmpty) { return n; }

        // Do not sacrifice a plate just to preserve earlier easing. Only use the raw layout if it rescues
        // a geometrically blocked plate; fall back as a group so the raw and eased stacks never mix.
        Span<FiendPlacement> raw = stackalloc FiendPlacement[SLOT_COUNT];
        int raw_count = place_pass(bars, hud, raw[..Math.Min(output.Length, SLOT_COUNT)], width, height, gap, inset,
                                   overlap, hud_mode, hud_fade, boss, [], 1, out _);
        if (raw_count < n) { return n; }
        foreach (FiendPlacement p in raw[..raw_count]) {
            if ((blocked & (1u << p.slot)) == 0) { continue; }
            raw[..raw_count].CopyTo(output);
            return raw_count;
        }
        return n;
    }

    private static int place_pass(ReadOnlySpan<FiendPlate> bars, ReadOnlySpan<ChatRect> hud, Span<FiendPlacement> output,
                                  float width, float height, float gap, float inset, FiendOverlap overlap, FiendHud hud_mode,
                                  float hud_fade, ChatRect? boss, ReadOnlySpan<FiendOffset> previous, float motion, out uint blocked) {
        Span<ChatRect> actual = stackalloc ChatRect[SLOT_COUNT];
        Span<ChatRect> anchors = stackalloc ChatRect[SLOT_COUNT];
        blocked = 0;
        int n = 0;
        foreach (FiendPlate b in bars) {
            if (n == output.Length) { break; }
            float half = Math.Min(b.width / 2, width / 2 - inset);
            if (half <= 0 || height < 2 * inset + b.height) { continue; }
            float cx = Math.Clamp(b.head.X, inset + half, width - inset - half);
            float top = anchor_top(b.head.Y, b.height, height, gap, inset);
            ChatRect anchor = new(cx - half, top, cx + half, top + b.height);
            FiendOffset old = (uint)b.slot < (uint)previous.Length ? previous[b.slot] : default;
            float offset = 0;
            if (!previous.IsEmpty && overlap == FiendOverlap.Stack) {
                for (int i = 0; i < n; i++) {
                    // A front plate with a carried offset must not let its raw neighbour slip below it.
                    if (above(anchors[i], anchor.x0, anchor.x1, top, b.height, gap) < top) {
                        offset = Math.Min(offset, actual[i].y0 - gap - b.height - top);
                    }
                }
            }
            if (top + offset < inset) { blocked |= 1u << b.slot; continue; }
            ChatRect start = anchor with { y0 = top + offset, y1 = top + offset + b.height };
            if (resolve(start, offset, old.offset, old.placed, motion, inset, gap, overlap, hud_mode, hud, boss,
                        actual[..n]) is not { } rect) {
                blocked |= 1u << b.slot;
                continue;
            }
            float alpha = 1;
            if (hud_mode != FiendHud.MoveUp) {
                foreach (ChatRect r in hud) {
                    if (!intersects(rect, r)) { continue; }
                    alpha = hud_mode == FiendHud.Hide ? 0 : hud_fade;
                    break;
                }
            }
            if (alpha <= 0) { continue; }
            if (overlap == FiendOverlap.Fade) {
                foreach (ChatRect r in actual[..n]) {
                    if (intersects(rect, r)) { alpha *= .4f; break; }
                }
            }
            anchors[n] = anchor;
            actual[n] = rect;
            output[n++] = new(b.slot, rect, alpha);
        }
        return n;
    }

    public static float anchor_top(float y, float h, float height, float gap, float inset) =>
        Math.Clamp(y - gap - h, inset, height - inset - h);

    public static bool draws(bool projected, float alpha) => projected && alpha > .001f;

    public static ChatRect? resolve(ChatRect rect, float offset, float previous, bool placed, float motion, float inset,
                                    float gap, FiendOverlap overlap, FiendHud hud_mode, ReadOnlySpan<ChatRect> hud,
                                    ChatRect? boss, ReadOnlySpan<ChatRect> earlier) {
        float h = rect.y1 - rect.y0;
        bool stack = overlap == FiendOverlap.Stack;
        if (hud_mode != FiendHud.MoveUp) { hud = []; }
        if (!stack) { earlier = []; }
        // Resolve the current raw target first; the previous offset is only an easing input.
        float target = resolve_up(rect, rect.y0, h, gap, inset, boss, hud, earlier);
        if (target < inset) { return null; }
        float dy = Math.Min(0, (previous - (offset + target - rect.y0)) * (1 - motion));
        float top = placed ? target + dy : target;
        // Do not ease through a live obstacle to get back to a target below it. Clamp to that side
        // first, otherwise the upward solver would put the plate back on its previous side forever.
        float floor = inset;
        if (boss is { } band) { floor = Math.Max(floor, below_floor(rect, target, band, gap)); }
        foreach (ChatRect r in hud) { floor = Math.Max(floor, below_floor(rect, target, r, gap)); }
        foreach (ChatRect r in earlier) { floor = Math.Max(floor, below_floor(rect, target, r, gap)); }
        top = resolve_up(rect, Math.Max(floor, top), h, gap, floor, boss, hud, earlier);
        return top < floor ? null : rect with { y0 = top, y1 = top + h };
    }

    private static float below_floor(ChatRect rect, float target, ChatRect obstacle, float gap) =>
        rect.overlaps_x(obstacle.x0, obstacle.x1) && target >= obstacle.y1 + gap ? obstacle.y1 + gap : 0;

    private static float resolve_up(ChatRect rect, float top, float h, float gap, float floor, ChatRect? boss,
                                    ReadOnlySpan<ChatRect> hud, ReadOnlySpan<ChatRect> earlier) {
        while (top >= floor) {
            float next = top;
            if (boss is { } band) { next = above(band, rect.x0, rect.x1, top, h, gap); }
            foreach (ChatRect r in hud) { next = Math.Min(next, above(r, rect.x0, rect.x1, top, h, gap)); }
            foreach (ChatRect r in earlier) { next = Math.Min(next, above(r, rect.x0, rect.x1, top, h, gap)); }
            if (top == next) { break; }
            top = next;
        }
        return top;
    }

    public static bool intersects(ChatRect a, ChatRect b) => a.overlaps_x(b.x0, b.x1) && a.y0 < b.y1 && b.y0 < a.y1;

    private static float above(ChatRect r, float x0, float x1, float top, float h, float gap) =>
        x0 < r.x1 && x1 > r.x0 && top < r.y1 + gap && top + h > r.y0 - gap
            ? Math.Min(top, r.y0 - gap - h) : top;

    public static FiendNameFit fit_name(float room, float width, int gaps, float spacing) {
        const float min_x = .75f, min_size = .82f;
        float glyphs = width - gaps * spacing;
        if (room >= width || glyphs <= 0) { return new(1, spacing, 1, false); }
        float x = (room - gaps * spacing) / glyphs;
        if (x >= min_x) { return new(x, spacing, 1, false); }
        float tight = spacing * .2f, squished = glyphs * min_x;
        if (gaps > 0 && room >= squished + gaps * tight) { return new(min_x, (room - squished) / gaps, 1, false); }
        float k = room / (squished + gaps * tight);
        return new(min_x, tight * Math.Max(min_size, k), Math.Max(min_size, k), k < min_size);
    }
}
