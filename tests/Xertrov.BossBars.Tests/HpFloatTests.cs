// Lane hpfloat: the boss bar's damage float (HpFloat.Pure.cs) and the themed form gems (HpPhase.gem).

namespace Xertrov.BossBars.Tests;

using Xunit;

public class HpFloatTests {
    private const int YUNALESCA = 0x1000 + 130, BFA = 0x1000 + 132;

    private static HpFloat Started(int hp = 1992, int max = 48000, HpFloatStyle? st = null) {
        var f = new HpFloat { style = st ?? HpFloatStyles.A };
        f.update(hp, max, false, 0);
        return f;
    }

    private static List<HpFloatLabel> Labels(HpFloat f, double now) {
        var o = new List<HpFloatLabel>();
        for (int i = 0; i < HpFloat.SLOTS; i++) { if (f.label(i, now, out var l)) { o.Add(l); } }
        return o;
    }

    // ---- spawn ----
    [Fact]
    public void the_first_value_and_no_change_show_no_label() {
        var f = Started();
        Assert.Empty(Labels(f, 10));
        f.update(1992, 48000, false, 100);
        Assert.Empty(Labels(f, 120));
        Assert.Equal(1992, f.count(120));
        Assert.Equal(1f, f.count_alpha(120));
    }

    [Fact]
    public void a_hit_spawns_its_delta_over_the_count_which_eases_to_the_new_hp() {
        var f = Started();
        f.update(1033, 48000, false, 1000);
        var l = Assert.Single(Labels(f, 1000 + HpFloatStyles.A.fade_in_ms));
        Assert.Equal(-959, l.value);
        Assert.Equal(1f, l.a, 2);                       // fully faded in after fade_in
        // a frame after spawn it still sits on the count (it starts from rest)
        Assert.True(f.label(0, 1016, out var first) || first.a > 0);
        Assert.InRange(first.dy, -0.5f, 0f);
        // the count hides under it until it has lifted REVEAL_FROM units
        Assert.InRange(l.dy, -HpFloat.REVEAL_FROM, 0f);
        Assert.InRange(f.count_alpha(1000 + HpFloatStyles.A.fade_in_ms), 0f, 0.01f);
        // the count starts at the old value and lands on the new
        Assert.Equal(1992, f.count(1000));
        int mid = f.count(1000 + HpFloatStyles.A.count_ms / 2);
        Assert.InRange(mid, 1034, 1991);
        Assert.Equal(1033, f.count(1000 + HpFloatStyles.A.count_ms + 1));
    }

    [Fact]
    public void the_label_fades_in_without_a_pop_and_is_gone_at_the_end() {
        var f = Started();
        f.update(1033, 48000, false, 1000);
        // frame 0: alpha 0 (it crossfades in), the count fully visible
        Assert.Empty(Labels(f, 1000));
        Assert.Equal(1f, f.count_alpha(1000), 3);
        // fully in: the count is hidden under it
        Assert.InRange(f.count_alpha(1000 + HpFloatStyles.A.fade_in_ms), 0f, 0.2f);
        // risen past COVER_H the count shows fully again
        Assert.Empty(Labels(f, 1000 + HpFloatStyles.A.dur_ms));
        Assert.Equal(1f, f.count_alpha(1000 + HpFloatStyles.A.dur_ms), 3);
    }

    // The pure curve itself: dy is fractional and never speeds up once under way (no 1 px stepping IN THE CURVE).
    // What reaches the screen is the draw's job: ImGui truncates text positions, so the draw uses place() (tests
    // below: drawn at a whole pixel, the fraction and the swell put back on the vertices).
    [Fact]
    public void the_rise_eases_out_and_moves_sub_pixel_without_steps() {
        var f = Started();
        f.update(1033, 48000, false, 0.0001);
        var st = HpFloatStyles.A;
        float prev = 0, prev_step = float.MaxValue;
        bool sub_px = false;
        for (double t = 16; t < st.dur_ms * 0.9; t += 16) {
            Assert.True(f.label(0, t, out var l) || l.a == 0);
            float step = prev - l.dy;            // upward movement this frame
            Assert.True(step >= -1e-4f, $"never moves down ({t})");
            if (t > 200) { Assert.True(step <= prev_step + 1e-3f, $"ease-out: never speeds up once under way ({t})"); }
            if (step > 0 && step < 1) { sub_px = true; }
            prev = l.dy; prev_step = step;
        }
        Assert.True(sub_px, "fractional steps late in the rise (no 1 px stepping)");
        Assert.True(f.label(0, st.dur_ms * 0.9, out var end) && end.dy < -st.rise * 0.9f);
    }

    [Fact]
    public void curves_at_fixed_times() {
        var st = HpFloatStyles.A;
        var f = Started(st: st);
        f.update(1033, 48000, false, 0);
        Assert.True(f.label(0, st.dur_ms / 2, out var half));
        float ep = 1 - 0.5f * 0.5f * 0.5f;       // ease_out(0.5)
        Assert.Equal(-st.rise * ep, half.dy, 2);
        Assert.Equal(st.scale_peak, half.scale, 3);   // the swell peaks by 35% and holds
        Assert.True(f.label(0, st.dur_ms * 0.25, out var q));
        Assert.Equal(1f, q.a, 3);                // full until fade_out_from
        Assert.True(f.label(0, st.dur_ms * 0.75, out var late));
        Assert.InRange(late.a, 0.2f, 0.8f);      // fading out
        Assert.Equal(st.glow * late.a, late.glow, 3);
    }

    [Fact]
    public void thirty_and_one_twenty_fps_draw_the_same_frame_at_the_same_time() {
        // 30 fps frame times (k x 33.3 ms) are a subset of 120 fps ones (k x 8.3 ms); the hits land on both grids
        HpFloat Run(int per_s) {
            var f = Started();
            for (int i = 0; i * 1000.0 / per_s <= 1500; i++) {
                double t = i * 1000.0 / per_s;
                int hp = t >= 700 - 1e-6 ? 900 : t >= 200 - 1e-6 ? 1200 : t >= 100 - 1e-6 ? 1500 : 1992;
                f.update(hp, 48000, false, t);
            }
            return f;
        }
        HpFloat a = Run(30), b = Run(120);
        foreach (double t in new double[] { 300, 450, 800, 1000, 1400 }) {
            Assert.Equal(a.count(t), b.count(t));
            Assert.Equal(a.count_alpha(t), b.count_alpha(t), 4);
            for (int i = 0; i < HpFloat.SLOTS; i++) {
                bool la = a.label(i, t, out var x), lb = b.label(i, t, out var y);
                Assert.Equal(la, lb);
                if (la) { Assert.Equal(x, y); }
            }
        }
        Assert.NotEmpty(Labels(a, 800));
    }

    // ---- several hits ----
    [Fact]
    public void hits_within_the_merge_window_grow_one_label() {
        var f = Started(4000);
        f.update(3041, 48000, false, 1000);
        f.update(2082, 48000, false, 1000 + 100);
        f.update(1123, 48000, false, 1000 + 200);   // 100 ms after the last: still merges (window from the last hit)
        var l = Assert.Single(Labels(f, 1300));
        Assert.Equal(-2877, l.value);
        Assert.Equal(1123, f.count(1000 + 200 + HpFloatStyles.A.count_ms + 1));
    }

    [Fact]
    public void a_later_hit_starts_a_new_label_that_pushes_the_older_up() {
        var f = Started(4000);
        f.update(3000, 48000, false, 1000);
        Assert.True(f.label(0, 1300, out var before));
        f.update(2500, 48000, false, 1000 + HpFloat.MERGE_MS + 50);
        var ls = Labels(f, 1300 + HpFloatStyles.A.push_ms);
        Assert.Equal(2, ls.Count);
        var old = ls.Single(x => x.value == -1000);
        var neu = ls.Single(x => x.value == -500);
        Assert.True(old.dy < neu.dy - HpFloatStyles.A.push * 0.9f, "the older label sits a push higher");
    }

    [Fact]
    public void at_most_three_fly_and_a_fourth_retires_the_oldest_smoothly() {
        var f = Started(9000);
        int[] hps = [8000, 6000, 3000, 2900];   // deltas -1000, -2000, -3000, -100, 200 ms apart (no merge)
        for (int k = 0; k < 4; k++) { f.update(hps[k], 48000, false, 1000 + k * 200); }
        double t = 1000 + 3 * 200;
        Assert.Contains(Labels(f, t + 1), x => x.value == -1000 && x.a > 0.5f);   // the oldest fades, no pop
        var later = Labels(f, t + HpFloat.RETIRE_MS + 1);
        Assert.Equal(3, later.Count);
        Assert.Equal(new[] { -3000, -2000, -100 }, later.Select(x => x.value).OrderBy(x => x).ToArray());
    }

    [Fact]
    public void a_heal_floats_plus_n_and_does_not_merge_into_a_hit() {
        var f = Started(1000);
        f.update(900, 48000, false, 1000);
        f.update(2100, 48000, false, 1050);
        var ls = Labels(f, 1100);
        Assert.Equal(2, ls.Count);
        Assert.Contains(ls, x => x.value == 1200);
        Span<byte> b = stackalloc byte[16];
        int n = HpFloat.format(1200, b);
        Assert.Equal("+1,200", System.Text.Encoding.ASCII.GetString(b[..n]));
        n = HpFloat.format(-959, b);
        Assert.Equal("-959", System.Text.Encoding.ASCII.GetString(b[..n]));
        Assert.Equal(HpBarColours.LEAD, f.colours(1200).bottom);
        Assert.NotEqual(HpBarColours.LEAD, f.colours(-5).bottom);
    }

    // ---- rules ----
    [Fact]
    public void no_label_during_a_form_change_or_its_climb() {
        var f = Started(100);
        f.update(48000, 60000, true, 1000);          // a new form (new max)
        Assert.Empty(Labels(f, 1100));
        Assert.Equal(48000, f.count(1100));
        f.update(47000, 60000, true, 1500);          // a hit while the climb owns the number
        Assert.Empty(Labels(f, 1600));
        Assert.Equal(47000, f.count(1600));
        // after the climb, a hit floats again and eases from the number shown
        f.shown(47000);
        f.update(47000, 60000, false, 4000);
        f.update(46000, 60000, false, 4100);
        Assert.Equal(-1000, Assert.Single(Labels(f, 4200)).value);
        Assert.Equal(47000, f.count(4100));
    }

    [Fact]
    public void a_ko_shows_its_delta_and_counts_to_zero() {
        var f = Started(500);
        f.update(0, 48000, false, 1000);
        Assert.Equal(-500, Assert.Single(Labels(f, 1100)).value);
        Assert.InRange(f.count(1000 + HpFloatStyles.A.count_ms / 2), 1, 499);
        Assert.Equal(0, f.count(1000 + HpFloatStyles.A.count_ms + 1));
    }

    [Fact]
    public void a_hit_that_ends_a_form_climb_floats_minus_the_number_shown() {
        // r1 L2: a KO (or a big hit) cuts the climb (HpBarAnim form_cut): form_rising turns false in the same frame
        var f = Started(100, 48000);
        f.update(60000, 60000, true, 1000);          // a new form: the climb owns the number
        f.update(60000, 60000, true, 1500);
        f.shown(30000);                              // the count-up has reached 30,000 on screen
        f.update(0, 60000, false, 1600);             // KO mid-climb
        var l = Assert.Single(Labels(f, 1600 + HpFloatStyles.A.fade_in_ms));
        Assert.Equal(-30000, l.value);               // minus what the viewer saw, not minus the form's max
        Assert.Equal(30000, f.count(1600));          // the count eases on from the number shown, no jump
        Assert.Equal(0, f.count(1600 + HpFloatStyles.A.count_ms + 1));
    }

    [Fact]
    public void a_long_multi_hit_chain_stays_one_readable_total() {
        // r1 L1: 8 hits 140 ms apart (a long overdrive): every hit merges into the one label, which stays fully
        // visible while the chain runs and shows the final total well after the last hit
        var f = Started(48000);
        int hp = 48000, total = 0;
        for (int k = 0; k < 8; k++) {
            double t = 1000 + k * 140;
            hp -= 1000 + k; total -= 1000 + k;
            f.update(hp, 48000, false, t);
            var now = Assert.Single(Labels(f, t + HpFloatStyles.A.fade_in_ms));
            Assert.Equal(total, now.value);
            Assert.True(now.a > 0.95f, $"still fully visible after hit {k} (a {now.a})");
        }
        double last = 1000 + 7 * 140;
        var end = Assert.Single(Labels(f, last + 300));
        Assert.Equal(total, end.value);
        Assert.True(end.a > 0.5f, $"the final total reads ({end.a})");
        // the rise is not restarted by a merge (no jump back down), and the label still leaves in the end
        Assert.True(f.label(0, last, out var mid) && mid.dy < -HpFloatStyles.A.rise * 0.9f);
        Assert.Empty(Labels(f, last + HpFloatStyles.A.dur_ms + 1));
    }

    [Fact]
    public void a_hit_mid_ease_eases_on_from_the_number_shown() {
        var f = Started(2000);
        f.update(1000, 48000, false, 0);
        int at = f.count(HpFloatStyles.A.count_ms / 3);
        f.update(500, 48000, false, HpFloatStyles.A.count_ms / 3);
        Assert.Equal(at, f.count(HpFloatStyles.A.count_ms / 3));   // no jump
        Assert.Equal(500, f.count(HpFloatStyles.A.count_ms / 3 + HpFloatStyles.A.count_ms + 1));
    }

    [Fact]
    public void label_sampling_allocates_nothing() {
        Action prepare() {
            var f = Started();
            f.update(1033, 48000, false, 0);
            return () => {
                Span<byte> b = stackalloc byte[16];
                for (int k = 0; k < 200; k++) {
                    f.update(1033 - k, 48000, false, k * 8);
                    for (int i = 0; i < HpFloat.SLOTS; i++) { if (f.label(i, k * 8 + 4, out var l)) { HpFloat.format(l.value, b); } }
                    f.count(k * 8); f.count_alpha(k * 8);
                }
            };
        }
        prepare()();
        Assert.Equal(0, AllocWindow.bytes(prepare));
    }

    // ---- the draw's sub-pixel placement (r1 M1: ImGui truncates text positions and rounds font sizes) ----
    [Fact]
    public void place_draws_at_a_whole_pixel_and_puts_the_fraction_back() {
        foreach (float top in new[] { 100f, 100.37f, 99.999f, 41.28f, 0.5f }) {
            var p = HpFloat.place(top, 300, top + 20, 1);
            Assert.Equal(MathF.Floor(top), p.y0);                     // ImGui's IM_TRUNC is then a no-op
            Assert.InRange(p.fy, 0f, 0.99999f);
            // a glyph vertex ImGui put 7 px below the whole-pixel origin lands 7 px below the exact top
            var v = p.apply(new System.Numerics.Vector2(250, p.y0 + 7));
            Assert.Equal(top + 7, v.Y, 4);
            Assert.Equal(250, v.X, 4);
        }
    }

    [Fact]
    public void place_moves_every_frame_of_a_slow_rise_with_no_holds_or_jumps() {
        // late in the ease-out the label rises well under 1 px per frame: each frame must still move by exactly that
        float prev = float.NaN;
        for (float top = 120; top > 116; top -= 0.13f) {
            var p = HpFloat.place(top, 300, top + 20, 1);
            // ImGui truncates the position it is given (IM_TRUNC), then puts the glyph's corner 3 px below it
            float y = p.apply(new System.Numerics.Vector2(0, MathF.Floor(p.y0) + 3)).Y;
            if (!float.IsNaN(prev)) { Assert.Equal(-0.13f, y - prev, 3); }
            prev = y;
        }
    }

    [Fact]
    public void place_swells_about_the_anchor_smoothly() {
        // the swell scales the vertices about the baseline's right end (the font size stays the count's: no 1 px
        // size jump), so the anchor stays put and a point d away lands d x scale away
        const float top = 80.4f, ax = 300, ay = 100.4f;
        foreach (float sc in new[] { 1f, 1.013f, 1.03f, 1.06f }) {
            var p = HpFloat.place(top, ax, ay, sc);
            Assert.Equal(sc, p.scale);
            var anchor = p.apply(new System.Numerics.Vector2(ax, ay - p.fy));
            Assert.Equal(ax, anchor.X, 3); Assert.Equal(ay, anchor.Y, 3);
            var left = p.apply(new System.Numerics.Vector2(ax - 40, ay - p.fy - 10));
            Assert.Equal(ax - 40 * sc, left.X, 3);
            Assert.Equal(ay - 10 * sc, left.Y, 3);
        }
    }

    // ---- themed gems ----
    [Fact]
    public void the_current_gem_takes_its_forms_fill_and_never_the_warm_tiers() {
        for (int st = 1; st <= 3; st++) {
            var g = HpPhase.gem(st, 3, YUNALESCA);
            var fill = HpPhase.fill(st, 3, YUNALESCA);
            // same hue family: the mid stop is the fill's mid (lifted only if too dark)
            Assert.Equal(HpPhase.lift(fill.mid, HpPhase.GEM_MID_LUMA), g.mid);
            foreach (HpTier t in new[] { HpTier.Wounded, HpTier.Low, HpTier.Critical }) {
                Assert.NotEqual(HpBarColours.fill(t).mid, g.mid);
            }
        }
        Assert.Equal(HpPhase.lift(HpTheme.BLOOD.mid, HpPhase.GEM_MID_LUMA), HpPhase.gem(3, 3, YUNALESCA).mid);
        Assert.NotEqual(HpPhase.gem(1, 3, YUNALESCA).mid, HpPhase.gem(2, 3, YUNALESCA).mid);
        Assert.Equal(HpPhase.lift(0x3C8CF0, HpPhase.GEM_MID_LUMA), HpPhase.gem(1, 2, BFA).mid);
    }

    [Fact]
    public void every_gem_palette_keeps_contrast_on_the_dark_seat() {
        foreach (int id in new[] { YUNALESCA, BFA, 0x1000 + 138, 0x1000 + 140, 0x1000 + 131, 0x1000 + 163, 0x1000 + 180, 0x1000 + 176, 999 }) {
            for (int st = 1; st <= 3; st++) {
                var g = HpPhase.gem(st, 3, id);
                Assert.True(HpPhase.luma(g.light) >= HpPhase.GEM_LIGHT_LUMA - 0.5f, $"{id:x}/{st} light");
                Assert.True(HpPhase.luma(g.mid) >= HpPhase.GEM_MID_LUMA - 0.5f, $"{id:x}/{st} mid");
                Assert.True(HpPhase.luma(g.dark) >= HpPhase.GEM_DARK_LUMA - 0.5f, $"{id:x}/{st} dark");
                Assert.True(HpPhase.luma(g.rim) > HpPhase.luma(0x0B0E18) + 60, $"{id:x}/{st} rim");
            }
        }
        // the deep violet (Yunalesca 2, luma ~78) is lifted; a bright one is left as it is
        Assert.NotEqual(0x6236E8u, HpPhase.gem(2, 3, YUNALESCA).mid);
        Assert.Equal(0x3CC489u, HpPhase.lift(0x3CC489, HpPhase.GEM_MID_LUMA));
    }

    [Fact]
    public void lift_keeps_the_hue_and_reaches_the_floor() {
        uint c = HpPhase.lift(0x220E80, 80);
        Assert.InRange(HpPhase.luma(c), 79.5f, 84f);
        Assert.True((c & 0xFF) > ((c >> 16) & 0xFF), "still blue-violet");
    }
}
