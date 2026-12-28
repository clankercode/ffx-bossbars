// Lane hpbars1 / epicbar: the boss HP bar's drawing (render thread). The host's render_imgui calls draw_hp_bars (in
// ff33.control: McpOsdModule, inside the strip's pass and its save/load and screenshot policy, but not the strip
// toggle). The numbers come from BarFeed.osd_hp_bars() (BarFeed.HpBars.cs); the decisions are in HpBars.Pure.cs and
// HpHerald.Pure.cs.
//
// Look (lane epicbar, Max 2026-11-29: gallery option A "Herald", ~/served-html/ff33/epic-bossbar/mock.html drawA): no
// plate, a feathered dark scrim; the epithet in Cinzel over the boss's name in Cinzel (silver, top to bottom), gold
// rules either side, the HP numbers right; under them a double-pointed blade gauge with quarter notches, the form gems
// in a seat on its spine, an ember chip that sheds sparks. Final form: rules, rim, epithet and gem go crimson.
// ImGui has no gradients, letter-spacing or blur: gradients recolour the vertices just drawn (shade), the scrim is a
// fan with a centre vertex, text is drawn glyph by glyph over a dark outline, glows are stacked translucent copies.
// Texts are encoded only when the record changes; nothing allocates per frame.

using System.Numerics;
using Hexa.NET.ImGui;
using static Xertrov.BossBars.BarDraw;

namespace Xertrov.BossBars;

public sealed unsafe partial class BarRenderer {
    private sealed class BarText {
        public HpBarData? src;
        public float scale = -1;
        public bool numbers;
        public string? epithet_line;
        public byte[] name = [], epithet = [], hp = [], max = [];
        public float name_w, epithet_w, hp_w, max_w;
        public int epithet_n, name_gaps;   // name_gaps: helpers (glyphs - 1; their name_w has no spacing)
        // the epithet being burnt out during a phase transition (lane bosstitles): the previous form's, kept by reference
        public byte[] old_epithet = [];
        public float old_w;
        public int old_n;
        public bool old_final;
        public byte[] final_wm = [];
        public float final_wm_w;
    }

    // ---- the Herald's palette (mock.html), 0xRRGGBB ----
    private const uint H_GOLD = 0xF3B53A, H_GOLD2 = 0xFFDF8A, H_INK = 0xF4F5F9, H_MUTE = 0xBCC0D8, H_EPITHET = 0xD8C28C,
                       H_CRIMSON = 0xE0304E, H_FINAL_TEXT = 0xFF9C86, H_RIM = 0x8E93B4, H_RIM_FINAL = 0x7A1A26,
                       H_TRACK = 0x05070B, H_SHADOW = 0x04040C, H_SCRIM = 0x05060D, H_RIM_DEAD = 0x6E7186;

    private readonly HpBarFade _hp_fade = new();
    private readonly HpBarMotion _hp_motion = new();
    private readonly HpBarHeldObstacles _hp_held = new();
    private readonly HpBarAnim[] _hp_help_anim = [new(), new(), new(), new()];   // HpBarsModel.MAX_HELPERS
    private readonly byte[] _hp_count = new byte[16];   // the counting-up HP text (no per-frame allocation)
    // fix1 L1: each helper plate's kill float (kills only: helpers show no hit labels)
    private readonly HpFloat[] _hp_help_float = [new() { kills_only = true }, new() { kills_only = true }, new() { kills_only = true },
                                                  new() { kills_only = true }];
    private readonly byte[] _hp_float_buf = new byte[16];
    private readonly BarText[] _hp_help_text = [new(), new(), new(), new()];
    private HpBarsData? _hp_last;
    // lane bossodbar: the boss OD gauge under the blade (HpOd.Pure.cs); lane multiboss: helpers have no OD line.
    // Each bar's OD row keeps its own open factor (BossDraw.od_open); lane bossodbar2
    private long _hp_battle = -1;
    private int _hp_main_slot = -1;

    /// <summary>One boss bar's draw state (lane multiboss: one per co-boss, by slot, wherever it is drawn: the big bar,
    ///     a row plate or a peers blade; its fill, floats and OD carry over when it moves between them).</summary>
    private sealed class BossDraw {
        public int slot = -1;
        public readonly HpBarAnim anim = new();
        public readonly HpPhase phase = new();
        public readonly HpFloat flt = new();                           // the big bar's float (lane hpfloat)
        public readonly HpFloat kill = new() { kills_only = true };   // a row plate's / peers blade's kill float
        public readonly BarText text = new(), small = new();
        public readonly HpOdAnim od = new();
        // lane bossodbar2: the gauge this bar draws (HpOdHold: the last one is kept through camera moves and the
        // fade-out) and its own OD row open factor (snaps on a fight's first frame, eases when the bar goes)
        public readonly HpOdHold od_hold = new();
        public readonly HpOdOpen od_open = new();
        public OdGauge od_now;    // what is drawn this frame (has false: nothing)
        public float odv;         // this bar's OD row open factor, 0..1
        public HpBarFrame f;      // this frame's fill (anim.update once per frame)
        public float nums_w;      // the big bar's numbers' width (text)

        public void reset() {
            slot = -1;
            anim.reset();
            phase.reset();
            flt.reset();
            kill.reset();
            od.reset();
            od_hold.reset();
            od_open.reset();
            od_now = default;
            odv = 0;
            text.src = small.src = null;
        }
    }

    private readonly BossDraw[] _boss = [new(), new(), new(), new()];   // HpBarsModel.MAX_BOSSES
    // lane multiboss: the primary's swap (HpSwap, by slot), the row's plates last frame and at the swap's start
    private readonly HpSwap _swap = new();
    private readonly HpOdOpen _co_open = new();
    private int _lead_slot = -1, _row_n, _row_from_n;
    private readonly int[] _row_slots = new int[HpBarsModel.MAX_BOSSES], _row_from = new int[HpBarsModel.MAX_BOSSES];
    private readonly BarText _group_text = new();
    private HpBarsData? _group_src, _group_text_src;
    private HpGroupTitle? _group_title;

    private BossDraw boss_draw(int slot) {
        foreach (BossDraw b in _boss) { if (b.slot == slot) { return b; } }
        foreach (BossDraw b in _boss) {
            if (b.slot < 0) { b.reset(); b.slot = slot; return b; }
        }
        BossDraw last = _boss[^1];   // never in the game (MAX_BOSSES); reuse the last
        last.reset();
        last.slot = slot;
        return last;
    }

    private static HpBarData? boss_by_slot(HpBarsData d, int slot) {
        for (int i = 0; i < d.boss_count; i++) { if (d.boss(i).slot == slot) { return d.boss(i); } }
        return null;
    }

    private HpMultiStyle multi_style() => _settings?.multiboss_layout.get() ?? HpMultiStyle.LeadRow;

    // ---- fonts (resources/fonts, SIL OFL 1.1), added to ImGui's atlas on first use (1.92 bakes glyphs on demand) ----
    private readonly string? _fonts_dir;
    private bool _fonts_tried;
    private ImFontPtr _f_cinzel, _f_num, _f_num_sb, _f_rubik;
    private HpFace _x_cinzel = HpHerald.NOTO, _x_num = HpHerald.NOTO, _x_rubik = HpHerald.NOTO;

    private bool hp_bars_on() => _settings?.hp_bars.get() ?? true;
    private bool hp_numbers() => _settings?.hp_numbers.get() ?? true;

    private void hp_fonts(ImFontPtr fallback) {
        if (_fonts_tried) { return; }
        _fonts_tried = true;
        _f_cinzel = _f_num = _f_num_sb = _f_rubik = fallback;
        if (_fonts_dir == null) { _logger.Warning("HP bar: no fonts dir; using the default font"); return; }
        ImFontAtlasPtr atlas = ImGui.GetIO().Fonts;
        ImFontPtr load(string file, ImFontPtr fb, ref bool ok) {
            string p = Path.Join(_fonts_dir, file);
            if (!File.Exists(p)) { ok = false; _logger.Warning($"HP bar: {p} missing; using the default font"); return fb; }
            ImFontPtr f = atlas.AddFontFromFileTTF(p, 20f);
            if (f.Handle == null) { ok = false; _logger.Warning($"HP bar: {p} did not load; using the default font"); return fb; }
            return f;
        }
        try {
            bool ok = true;
            _f_cinzel = load("Cinzel-Bold.ttf", fallback, ref ok);
            if (ok) { _x_cinzel = HpHerald.CINZEL; }
            ok = true;
            _f_num = load("BarlowSemiCondensed-Bold.ttf", fallback, ref ok);
            _f_num_sb = ok ? load("BarlowSemiCondensed-SemiBold.ttf", _f_num, ref ok) : fallback;
            if (ok) { _x_num = HpHerald.BARLOW; } else { _f_num = _f_num_sb = fallback; }
            ok = true;
            _f_rubik = load("Rubik-SemiBold.ttf", fallback, ref ok);
            if (ok) { _x_rubik = HpHerald.RUBIK; }
        }
        catch (Exception e) {
            _logger.Warning($"HP bar: font load failed ({e.Message}); using the default font");
            _f_cinzel = _f_num = _f_num_sb = _f_rubik = fallback;
            _x_cinzel = _x_num = _x_rubik = HpHerald.NOTO;
        }
    }

    private static float px(float css, float s) => MathF.Max(HpHerald.MIN_TEXT_PX, css * s);

    private void hp_text_main(BarText t, HpBarData d, string? epithet, bool numbers, float s) {
        if (ReferenceEquals(t.src, d) && t.scale == s && t.numbers == numbers && t.epithet_line == epithet) { return; }
        bool names = t.src == null || t.src.name != d.name || t.src.stage != d.stage || t.src.stages != d.stages
                     || t.src.monster_id != d.monster_id || t.scale != s || t.epithet_line != epithet;
        t.src = d;
        t.scale = s;
        t.numbers = numbers;
        t.epithet_line = epithet;
        if (names) {
            t.name = Encoding.UTF8.GetBytes(d.name.ToUpperInvariant());
            t.epithet = Encoding.UTF8.GetBytes(epithet ?? "");
            t.name_w = spaced_w(_f_cinzel, _x_cinzel.size(px(HpHerald.NAME_PX, s)), HpHerald.NAME_LS * s, t.name);
            t.epithet_w = spaced_w(_f_cinzel, _x_cinzel.size(px(HpHerald.EPITHET_PX, s)), HpHerald.EPITHET_LS * s, t.epithet);
            t.epithet_n = glyphs(t.epithet);
            bool fin = HpHerald.final_form(d) && HpHerald.final_style == HpHerald.FinalStyle.Unique;
            t.final_wm = fin ? HpHerald.FINAL_FORM_BYTES : [];
            t.final_wm_w = fin ? spaced_w(_f_cinzel, _x_cinzel.size(px(HpHerald.WATERMARK_PX, s)), HpHerald.WATERMARK_LS * s, t.final_wm) : 0;
        }
        if (HpBarText.numbers(d, numbers) is { } n) {
            t.hp = Encoding.UTF8.GetBytes(n.hp);
            t.max = Encoding.UTF8.GetBytes(n.max);
        }
        else { t.hp = []; t.max = []; }
        t.hp_w = spaced_w(_f_num, _x_num.size(px(HpHerald.NUM_PX, s)), HpHerald.NUM_LS * s, t.hp);
        t.max_w = width(_f_num_sb, _x_num.size(px(HpHerald.MAX_PX, s)), t.max);
    }

    private void hp_text_helper(BarText t, HpBarData d, bool numbers, float s, float name_px = HpHerald.HELPER_NAME_PX,
                                float hp_px = HpHerald.HELPER_HP_PX) {
        if (ReferenceEquals(t.src, d) && t.scale == s && t.numbers == numbers) { return; }
        if (t.src == null || t.src.name != d.name || t.scale != s) {
            t.name = Encoding.UTF8.GetBytes(d.name.ToUpperInvariant());
            t.name_w = spaced_w(_f_cinzel, _x_cinzel.size(px(name_px, s)), 0, t.name);
            t.name_gaps = Math.Max(0, glyphs(t.name) - 1);
        }
        t.src = d;
        t.scale = s;
        t.numbers = numbers;
        t.hp = HpBarText.numbers(d, numbers) is { } n ? Encoding.UTF8.GetBytes(n.hp) : [];
        t.hp_w = spaced_w(_f_num, _x_num.size(px(hp_px, s)), HpHerald.HELPER_HP_LS * s, t.hp);
    }

    public void draw_hp_bars(ImDrawListPtr dl, ImFontPtr font, BarFeed? feed, ReadOnlySpan<ChatRect> avoid,
                              Vector2 disp, double now) {
        _fiend_boss_band = null;
        HpBarsData? d = hp_bars_on() ? feed?.osd_hp_bars() : null;
        if (d != null) { _hp_last = d; }
        HpBarsData? show = d ?? _hp_last;
        // lane killfloat: an ending bar holds while the killing blow's float still reads (no pop); lane multiboss: any
        // co-boss's float too
        double keep = 0;
        foreach (BossDraw b in _boss) {
            if (b.slot < 0) { continue; }
            keep = Math.Max(keep, Math.Max(b.flt.remaining(now), b.kill.remaining(now)));
        }
        foreach (HpFloat hf in _hp_help_float) { keep = Math.Max(keep, hf.remaining(now)); }
        float a = _hp_fade.update(d != null, d == null || HpBarFade.ending(d), now, keep);
        if (a <= 0.001f || show == null) {
            if (a <= 0.001f) { _hp_last = d; }
            return;
        }
        hp_fonts(font);
        if (show.battle != _hp_battle || show.main.slot != _hp_main_slot) {
            _hp_battle = show.battle;
            _hp_main_slot = show.main.slot;
            foreach (BossDraw b in _boss) { b.reset(); }
            _host.sfx?.reset();   // lane bosssfx: a new battle or boss plays nothing left over
            foreach (HpBarAnim h in _hp_help_anim) { h.reset(); }
            foreach (HpFloat hf in _hp_help_float) { hf.reset(); }
            _hp_motion.reset();
            _hp_held.reset();
            _co_open.reset();   // (the bars' OD rows reset with their BossDraw)
            _swap.reset();
            _lead_slot = -1;
            _row_n = _row_from_n = 0;
            _group_src = _group_text_src = null;
        }
        int nh = Math.Min(show.helpers.Length, _hp_help_anim.Length);
        float s = BarUi.scale(disp.Y);
        bool numbers = hp_numbers();
        HpOverkillStyle ov = hp_overkill_style();
        HpBarData lead = show.lead;
        HpMultiStyle st = show.multi ? multi_style() : HpMultiStyle.LeadRow;
        if (!ReferenceEquals(_group_src, show)) {
            _group_src = show;
            _group_title = HpGroup.of(show);
        }

        // The KO that selects a new primary belongs to the outgoing big bar. On other frames use the visible
        // side of the hand-off. Both trackers consume the kill seq, but only its owning surface spawns a float.
        bool swapping = _lead_slot >= 0 && lead.slot != _lead_slot && show.multi;
        HpBarData? outgoing = swapping ? boss_by_slot(show, _lead_slot) : null;
        int large_slot = lead.slot;
        if (st == HpMultiStyle.Peers) { large_slot = -1; }
        else if (swapping && outgoing != null) { large_slot = outgoing.slot; }
        else if (show.multi && _swap.to == lead.slot && _swap.frame(now).out_a > 0.001f) { large_slot = _swap.from; }


        // ---- every boss bar's state, once per frame, wherever it is drawn (lane multiboss) ----
        int nb = Math.Min(show.boss_count, _boss.Length);
        float any_od = 0;   // the widest OD row this frame (the layout reserves its push)
        for (int i = 0; i < nb; i++) {
            HpBarData b = show.boss(i);
            BossDraw bd = boss_draw(b.slot);
            BarText t = bd.text;
            if (bd.phase.update(b, now)) {
                // a new form: keep the old epithet to burn out (the new one is encoded just below)
                t.old_epithet = t.epithet;
                t.old_w = t.epithet_w;
                t.old_n = t.epithet_n;
                t.old_final = t.src != null && HpHerald.final_form(t.src);
                if (i == 0) { _host.sfx?.transition(now, HpHerald.final_form(b), b.monster_id); }   // lane bosssfx
            }
            bd.f = bd.anim.update(b.hp, b.max_hp, now);
            bd.flt.overkill = ov;
            bd.flt.update(b.hp, b.max_hp, bd.anim.form_rising, now, b.kill, show_kill: b.slot == large_slot);
            bd.kill.overkill = ov;
            bd.kill.update(b.hp, b.max_hp, false, now, b.kill, show_kill: b.slot != large_slot);
            hp_text_main(t, b, HpGroup.lead_epithet(b, _group_title), numbers, s);
            bd.nums_w = t.hp.Length > 0 ? t.hp_w + 2 * s + t.max_w : 0;
            // lane bossodbar: the gauge while the game has one, kept through camera moves and the fade-out
            // (HpOdHold). Lane bossodbar2: each bar's OD line has its own eased factor, so one co-boss's can fade
            // while another's stays open
            HpOdHoldFrame held = bd.od_hold.update(feed?.osd_od(b.slot) ?? default, d != null);
            bd.od_now = held.gauge;
            bd.odv = bd.od_open.update(held.open, now);
            any_od = Math.Max(any_od, bd.odv);
        }
        _host.sfx?.tick(now);   // lane bosssfx: the cues due now (before any early return below)
        _host.sfx?.kills(show, now);   // lane killsfx: a boss defeat / helper kill (killfloat's kill seqs)

        // ---- the primary (HpPrimary's pick) and its swap ----
        if (swapping) {
            bool promo = outgoing == null || outgoing.dead || !outgoing.present;
            double keep_float = promo && outgoing != null ? boss_draw(outgoing.slot).flt.remaining(now) : 0;
            _swap.start(_lead_slot, lead.slot, promo, now, keep_float);
            Array.Copy(_row_slots, _row_from, _row_slots.Length);
            _row_from_n = _row_n;
        }
        _lead_slot = lead.slot;
        _row_n = Math.Min(show.row.Length, _row_slots.Length);
        for (int k = 0; k < _row_n; k++) { _row_slots[k] = show.boss(show.row[k]).slot; }

        BossDraw ld = boss_draw(lead.slot);
        float need = HpHerald.need_w(ld.text.name_w, ld.nums_w, s);
        // FFX's Sensor/Info window is no obstacle (lane epicbar fix1, Max 2026-11-29: "ignore sensor. it's okay to
        // overlap it ... steady and wide"): the bar may draw over it and keeps one width all fight.
        // lane bossodbar: the OD row eases open, pushing what is under it down (each bar's first frame of a fight
        // snaps: HpOdOpen). lane multiboss: open while any co-boss has a gauge, so a swap never moves the row
        float odo = any_od;
        float co = _co_open.update(show.multi, now);   // snaps on a fight's first frame the same way
        int nco = st == HpMultiStyle.LeadRow ? Math.Min(show.co.Length, _row_n) : nb;
        int helper_gap = (int)(_settings?.helper_gap.get() ?? HpBarLayout.HELPER_GAP_DEFAULT);
        HpBarPlace? placed = show.multi ? HpBarLayout.place_multi(disp.X, disp.Y, nh, avoid, st, nco, odo, need)
                                        : HpBarLayout.place(disp.X, disp.Y, nh, avoid, need, odo, helper_gap: helper_gap);
        if (placed is not { } target) { return; }
        _native_od_battle = show.battle;
        _native_od_inside_sin = feed?.native_od_inside_sin ?? false;
        ChatRect main = _hp_motion.update(target.main, now);
        HpBarPlace p = HpBarLayout.at(target, main, nh, odo, helper_gap);

        float band_bottom = show.multi ? main.y1 + HpMultiLayout.extra_h(st, nco, nh, odo) * s
            : nh > 0 ? p.helpers.y1 : main.y1 + HpOdLayout.extra_h(odo) * s;
        _fiend_boss_band = new(main.x0, main.y0 - 4 * s, main.x1, band_bottom + 4 * s);
        // the co-boss row's place under the main plate (C): what the main bar's OD halo stops at, too
        HpMultiPlace cp = show.multi && st == HpMultiStyle.LeadRow ? HpMultiLayout.at(st, s, main, nco, nh, odo) : default;
        if (show.multi && st == HpMultiStyle.Peers) {
            HpMultiPlace mp = HpMultiLayout.at(st, s, main, 0, nh, odo);
            draw_peers(dl, show, nb, mp, now, a, s);
            draw_helpers(dl, show, nh, p, mp, co, numbers, now, a, s);
            return;
        }

        // the big bar: the primary; a swap crossfades the outgoing and incoming bosses in one place (design.md "Swaps")
        HpSwapFrame fr = show.multi ? _swap.frame(now) : HpSwapFrame.Still;
        HpBarData? from = fr.running ? boss_by_slot(show, _swap.from) : null;
        ChatRect odr = HpOdLayout.rect(main, s);
        // lane bossodbar2 fix1 (review r1 N1): a plate that changes occupant in the swap draws its incoming copy above
        // the co-boss row, drifting down into place; while that copy shows, its top is the edge the main halo keeps
        // clear of (the same plates the row loop below draws as a pair: co_leaving)
        float ra = a * co;
        bool co_swap = false;
        for (int k = 0; k < nco && !co_swap; k++) { co_swap = co_leaving(show, fr, k) >= 0; }
        var room = HpOdLayout.main_room(p, cp, nh, nco, co, HpMultiLayout.co_top(cp.co.y0, s, co_swap, fr, ra), s);
        if (from != null && _swap.to == lead.slot) {
            BossDraw fd = boss_draw(from.slot);
            draw_herald(dl, from, fd, main, now, a, a * (1 - fr.mix), a * fr.out_a, fr.out_dy, 1, 0, s);
            draw_herald(dl, lead, ld, main, now, 0, a * fr.mix, a * fr.in_a, fr.in_dy, fr.sweep, a, s);
            draw_od(dl, odr, HpOdLayout.TIP * s, HpOdLayout.FRAME * s, from, fd, now, a * fd.odv * fr.out_a, s, room);
            draw_od(dl, odr, HpOdLayout.TIP * s, HpOdLayout.FRAME * s, lead, ld, now, a * ld.odv * fr.in_a, s, room);
        }
        else {
            draw_herald(dl, lead, ld, main, now, a, a, a, 0, 1, a, s);
            draw_od(dl, odr, HpOdLayout.TIP * s, HpOdLayout.FRAME * s, lead, ld, now, a * ld.odv, s, room);
        }

        if (!show.multi) {
            draw_helpers(dl, show, nh, p, default, 0, numbers, now, a, s);
            return;
        }

        // ---- layout C: the co-boss row (the outgoing primary takes the incoming one's plate) ----
        for (int k = 0; k < nco; k++) {
            ChatRect r = HpMultiLayout.co_plate(cp, k);
            int now_slot = _row_slots[k];
            if (co_leaving(show, fr, k) is var was_slot && was_slot >= 0
                && boss_by_slot(show, was_slot) is { } wb && boss_by_slot(show, now_slot) is { } nb_) {
                draw_co(dl, wb, boss_draw(was_slot), r, now, ra * fr.out_a, fr.out_dy, s);
                draw_co(dl, nb_, boss_draw(now_slot), r, now, ra * fr.in_a, fr.in_dy, s);
            }
            else if (boss_by_slot(show, now_slot) is { } cb) {
                draw_co(dl, cb, boss_draw(now_slot), r, now, ra, 0, s);
            }
        }
        draw_helpers(dl, show, nh, p, cp, co, numbers, now, a, s);
    }

    /// <summary>Layout C: the boss a running primary swap is taking out of row plate <paramref name="k"/> this frame (-1:
    ///     none: no swap runs, the plate keeps its boss, or either boss is gone from the model). While it is set the plate
    ///     draws that boss drifting out and the incoming one drifting in from above the row (HpMultiLayout.co_top).</summary>
    private int co_leaving(HpBarsData show, HpSwapFrame fr, int k) {
        if (!fr.running || k >= _row_n) { return -1; }
        int now_slot = _row_slots[k];
        int was_slot = k < _row_from_n ? _row_from[k] : now_slot;
        return was_slot != now_slot && boss_by_slot(show, was_slot) != null && boss_by_slot(show, now_slot) != null ? was_slot : -1;
    }

    // ---- helper plates: centred in single-boss fights; the co-boss layout keeps its existing opening motion ----
    private void draw_helpers(ImDrawListPtr dl, HpBarsData show, int nh, HpBarPlace p, HpMultiPlace mp, float co, bool numbers,
                              double now, float a, float s) {
        for (int i = 0; i < nh; i++) {
            HpBarData h = show.helpers[i];
            hp_text_helper(_hp_help_text[i], h, numbers, s);
            ChatRect hr = HpBarLayout.helper(p, i);
            if (co > 0.001f && i < mp.helper_n) { hr = lerp_rect(hr, HpMultiLayout.helper(mp, i), co); }
            draw_helper(dl, h, _hp_help_text[i], hr, _hp_help_anim[i], _hp_help_float[i], now, h.present ? a : a * 0.5f, a, s);
        }
    }

    private static ChatRect lerp_rect(ChatRect x, ChatRect y, float t) =>
        new(x.x0 + (y.x0 - x.x0) * t, x.y0 + (y.y0 - x.y0) * t, x.x1 + (y.x1 - x.x1) * t, x.y1 + (y.y1 - x.y1) * t);

    /// <summary>A co-boss plate's and a peers blade's texts (Cinzel name, Barlow HP and max at the row's sizes).</summary>
    private void hp_text_small(BarText t, HpBarData d, bool numbers, float s, float name_px, float name_ls) {
        if (ReferenceEquals(t.src, d) && t.scale == s && t.numbers == numbers) { return; }
        if (t.src == null || t.src.name != d.name || t.scale != s) {
            t.name = Encoding.UTF8.GetBytes(d.name.ToUpperInvariant());
            t.name_w = spaced_w(_f_cinzel, _x_cinzel.size(px(name_px, s)), name_ls * s, t.name);
        }
        t.src = d;
        t.scale = s;
        t.numbers = numbers;
        if (HpBarText.numbers(d, numbers) is { } n) {
            t.hp = Encoding.UTF8.GetBytes(n.hp);
            t.max = Encoding.UTF8.GetBytes(n.max);
        }
        else { t.hp = []; t.max = []; }
        t.hp_w = width(_f_num, _x_num.size(px(HpMultiLayout.CO_HP_PX, s)), t.hp);
        t.max_w = width(_f_num_sb, _x_num.size(px(HpMultiLayout.CO_MAX_PX, s)), t.max);
    }

    /// <summary>The name, HP and max of a small bar, left from <paramref name="nx"/> and right to <paramref name="rx"/> on
    ///     baseline <paramref name="base_"/>; the name fits (down to 82 %, then a soft fade) before the numbers; the
    ///     kill float rises off the HP count.</summary>
    private void small_texts(ImDrawListPtr dl, HpBarData b, BossDraw bd, float nx, float rx, float base_, uint name_top,
                             uint name_bottom, double now, float a, float s) {
        BarText t = bd.small;
        float npx = px(HpMultiLayout.CO_NAME_PX, s), hpx = px(HpMultiLayout.CO_HP_PX, s), mpx = px(HpMultiLayout.CO_MAX_PX, s);
        float hp_x = rx;
        if (t.max.Length > 0) {
            outlined(dl, _f_num_sb, _x_num.size(mpx), rx - t.max_w, _x_num.top(base_, mpx), t.max, H_MUTE, a);
            hp_x = rx - t.max_w - 2 * s;
        }
        if (t.hp.Length > 0) {
            outlined(dl, _f_num, _x_num.size(hpx), hp_x - t.hp_w, _x_num.top(base_, hpx), t.hp, b.dead ? 0x9AA4B4u : H_INK, a);
            helper_kill_float(dl, bd.kill, hp_x, base_, hpx, now, a, s, HpMultiLayout.CO_HP_PX / HpHerald.NUM_PX);
        }
        float nx1 = (t.hp.Length > 0 ? hp_x - t.hp_w : rx) - HpMultiLayout.CO_NAME_GAP * s;
        float room = nx1 - nx, k = t.name_w <= 0 ? 1 : Math.Clamp(room / t.name_w, 0.82f, 1f);
        float nsize = _x_cinzel.size(npx * k), ntop = _x_cinzel.top(base_, npx * k);
        dl.PushClipRect(new Vector2(nx - 4 * s, ntop - 4 * s), new Vector2(MathF.Max(nx, nx1), base_ + 8 * s), true);
        int all = dl.VtxBuffer.Size;
        int first = spaced(dl, _f_cinzel, nsize, nx, ntop, HpMultiLayout.CO_NAME_LS * s * k, t.name, 0xFFFFFF, a, out float drawn_w);
        shade(dl, first, true, ntop + nsize * 0.2f, ntop + nsize * 0.85f, [(0, name_top, 1), (1, name_bottom, 1)]);
        if (nx + drawn_w > nx1 + 0.5f) { soften_right(dl, all, nx1, HpHerald.HELPER_NAME_FADE * s); }
        dl.PopClipRect();
    }

    /// <summary>A small blade (a co plate's, a peers blade): rim, track, ember chip, lead, the themed fill (the tier's
    ///     warm colours when low), the top light and the notches at <paramref name="notches"/>.</summary>
    private void small_blade(ImDrawListPtr dl, HpBarData b, BossDraw bd, float ix0, float ix1, float by0, float by1, float tip,
                             float rim, uint rim_rgb, float rim_a, float rim_w, ReadOnlySpan<float> notches, float a, float s) {
        Span<Vector2> outer = stackalloc Vector2[6], sh = stackalloc Vector2[6], part = stackalloc Vector2[8];
        HpHerald.blade(outer, ix0, ix1, by0, by1, tip, rim);
        poly(dl, outer, col(0x020309, 0.9f * a));
        line_poly(dl, outer, col(rim_rgb, rim_a * a), true, rim_w);
        HpHerald.blade(sh, ix0, ix1, by0, by1, tip);
        poly(dl, sh, col(H_TRACK, 0.9f * a));
        HpBarFrame f = bd.f;
        float L = ix1 - ix0, fx = ix0 + L * f.fill;
        if (f.chip > f.fill + 0.0005f && HpHerald.band(sh, fx, ix0 + L * f.chip, part) is var nc and > 0) {
            int fi = dl.VtxBuffer.Size;
            poly(dl, part[..nc], col(0xFFFFFF, a));
            shade(dl, fi, true, by0, by1, [(0, 0xFFE2A0, 1), (0.15f, 0xF08A30, 1), (0.7f, 0xF08A30, 1), (1, 0x9A3410, 1)]);
        }
        if (f.lead > f.fill + 0.0005f && HpHerald.band(sh, fx, ix0 + L * f.lead, part) is var nl and > 0) {
            poly(dl, part[..nl], col(HpBarColours.LEAD, 0.75f * a));
        }
        if (f.fill > 0.0005f && HpHerald.band(sh, ix0 - 1, MathF.Max(fx, ix0 + 1), part) is var nf and > 0) {
            HpTier tier = HpBarColours.tier(b.hp, b.max_hp);
            (uint top, uint mid, uint bottom) = HpPhase.tier_fill(tier, b.stage, b.stages, b.monster_id);
            int fi = dl.VtxBuffer.Size;
            poly(dl, part[..nf], col(0xFFFFFF, a));
            shade(dl, fi, true, by0, by1, [(0, top, 1), (0.45f, mid, 1), (1, bottom, 1)]);
            fi = dl.VtxBuffer.Size;
            poly(dl, part[..nf], col(0x000000, a));
            shade(dl, fi, false, ix0, MathF.Max(fx, ix0 + 1), [(0, 0x000000, 0.28f), (1, 0x000000, 0)]);
            if (fx < ix1 - 1.5f) {
                float hh = HpHerald.half_at(ix0, ix1, fx, tip, (by1 - by0) / 2), my = (by0 + by1) / 2;
                if (hh > 0.5f) { dl.AddLine(new Vector2(fx, my - hh), new Vector2(fx, my + hh), col(0xFFFFFF, 0.8f * a), MathF.Max(1f, 1.2f * s)); }
            }
        }
        dl.AddLine(new Vector2(ix0 + tip, by0 + 0.5f), new Vector2(ix1 - tip, by0 + 0.5f), col(0xFFFFFF, 0.35f * a), 1f);
        foreach (float q in notches) {
            float nx = MathF.Round(ix0 + L * q) + 0.5f;
            dl.AddLine(new Vector2(nx, by0), new Vector2(nx, by1), col(H_TRACK, 0.8f * a), MathF.Max(1f, 1.6f * s));
        }
    }

    private static readonly float[] CO_NOTCHES = [0.25f, 0.5f, 0.75f], D_NOTCHES = [0.5f];

    /// <summary>A gem on a small bar: lit (the boss's theme, as the form gems), unlit (a sealed rim) or ash (dead).</summary>
    private static void small_gem(ImDrawListPtr dl, HpBarData b, float x, float y, float r, bool lit, float a, float s) {
        Span<Vector2> dia = stackalloc Vector2[4];
        if (b.dead) { gem_ash(dl, dia, x, y, r, a, s); return; }
        (uint gl, uint gm, uint gd, uint grim) = HpPhase.gem(Math.Max(1, b.stage), Math.Max(1, b.stages), b.monster_id);
        diamond(dia, x, y, r);
        if (!lit) {
            poly(dl, dia, col(0x0B0E18, a));
            line_poly(dl, dia[..4], col(grim, 0.8f * a), true, MathF.Max(1f, 1.1f * s));
            return;
        }
        for (int k = 2; k >= 1; k--) { diamond(dia, x, y, r + 2.2f * k * s); poly(dl, dia, col(gm, 0.16f * a)); }
        diamond(dia, x, y, r);
        int fi = dl.VtxBuffer.Size;
        poly(dl, dia, col(0xFFFFFF, a));
        shade(dl, fi, true, y - r, y + r, [(0, lerp_rgb(gl, 0xFFFFFF, 0.6f), 1), (0.12f, gl, 1), (0.5f, gm, 1), (1, gd, 1)]);
        line_poly(dl, dia[..4], col(lerp_rgb(gl, 0xFFFFFF, 0.35f), 0.75f * a), true, 1f);
    }

    // ---- layout C's co-boss plate (gallery multiboss mock.html coPlate): a slanted plate on a scrim with a steel
    // hairline on top and a gold one under it, gem + Cinzel name, HP / max right, a quartered blade and its own OD line.
    // It is its own piece (not the helper plate scaled up), drawn by HpMultiLayout's rect ----
    private void draw_co(ImDrawListPtr dl, HpBarData b, BossDraw bd, ChatRect r, double now, float a, float dy, float s) {
        if (a <= 0.002f) { return; }
        hp_text_small(bd.small, b, hp_numbers(), s, HpMultiLayout.CO_NAME_PX, HpMultiLayout.CO_NAME_LS);
        float x0 = MathF.Round(r.x0), x1 = MathF.Round(r.x1), y0 = MathF.Round(r.y0 + dy * s), y1 = y0 + MathF.Round(r.y1 - r.y0);
        float pt = HpMultiLayout.CO_SLANT * s;
        Span<Vector2> plate = [new(x0, y1), new(x0 + pt, y0), new(x1, y0), new(x1 - pt, y1)];
        int fi = dl.VtxBuffer.Size;
        poly(dl, plate, col(H_SCRIM, a));
        shade(dl, fi, false, x0, x1, [(0, H_SCRIM, 0.76f), (1, H_SCRIM, 0.52f)]);
        dl.AddRectFilledMultiColor(new Vector2(x0 + pt, y0), new Vector2(x1, y0 + 1), col(H_RIM, 0.75f * a), col(H_RIM, 0.2f * a),
                                   col(H_RIM, 0.2f * a), col(H_RIM, 0.75f * a));
        dl.AddRectFilledMultiColor(new Vector2(x0, y1 - 1), new Vector2(x1 - pt, y1), col(H_GOLD, 0.85f * a), col(H_GOLD, 0.05f * a),
                                   col(H_GOLD, 0.05f * a), col(H_GOLD, 0.85f * a));
        float ix0 = x0 + HpMultiLayout.CO_INSET * s, ix1 = x1 - HpMultiLayout.CO_INSET * s;
        small_gem(dl, b, x0 + HpMultiLayout.CO_GEM_X * s, y0 + HpMultiLayout.CO_GEM_Y * s, HpMultiLayout.CO_GEM_R * s, !b.dead, a, s);
        bool dead = b.dead;
        small_texts(dl, b, bd, x0 + HpMultiLayout.CO_NAME_X * s, ix1, y0 + HpMultiLayout.CO_TEXT_BASE * s,
                    dead ? 0x9AA4B4u : 0xFFFFFFu, dead ? H_RIM_DEAD : 0xE6E9F6u, now, a, s);
        float by0 = y0 + HpMultiLayout.CO_BLADE_Y0 * s, by1 = by0 + HpMultiLayout.CO_BLADE_H * s, tip = HpMultiLayout.CO_TIP * s;
        small_blade(dl, b, bd, ix0, ix1, by0, by1, tip, HpMultiLayout.CO_RIM * s, dead ? H_RIM_DEAD : H_RIM, 0.7f, 1f, CO_NOTCHES, a, s);
        // its own OD line (design Q4) while it has a gauge and fights; the halo stays inside the plate, off the blade
        if (!dead) {
            float ot = HpMultiLayout.CO_OD_TIP * s;
            var orc = new ChatRect(ix0 + tip, y0 + HpMultiLayout.CO_OD_Y0 * s, ix1 - tip, y0 + (HpMultiLayout.CO_OD_Y0 + HpMultiLayout.CO_OD_H) * s);
            draw_od(dl, orc, ot, HpMultiLayout.CO_OD_FRAME * s, b, bd, now, a * bd.odv, s, HpMultiLayout.co_room(y0, y1, s));
        }
    }

    // ---- layout D (F7 hpbars.multiboss_layout "Peers"): the group title + subtitle head the bar; one equal blade per
    // co-boss side by side, names and HP above, OD lines under; the primary's blade is lit (gold rim, a glow in its theme
    // colour, a lit gem; HpSwap.light crossfades it), a KO greys a blade in place. Nothing changes place ----
    private void draw_peers(ImDrawListPtr dl, HpBarsData show, int nb, HpMultiPlace mp, double now, float a, float s) {
        ChatRect box = mp.main;
        var room = HpMultiLayout.d_room(box, mp.helpers, s);
        if (!ReferenceEquals(_group_text_src, show) || _group_text.scale != s) {
            _group_text_src = show;
            BarText g = _group_text;
            HpGroupTitle? gt = _group_title;
            string title = gt?.title ?? show.lead.name.ToUpperInvariant();
            string sub = gt?.subtitle ?? HpHerald.epithet(show.lead) ?? "";
            g.scale = s;
            g.name = Encoding.UTF8.GetBytes(title);
            g.name_w = spaced_w(_f_cinzel, _x_cinzel.size(px(HpMultiLayout.D_TITLE_PX, s)), HpMultiLayout.D_TITLE_LS * s, g.name);
            g.epithet = Encoding.UTF8.GetBytes(sub);
            g.epithet_w = spaced_w(_f_cinzel, _x_cinzel.size(px(HpHerald.EPITHET_PX, s)), HpHerald.EPITHET_LS * s, g.epithet);
        }
        BarText t = _group_text;
        float x0 = MathF.Round(box.x0), x1 = MathF.Round(box.x1), y0 = MathF.Round(box.y0);
        float cx = MathF.Round((x0 + x1) / 2), half = (x1 - x0) / 2;
        float Y(float u) => y0 + u * s;
        scrim(dl, new Vector2(cx, Y(66)), half + 80 * s, 84 * s, a);
        if (t.epithet.Length > 0) {
            float k = HpHerald.epithet_draw_scale(x1 - x0, t.epithet_w, s), epx = HpHerald.epithet_px(s, k);
            spaced(dl, _f_cinzel, _x_cinzel.size(epx), cx - t.epithet_w * k / 2, _x_cinzel.top(Y(HpHerald.EPITHET_BASE), epx),
                   HpHerald.EPITHET_LS * s * k, t.epithet, H_EPITHET, a, out _);
        }
        float tpx = px(HpMultiLayout.D_TITLE_PX, s), tk = Math.Clamp((x1 - x0 - 2 * HpHerald.EPITHET_MARGIN * s) / MathF.Max(1, t.name_w), 0.6f, 1f);
        float tsz = _x_cinzel.size(tpx * tk), ttop = _x_cinzel.top(Y(HpHerald.NAME_BASE), tpx * tk), nw = t.name_w * tk;
        int first = spaced(dl, _f_cinzel, tsz, cx - nw / 2, ttop, HpMultiLayout.D_TITLE_LS * s * tk, t.name, 0xFFFFFF, a, out _);
        shade(dl, first, true, ttop + tsz * 0.18f, ttop + tsz * 0.78f, [(0, 0xFFFFFF, 1), (0.55f, HpHerald.NAME_MID, 1), (1, 0xC9CEE6, 1)]);
        float ry = Y(HpHerald.RULE_Y);
        for (int sg = -1; sg <= 1; sg += 2) {
            if (HpHerald.rule(cx, half, nw / 2, sg, s) is not var (xa, xb)) { continue; }
            float lx0 = MathF.Min(xa, xb), lx1 = MathF.Max(xa, xb);
            uint ca = col(H_GOLD, 0.95f * a), cb = col(H_GOLD, 0);
            dl.AddRectFilledMultiColor(new Vector2(lx0, ry - 0.8f * s), new Vector2(lx1, ry + 0.8f * s),
                                       sg < 0 ? cb : ca, sg < 0 ? ca : cb, sg < 0 ? ca : cb, sg < 0 ? cb : ca);
            Span<Vector2> dm = [new(xa - sg * 1 * s, ry), new(xa + sg * 7 * s, ry - 4 * s), new(xa + sg * 15 * s, ry), new(xa + sg * 7 * s, ry + 4 * s)];
            poly(dl, dm, col(H_GOLD, a));
        }
        float by0 = Y(HpMultiLayout.D_BLADE_Y0), by1 = Y(HpMultiLayout.D_BLADE_Y1), tip = HpMultiLayout.D_TIP * s;
        Span<Vector2> halo = stackalloc Vector2[6];
        for (int i = 0; i < nb; i++) {
            HpBarData b = show.boss(i);
            BossDraw bd = boss_draw(b.slot);
            hp_text_small(bd.small, b, hp_numbers(), s, HpMultiLayout.D_NAME_PX, HpMultiLayout.D_NAME_LS);
            (float bx0, float bx1) = HpMultiLayout.d_blade(box, i, nb, s);
            bx0 = MathF.Round(bx0); bx1 = MathF.Round(bx1);
            bool dead = b.dead;
            float fw = dead ? 0 : _swap.light(b.slot, show.lead.slot, now);
            if (fw > 0.002f) {
                // the lit blade's glow in its theme colour
                (_, uint gm, _) = HpPhase.fill(Math.Max(1, b.stage), Math.Max(1, b.stages), b.monster_id);
                for (int k = 3; k >= 1; k--) {
                    HpHerald.blade(halo, bx0, bx1, by0, by1, tip, (HpMultiLayout.D_RIM + 2.4f * k) * s);
                    poly(dl, halo, col(gm, 0.12f * fw * a));
                }
            }
            small_gem(dl, b, bx0 + tip + 2 * s, Y(HpMultiLayout.D_GEM_Y), HpMultiLayout.D_GEM_R * s, fw > 0.5f, a, s);
            uint ntop = dead ? 0x9AA4B4u : lerp_rgb(0xE6E9F6, 0xFFFFFF, fw), nbot = dead ? H_RIM_DEAD : lerp_rgb(0x9AA0BE, 0xF2D9B0, fw);
            small_texts(dl, b, bd, bx0 + tip + 12 * s, bx1 - tip + 2 * s, Y(HpMultiLayout.D_LABEL_BASE), ntop, nbot, now, a, s);
            uint rim = fw > 0.002f && !dead ? lerp_rgb(H_RIM, H_GOLD, fw) : dead ? H_RIM_DEAD : H_RIM;
            small_blade(dl, b, bd, bx0, bx1, by0, by1, tip, HpMultiLayout.D_RIM * s, rim, 0.75f + 0.2f * fw, 1 + 0.6f * fw, D_NOTCHES, a, s);
            if (!dead) {
                var orc = new ChatRect(bx0 + tip, Y(HpMultiLayout.D_OD_Y0), bx1 - tip, Y(HpMultiLayout.D_OD_Y0 + HpMultiLayout.D_OD_H));
                draw_od(dl, orc, HpMultiLayout.D_OD_TIP * s, HpOdLayout.FRAME * s, b, bd, now, a * bd.odv, s, room);
            }
        }
    }

    // ---- the main banner + blade ----
    /// <summary>The Herald bar for <paramref name="d"/> in <paramref name="box"/>. Lane multiboss: three alphas, so a
    ///     primary swap can crossfade two bosses in one place: <paramref name="frame_a"/> the plate (scrim, rim, track,
    ///     notches, top light), <paramref name="fill_a"/> the gauge (fill, chip, sparks, shards, gems),
    ///     <paramref name="text_a"/> the texts (epithet, name, rules, numbers, floats) drifting <paramref name="text_dy"/>
    ///     design units; <paramref name="sweep"/> (0..1) scales the fill (a KO promotion's sweep up from empty);
    ///     <paramref name="over_a"/> the parts drawn over the fill (top light, notches; drawn once, by the incoming boss).</summary>
    private void draw_herald(ImDrawListPtr dl, HpBarData d, BossDraw bd, ChatRect box, double now, float frame_a, float fill_a,
                             float text_a, float text_dy, float sweep, float over_a, float s) {
        BarText t = bd.text;
        float nums_w = bd.nums_w;
        // the phase transition (lane bosstitles): ms since the form change, NaN when none runs
        double pt = bd.phase.active(now) ? bd.phase.since(now) : double.NaN;
        bool trans = !double.IsNaN(pt);
        // a climb cut short (a KO mid-climb, review r1 M1) plays no sweep head and no surge at full
        bool climb_fx = trans && !bd.anim.form_cut;
        (float shine, float pulse, float sdx, float sdy) = climb_fx ? HpPhase.surge(pt) : (float.NaN, 0f, 0f, 0f);
        float x0 = MathF.Round(box.x0 + sdx * s), x1 = MathF.Round(box.x1 + sdx * s), y0 = MathF.Round(box.y0 + sdy * s);
        float cx = MathF.Round((x0 + x1) / 2), half = (x1 - x0) / 2;
        bool final_ = HpHerald.final_form(d), dead = d.dead;
        float Y(float u) => y0 + u * s;
        float TY(float u) => y0 + (u + text_dy) * s;

        // scrim: a feathered dark ellipse behind the banner and blade (no plate)
        scrim(dl, new Vector2(cx, Y(56)), half + 70 * s, 74 * s, frame_a);

        // the final form's crimson rides the transition: the rules turn behind the flare, the rim behind the sweep
        bool to_final = trans && final_;

        // FINAL FORM watermark (Max on bt_final: "FINAL FORM somewhere ... in the background, blurry and
        // semitransparent"): a large crimson word behind the name, soft from stacked offset copies; it fades in with the
        // new title on the transition
        if (final_ && t.final_wm.Length > 0) {
            float wa = trans ? HpPhase.smooth((pt - HpPhaseTimes.STRIKE_AT) / 600) : 1;
            if (wa > 0.01f) {
                float wpx = px(HpHerald.WATERMARK_PX, s), wsz = _x_cinzel.size(wpx), wls = HpHerald.WATERMARK_LS * s;
                float wx = cx - t.final_wm_w / 2, wy = _x_cinzel.top(TY(HpHerald.WATERMARK_BASE), wpx);
                watermark(dl, _f_cinzel, wsz, wx, wy, wls, t.final_wm, wa * text_a, s);
            }
        }

        // epithet: shrinks to keep clear of the plate's ends (a long per-form title on a narrow plate); during a
        // transition the old one burns out letter by letter and the new one strikes in from the centre
        float ebase = TY(HpHerald.EPITHET_BASE);
        if (trans && !HpPhase.burnt(pt) && t.old_epithet.Length > 0) {
            float k = HpHerald.epithet_draw_scale(x1 - x0, t.old_w, s), epx = HpHerald.epithet_px(s, k);
            spaced_fx(dl, _f_cinzel, _x_cinzel.size(epx), cx - t.old_w * k / 2, _x_cinzel.top(ebase, epx),
                      HpHerald.EPITHET_LS * s * k, t.old_epithet, t.old_n, t.old_final ? H_FINAL_TEXT : H_EPITHET, true, pt, s, text_a);
            for (int i = 0; i < HpPhaseTimes.EMBER_COUNT; i++) {
                HpSpark e = HpPhase.ember(i, pt, cx - t.old_w * k / 2, t.old_w * k, ebase, s);
                if (e.a > 0.01f) { spark(dl, e, text_a); }
            }
        }
        if (t.epithet.Length > 0) {
            float k = HpHerald.epithet_draw_scale(x1 - x0, t.epithet_w, s), epx = HpHerald.epithet_px(s, k);
            float ep = _x_cinzel.size(epx), etop = _x_cinzel.top(ebase, epx);
            uint ec = final_ ? H_FINAL_TEXT : H_EPITHET;
            if (trans) {
                spaced_fx(dl, _f_cinzel, ep, cx - t.epithet_w * k / 2, etop, HpHerald.EPITHET_LS * s * k, t.epithet,
                          t.epithet_n, ec, false, pt, s, text_a);
            }
            else { spaced(dl, _f_cinzel, ep, cx - t.epithet_w * k / 2, etop, HpHerald.EPITHET_LS * s * k, t.epithet, ec, text_a, out _); }
        }

        // name (shrinks to clear the numbers on a narrow plate), silver top to bottom with its lower part leaning toward
        // the form's theme (lane nametint), also on the final form
        float ns = HpHerald.name_scale(x1 - x0, t.name_w, nums_w, s);
        float npx = px(HpHerald.NAME_PX, s) * ns, nsize = _x_cinzel.size(npx), nw = t.name_w * ns;
        float ntop = _x_cinzel.top(TY(HpHerald.NAME_BASE), npx);
        int first = spaced(dl, _f_cinzel, nsize, cx - nw / 2, ntop, HpHerald.NAME_LS * s * ns, t.name, 0xFFFFFF, text_a, out _);
        if (dead) { shade(dl, first, true, ntop, ntop + nsize, [(0, 0x9AA4B4, 1), (1, 0x6E7186, 1)]); }
        else {
            // lane nametint: the lower stops lean toward the form's theme (the wash's lookup, so it moves with the fill)
            (uint th_top, uint th_mid, _) = HpPhase.fill(d.stage, d.stages, d.monster_id);
            (uint nlow, uint nbottom) = HpHerald.name_tint(th_top, th_mid);
            shade(dl, first, true, ntop + nsize * 0.18f, ntop + nsize * 0.78f,
                  [(0, 0xFFFFFF, 1), (0.55f, HpHerald.NAME_MID, 1), (0.8f, nlow, 1), (1, nbottom, 1)]);
        }

        // rules: from the name out toward the blade's ends, fading out; a diamond and a curl at the inner end
        (float fh, float fa) = trans ? HpPhase.flare(pt) : (0f, 0f);
        // the rules' colour: crimson on the final form; while turning final, gold ahead of the flare's head
        uint rc = final_ && !(to_final && fh < 1) ? H_CRIMSON : H_GOLD;
        uint dc = to_final && fh < 1 ? lerp_rgb(H_GOLD, H_CRIMSON, Math.Clamp(fh * 3, 0, 1)) : rc;
        float ry = TY(HpHerald.RULE_Y);
        for (int sg = -1; sg <= 1; sg += 2) {
            if (HpHerald.rule(cx, half, nw / 2, sg, s) is not var (xa, xb)) { continue; }
            float lx0 = MathF.Min(xa, xb), lx1 = MathF.Max(xa, xb);
            uint ca = col(rc, 0.95f * text_a), cb = col(rc, 0);
            dl.AddRectFilledMultiColor(new Vector2(lx0, ry - 0.8f * s), new Vector2(lx1, ry + 0.8f * s),
                                       sg < 0 ? cb : ca, sg < 0 ? ca : cb, sg < 0 ? ca : cb, sg < 0 ? cb : ca);
            float hx = xa + (xb - xa) * fh;
            if (to_final && fh > 0 && fh < 1) {
                // crimson spreads out behind the flare's head
                float c0 = MathF.Min(xa, hx), c1 = MathF.Max(xa, hx);
                uint cc0 = col(H_CRIMSON, 0.95f * text_a), cc1 = col(H_CRIMSON, 0.95f * text_a * (1 - 0.9f * fh));
                dl.AddRectFilledMultiColor(new Vector2(c0, ry - 0.85f * s), new Vector2(c1, ry + 0.85f * s),
                                           sg < 0 ? cc1 : cc0, sg < 0 ? cc0 : cc1, sg < 0 ? cc0 : cc1, sg < 0 ? cc1 : cc0);
            }
            if (fa > 0.01f) {
                // the flare: a lit trail behind the head, a bloom and a white-gold point; sparks shed along the run
                float tx = xa + (hx - xa) * 0.55f;
                uint t0 = col(H_GOLD2, 0), t1 = col(0xFFF6D8, 0.95f * fa * text_a);
                float tl = MathF.Min(tx, hx), tr = MathF.Max(tx, hx);
                if (tr - tl > 1) {
                    dl.AddRectFilledMultiColor(new Vector2(tl, ry - 1.2f * s), new Vector2(tr, ry + 1.2f * s),
                                               sg < 0 ? t1 : t0, sg < 0 ? t0 : t1, sg < 0 ? t0 : t1, sg < 0 ? t1 : t0);
                }
                for (int k = 3; k >= 1; k--) {
                    dl.AddCircleFilled(new Vector2(hx, ry), (2 + 3 * k) * s, col(H_GOLD2, 0.12f * fa * text_a), 16);
                }
                dl.AddCircleFilled(new Vector2(hx, ry), 2.2f * s, col(0xFFFDF2, fa * text_a), 12);
                for (int k = 0; k < HpPhaseTimes.FLARE_SPARKS; k++) {
                    HpSpark fs = HpPhase.flare_spark(k, pt, xa, xb, ry, s);
                    if (fs.a > 0.01f) { spark(dl, fs, text_a); }
                }
            }
            Span<Vector2> dm = [new(xa - sg * 1 * s, ry), new(xa + sg * 7 * s, ry - 4 * s), new(xa + sg * 15 * s, ry), new(xa + sg * 7 * s, ry + 4 * s)];
            poly(dl, dm, col(dc, text_a));
            uint cc = col(dc, 0.7f * text_a);
            float w = MathF.Max(1f, 1.2f * s);
            Vector2 q0 = new(xa + sg * 22 * s, ry), q1 = new(xa + sg * 42 * s, ry - 4 * s), q2 = new(xa + sg * 42 * s, ry + 3 * s);
            dl.AddBezierQuadratic(q0, new Vector2(xa + sg * 32 * s, ry - 9 * s), q1, cc, w, 12);
            dl.AddBezierQuadratic(q1, new Vector2(xa + sg * 48 * s, ry), q2, cc, w, 8);
        }


        // the blade: rim, track, chip, fill
        float by0 = Y(HpHerald.BLADE_Y0), by1 = Y(HpHerald.BLADE_Y1), tip = HpHerald.TIP * s;
        Span<Vector2> outer = stackalloc Vector2[6], blade = stackalloc Vector2[6], part = stackalloc Vector2[8];
        HpHerald.blade(outer, x0, x1, by0, by1, tip, HpHerald.RIM * s);
        HpHerald.blade(blade, x0, x1, by0, by1, tip);
        HpBarFrame f = bd.f;
        if (sweep < 0.999f) {
            // a KO promotion: the incoming fill sweeps up from empty (no chip, no lead)
            float sv = f.fill * Math.Clamp(sweep, 0f, 1f);
            f = new HpBarFrame(sv, sv, sv, f.target);
        }
        if (_host.sfx is { } bsfx) {
            // lane bosssfx: a climb cut short (a KO) drops the surge; then hand over the cues due now
            if (bd.anim.form_cut) { bsfx.cut(); }
        }
        float L = x1 - x0, fx = x0 + L * f.fill, chx = x0 + L * f.chip;
        float sw = climb_fx ? HpPhase.sweep(pt) : 0;
        poly(dl, outer, col(0x020309, 0.9f * frame_a));
        if (to_final && f.fill < 0.999f) {
            // turning final: the rim stays steel ahead of the sweep and turns crimson behind it
            line_poly(dl, outer[..6], col(H_RIM, 0.75f * frame_a), true, 1f);
            if (f.fill > 0.0005f) { rim_upto(dl, outer, fx + 4 * s, col(H_RIM_FINAL, 0.95f * frame_a), MathF.Max(1f, 1.3f * s)); }
        }
        else { line_poly(dl, outer[..6], col(final_ ? H_RIM_FINAL : H_RIM, 0.75f * frame_a), true, 1f); }
        if (pulse > 0.01f) {
            // the surge's rim pulse: the rim grows out and glows, then settles
            Span<Vector2> pr = stackalloc Vector2[6];
            uint pc = final_ ? 0xFF6A80u : H_GOLD2;
            for (int k = 3; k >= 1; k--) {
                HpHerald.blade(pr, x0, x1, by0, by1, tip, (HpHerald.RIM + 2.5f * k * pulse * 2) * s);
                line_poly(dl, pr[..6], col(pc, 0.22f * pulse * fill_a), true, MathF.Max(1f, (1 + k) * s));
            }
        }
        if (frame_a > 0.002f) {
            if (hp_track() == HpTrackStyle.Black) { poly(dl, blade, col(H_TRACK, 0.86f * frame_a)); }
            else { glass_track(dl, blade, x0, x1, by0, by1, d, frame_a, s); }
        }
        double tz = bd.phase.since_zero(now);
        if (bd.phase.shattering(now) && HpPhase.death_flash(tz) is var df and > 0) { poly(dl, blade, col(0xFFE2A0, df * fill_a)); }
        HpTier tier = HpBarColours.tier(d.hp, d.max_hp);
        // each form its own palette in the normal tier (Max: "more extreme and aggressive" per phase); the warm
        // low/critical tiers win over every theme — except on the final form, where they deepen the crimson
        // (lane bossbar3a, Max: "stay the same or go a deeper red, even deeper still for critical")
        (uint top, uint mid, uint bottom) = HpPhase.tier_fill(tier, d.stage, d.stages, d.monster_id);
        if (tier == HpTier.Critical) {
            // critical pulses (it must read apart from a crimson final-form theme)
            float cp = HpBarColours.critical_pulse(now);
            top = lerp_rgb(top, 0xFFFFFF, 0.25f * cp);
            mid = lerp_rgb(mid, 0xFF7A66, 0.35f * cp);
        }
        bool chip = f.chip > f.fill + 0.0005f;
        if (chip && HpHerald.band(blade, fx, chx, part) is var nc and > 0) {
            // ember glow, then the ember: a thin pale top highlight over a saturated orange body, deep orange at the bottom (r1 N2)
            for (int k = 3; k >= 1; k--) {
                float g = 2.2f * k * s;
                dl.AddRectFilled(new Vector2(MathF.Max(fx - g, x0 + tip), by0 - g), new Vector2(MathF.Min(chx + g, x1 - tip), by1 + g),
                                 col(0xFF8A2A, 0.10f * fill_a), g + 2 * s);
            }
            ReadOnlySpan<(float t, uint rgb, float a)> ember = [(0, 0xFFE2A0, 1), (0.15f, 0xF08A30, 1), (0.7f, 0xF08A30, 1), (1, 0x9A3410, 1)];
            Span<Vector2> strip = stackalloc Vector2[10];
            poly(dl, part[..nc], col(0xF08A30, fill_a));          // the body with an anti-aliased outline
            ImDrawListFlags fl = dl.Flags;
            dl.Flags &= ~ImDrawListFlags.AntiAliasedFill;   // the strips over it: no fringe seams between them
            for (int k = 0; k + 1 < ember.Length; k++) {
                float sy0 = by0 + (by1 - by0) * ember[k].t, sy1 = by0 + (by1 - by0) * ember[k + 1].t;
                if (HpHerald.band_y(part[..nc], sy0, sy1, strip) is var nst and > 0) {
                    int fi = dl.VtxBuffer.Size;
                    poly(dl, strip[..nst], col(0xFFFFFF, fill_a));
                    shade(dl, fi, true, sy0, sy1, ember.Slice(k, 2));
                }
            }
            dl.Flags = fl;
        }
        if (f.lead > f.fill + 0.0005f && HpHerald.band(blade, fx, x0 + L * f.lead, part) is var nl and > 0) {
            poly(dl, part[..nl], col(HpBarColours.LEAD, 0.75f * fill_a));
        }
        if (f.fill > 0.0005f && HpHerald.band(blade, x0 - 1, MathF.Max(fx, x0 + 1), part) is var nf and > 0) {
            int fi = dl.VtxBuffer.Size;
            poly(dl, part[..nf], col(0xFFFFFF, fill_a));
            shade(dl, fi, true, by0, by1, [(0, top, 1), (0.45f, mid, 1), (1, bottom, 1)]);
            // darker toward the far end (left), the bright lead edge
            fi = dl.VtxBuffer.Size;
            poly(dl, part[..nf], col(0x000000, fill_a));
            shade(dl, fi, false, x0, MathF.Max(fx, x0 + 1), [(0, 0x000000, 0.28f), (1, 0x000000, 0)]);
            // the lead edge, as tall as the blade is at fx: it narrows in a tip and is gone at full HP (r1 L1)
            float bh = (by1 - by0) / 2, lh = HpHerald.half_at(x0, x1, fx, tip, bh), bm = (by0 + by1) / 2;
            if (lh > 0.75f) {
                float gr = 2 * s * lh / bh;
                dl.AddRectFilled(new Vector2(MathF.Max(x0, fx - 2.5f * s), bm - lh - gr), new Vector2(MathF.Min(x1, fx + 2.5f * s), bm + lh + gr),
                                 col(top, 0.35f * fill_a), MathF.Min(2 * s, lh));
                dl.AddLine(new Vector2(fx, bm - lh), new Vector2(fx, bm + lh), col(0xFFFFFF, 0.9f * fill_a), MathF.Max(1f, 1.6f * s));
            }
        }
        // the refill sweep (lane bosstitles): a bright band behind the head, a bloom and a white edge
        if (sw > 0.01f && f.fill > 0.0005f && f.fill < 0.9995f) {
            float tail = MathF.Max(x0, fx - 200 * s);
            if (HpHerald.band(blade, tail, fx, part) is var nsw and > 0) {
                int fi = dl.VtxBuffer.Size;
                poly(dl, part[..nsw], col(0xFFF6D8, fill_a));
                shade(dl, fi, false, tail, fx, [(0, 0xFFF6D8, 0), (1, 0xFFF6D8, 0.55f * sw)]);
            }
            float bm = (by0 + by1) / 2;
            uint bc = to_final ? 0xFF9C86u : 0xFFF1C2u;
            for (int k = 4; k >= 1; k--) { dl.AddCircleFilled(new Vector2(fx, bm), (4 + 5f * k) * s, col(bc, 0.12f * sw * fill_a), 20); }
            dl.AddLine(new Vector2(fx, by0), new Vector2(fx, by1), col(0xFFFFFF, sw * fill_a), MathF.Max(1f, 2 * s));
        }
        // the surge's shine: a white band sweeping the full blade left to right
        if (!float.IsNaN(shine)) {
            float sx = x0 + (x1 - x0) * shine, sw0 = MathF.Max(x0, sx - 90 * s), sw1 = MathF.Min(x1, sx + 24 * s);
            if (HpHerald.band(blade, sw0, sw1, part) is var nsh and > 0) {
                int fi = dl.VtxBuffer.Size;
                poly(dl, part[..nsh], col(0xFFFFFF, fill_a));
                shade(dl, fi, false, sw0, sw1, [(0, 0xFFFFFF, 0), (0.78f, 0xFFFFFF, 0.75f), (1, 0xFFFFFF, 0)]);
            }
        }
        // top light along the upper edge
        dl.AddLine(new Vector2(x0 + tip, by0 + 0.5f), new Vector2(x1 - tip, by0 + 0.5f), col(0xFFFFFF, 0.35f * over_a), 1f);

        // quarter notches and their ticks below the blade
        bool gems = HpHerald.has_gems(d);
        foreach (float q in HpHerald.notches(gems)) {
            float nx = MathF.Round(x0 + L * q) + 0.5f;
            dl.AddLine(new Vector2(nx, by0), new Vector2(nx, by1), col(H_TRACK, 0.85f * over_a), MathF.Max(1f, 2 * s));
            dl.AddTriangleFilled(new Vector2(nx, by1 + 3 * s), new Vector2(nx + 3 * s, by1 + 8 * s), new Vector2(nx - 3 * s, by1 + 8 * s),
                                 col(H_RIM, 0.8f * over_a));
        }

        // sparks off the ember while it shows
        if (chip && chx - fx > 1) {
            for (int i = 0; i < HpSparks.COUNT; i++) {
                HpSpark sp = HpSparks.at(i, now, fx, chx, by0, s);
                if (sp.a <= 0.01f) { continue; }
                Vector2 c = new(sp.x, sp.y);
                dl.AddCircleFilled(c, sp.r * 2.6f, col(0xFF9A3A, sp.a * 0.18f * fill_a), 12);
                dl.AddCircleFilled(c, sp.r * 1.6f, col(0xFF9A3A, sp.a * 0.25f * fill_a), 10);
                dl.AddCircleFilled(c, MathF.Max(0.8f, sp.r), col(sp.hot ? 0xFFE7A0u : 0xFFB25Au, sp.a * fill_a), 8);
            }
        }

        // shards thrown off the blade when the bar reaches 0 (fixed table, gravity)
        if (bd.phase.shattering(now)) {
            float spread = MathF.Max(40 * s, L * bd.phase.zero_frac * 1.4f);
            Span<Vector2> tri = stackalloc Vector2[3];
            for (int i = 0; i < HpPhaseTimes.SHARD_COUNT; i++) {
                HpShard sh = HpPhase.shard(i, tz, x0 + tip, spread, (by0 + by1) / 2, s);
                if (sh.a <= 0.01f) { continue; }
                float c = MathF.Cos(sh.rot), sn = MathF.Sin(sh.rot), r = sh.r;
                tri[0] = new(sh.x - (-r) * sn, sh.y + (-r) * c);
                tri[1] = new(sh.x + r * 0.6f * c - r * 0.5f * sn, sh.y + r * 0.6f * sn + r * 0.5f * c);
                tri[2] = new(sh.x - r * 0.7f * c - r * 0.3f * sn, sh.y - r * 0.7f * sn + r * 0.3f * c);
                poly(dl, tri, col(sh.hot ? 0xFFD27Au : 0xF08A30u, sh.a * fill_a));
            }
        }

        // form gems in a seat on the blade's spine (a transition spends the old and ignites the new)
        if (gems) { draw_gems(dl, d, cx, by0 - 1 * s, fill_a, s, trans ? pt : double.NaN, bd.phase.from, bd.phase.to); }

        // numbers last (over the sparks): right end, over the blade
        if (t.hp.Length > 0) {
            float base_ = TY(HpHerald.NUM_BASE), mpx = px(HpHerald.MAX_PX, s), hpx = px(HpHerald.NUM_PX, s);
            float mx = x1 - HpHerald.NUM_INSET * s - t.max_w, rx = mx - 2 * s;
            float nsz = _x_num.size(hpx), nls = HpHerald.NUM_LS * s, numtop = _x_num.top(base_, hpx);
            outlined(dl, _f_num_sb, _x_num.size(mpx), mx, _x_num.top(base_, mpx), t.max, H_MUTE, text_a);
            // a new form's climb: the number counts up with the blade (it must not read full before the blade does);
            // otherwise it eases from the old HP to the new under the damage float (lane hpfloat)
            int shown_hp = bd.anim.form_rising ? HpBarText.count_up(d.hp, f.fill, f.target) : bd.flt.count(now);
            bd.flt.shown(shown_hp);
            ReadOnlySpan<byte> hp = t.hp;
            float hw = t.hp_w;
            if (shown_hp != d.hp && HpBarText.format_n0(shown_hp, _hp_count) is var cn and > 0) {
                hp = _hp_count.AsSpan(0, cn);
                hw = spaced_w(_f_num, nsz, nls, hp);
            }
            float ca = bd.flt.count_alpha(now);
            if (ca > 0.004f) { spaced(dl, _f_num, nsz, rx - hw, numtop, nls, hp, H_INK, text_a * ca, out _); }
            // the delta labels: same font, size and right edge as the count, rising from it. Drawn at the count's own
            // size and (rounded) glyph positions, so at rest it sits exactly on the count; the sub-pixel rise and the
            // swell (about the baseline's right end) go onto the vertices (HpFloat.place; ImGui truncates positions
            // and rounds font sizes, r1 M1)
            float rtop = MathF.Round(numtop);
            for (int i = 0; i < HpFloat.SLOTS; i++) {
                if (!bd.flt.label(i, now, out HpFloatLabel l)) { continue; }
                int n = HpFloat.format(l.value, _hp_float_buf);
                if (n <= 0) { continue; }
                (uint ct, uint cb, uint cg) = bd.flt.colours(l);
                ReadOnlySpan<byte> lt = _hp_float_buf.AsSpan(0, n);
                float lw = spaced_w(_f_num, nsz, nls, lt);
                float ltop = rtop + l.dy * s;
                if (l.kind == HpFloat.OVERKILL) {
                    overkill_float(dl, bd.flt.overkill, l, lt, lw, nsz, nls, rx, ltop, rtop, base_ - numtop, ct, cb, cg, text_a, s);
                    continue;
                }
                HpFloatPlace pl = HpFloat.place(ltop, rx, ltop + (base_ - numtop), l.scale);
                float_text(dl, _f_num, nsz, rx - lw, pl, nls, lt, ct, cb, cg, l.a * text_a, l.glow * text_a,
                           bd.flt.style.glow_r * s);
            }
        }
    }

    /// <summary>A helper's kill labels (fix1 L1): drawn like the main count's, from the helper's HP count (right edge
    ///     <paramref name="rx"/>, baseline <paramref name="base_"/>), at its size; an overkill in the overkill look,
    ///     scaled by the helper's number size over the main one's.</summary>
    private void helper_kill_float(ImDrawListPtr dl, HpFloat kf, float rx, float base_, float hpx, double now, float a, float s,
                                   float k = HpHerald.HELPER_HP_PX / HpHerald.NUM_PX) {
        float nsz = _x_num.size(hpx), nls = HpHerald.NUM_LS * s, numtop = _x_num.top(base_, hpx);
        float rtop = MathF.Round(numtop);
        for (int i = 0; i < HpFloat.SLOTS; i++) {
            if (!kf.label(i, now, out HpFloatLabel l)) { continue; }
            int n = HpFloat.format(l.value, _hp_float_buf);
            if (n <= 0) { continue; }
            (uint ct, uint cb, uint cg) = kf.colours(l);
            ReadOnlySpan<byte> lt = _hp_float_buf.AsSpan(0, n);
            float lw = spaced_w(_f_num, nsz, nls, lt);
            float ltop = rtop + l.dy * s * k;
            if (l.kind == HpFloat.OVERKILL) {
                overkill_float(dl, kf.overkill, l, lt, lw, nsz, nls, rx, ltop, rtop, base_ - numtop, ct, cb, cg, a, s * k);
                continue;
            }
            HpFloatPlace pl = HpFloat.place(ltop, rx, ltop + (base_ - numtop), l.scale);
            float_text(dl, _f_num, nsz, rx - lw, pl, nls, lt, ct, cb, cg, l.a * a, l.glow * a, kf.style.glow_r * s * k);
        }
    }

    // ---- the overkill float (lane killfloat; HpOverkill.Pure.cs has the look's curves) ----
    private HpOverkillStyle? _env_overkill;
    private bool _env_overkill_read;

    private HpOverkillStyle hp_overkill_style() {
        if (!_env_overkill_read) {
            _env_overkill_read = true;
            _env_overkill = HpOverkillStyles.parse(Environment.GetEnvironmentVariable(HpOverkillStyles.ENV));
        }
        return _env_overkill ?? HpOverkillStyles.of((int)(_settings?.overkill_style.get() ?? OverkillLook.CrimsonRadiance));
    }

    /// <summary>The overkill label: behind it a bloom (a fan, glow colour, fading out) and a ring; then the number at
    ///     its stamp scale about the baseline's right end, white-hot easing to the look's gradient, shaken; a burst of
    ///     embers or rays from its centre; the "OVERKILL" tag (Cinzel, letter-spaced, striking in) above it.</summary>
    private void overkill_float(ImDrawListPtr dl, HpOverkillStyle st, HpFloatLabel l, ReadOnlySpan<byte> lt, float lw,
                                float nsz, float nls, float rx, float ltop, float rest_top, float base_off, uint ct,
                                uint cb, uint cg, float a, float s) {
        double kt = l.kt;
        float la = l.a * a;
        // one geometry for the draw and the safe-area test (HpOverkillLayout, fix1 N3)
        HpOverkillLayout L = HpOverkillLayout.at(st, kt, rx, ltop, base_off, nsz, lw, l.scale, s);
        float ox = L.ox, oy = L.oy, ax = L.ax, ay = L.ay, h = L.h;
        Vector2 c = new(L.cx, L.cy);
        // bloom + ring behind
        (float ba, float br) = st.bloom(kt);
        if (ba > 0.004f && la > 0.002f) {
            float rxb = (lw * l.scale / 2 + st.bloom_r * s) * br, ryb = (h * 0.6f + st.bloom_r * 0.45f * s) * br;
            glow_fan(dl, c, rxb, ryb, cg, 0.55f * ba * la);
            glow_fan(dl, c, rxb * 0.55f, ryb * 0.55f, st.hot, 0.35f * ba * la);
        }
        (float rr, float ra) = st.ring_at(kt);
        if (ra > 0.004f && la > 0.002f) {
            float rxr = (lw * l.scale / 2 + 10 * s) + st.bloom_r * 1.3f * s * rr, ryr = h * 0.55f + st.bloom_r * 0.5f * s * rr;
            ellipse(dl, c, rxr, ryr, col(st.burst_rgb, ra * la), MathF.Max(1f, 2.2f * (1 - rr) * s + 0.6f));
        }
        // look D: the OVERKILL word, beneath the number (fix1, Max): it rises slower than the number to sit behind it,
        // grows, widens, turns from gold to orange, outlives the number and burns out (fix3)
        if (st.word is { } ws && ws.at(kt) is var w && w.a > 0.004f) {
            overkill_word(dl, st, w, kt, HpOverkillLayout.word_cx(st, rx, lw),
                          HpOverkillLayout.word_centre(st, w, rest_top, base_off, nsz, s), a, l.a, s);
        }
        // the number: white-hot to the gradient
        if (la > 0.002f) {
            float heat = st.heat(kt);
            uint top = lerp_rgb(ct, st.hot, heat), bot = lerp_rgb(cb, st.hot, heat * 0.85f);
            // drawn at the count's whole-pixel x; the shake's fractional x goes back on the vertices (fix2: no rounding)
            HpFloatPlace pl = HpFloat.place(ltop + oy, ax, ay, l.scale, fx: ox);
            float_text(dl, _f_num, nsz, rx - lw, pl, nls, lt, top, bot, cg, la, la, 3.2f * s * l.scale);
        }
        // the burst over it
        for (int i = 0; i < st.burst && la > 0.002f; i++) {
            HpBurst p = st.particle(i, kt);
            if (p.a <= 0.004f) { continue; }
            Vector2 at = c + new Vector2(p.x * s, p.y * s);
            uint pc = col(i % 3 == 0 ? st.hot : st.burst_rgb, p.a * la);
            if (st.rays) {
                Vector2 dir = new(MathF.Cos(p.ang) * 1.6f, MathF.Sin(p.ang) * 0.75f);
                dir = Vector2.Normalize(dir);
                float len = MathF.Min(p.dist, 16f) * s;
                dl.AddLine(at - dir * len, at, pc, MathF.Max(1f, p.r * s));
            }
            else {
                dl.AddCircleFilled(at, p.r * 2.6f * s, col(st.glow, 0.25f * p.a * la), 10);
                dl.AddCircleFilled(at, MathF.Max(0.8f, p.r * s), pc, 8);
            }
        }
        // the classic tag (looks A/B/C): Cinzel, letter-spaced, centred over the number, striking in from wider spacing
        (float tga, float spread) = st.tag_at(kt);
        if (st.word == null && tga > 0.004f && st.tag.Length > 0) {
            ReadOnlySpan<byte> tag = HpOverkillTag(st);
            float tpx = px(st.tag_px, s), tsz = _x_cinzel.size(tpx), tls = 3.2f * s * spread;
            float tw = spaced_w(_f_cinzel, tsz, tls, tag);
            float tx = c.X - tw / 2 + ox * 0.5f;
            spaced(dl, _f_cinzel, tsz, tx, _x_cinzel.top(L.tag_base(s), tpx), tls, tag, st.tag_rgb, tga * la, out _);
        }
    }

    /// <summary>Look D's word: every glyph placed at its exact sub-pixel position and size (HpGlyphPlace: drawn at a
    ///     whole pixel at one fixed font size, the vertices then moved and scaled), so the glide, the growth and the
    ///     widening spacing never step by a pixel (fix2). fix3 (Max: the blur "looks a bit tacky (looks much better on
    ///     'FINAL FORM')"): no haze; a tight trace like the FINAL FORM watermark's (copies on two rings, low alpha, no
    ///     outline under them), a dark outline, the core; in its last 840 ms the letters burn out left to right on the
    ///     boss title's burn (HpPhase.burn colour ramp, rise and embers, the same as the epithet's).
    ///     <paramref name="cx"/>, <paramref name="cy"/>: the word's centre and its caps' centre (pixels).</summary>
    private void overkill_word(ImDrawListPtr dl, HpOverkillStyle st, HpOverkillWord w, double kt, float cx, float cy,
                               float a, float number_a, float s) {
        ReadOnlySpan<byte> tag = HpOverkillTag(st);
        HpOverkillWordStyle ws = st.word!;
        // one font size for the whole animation (the largest, so scaling only shrinks); the size is a vertex scale
        float base_sz = _x_cinzel.size(px(ws.px_to, s)), tpx = px(w.px, s), sz = _x_cinzel.size(tpx);
        float k = sz / base_sz, tls = w.ls * s;
        int n = Math.Min(tag.Length, 16);
        Span<float> gx = stackalloc float[16];
        float tw = 0;
        fixed (byte* p = tag) {
            for (int i = 0; i < n; i++) {
                gx[i] = tw;
                tw += _f_cinzel.CalcTextSizeA(base_sz, float.MaxValue, 0f, p + i, p + i + 1).X * k + (i < n - 1 ? tls : 0);
            }
        }
        // the glyph's top-left from the caps' centre: the baseline is centre + cap/2, the ImGui top is baseline - ascent
        float x0 = cx - tw / 2, bl = HpOverkillLayout.word_base(cy, tpx), ty = _x_cinzel.top(bl, tpx);
        // while the number is up the word stays a step back (fix1 live: a solid word behind the fading number made the
        // number hard to read); it comes forward as the number fades
        float wa = w.a * a * (1 - 0.5f * w.travel * number_a), halo = w.halo * s;
        float d = MathF.Max(1f, sz / 26f);
        fixed (byte* p = tag) {
            for (int i = 0; i < n; i++) {
                HpGlyph g = ws.glyph(i, n, kt);
                if (g.a <= 0.004f) { continue; }
                float ga = wa * g.a;
                uint c = HpPhase.burn_rgb(w.rgb, g.heat);
                Vector2 o = new(x0 + gx[i], ty + g.dy * s);
                // the FINAL FORM watermark's softness: copies on two rings (2.2 and 4.4 units there), very low alpha
                if (halo > 0.3f) {
                    for (int ring = 2; ring >= 1; ring--) {
                        float r = halo * ring / 2;
                        for (int q = 0; q < 8; q++) {
                            float th = q * MathF.Tau / 8 + ring * 0.39f;
                            glyph(dl, _f_cinzel, base_sz, p + i, o + new Vector2(MathF.Cos(th) * r, MathF.Sin(th) * r), k,
                                  col(c, ga * (ring == 1 ? 0.10f : 0.06f)));
                        }
                    }
                }
                // a dark outline, so it reads on a bright scene (as the title's burning epithet), then the core
                for (int q = 0; q < 8; q++) {
                    Vector2 off = new(MathF.Cos(q * MathF.PI / 4) * d, MathF.Sin(q * MathF.PI / 4) * d + 0.6f * d);
                    glyph(dl, _f_cinzel, base_sz, p + i, o + off, k, col(H_SHADOW, 0.3f * ga));
                }
                glyph(dl, _f_cinzel, base_sz, p + i, o, k, col(c, ga));
            }
        }
        // the burn's embers off the word, as off the burning epithet
        if (kt >= ws.fade_from) {
            for (int i = 0; i < HpPhaseTimes.EMBER_COUNT; i++) {
                HpSpark e = HpPhase.ember(i, kt - ws.fade_from, x0, tw, bl, s);
                if (e.a > 0.01f) { spark(dl, e, a); }
            }
        }
    }

    /// <summary>One single-byte glyph at the exact position <paramref name="at"/> and scale <paramref name="k"/> of the
    ///     font size <paramref name="size"/> (HpGlyphPlace: ImGui draws it at the whole pixel, its vertices then move).</summary>
    private static void glyph(ImDrawListPtr dl, ImFontPtr font, float size, byte* g, Vector2 at, float k, uint c) {
        HpGlyphPlace gp = HpGlyphPlace.at(at, k);
        int first = dl.VtxBuffer.Size;
        dl.AddText(font, size, gp.o0, c, g, g + 1);
        var v = dl.VtxBuffer;
        for (int i = first; i < v.Size; i++) {
            ref ImDrawVert w = ref v.Data[i];
            w.Pos = gp.apply(w.Pos);
        }
    }

    private static readonly byte[] OVERKILL_BYTES = "OVERKILL"u8.ToArray();
    private static ReadOnlySpan<byte> HpOverkillTag(HpOverkillStyle st) => OVERKILL_BYTES;

    /// <summary>A soft radial glow: a fan with an opaque-ish centre and a transparent rim.</summary>
    private static void glow_fan(ImDrawListPtr dl, Vector2 c, float rx, float ry, uint rgb, float a) {
        const int N = 32;
        Vector2 uv = ImGui.GetFontTexUvWhitePixel();
        uint c0 = col(rgb, a), c1 = col(rgb, 0);
        dl.PrimReserve(N * 3, 1 + N);
        uint b = dl.VtxCurrentIdx;
        dl.PrimWriteVtx(c, uv, c0);
        for (int i = 0; i < N; i++) {
            float th = i * MathF.Tau / N;
            dl.PrimWriteVtx(new Vector2(c.X + MathF.Cos(th) * rx, c.Y + MathF.Sin(th) * ry), uv, c1);
        }
        for (int i = 0; i < N; i++) {
            dl.PrimWriteIdx((ushort)b); dl.PrimWriteIdx((ushort)(b + 1 + i)); dl.PrimWriteIdx((ushort)(b + 1 + (i + 1) % N));
        }
    }

    private static void ellipse(ImDrawListPtr dl, Vector2 c, float rx, float ry, uint colr, float w) {
        Span<Vector2> pts = stackalloc Vector2[40];
        for (int i = 0; i < pts.Length; i++) {
            float th = i * MathF.Tau / pts.Length;
            pts[i] = new(c.X + MathF.Cos(th) * rx, c.Y + MathF.Sin(th) * ry);
        }
        line_poly(dl, pts, colr, true, w);
    }

    // ---- the glass track (lane bossbar3; HpGlass.Pure.cs has the why, HpGlass.cs the D3D11 side) ----
    private HpTrackStyle? _env_track;
    private bool? _env_tint;
    private bool _env_read;

    private HpTrackStyle hp_track() {
        if (!_env_read) {
            _env_read = true;
            _env_track = HpGlass.parse_style(Environment.GetEnvironmentVariable(HpGlass.ENV_STYLE));
            _env_tint = HpGlass.parse_bool(Environment.GetEnvironmentVariable(HpGlass.ENV_TINT));
            HpGlassGpu.set_logger(m => _logger.Info(m));
            HpGlassGpu.pointers ??= _host.d3d;
        }
        return HpGlass.style(_env_track, _settings?.track_glass.get() ?? true);
    }

    private bool hp_track_tint() => HpGlass.tint(_env_tint, _settings?.track_tint.get() ?? false);

    /// <summary>The empty track as frosted glass: the game frame under the blade, blurred (a coarse mip drawn as four
    ///     offset bilinear taps), under a dark wash (tinted with the form's theme when hpbars.track_tint is on) and a
    ///     frost sheen. Without the blur (no device yet, an unsupported backbuffer) the wash alone, denser.</summary>
    private void glass_track(ImDrawListPtr dl, ReadOnlySpan<Vector2> blade, float x0, float x1, float y0, float y1,
                             HpBarData d, float a, float s) {
        int lvl = HpGlass.level(s);
        OsdViewportInput m = _host.viewport;
        int bw = (int)(m.back_w > 0 ? m.back_w : m.display_w), bh = (int)(m.back_h > 0 ? m.back_h : m.display_h);
        HpGlassRegion want = HpGlass.region(x0 - HpHerald.TIP * s, y0, x1 + HpHerald.TIP * s, y1, lvl, bw, bh);
        bool blur = HpGlassGpu.capture(want, ImGui.GetFrameCount()) && HpGlassGpu.has_level(lvl);
        if (blur) {
            HpGlassRegion r = HpGlassGpu.region;
            (int tw, int th) = HpGlassGpu.size;
            dl.PushTexture(HpGlassGpu.texture(lvl));
            for (int k = 0; k < HpGlass.TAPS; k++) {
                HpGlassGpu.tap_callback(dl, k, HpGlass.factor(k, a * _host.alpha));   // lane shotclean: a blend factor, not a vertex colour
                (float dx, float dy) = HpGlass.tap(k);
                textured_fan(dl, blade, r, tw, th, lvl, dx, dy);
            }
            HpGlassGpu.restore_callback(dl);
            dl.PopTexture();
        }
        bool tint = hp_track_tint();
        (uint wrgb, float wa) = HpGlass.wash(tint, HpPhase.fill(d.stage, d.stages, d.monster_id).mid);
        poly(dl, blade, col(wrgb, HpGlass.wash_alpha(blur, wa) * a));
        // frost: a pale sheen from the top edge to the middle, a soft shade up from the bottom edge
        int fi = dl.VtxBuffer.Size;
        poly(dl, blade, col(0xFFFFFF, a));
        shade(dl, fi, true, y0, y1, [(0, HpGlass.FROST, HpGlass.FROST_TOP_A), (HpGlass.FROST_MID, HpGlass.FROST, 0),
                                     (HpGlass.FROST_MID, 0x000000, 0), (1, 0x000000, HpGlass.SHADE_BOTTOM_A)]);
    }

    /// <summary>The convex blade as a textured fan (no anti-aliased fringe: the wash and the rim cover the edge), UVs
    ///     from the backbuffer position into the glass texture, shifted by a tap offset.</summary>
    private static void textured_fan(ImDrawListPtr dl, ReadOnlySpan<Vector2> pts, HpGlassRegion r, int tw, int th, int lvl,
                                     float dx, float dy) {
        int n = pts.Length;
        dl.PrimReserve((n - 2) * 3, n);
        uint b = dl.VtxCurrentIdx;
        uint white = 0xFFFFFFFF;
        for (int i = 0; i < n; i++) {
            (float u, float v) = HpGlass.uv(pts[i].X, pts[i].Y, r, tw, th, lvl, dx, dy);
            dl.PrimWriteVtx(pts[i], new Vector2(u, v), white);
        }
        for (int i = 1; i + 1 < n; i++) {
            dl.PrimWriteIdx((ushort)b); dl.PrimWriteIdx((ushort)(b + i)); dl.PrimWriteIdx((ushort)(b + i + 1));
        }
    }

    private static void draw_gems(ImDrawListPtr dl, HpBarData d, float cx, float gy, float a, float s,
                                  double pt, int from, int to) {
        float sw = HpHerald.seat_half(d.stages, s);
        Span<Vector2> seat = [new(cx - sw, gy), new(cx - sw + 10 * s, gy - 9 * s), new(cx + sw - 10 * s, gy - 9 * s),
                              new(cx + sw, gy), new(cx + sw - 10 * s, gy + 9 * s), new(cx - sw + 10 * s, gy + 9 * s)];
        poly(dl, seat, col(H_TRACK, 0.92f * a));
        line_poly(dl, seat[..6], col(H_RIM, 0.6f * a), true, 1f);
        Span<Vector2> dia = stackalloc Vector2[4];
        for (int i = 1; i <= d.stages; i++) {
            float x = HpHerald.gem_x(cx, i, d.stages, s);
            HpGem g = HpHerald.gem(i, d.stage, d.stages);
            // lane hpfloat (Max): each gem takes its own form's full-HP colours (the Current one lit, a Sealed one as
            // a faint tinted rim), so the row previews the boss's arc (Yunalesca orchid -> violet -> crimson)
            (uint gl, uint gm, uint gd, uint grim) = HpPhase.gem(i, d.stages, d.monster_id);
            float r = (g == HpGem.Current ? HpHerald.GEM_R_CURRENT : HpHerald.GEM_R) * s;
            float ign = 1;
            if (!double.IsNaN(pt)) {
                if (i == from) {
                    (float flash, float ash) = HpPhase.spend(pt);
                    if (ash <= 0) {
                        // the spent gem flashes white and swells before it dies
                        float rr = (HpHerald.GEM_R_CURRENT + 2 * flash) * s;
                        for (int k = 3; k >= 1; k--) { diamond(dia, x, gy, rr + 2.2f * k * s); poly(dl, dia, col(lerp_rgb(gm, 0xFFFFFF, 0.5f), 0.14f * a)); }
                        diamond(dia, x, gy, rr);
                        poly(dl, dia, col(lerp_rgb(gl, 0xFFFFFF, flash), a));
                        continue;
                    }
                    // ash, with the last of its light fading over it
                    gem_ash(dl, dia, x, gy, r, a, s);
                    diamond(dia, x, gy, (HpHerald.GEM_R_CURRENT * (1 - ash) + HpHerald.GEM_R * ash) * s);
                    poly(dl, dia, col(lerp_rgb(gl, 0xFFFFFF, 0.4f), 0.8f * (1 - ash) * a));
                    continue;
                }
                if (i == to) {
                    (float p, float scale, float ring_r, float ring_a) = HpPhase.ignite(pt);
                    if (p <= 0) { g = HpGem.Sealed; r = HpHerald.GEM_R * s; }
                    else {
                        dl.AddCircle(new Vector2(x, gy), ring_r * s, col(gl, ring_a * a), 32, MathF.Max(1f, 2 * (1 - p) * s));
                        r *= scale;
                        ign = Math.Min(1, p * 2);
                    }
                }
            }
            diamond(dia, x, gy, r);
            switch (g) {
                case HpGem.Spent:
                    gem_ash(dl, dia, x, gy, r, a, s);
                    break;
                case HpGem.Current: {
                    for (int k = 3; k >= 1; k--) {
                        diamond(dia, x, gy, r + 2.2f * k * s);
                        poly(dl, dia, col(gm, 0.16f * ign * a));
                    }
                    diamond(dia, x, gy, r);
                    float gy0 = gy - r, gy1 = gy + r;
                    int fi = dl.VtxBuffer.Size;
                    poly(dl, dia, col(0xFFFFFF, a));
                    shade(dl, fi, true, gy0, gy1, [(0, lerp_rgb(gl, 0xFFFFFF, 0.6f), 1), (0.12f, gl, 1), (0.5f, gm, 1), (1, gd, 1)]);
                    line_poly(dl, dia[..4], col(lerp_rgb(gl, 0xFFFFFF, 0.35f), 0.75f * a), true, 1f);
                    break;
                }
                default:
                    poly(dl, dia, col(0x0B0E18, a));
                    line_poly(dl, dia[..4], col(grim, 0.8f * a), true, MathF.Max(1f, 1.1f * s));
                    break;
            }
        }
    }

    private static void gem_ash(ImDrawListPtr dl, Span<Vector2> dia, float x, float gy, float r, float a, float s) {
        diamond(dia, x, gy, r);
        poly(dl, dia, col(0x3A3C48, a));
        line_poly(dl, dia[..4], col(0x6E7186, a), true, 1f);
        Span<Vector2> crack = [new(x - 2 * s, gy - 4 * s), new(x + 1 * s, gy - 1 * s), new(x - 1 * s, gy + 1 * s), new(x + 2 * s, gy + 4 * s)];
        line_poly(dl, crack[..4], col(0x14151C, a), false, MathF.Max(1f, 1.2f * s));
    }

    /// <summary>The rim's top and bottom edges from the left point up to x = <paramref name="hx"/> (the part the
    ///     sweep has passed), as two open polylines.</summary>
    private static void rim_upto(ImDrawListPtr dl, ReadOnlySpan<Vector2> outer, float hx, uint c, float w) {
        Span<Vector2> pts = stackalloc Vector2[4];
        ReadOnlySpan<int> top = [0, 1, 2, 3], bottom = [0, 5, 4, 3];
        for (int e = 0; e < 2; e++) {
            ReadOnlySpan<int> ch = e == 0 ? top : bottom;
            int n = 0;
            pts[n++] = outer[ch[0]];
            for (int i = 1; i < ch.Length; i++) {
                Vector2 p = outer[ch[i - 1]], q = outer[ch[i]];
                if (q.X <= hx) { pts[n++] = q; continue; }
                if (p.X < hx) { pts[n++] = Vector2.Lerp(p, q, (hx - p.X) / (q.X - p.X)); }
                break;
            }
            if (n >= 2) { line_poly(dl, pts[..n], c, false, w); }
        }
    }

    private static void spark(ImDrawListPtr dl, HpSpark sp, float a) {
        Vector2 c = new(sp.x, sp.y);
        dl.AddCircleFilled(c, sp.r * 3.2f, col(0xFF8A2A, sp.a * 0.22f * a), 12);
        dl.AddCircleFilled(c, sp.r * 1.8f, col(0xFF8A2A, sp.a * 0.3f * a), 10);
        dl.AddCircleFilled(c, MathF.Max(0.8f, sp.r), col(sp.hot ? 0xFFE7A0u : 0xFFB25Au, sp.a * a), 8);
    }

    // ---- lane bossodbar: an OD gauge in FFX's own colours (TOBtlDrawStatusLimitGauge 0x008960e0) ----
    /// <summary>A boss's OD line in <paramref name="r"/> (the fill's span, pixels): nothing while it holds no gauge.
    ///     A black frame <paramref name="frame"/> round a hexagon of the blade's family (tips <paramref name="tip"/>),
    ///     FFX's half-alpha dark track, the fill a left-to-right gradient across the filled part (FFX's 255,210,0 ->
    ///     255,138,0), easing to FFX's solid red-orange when full, with FFX's slow glow pulse round it (HpOdColours.look).
    ///     The fill eases (HpOdAnim): no steps, no flash. <paramref name="room"/>: the bars' next edges above and below
    ///     the line (pixels; NaN: none); the glow's halo never crosses them (HpOdLayout.halo_reach), sideways it keeps
    ///     its reach past the bar's points.</summary>
    private void draw_od(ImDrawListPtr dl, ChatRect r, float tip, float frame, HpBarData boss, BossDraw bd, double now, float a, float s,
                                (float above, float below) room) {
        if (a <= 0.002f || !bd.od_now.has) { return; }
        OdGauge g = bd.od_now;
        HpOdAnim anim = bd.od;
        float x0 = MathF.Round(r.x0), x1 = MathF.Round(r.x1), y0 = MathF.Round(r.y0), y1 = MathF.Round(r.y0) + MathF.Round(r.y1 - r.y0);
        Span<Vector2> outer = stackalloc Vector2[6], bar = stackalloc Vector2[6], part = stackalloc Vector2[8], halo = stackalloc Vector2[6];
        HpHerald.blade(outer, x0, x1, y0, y1, tip, frame);
        HpHerald.blade(bar, x0, x1, y0, y1, tip);
        float f = anim.update(g.frac, now);
        OdLook look = HpOdColours.look(anim.full_mix(g.full, now), now);
        if (look.glow > 0.001f) {
            // FFX's full glow: three stacked rings round the gauge, alpha pulsing with its cos(3 t); up and down only
            // as far as the room to the ticks / the rows under it (lane bossodbar2, review r1 N3)
            var (up, down) = HpOdLayout.halo_reach(y0 - frame, y1 + frame, room.above, room.below, s);
            for (int k = 3; k >= 1; k--) {
                HpOdLayout.halo(halo, x0, x1, y0, y1, tip, frame + up * k / 3, frame + down * k / 3, frame + HpOdLayout.HALO * s * k / 3);
                poly(dl, halo, col(HpOdColours.FULL, 0.10f * look.glow * a));
            }
        }
        int vertices = dl.VtxBuffer.Size;
        poly(dl, outer, col(HpOdColours.FRAME, 0.9f * a));
        if (boss.present && !boss.dead && dl.VtxBuffer.Size > vertices) {
            _native_od_drawn = NativeEnemyOd.mark(_native_od_drawn, boss.slot, boss.monster_id, _native_od_inside_sin, a, _host.alpha);
        }
        poly(dl, bar, col(HpOdColours.TRACK, HpOdColours.TRACK_A * a));
        float L = x1 - x0, fx = x0 + L * f;
        if (f > 0.0005f && HpHerald.band(bar, x0 - 1, MathF.Max(fx, x0 + 1), part) is var nf and > 0) {
            int fi = dl.VtxBuffer.Size;
            poly(dl, part[..nf], col(0xFFFFFF, a));
            shade(dl, fi, false, x0, MathF.Max(fx, x0 + 1), [(0, look.left, 1), (1, look.right, 1)]);
        }
    }

    // ---- Style B: ink plate, soft tier wash and a bright HP lip (bosshelpers mock) ----
    private void draw_helper(ImDrawListPtr dl, HpBarData h, BarText ht, ChatRect r, HpBarAnim anim, HpFloat kf, double now,
                             float a, float fa, float s) {
        HpBarFrame f = anim.update(h.hp, h.max_hp, now);
        kf.overkill = hp_overkill_style();
        kf.update(h.hp, h.max_hp, false, now, h.kill);
        draw_ink_plate(dl, h.hp, h.max_hp, ht, ht.hp, r, f, kf, now, a, fa, s);
    }

    private void draw_ink_plate(ImDrawListPtr dl, int hp, int max_hp, BarText ht, ReadOnlySpan<byte> hp_text, ChatRect r, HpBarFrame f, HpFloat kf,
                                double now, float a, float fa, float s, bool fiend = false, float full = 1) {
        float hx0 = MathF.Floor(r.x0), hy0 = MathF.Floor(r.y0), hx1 = MathF.Floor(r.x1);
        int plate_start = dl.VtxBuffer.Size;
        float ix0 = hx0 + HpHerald.HELPER_INSET * s, ix1 = hx1 - HpHerald.HELPER_INSET * s;
        float by0 = hy0 + (fiend ? 2 : HpHerald.HELPER_BAR_Y0) * s;
        float by1 = fiend ? hy0 + (r.y1 - r.y0) - 2 * s : by0 + HpHerald.HELPER_BAR_H * s;
        float tip = Math.Min(HpHerald.HELPER_TIP * s, (ix1 - ix0) / 4);
        if (tip <= 0) { return; }
        Span<Vector2> rim = stackalloc Vector2[6], sh = stackalloc Vector2[6], part = stackalloc Vector2[12], strip = stackalloc Vector2[10];
        HpHerald.blade(rim, ix0, ix1, by0, by1, tip, HpHerald.HELPER_RIM * s);
        poly(dl, rim, col(0x020309, 0.92f * a));
        line_poly(dl, rim, col(hp <= 0 ? H_RIM_DEAD : H_RIM, 0.8f * a), true, s);
        HpHerald.blade(sh, ix0, ix1, by0, by1, tip);
        poly(dl, sh, col(H_TRACK, 0.94f * a));
        HpTier tier = HpBarColours.tier(hp, max_hp);
        (uint top, uint mid, uint bottom) = tier == HpTier.Dead ? (0x6E7186u, 0x4A4C58u, 0x24252Eu) : HpBarColours.fill(tier);
        float fx = ix0 + (ix1 - ix0) * f.fill, ly = by1 - HpHerald.HELPER_LIP_H * s;
        if (f.fill > 0 && HpHerald.band(sh, ix0, fx, part) is var wash && wash >= 3) {
            poly(dl, part[..wash], col(mid, 0.16f * a));
        }
        if (HpHerald.band_y(sh, ly, by1, part) is var lip && lip >= 3) {
            poly(dl, part[..lip], col(H_TRACK, a));
            if (fiend) {
                if (f.chip > f.fill && HpHerald.band(part[..lip], fx, ix0 + (ix1 - ix0) * f.chip, strip) is var chip && chip >= 3) {
                    poly(dl, strip[..chip], col(0xF08A30, a));
                }
                if (f.lead > f.fill && HpHerald.band(part[..lip], fx, ix0 + (ix1 - ix0) * f.lead, strip) is var heal && heal >= 3) {
                    poly(dl, strip[..heal], col(HpBarColours.LEAD, .8f * a));
                }
            }
            if (f.fill > 0 && HpHerald.band(part[..lip], ix0, fx, strip) is var fill && fill >= 3) {
                // Draw both halves so the gradient has a real midpoint on the flat of the lip.
                float my = (ly + by1) / 2;
                ImDrawListFlags flags = dl.Flags;
                dl.Flags &= ~ImDrawListFlags.AntiAliasedFill; // internal seam, no double fringe
                if (HpHerald.band_y(strip[..fill], ly, my, part) is var upper && upper >= 3) {
                    int lip_start = dl.VtxBuffer.Size;
                    poly(dl, part[..upper], col(0xFFFFFF, a));
                    shade(dl, lip_start, true, ly, my, [(0, top, 1), (1, mid, 1)]);
                }
                if (HpHerald.band_y(strip[..fill], my, by1, part) is var lower && lower >= 3) {
                    int lip_start = dl.VtxBuffer.Size;
                    poly(dl, part[..lower], col(0xFFFFFF, a));
                    shade(dl, lip_start, true, my, by1, [(0, mid, 1), (1, bottom, 1)]);
                }
                dl.Flags = flags;
                if (HpHerald.band_y(strip[..fill], ly, ly + s, part) is var light && light >= 3) {
                    poly(dl, part[..light], col(0xFFFFFF, 0.45f * a));
                }
            }
            // Clip the 1.4 px lead edge to the whole blade, like the mock: starts 1 px above the lip.
            if (f.fill is > 0 and < 0.999f && HpHerald.band(sh, fx - 0.7f * s, fx + 0.7f * s, strip) is var edge && edge >= 3
                && HpHerald.band_y(strip[..edge], ly - s, by1, part) is var line && line >= 3) {
                poly(dl, part[..line], col(0xFFFFFF, 0.95f * a));
            }
        }
        line_poly(dl, sh[..4], col(0xFFFFFF, 0.25f * a), false, s);

        float t0 = ix0 + tip + HpHerald.HELPER_TEXT_PAD * s, t1 = ix1 - tip - HpHerald.HELPER_TEXT_PAD * s;
        float base_ = hy0 + (fiend ? 14.5f : HpHerald.HELPER_NAME_BASE) * s;
        float npx = px(fiend ? FIEND_NAME_PX : HpHerald.HELPER_NAME_PX, s);
        float hpx = px(fiend ? FIEND_HP_PX : HpHerald.HELPER_HP_PX, s);
        float hp_cx = (t0 + t1 - ht.hp_w) / 2;
        float hp_x = t1 - ht.hp_w;
        var (label_alpha, label_y, compact_alpha) = FiendBars.focus_text(full);
        if (hp_text.Length > 0) {
            uint hp_color = hp <= 0 ? 0x9AA4B4u : tier == HpTier.Normal ? 0xFFFFFFu : top;
            draw_fiend_hp_labels(dl, hp_text, hp_cx, hp_x, base_ + 0.4f * s, hpx, hp_color, a, s,
                label_alpha, label_y, compact_alpha);
            float float_x = hp_cx + (hp_x - hp_cx) * full;
            helper_kill_float(dl, kf, float_x + ht.hp_w, base_, hpx, now, fa, s,
                (fiend ? FIEND_HP_PX : HpHerald.HELPER_HP_PX) / HpHerald.NUM_PX);
        }
        if (label_alpha > .002f) {
            float end = hp_text.Length > 0 ? hp_x - HpHerald.HELPER_NAME_GAP * s : t1;
            draw_ink_name(dl, ht, t0, end, base_ + label_y * s, npx, s, a * label_alpha, hp <= 0);
        }
        if (fiend) {
            Vector2 sub = new(r.x0 - hx0, r.y0 - hy0);
            var v = dl.VtxBuffer;
            for (int i = plate_start; i < v.Size; i++) { v.Data[i].Pos += sub; }
        }
    }

    private void draw_ink_name(ImDrawListPtr dl, BarText text_, float x, float end, float baseline, float px_,
                               float s, float alpha, bool dead) {
        if (end <= x || text_.name.Length == 0) { return; }
        float ls = HpHerald.HELPER_NAME_LS * s;
        FiendNameFit fit = FiendBars.fit_name(end - x, text_.name_w + text_.name_gaps * ls, text_.name_gaps, ls);
        float npx = px_ * fit.size_scale, size = _x_cinzel.size(npx), y = _x_cinzel.top(baseline, npx);
        ReadOnlySpan<byte> name = text_.name, ellipsis = "..."u8;
        float reserve = fit.ellipsis ? spaced_w(_f_cinzel, size, fit.spacing, ellipsis) * fit.x_scale
            + (1 - fit.x_scale) * fit.spacing * 2 : 0;
        int first = dl.VtxBuffer.Size;
        float gx = x;
        fixed (byte* p = name, dots = ellipsis) {
            for (int i = 0; i < name.Length;) {
                int len = Math.Min(utf8_len(name[i]), name.Length - i);
                float w = _f_cinzel.CalcTextSizeA(size, float.MaxValue, 0, p + i, p + i + len).X * fit.x_scale;
                if (gx + w + (fit.ellipsis ? reserve + fit.spacing : 0) > end + .25f) { break; }
                draw_squished_glyph(dl, size, gx, y, p + i, len, fit.x_scale, alpha);
                gx += w + fit.spacing;
                i += len;
            }
            if (fit.ellipsis && reserve <= end - gx) {
                for (int i = 0; i < ellipsis.Length; i++) {
                    draw_squished_glyph(dl, size, gx, y, dots + i, 1, fit.x_scale, alpha);
                    gx += _f_cinzel.CalcTextSizeA(size, float.MaxValue, 0, dots + i, dots + i + 1).X * fit.x_scale + fit.spacing;
                }
            }
        }
        if (dead) { shade(dl, first, true, y, y + size, [(0, 0x9AA4B4, 1), (1, 0x6E7186, 1)]); }
        else { shade(dl, first, true, y + size * .2f, y + size * .85f, [(0, 0xFFFFFF, 1), (.55f, 0xE6E9F6, 1), (1, 0xAEB5D6, 1)]); }
    }

    private void draw_squished_glyph(ImDrawListPtr dl, float size, float x, float y, byte* p, int n, float scale, float alpha) {
        float xi = MathF.Floor(x);
        int first = dl.VtxBuffer.Size;
        dl.AddText(_f_cinzel, size, new Vector2(xi, MathF.Round(y)), col(0xFFFFFF, alpha), p, p + n);
        var v = dl.VtxBuffer;
        for (int i = first; i < v.Size; i++) { v.Data[i].Pos.X = x + (v.Data[i].Pos.X - xi) * scale; }
    }

    // ---- primitives ----
    private static void diamond(Span<Vector2> o, float x, float y, float r) {
        o[0] = new(x, y - r); o[1] = new(x + r * 0.8f, y); o[2] = new(x, y + r); o[3] = new(x - r * 0.8f, y);
    }

    private static void line_poly(ImDrawListPtr dl, ReadOnlySpan<Vector2> pts, uint c, bool closed, float w) {
        fixed (Vector2* p = pts) { dl.AddPolyline(p, pts.Length, c, w, closed ? ImDrawFlags.Closed : ImDrawFlags.None); }
    }

    private static void poly(ImDrawListPtr dl, ReadOnlySpan<Vector2> pts, uint c) {
        if (pts.Length < 3) { return; }
        fixed (Vector2* p = pts) { dl.AddConvexPolyFilled(p, pts.Length, c); }
    }

    /// <summary>Recolours the vertices drawn since <paramref name="first"/> along y (vertical) or x: each vertex takes
    ///     the colour of the stops at its position (clamped) and its own alpha times the stop's alpha, so a shape drawn
    ///     white at alpha a keeps a and its anti-aliased fringe.</summary>
    private static void shade(ImDrawListPtr dl, int first, bool vertical, float p0, float p1,
                              ReadOnlySpan<(float t, uint rgb, float a)> stops) {
        var v = dl.VtxBuffer;
        float span = MathF.Abs(p1 - p0) < 0.001f ? 1 : p1 - p0;
        for (int i = first; i < v.Size; i++) {
            ref ImDrawVert x = ref v.Data[i];
            float t = Math.Clamp(((vertical ? x.Pos.Y : x.Pos.X) - p0) / span, 0, 1);
            int k = 1;
            while (k < stops.Length - 1 && t > stops[k].t) { k++; }
            var (ta, ca, aa) = stops[k - 1];
            var (tb, cb, ab) = stops[k];
            float u = tb > ta ? Math.Clamp((t - ta) / (tb - ta), 0, 1) : 1;
            float va = (x.Col >> 24) / 255f;
            x.Col = col(lerp_rgb(ca, cb, u), va * (aa + (ab - aa) * u));
        }
    }

    private static uint lerp_rgb(uint a, uint b, float t) {
        uint ch(int sh) {
            float x = ((a >> sh) & 0xFF) + ((((b >> sh) & 0xFF) - (float)((a >> sh) & 0xFF)) * t);
            return (uint)Math.Clamp((int)MathF.Round(x), 0, 255) << sh;
        }
        return ch(16) | ch(8) | ch(0);
    }

    /// <summary>The scrim: a fan of two rings around a centre vertex, alpha .62 at the centre, .42 at 62%, 0 at the
    ///     rim (the mock's radial gradient).</summary>
    private static void scrim(ImDrawListPtr dl, Vector2 c, float rx, float ry, float a) {
        const int N = 48;
        Vector2 uv = ImGui.GetFontTexUvWhitePixel();
        uint c0 = col(H_SCRIM, 0.62f * a), c1 = col(H_SCRIM, 0.42f * a), c2 = col(H_SCRIM, 0);
        dl.PrimReserve(N * 9, 1 + 2 * N);
        uint b = dl.VtxCurrentIdx;
        dl.PrimWriteVtx(c, uv, c0);
        for (int i = 0; i < N; i++) {
            float th = i * MathF.Tau / N, cs = MathF.Cos(th), sn = MathF.Sin(th);
            dl.PrimWriteVtx(new Vector2(c.X + cs * rx * 0.62f, c.Y + sn * ry * 0.62f), uv, c1);
            dl.PrimWriteVtx(new Vector2(c.X + cs * rx, c.Y + sn * ry), uv, c2);
        }
        for (int i = 0; i < N; i++) {
            int j = (i + 1) % N;
            ushort m0 = (ushort)(b + 1 + 2 * i), o0 = (ushort)(b + 2 + 2 * i), m1 = (ushort)(b + 1 + 2 * j), o1 = (ushort)(b + 2 + 2 * j);
            dl.PrimWriteIdx((ushort)b); dl.PrimWriteIdx(m0); dl.PrimWriteIdx(m1);
            dl.PrimWriteIdx(m0); dl.PrimWriteIdx(o0); dl.PrimWriteIdx(o1);
            dl.PrimWriteIdx(m0); dl.PrimWriteIdx(o1); dl.PrimWriteIdx(m1);
        }
    }

    // ---- text ----
    /// <summary>The text's width with <paramref name="ls"/> after every glyph but the last.</summary>
    private static float spaced_w(ImFontPtr font, float size, float ls, ReadOnlySpan<byte> t) {
        if (t.Length == 0) { return 0; }
        float w = 0;
        int n = 0;
        fixed (byte* p = t) {
            for (int i = 0; i < t.Length; i += utf8_len(t[i]), n++) {
                int l = Math.Min(utf8_len(t[i]), t.Length - i);
                w += font.CalcTextSizeA(size, float.MaxValue, 0f, p + i, p + i + l).X;
            }
        }
        return w + ls * (n - 1);
    }

    /// <summary>The FINAL FORM watermark: crimson, soft (copies on a ring, very low alpha), no outline.</summary>
    private static void watermark(ImDrawListPtr dl, ImFontPtr font, float size, float x, float y, float ls, ReadOnlySpan<byte> t,
                                  float a, float s) {
        if (t.Length == 0) { return; }
        fixed (byte* p = t) {
            for (int ring = 2; ring >= 0; ring--) {
                float r = ring * 2.2f * s;
                int n = ring == 0 ? 1 : 8;
                for (int k = 0; k < n; k++) {
                    Vector2 o = new(MathF.Cos(k * MathF.Tau / n) * r, MathF.Sin(k * MathF.Tau / n) * r);
                    float gx = MathF.Round(x);
                    for (int i = 0; i < t.Length;) {
                        int l = Math.Min(utf8_len(t[i]), t.Length - i);
                        dl.AddText(font, size, new Vector2(gx, MathF.Round(y)) + o, col(H_CRIMSON, (ring == 0 ? 0.10f : 0.045f) * a), p + i, p + i + l);
                        gx += font.CalcTextSizeA(size, float.MaxValue, 0f, p + i, p + i + l).X + ls;
                        i += l;
                    }
                }
            }
        }
    }

    private static int glyphs(ReadOnlySpan<byte> t) {
        int n = 0;
        for (int i = 0; i < t.Length; i += utf8_len(t[i])) { n++; }
        return n;
    }

    /// <summary>Text drawn glyph by glyph through the phase transition (lane bosstitles): burning out (the glyph goes
    ///     orange then dark ember and rises as it fades) or striking in (from the centre out, white-gold settling to
    ///     <paramref name="rgb"/>). Same metrics as <see cref="spaced"/>, so the text does not shift between them.</summary>
    private static void spaced_fx(ImDrawListPtr dl, ImFontPtr font, float size, float x, float y, float ls, ReadOnlySpan<byte> t,
                                  int n, uint rgb, bool burn, double pt, float s, float a) {
        if (t.Length == 0) { return; }
        x = MathF.Round(x); y = MathF.Round(y);
        float d = MathF.Max(1f, size / 26f), gx = x;
        fixed (byte* p = t) {
            for (int i = 0, gi = 0; i < t.Length; gi++) {
                int l = Math.Min(utf8_len(t[i]), t.Length - i);
                float adv = font.CalcTextSizeA(size, float.MaxValue, 0f, p + i, p + i + l).X;
                HpGlyph g = burn ? HpPhase.burn(gi, n, pt) : HpPhase.strike(gi, n, pt);
                if (g.a > 0.004f) {
                    uint c = burn ? HpPhase.burn_rgb(rgb, g.heat)
                                  : lerp_rgb(rgb, 0xFFF6D8, g.heat);
                    Vector2 at = new(MathF.Round(gx), MathF.Round(y + g.dy * s));
                    for (int k = 0; k < 8; k++) {
                        Vector2 o = new(MathF.Cos(k * MathF.PI / 4) * d, MathF.Sin(k * MathF.PI / 4) * d);
                        dl.AddText(font, size, at + o, col(H_SHADOW, 0.45f * g.a * a), p + i, p + i + l);
                    }
                    dl.AddText(font, size, at, col(c, g.a * a), p + i, p + i + l);
                }
                gx += adv + ls;
                i += l;
            }
        }
    }

    private static int utf8_len(byte b) => b < 0x80 ? 1 : b >= 0xF0 ? 4 : b >= 0xE0 ? 3 : b >= 0xC0 ? 2 : 1;

    /// <summary>Text with letter-spacing over the game-like dark outline (the mock's two strokes); returns the first
    ///     vertex of the fill pass (for shade) and the drawn width.</summary>
    private static int spaced(ImDrawListPtr dl, ImFontPtr font, float size, float x, float y, float ls, ReadOnlySpan<byte> t,
                              uint rgb, float a, out float w) {
        w = 0;
        if (t.Length == 0) { return dl.VtxBuffer.Size; }
        x = MathF.Round(x); y = MathF.Round(y);
        float d = MathF.Max(1f, size / 26f);
        fixed (byte* p = t) {
            // soft outer shadow, then the tight outline, then the fill
            for (int pass = 0; pass < 3; pass++) {
                int first = dl.VtxBuffer.Size;
                float gx = x;
                for (int i = 0; i < t.Length;) {
                    int l = Math.Min(utf8_len(t[i]), t.Length - i);
                    float adv = font.CalcTextSizeA(size, float.MaxValue, 0f, p + i, p + i + l).X;
                    Vector2 at = new(MathF.Round(gx), y);
                    if (pass == 0) {
                        float r = 2.2f * d;
                        for (int k = 0; k < 8; k++) {
                            Vector2 o = new(MathF.Cos(k * MathF.PI / 4) * r, MathF.Sin(k * MathF.PI / 4) * r + d * 0.6f);
                            dl.AddText(font, size, at + o, col(H_SHADOW, 0.12f * a), p + i, p + i + l);
                        }
                    }
                    else if (pass == 1) {
                        for (int k = 0; k < 8; k++) {
                            Vector2 o = new(MathF.Cos(k * MathF.PI / 4) * d, MathF.Sin(k * MathF.PI / 4) * d);
                            dl.AddText(font, size, at + o, col(H_SHADOW, 0.45f * a), p + i, p + i + l);
                        }
                    }
                    else { dl.AddText(font, size, at, col(rgb, a), p + i, p + i + l); }
                    gx += adv + ls;
                    i += l;
                }
                if (pass == 2) { w = gx - ls - x; return first; }
            }
        }
        return dl.VtxBuffer.Size;
    }

    /// <summary>The damage float's label (lane hpfloat): a soft glow (copies on a ring at <paramref name="gr"/>), the
    ///     game-like dark outline, then the fill shaded top to bottom; drawn at the whole pixel <c>pl.y0</c> (glyph x
    ///     rounded like <see cref="spaced"/>), then every vertex it added is moved by <paramref name="pl"/>: the
    ///     fractional rise and the swell (true sub-pixel motion with the backend's bilinear atlas sampling).</summary>
    private static void float_text(ImDrawListPtr dl, ImFontPtr font, float size, float x, HpFloatPlace pl, float ls, ReadOnlySpan<byte> t,
                                   uint top, uint bottom, uint glow_rgb, float a, float glow, float gr) {
        if (t.Length == 0 || a <= 0.002f) { return; }
        float d = MathF.Max(1f, size / 26f), y = pl.y0;
        x = MathF.Round(x);
        int first_all = dl.VtxBuffer.Size;
        fixed (byte* p = t) {
            for (int pass = 0; pass < 3; pass++) {
                if (pass == 0 && glow <= 0.004f) { continue; }
                int first = dl.VtxBuffer.Size;
                float gx = x;
                for (int i = 0; i < t.Length;) {
                    int l = Math.Min(utf8_len(t[i]), t.Length - i);
                    float adv = font.CalcTextSizeA(size, float.MaxValue, 0f, p + i, p + i + l).X;
                    Vector2 at = new(MathF.Round(gx), y);
                    if (pass == 0) {
                        for (int k = 0; k < 8; k++) {
                            Vector2 o = new(MathF.Cos(k * MathF.PI / 4) * gr, MathF.Sin(k * MathF.PI / 4) * gr);
                            dl.AddText(font, size, at + o, col(glow_rgb, 0.16f * glow), p + i, p + i + l);
                        }
                    }
                    else if (pass == 1) {
                        for (int k = 0; k < 8; k++) {
                            Vector2 o = new(MathF.Cos(k * MathF.PI / 4) * d, MathF.Sin(k * MathF.PI / 4) * d);
                            dl.AddText(font, size, at + o, col(H_SHADOW, 0.55f * a), p + i, p + i + l);
                        }
                    }
                    else { dl.AddText(font, size, at, col(0xFFFFFF, a), p + i, p + i + l); }
                    gx += adv + ls;
                    i += l;
                }
                if (pass == 2) { shade(dl, first, true, y + size * 0.2f, y + size * 0.8f, [(0, top, 1), (1, bottom, 1)]); }
            }
        }
        // the buffer may have grown (reallocated) while drawing: fetch it after
        var v = dl.VtxBuffer;
        for (int i = first_all; i < v.Size; i++) {
            ref ImDrawVert w = ref v.Data[i];
            w.Pos = pl.apply(w.Pos);
        }
    }

    private static void outlined(ImDrawListPtr dl, ImFontPtr font, float size, float x, float y, ReadOnlySpan<byte> t, uint rgb, float a) =>
        spaced(dl, font, size, x, y, 0, t, rgb, a, out _);
}
