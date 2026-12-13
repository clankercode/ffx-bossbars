using System.Numerics;
using Hexa.NET.ImGui;
using static Xertrov.BossBars.BarDraw;

namespace Xertrov.BossBars;

public sealed unsafe partial class BarRenderer {
    private const float FIEND_NAME_PX = 12.5f, FIEND_HP_PX = 14.5f;
    public bool fiends_enabled => _settings?.fiends.get() ?? false;

    private sealed class FiendDraw {
        public FiendBarActor actor;
        public int cut;
        public FiendSeen seen;
        public FiendExpansion expansion;
        public float full;
        public readonly HpBarAnim anim = new();
        public readonly HpFloat floats = new();
        public readonly HpBarFade fade = new();
        public readonly BarText text = new();
        public readonly FiendHpText number = new();
        public string? name;
        public bool projected, was_visible, placed;
        public float offset, alpha;
        public HpBarFrame frame;

        public void reset() {
            actor = default;
            cut = 0;
            seen = default;
            expansion = default;
            anim.reset();
            floats.reset();
            fade.reset();
            projected = was_visible = placed = false;
            offset = alpha = 0;
        }
    }

    private readonly FiendBarActor[] _fiend_input = new FiendBarActor[FiendBars.SLOT_COUNT];
    private readonly FiendDraw[] _fiend_draw = Array.ConvertAll(new int[FiendBars.SLOT_COUNT], _ => new FiendDraw());
    private ChatRect? _fiend_boss_band;
    private int _fiend_draw_epoch = -1;
    private double _fiend_draw_ms;

    public void draw_fiend_bars(ImDrawListPtr dl, ImFontPtr font, BarFeed? feed, ReadOnlySpan<ChatRect> avoid,
                                 Vector2 disp, double now) {
        if (feed == null || !fiends_enabled || disp.X <= 0 || disp.Y <= 0) { return; }
        FiendBattle battle = feed.osd_fiend_actors(_fiend_input);
        if (battle.epoch != _fiend_draw_epoch) {
            _fiend_draw_epoch = battle.epoch;
            foreach (FiendDraw d in _fiend_draw) { d.reset(); }
        }
        float motion = FiendBars.ease(now - _fiend_draw_ms);
        _fiend_draw_ms = now;
        double sample_now = BarFeed.fiend_clock_ms();
        int living = 0;
        foreach (FiendBarActor f in _fiend_input) { if (f.live) { living++; } }
        bool compact = FiendBars.compact(living, _settings?.fiend_compact.get() ?? FiendBars.COMPACT_DEFAULT);
        FiendVisibility visibility = _settings?.fiend_visibility.get() switch {
            "after_hit_or_target" => FiendVisibility.AfterHitOrTarget, "targeted_only" => FiendVisibility.TargetedOnly,
            _ => FiendVisibility.Always,
        };
        FiendTheme theme = _settings?.fiend_theme.get() switch {
            "tile" => FiendTheme.Tile, "numbers" => FiendTheme.Numbers, "bare" => FiendTheme.Bare, _ => FiendTheme.Ink,
        };
        FiendHud hud_mode = _settings?.fiend_hud.get() switch {
            "fade" => FiendHud.Fade, "hide" => FiendHud.Hide, _ => FiendHud.MoveUp,
        };
        FiendOverlap overlap = _settings?.fiend_overlap.get() == "fade" ? FiendOverlap.Fade : FiendOverlap.Stack;
        bool focus = _settings?.fiend_unfocused.get() ?? false;
        bool name = theme == FiendTheme.Ink || (theme == FiendTheme.Tile && (_settings?.fiend_name.get() ?? true));
        bool numbers = theme is FiendTheme.Ink or FiendTheme.Numbers || (theme == FiendTheme.Tile && (_settings?.fiend_hp.get() ?? true));
        float full_width = theme == FiendTheme.Tile ? _settings?.fiend_width.get() ?? 200 : FiendBars.WIDTH;
        float scale = BarUi.scale(disp.Y), gap = (_settings?.fiend_gap.get() ?? FiendBars.GAP_DEFAULT) * scale;
        Span<FiendPlate> plates = stackalloc FiendPlate[FiendBars.SLOT_COUNT];
        Span<FiendPlacement> placed = stackalloc FiendPlacement[FiendBars.SLOT_COUNT];
        int count = 0;
        for (int i = 0; i < _fiend_draw.Length; i++) {
            FiendBarActor f = _fiend_input[i];
            FiendDraw d = _fiend_draw[i];
            if (f.data is not { } h) { if (d.actor.data != null) { d.reset(); } continue; }
            if (d.actor.data?.monster_id != h.monster_id || (f.live && !d.actor.live)) { d.reset(); }
            if (!f.on_screen || f.sample.cut != d.cut) { d.placed = false; }
            d.cut = f.sample.cut;
            d.projected = f.on_screen;
            if (f.live || d.actor.data == null) { d.full = d.expansion.update(focus ? f.target : !compact, now); }
            d.seen.observe(h.hp, f.target);
            bool visible = d.seen.visible(visibility, f.target);
            if (f.live) { d.was_visible = visible; }
            d.frame = d.anim.update(h.hp, h.max_hp, now);
            d.floats.overkill = hp_overkill_style();
            d.floats.update(h.hp, h.max_hp, false, now, h.kill, show_kill: d.was_visible);
            bool ending = !f.live && h.dead;
            d.alpha = d.fade.update(f.live ? visible : ending && d.was_visible, ending, now, d.floats.remaining(now));
            d.actor = f;
            if (!FiendBars.draws(d.projected, d.alpha)) { d.placed = false; continue; }
            Vector2 head = d.actor.sample.at(sample_now) * new Vector2(disp.X / 512f, disp.Y / 416f);
            float small = Math.Min(full_width, numbers ? FiendBars.COMPACT_WIDTH : 84);
            float w = small + (full_width - small) * d.full;
            float hgt = theme == FiendTheme.Ink ? FiendBars.HEIGHT : name || numbers ? 22 : 8;
            if (theme is FiendTheme.Numbers or FiendTheme.Bare) { w = numbers ? 112 : 84; }
            plates[count++] = new(i, head, w * scale, hgt * scale, f.depth);
        }
        if (count == 0) { return; }
        Span<ChatRect> hud = stackalloc ChatRect[12];
        int nh = 0;
        foreach (ChatRect r in avoid) { hud[nh++] = r; }
        if (battle.active) {
            if (battle.help) { hud[nh++] = fiend_zone(BarUi.BATTLE_HELP_BAR, disp); }
            if (battle.menu) {
                hud[nh++] = fiend_zone(BarUi.BATTLE_COMMAND_MENU, disp);
                hud[nh++] = fiend_zone(BarUi.BATTLE_OVERDRIVE_TAB, disp);
                hud[nh++] = fiend_zone(new(HpBarLayout.CTB_X0, .10f, .98f, .73f), disp);
            }
            hud[nh++] = fiend_zone(new(.68f, .72f, .99f, .98f), disp);
        }
        Span<FiendOffset> previous = stackalloc FiendOffset[FiendBars.SLOT_COUNT];
        for (int i = 0; i < previous.Length; i++) { previous[i] = new(_fiend_draw[i].offset, _fiend_draw[i].placed); }
        int n = FiendBars.place_frame(plates[..count], hud[..nh], placed, disp.X, disp.Y, gap, 8 * scale,
            overlap, hud_mode, (_settings?.fiend_hud_fade.get() ?? 40) / 100f, _fiend_boss_band, previous, motion);
        hp_fonts(font);
        uint drawn = 0;
        for (int i = 0; i < n; i++) {
            FiendPlacement p = placed[i];
            FiendDraw d = _fiend_draw[p.slot];
            ChatRect rect = p.rect;
            float anchor = FiendBars.anchor_top(d.actor.sample.at(sample_now).Y * disp.Y / 416f,
                rect.y1 - rect.y0, disp.Y, gap, 8 * scale);
            drawn |= 1u << p.slot;
            d.placed = true;
            d.offset = rect.y0 - anchor;
        }
        // Paint the furthest plate first so a faded overlap never sits in front of its nearer fiend.
        for (int i = n - 1; i >= 0; i--) {
            FiendPlacement p = placed[i];
            FiendDraw d = _fiend_draw[p.slot];
            ChatRect rect = p.rect;
            FiendPlateData h = d.actor.data!.Value;
            BarText text = d.text;
            if (d.name != h.name) {
                d.name = h.name;
                text.name = System.Text.Encoding.UTF8.GetBytes(h.name.ToUpperInvariant());
                text.name_gaps = Math.Max(0, glyphs(text.name) - 1);
                text.scale = -1;
            }
            if (text.scale != scale) {
                text.scale = scale;
                text.name_w = spaced_w(_f_cinzel, _x_cinzel.size(px(FIEND_NAME_PX, scale)), 0, text.name);
            }
            ReadOnlySpan<byte> hp = d.number.format(h.hp, h.max_hp, numbers);
            text.hp_w = spaced_w(_f_num, _x_num.size(px(FIEND_HP_PX, scale)), HpHerald.HELPER_HP_LS * scale, hp);
            float alpha = d.alpha * p.alpha;
            if (theme == FiendTheme.Ink) {
                draw_ink_plate(dl, h.hp, h.max_hp, text, hp, rect, d.frame, d.floats, now, alpha, alpha, scale, fiend: true, full: d.full);
            }
            else { draw_light_fiend(dl, d, hp, rect, now, alpha, scale, name, numbers, theme == FiendTheme.Tile); }
        }
        for (int i = 0; i < _fiend_draw.Length; i++) { if ((drawn & (1u << i)) == 0) { _fiend_draw[i].placed = false; } }
    }

    private void draw_light_fiend(ImDrawListPtr dl, FiendDraw d, ReadOnlySpan<byte> hp, ChatRect r, double now, float a, float s,
                                  bool name, bool numbers, bool tile) {
        FiendPlateData h = d.actor.data!.Value;
        float x0 = r.x0 + 2 * s, x1 = r.x1 - 2 * s, by = r.y1 - 2 * s;
        float band_h = name || numbers ? 4 * s : 6 * s;
        Span<Vector2> blade = stackalloc Vector2[6], piece = stackalloc Vector2[10];
        HpHerald.blade(blade, x0, x1, by - band_h, by, Math.Min(6 * s, (x1 - x0) / 4));
        poly(dl, blade, col(H_TRACK, .9f * a));
        line_poly(dl, blade, col(H_RIM, .6f * a), true, s);
        HpTier tier = HpBarColours.tier(h.hp, h.max_hp);
        var (top, mid, bottom) = HpBarColours.fill(tier);
        float length = x1 - x0, fx = x0 + length * d.frame.fill;
        if (d.frame.chip > d.frame.fill && HpHerald.band(blade, fx, x0 + length * d.frame.chip, piece) is var chip && chip >= 3) {
            poly(dl, piece[..chip], col(0xF08A30, a));
        }
        if (d.frame.lead > d.frame.fill && HpHerald.band(blade, fx, x0 + length * d.frame.lead, piece) is var lead && lead >= 3) {
            poly(dl, piece[..lead], col(HpBarColours.LEAD, a));
        }
        if (d.frame.fill > 0 && HpHerald.band(blade, x0, fx, piece) is var fill && fill >= 3) {
            int v = dl.VtxBuffer.Size;
            poly(dl, piece[..fill], col(0xFFFFFF, a));
            shade(dl, v, true, by - band_h, by, [(0, top, 1), (.5f, mid, 1), (1, bottom, 1)]);
        }
        float base_ = by - band_h - 2 * s, hpx = px(FIEND_HP_PX, s);
        float left = x0 + 4 * s, right = x1 - 4 * s;
        float centre = (left + right - d.text.hp_w) / 2;
        float hx = name ? right - d.text.hp_w : centre;
        var (label_alpha, label_y, compact_alpha) = FiendBars.focus_text(tile ? d.full : 1);
        if (name && label_alpha > .002f) {
            draw_ink_name(dl, d.text, left, numbers ? hx - 5 * s : right, base_ + label_y * s,
                          px(FIEND_NAME_PX, s), s, a * label_alpha, h.dead);
        }
        if (numbers) {
            draw_fiend_hp_labels(dl, hp, centre, hx, base_, hpx,
                h.dead ? 0x9AA4B4 : tier == HpTier.Normal ? 0xFFFFFF : top, a, s,
                label_alpha, label_y, compact_alpha);
        }
        float float_x = centre + (hx - centre) * d.full;
        helper_kill_float(dl, d.floats, numbers ? float_x + d.text.hp_w : right, base_, hpx, now, a, s, FIEND_HP_PX / HpHerald.NUM_PX);
    }

    private void draw_fiend_hp_labels(ImDrawListPtr dl, ReadOnlySpan<byte> hp, float compact_x, float full_x,
                                      float baseline, float size, uint color, float alpha, float scale,
                                      float label_alpha, float label_y, float compact_alpha) {
        float spacing = HpHerald.HELPER_HP_LS * scale;
        if (compact_alpha > .002f) {
            spaced(dl, _f_num, _x_num.size(size), compact_x, _x_num.top(baseline, size), spacing,
                   hp, color, alpha * compact_alpha, out _);
        }
        if (label_alpha > .002f) {
            spaced(dl, _f_num, _x_num.size(size), full_x, _x_num.top(baseline + label_y * scale, size), spacing,
                   hp, color, alpha * label_alpha, out _);
        }
    }

    private static ChatRect fiend_zone(BarZone z, Vector2 disp) => new(z.x0 * disp.X, z.y0 * disp.Y, z.x1 * disp.X, z.y1 * disp.Y);
}
