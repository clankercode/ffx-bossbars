// Lane bossodbar: the boss Overdrive gauge under the epic boss bar (HpOd.Pure.cs). The gauge latch (shown while the
// game shows its own enemy limit bar, the last value kept while the script's camera move hides it), the packed value
// the render thread reads, the layout under the HP blade and the helper row it pushes down, FFX's own gauge colours
// (TOBtlDrawStatusLimitGauge 0x008960e0), the smooth fill and the open/close ease.
// Lane bossodbar2 (review r1): the rules the draw code used to keep to itself: which gauge a bar holds and whether
// its row is open, the first-frame snap, the halo's reach, and one frame's colours.

namespace Xertrov.BossBars.Tests;

using Xunit;

public class HpOdTests {
    private static EnemyOdRaw raw(int charge, int max = 100, bool flag = true, bool cam = true, bool alive = true,
                                  bool in_battle = true, bool present = true, bool scale_nonzero = true) =>
        new(in_battle, !alive, charge, max, flag, cam, present, scale_nonzero);

    // ---- the packed gauge (game thread -> render thread) ----

    [Fact]
    public void a_gauge_packs_and_unpacks_and_none_is_zero() {
        Assert.Equal(0, default(OdGauge).pack());
        Assert.False(OdGauge.unpack(0).has);
        foreach (var g in new[] { new OdGauge(0, 100), new OdGauge(37, 100), new OdGauge(255, 255), new OdGauge(1, 1) }) {
            Assert.Equal(g, OdGauge.unpack(g.pack()));
            Assert.NotEqual(0, g.pack());
        }
    }

    [Fact]
    public void the_fraction_is_clamped_and_full_is_the_gauge_at_its_max() {
        Assert.Equal(0.3f, new OdGauge(30, 100).frac, 3);
        Assert.Equal(1f, new OdGauge(120, 100).frac, 3);
        Assert.True(new OdGauge(100, 100).full);
        Assert.False(new OdGauge(99, 100).full);
        Assert.Equal(0f, default(OdGauge).frac);
    }

    // ---- the latch: show-when ----

    [Fact]
    public void a_boss_without_a_bar_never_gets_one() {
        var b = new EnemyOdBar();
        Assert.False(b.step(20, raw(40, flag: false)).has);   // Seymour Flux, Yunalesca: property 137 never set
        Assert.False(b.step(20, raw(0, max: 0)).has);
        Assert.False(b.step(20, raw(40, cam: false)).has);   // never shown yet: nothing to keep
    }

    [Fact]
    public void the_shown_gauge_latches_and_a_camera_hide_keeps_the_last_value() {
        // lane bossodbar2 N1: a kept gauge is the last value, nothing else (the draw never read a "shown" flag)
        Assert.Equal(0, typeof(OdGauge).GetProperties().Count(pr => pr.PropertyType == typeof(bool) && pr.Name == "shown"));
        var b = new EnemyOdBar();
        Assert.Equal(new OdGauge(30, 100), b.step(20, raw(30)));
        // the script's camera move clears the cam flag (or the other gate inputs): the bar keeps 30, marked hidden
        Assert.Equal(new OdGauge(30, 100), b.step(20, raw(40, cam: false)));
        Assert.Equal(new OdGauge(30, 100), b.step(20, raw(40, present: false)));
        Assert.Equal(new OdGauge(30, 100), b.step(20, raw(40, scale_nonzero: false)));
        Assert.Equal(new OdGauge(40, 100), b.step(20, raw(40)));
    }

    [Fact]
    public void the_script_clearing_the_bar_flag_removes_it_and_a_dead_or_gone_boss_keeps_it_for_the_fade() {
        var b = new EnemyOdBar();
        b.step(20, raw(70));
        Assert.Equal(new OdGauge(70, 100), b.step(20, raw(70, alive: false)));      // the kill: no jump of the helpers
        Assert.Equal(new OdGauge(70, 100), b.step(20, raw(0, in_battle: false)));
        Assert.Equal(new OdGauge(70, 100), b.step(20, raw(70)));
        Assert.False(b.step(20, raw(70, flag: false)).has);   // property 137 cleared: the game no longer has a bar
    }

    [Fact]
    public void slots_are_independent_and_arm_starts_over() {
        var b = new EnemyOdBar();
        b.step(20, raw(10));
        b.step(22, raw(80));
        Assert.Equal(10, b.get(20).charge);
        Assert.Equal(80, b.get(22).charge);
        Assert.False(b.get(21).has);
        b.arm();
        Assert.False(b.get(20).has);
        Assert.False(b.get(22).has);
        Assert.False(b.step(5, raw(50)).has);    // a party slot: not covered
        Assert.False(b.get(40).has);
    }

    // ---- layout ----

    private static ChatRect round(ChatRect r) => new(MathF.Round(r.x0), MathF.Round(r.y0), MathF.Round(r.x1), MathF.Round(r.y1));

    [Fact]
    public void at_1080p_the_od_bar_sits_under_the_blade_inside_its_tips() {
        HpBarPlace p = HpBarLayout.place(1920, 1080, 0, [], od: 1)!.Value;
        Assert.Equal(new ChatRect(470, 170, 1450, 272), round(p.main));   // the plate itself does not move
        ChatRect od = HpOdLayout.rect(p.main, p.scale);
        Assert.Equal(new ChatRect(486, 275, 1434, 281), round(od));
        // below the blade's rim and its notch ticks (blade bottom 93, ticks to 101), a gap before the frame
        float ticks = p.main.y0 + HpHerald.BLADE_Y1 + 8;
        Assert.True(od.y0 - HpOdLayout.FRAME >= ticks + 1.99f);
        // the same slant as the blade: tip / half-height
        Assert.Equal(HpHerald.TIP / ((HpHerald.BLADE_Y1 - HpHerald.BLADE_Y0) / 2), HpOdLayout.TIP / (HpOdLayout.H / 2), 3);
    }

    [Fact]
    public void with_the_od_bar_open_the_helper_row_moves_down_clear_of_it() {
        foreach ((float w, float h) in new[] { (1280f, 720f), (1920f, 1080f), (2240f, 1260f) }) {
            HpBarPlace closed = HpBarLayout.place(w, h, 2, [])!.Value;
            HpBarPlace open = HpBarLayout.place(w, h, 2, [], od: 1)!.Value;
            float s = open.scale;
            Assert.Equal(closed.main, open.main);
            float rim = s; // style B: blade starts at +3, rim grows 2 px up
            Assert.Equal(8 * s, closed.helpers.y0 + rim - (closed.main.y0 + 101 * s), 2);
            ChatRect od = HpOdLayout.rect(open.main, s);
            Assert.Equal(8 * s, open.helpers.y0 + rim - (od.y1 + s), 2);
            Assert.Equal(open.helpers.y1 - open.helpers.y0, closed.helpers.y1 - closed.helpers.y0, 2);
        }
    }

    // ---- the helper plate restyle (Max: the plates looked basic next to the main bar) ----

    [Fact]
    public void the_helper_mini_blade_and_its_rim_stay_inside_the_plate() {
        // the rim's points stick out HELPER_RIM * 4/3 past the blade's ends and HELPER_RIM above/below it
        Assert.True(HpHerald.HELPER_INSET - HpHerald.HELPER_RIM * 4 / 3 >= 1, "left/right point");
        Assert.True(HpHerald.HELPER_BAR_Y0 - HpHerald.HELPER_RIM >= 0.5f, "top");
        Span<System.Numerics.Vector2> o = stackalloc System.Numerics.Vector2[6];
        float x1 = HpBarLayout.HELPER_W - HpHerald.HELPER_INSET, y1 = HpHerald.HELPER_BAR_Y0 + HpHerald.HELPER_BAR_H;
        HpHerald.blade(o, HpHerald.HELPER_INSET, x1, HpHerald.HELPER_BAR_Y0, y1, HpHerald.HELPER_TIP, HpHerald.HELPER_RIM);
        foreach (var v in o) {
            Assert.InRange(v.X, 0.5f, HpBarLayout.HELPER_W - 0.5f);
            Assert.InRange(v.Y, 0.5f, HpBarLayout.HELPER_H - 0.5f);
        }
    }

    [Fact]
    public void the_helper_name_and_hp_sit_inside_the_blade_flats_with_room_for_a_long_name() {
        // the text runs between the tips (the gauge's full height), its baseline inside the gauge
        float t0 = HpHerald.HELPER_INSET + HpHerald.HELPER_TIP + HpHerald.HELPER_TEXT_PAD;
        float t1 = HpBarLayout.HELPER_W - t0;
        Assert.InRange(HpHerald.HELPER_NAME_BASE, HpHerald.HELPER_BAR_Y0 + HpHerald.HELPER_BAR_H / 2,
                       HpHerald.HELPER_BAR_Y0 + HpHerald.HELPER_BAR_H - 2);
        // Widest measured name, beside the conservative six-digit HP envelope (see boss-helper-names research).
        float room = t1 - t0 - HpHerald.HELPER_NAME_GAP - 61.34f;
        (float ls, float k) = HpHerald.helper_name_fit(room, 166.35f, 17, 1);
        Assert.InRange(k, 0.916f, 0.918f);
        Assert.Equal(room, 166.35f * k + 17 * ls, 2);
    }

    [Fact]
    public void a_long_helper_name_tightens_its_spacing_then_shrinks_but_a_short_one_is_untouched() {
        const float s = 1;
        // fits: full spacing, full size
        Assert.Equal((HpHerald.HELPER_NAME_LS, 1f), HpHerald.helper_name_fit(200, 60, 5, s));
        // a little long: the spacing gives first, the size stays
        (float ls, float k) = HpHerald.helper_name_fit(100, 95, 10, s);
        Assert.Equal(1f, k);
        Assert.True(ls < HpHerald.HELPER_NAME_LS && ls >= HpHerald.HELPER_NAME_LS_MIN - 1e-4f);
        Assert.Equal(100, 95 + 10 * ls, 3);
        // much too long: minimum spacing, scaled down to fit
        (ls, k) = HpHerald.helper_name_fit(100, 110, 12, s);
        Assert.True(k < 1 && k >= HpHerald.HELPER_NAME_MIN_SCALE);
        Assert.Equal(100, (110 + 12 * HpHerald.HELPER_NAME_LS_MIN) * k, 2);
        // hopeless: never below the minimum scale (the clip takes the rest)
        (_, k) = HpHerald.helper_name_fit(40, 200, 12, s);
        Assert.Equal(HpHerald.HELPER_NAME_MIN_SCALE, k);
        // scales with s
        Assert.Equal((HpHerald.HELPER_NAME_LS * 2, 1f), HpHerald.helper_name_fit(400, 120, 5, 2));
    }

    [Fact]
    public void the_helper_plate_has_no_od_line_and_is_30_tall_with_its_rim_inside() {
        // lane multiboss (Max 2026-12-02): helpers lose the OD line (only the Magus Sisters ever had one, and they are
        // co-bosses now); the plate shrinks to the mini blade and its rim: 30 units, 256 wide (the size contract)
        Assert.Equal(256, HpBarLayout.HELPER_W);
        Assert.Equal(30, HpBarLayout.HELPER_H);
        float rim_bottom = HpHerald.HELPER_BAR_Y0 + HpHerald.HELPER_BAR_H + HpHerald.HELPER_RIM;
        Assert.Equal(1, HpBarLayout.HELPER_H - rim_bottom);
        Assert.Null(typeof(HpOdLayout).GetMethod("helper_rect"));
        Assert.Null(typeof(HpOdLayout).GetField("HELPER_Y0"));
    }

    [Fact]
    public void the_helper_push_follows_the_open_factor() {
        HpBarPlace p = HpBarLayout.place(1920, 1080, 3, [])!.Value;
        float y0 = HpBarLayout.at(p, p.main, 3).helpers.y0;
        Assert.Equal(y0 + 5.5f, HpBarLayout.at(p, p.main, 3, 0.5f).helpers.y0, 2);
        Assert.Equal(y0 + 11, HpBarLayout.at(p, p.main, 3, 1f).helpers.y0, 2);
    }

    [Fact]
    public void the_od_row_counts_in_the_obstacle_test() {
        // an obstacle that starts just under the closed plate (no helpers) but above where the OD bar would go:
        // without the OD bar the plate stays in the band; with it the bars step around the obstacle
        var under = new ChatRect(300, 272 + HpBarLayout.OBSTACLE_GAP + 1, 1600, 400);
        HpBarPlace a = HpBarLayout.place(1920, 1080, 0, [under])!.Value;
        Assert.Equal(170, a.main.y0, 1);
        HpBarPlace b = HpBarLayout.place(1920, 1080, 0, [under], od: 1)!.Value;
        ChatRect od = HpOdLayout.rect(b.main, b.scale);
        bool clear = od.y1 + HpOdLayout.FRAME + HpBarLayout.OBSTACLE_GAP <= under.y0 + 0.01f || od.x1 <= under.x0 || od.x0 >= under.x1
                     || b.main.y0 >= under.y1;
        Assert.True(clear);
    }

    // ---- the full gauge's glow: never across the bars' next edge (review r1 N3) ----

    /// <summary>The halo's outer ring for an OD bar at <paramref name="od"/> with its neighbours at
    /// <paramref name="above"/> and <paramref name="below"/>: the reach the draw gives it, then its outline.</summary>
    private static (float top, float bottom, float reach, (float up, float down) reach_ud) halo_ring(ChatRect od, float frame, float tip,
                                                                                                     float above, float below, float s) {
        float x0 = MathF.Round(od.x0), x1 = MathF.Round(od.x1), y0 = MathF.Round(od.y0), y1 = y0 + MathF.Round(od.y1 - od.y0);
        var (up, down) = HpOdLayout.halo_reach(y0 - frame, y1 + frame, above, below, s);
        Span<System.Numerics.Vector2> o = stackalloc System.Numerics.Vector2[6];
        float side = frame + HpOdLayout.HALO * s;   // the outermost of the three rings
        HpOdLayout.halo(o, x0, x1, y0, y1, tip, frame + up, frame + down, side);
        float top = float.MaxValue, bottom = float.MinValue;
        foreach (var v in o) { top = MathF.Min(top, v.Y); bottom = MathF.Max(bottom, v.Y); }
        return (top, bottom, x0 - o[0].X, (up, down));
    }

    [Fact]
    public void a_halo_grown_alike_on_every_side_is_the_grown_blade() {
        Span<System.Numerics.Vector2> a = stackalloc System.Numerics.Vector2[6], b = stackalloc System.Numerics.Vector2[6];
        HpHerald.blade(a, 486, 1434, 275, 281, 6, 5.55f);
        HpOdLayout.halo(b, 486, 1434, 275, 281, 6, 5.55f, 5.55f, 5.55f);
        Assert.Equal(a.ToArray(), b.ToArray());
    }

    [Fact]
    public void the_halo_reaches_its_full_way_where_nothing_is_near_and_stops_short_of_an_edge() {
        var (up, down) = HpOdLayout.halo_reach(274, 282, float.NaN, float.NaN, 1);
        Assert.Equal((HpOdLayout.HALO, HpOdLayout.HALO), (up, down));
        (up, down) = HpOdLayout.halo_reach(274, 282, 271, 285, 1);   // 3 above, 3 below
        Assert.Equal((2f, 2f), (up, down));                           // the 3 less the gap
        (up, down) = HpOdLayout.halo_reach(274, 282, 274.5f, 282.2f, 1);   // nearly touching: nothing, never negative
        Assert.Equal((0f, 0f), (up, down));
        Assert.Equal((HpOdLayout.HALO * 0.5f, HpOdLayout.HALO * 0.5f), HpOdLayout.halo_reach(137, 141, float.NaN, float.NaN, 0.5f));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2240, 1260)]
    public void the_main_bars_halo_stays_off_the_notch_ticks_and_the_helper_plates(int w, int h) {
        HpBarPlace p = HpBarLayout.place(w, h, 2, [], od: 1)!.Value;
        float s = p.scale;
        ChatRect od = HpOdLayout.rect(p.main, s);
        var (above, below) = HpOdLayout.main_room(p, default, 2, 0, 0, s);
        var (top, bottom, side, (up, down)) = halo_ring(od, HpOdLayout.FRAME * s, HpOdLayout.TIP * s, above, below, s);
        Assert.True(top >= above, $"{w}x{h}: halo top {top} over the ticks' bottom {above}");
        Assert.True(bottom <= below, $"{w}x{h}: halo bottom {bottom} over the helper plates' rim {below}");
        Assert.True(up > 0 && down > 0);                                   // it is still a halo
        Assert.Equal((HpOdLayout.FRAME + HpOdLayout.HALO) * s * 4 / 3, side, 3);   // and sideways it keeps its reach
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void the_main_bars_halo_stays_off_the_co_boss_row_and_the_centred_helpers_in_a_co_boss_fight(int w, int h) {
        HpBarPlace p = HpBarLayout.place(w, h, 2, [], od: 1, under: HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 2, 2, 1))!.Value;
        float s = p.scale;
        HpBarPlace at = HpBarLayout.at(p, p.main, 2, 1);
        HpMultiPlace mp = HpMultiLayout.at(HpMultiStyle.LeadRow, s, p.main, 2, 2, 1);
        ChatRect od = HpOdLayout.rect(p.main, s);
        float rim = (HpHerald.HELPER_BAR_Y0 - HpHerald.HELPER_RIM) * s;
        // the row open: the co-boss row is the next edge, not the helpers centred under it
        var (above, below) = HpOdLayout.main_room(at, mp, 2, 2, 1, s);
        Assert.Equal(mp.co.y0, below);
        var (top, bottom, _, (up, down)) = halo_ring(od, HpOdLayout.FRAME * s, HpOdLayout.TIP * s, above, below, s);
        Assert.True(top >= above && bottom <= below, $"{w}x{h}: {top}..{bottom} vs {above} / {below}");
        Assert.True(up > 0 && down > 0);
        // At the join the co-boss row is invisible. The default helper rim starts just below the
        // co-boss row's top, so that row takes over as the nearer edge once it opens.
        var (_, closed) = HpOdLayout.main_room(at, mp, 2, 2, 0, s);
        Assert.Equal(at.helpers.y0 + rim, closed);
        Assert.Equal(HpOdLayout.main_room(at, default, 2, 0, 0, s).below, closed);
        Assert.True(closed > mp.co.y0);
        for (float c = 0.05f; c < 1; c += 0.05f) {
            Assert.Equal(mp.co.y0, HpOdLayout.main_room(at, mp, 2, 2, c, s).below);
        }
    }

    // ---- review r1 N1 (fix1): a primary swap drifts a changing plate's incoming copy in from above the co-boss row ----

    [Fact]
    public void the_co_row_s_top_is_the_row_s_own_unless_a_swapped_plate_s_incoming_copy_is_showing() {
        var swap = new HpSwap();
        swap.start(1, 0, promo: false, now: 1000);
        const float y0 = 289;
        // no swap running, no plate of the row changing, or the outgoing boss's half of the swap: the row's top
        Assert.Equal(y0, HpMultiLayout.co_top(y0, 1, changing: false, swap.frame(1300), 1));
        Assert.Equal(y0, HpMultiLayout.co_top(y0, 1, changing: true, HpSwapFrame.Still, 1));
        Assert.Equal(y0, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1100), 1));
        // the incoming copy counts from where draw_co draws it (alpha over 0.002), not before
        Assert.True(swap.frame(1222).in_a > 0 && swap.frame(1222).in_a <= 0.002f);
        Assert.Equal(y0, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1222), 1));
        Assert.True(swap.frame(1226).in_a > 0.002f);
        // showing: its top, a hair under DRIFT up at first and drifting down into place, rounded as the draw rounds it
        Assert.Equal(y0 - 6, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1226), 1));
        Assert.Equal(y0 - 3, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1300), 1));
        Assert.Equal(y0 - 1, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1350), 1));
        Assert.Equal(y0, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1399), 1));
        // the bars faded to the draw's floor: the copy is not drawn, and the row's top is the edge again
        Assert.Equal(y0, HpMultiLayout.co_top(y0, 1, changing: true, swap.frame(1300), 0.002f));
        // the drift is in design units; the copy's top, rounded, is never taken below the row's own
        Assert.Equal(y0 - 4, HpMultiLayout.co_top(y0, 0.5f, changing: true, new HpSwapFrame(0, 6, 1, -8, 1, 1), 1));
        Assert.Equal(y0 + 0.6f, HpMultiLayout.co_top(y0 + 0.6f, 1, changing: true, new HpSwapFrame(0, 6, 1, -0.05f, 1, 1), 1));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2240, 1260)]
    public void during_a_swap_the_main_bars_halo_stays_off_the_incoming_co_plate_above_the_row(int w, int h) {
        // review r1 N1: in layout C the row's top leaves room for the halo's whole reach, so at rest nothing is cut.
        // A plate that changes occupant in a primary swap draws its incoming copy DRIFT units above the row, drifting
        // down into place: a third of the way in (1080p: 4 units up) the full halo reached over that copy's rim
        HpBarPlace p = HpBarLayout.place(w, h, 2, [], od: 1, under: HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 2, 2, 1))!.Value;
        float s = p.scale;
        HpBarPlace at = HpBarLayout.at(p, p.main, 2, 1);
        HpMultiPlace mp = HpMultiLayout.at(HpMultiStyle.LeadRow, s, p.main, 2, 2, 1);
        ChatRect od = HpOdLayout.rect(p.main, s);
        float frame_bottom = od.y1 + HpOdLayout.FRAME * s;
        Assert.True(mp.co.y0 - frame_bottom - HpOdLayout.HALO_GAP * s >= HpOdLayout.HALO * s, $"{w}x{h}: the row's top is a full reach off");
        var swap = new HpSwap();
        swap.start(1, 0, promo: false, now: 1000);
        bool third = false;
        for (double t = 1000; t <= 1000 + HpSwap.SWAP_MS; t += 1) {
            HpSwapFrame fr = swap.frame(t);
            float top = HpMultiLayout.co_top(mp.co.y0, s, changing: true, fr, 1);
            // draw_co's plate top this frame: the incoming copy once its alpha is over the floor, else the plate in place
            float drawn = fr.in_a > 0.002f ? MathF.Round(mp.co.y0 + fr.in_dy * s) : mp.co.y0;
            var (above, below) = HpOdLayout.main_room(at, mp, 2, 2, 1, top, s);
            var (_, bottom, _, (up, down)) = halo_ring(od, HpOdLayout.FRAME * s, HpOdLayout.TIP * s, above, below, s);
            string when = $"{w}x{h}, {t - 1000:0} ms into the swap (in_a {fr.in_a:0.000}, in_dy {fr.in_dy:0.00})";
            Assert.True(bottom <= drawn, $"{when}: halo bottom {bottom} over the co plate's top {drawn}");
            if (MathF.Abs(fr.in_a - 1f / 3) < 0.01f) {
                third = true;
                Assert.InRange(fr.in_dy, -4.06f, -3.94f);   // the review's case
                Assert.True(down > 0, $"{when}: the halo keeps some reach below");
            }
        }
        Assert.True(third, "the swap never passed in_a 1/3");
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void a_co_plates_halo_stays_inside_its_plate_off_its_own_blade(int w, int h) {
        HpBarPlace p = HpBarLayout.place(w, h, 2, [], od: 1, under: HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 2, 2, 1))!.Value;
        float s = p.scale;
        HpMultiPlace mp = HpMultiLayout.at(HpMultiStyle.LeadRow, s, p.main, 2, 2, 1);
        ChatRect plate = HpMultiLayout.co_plate(mp, 0);
        float y0 = MathF.Round(plate.y0), y1 = y0 + MathF.Round(plate.y1 - plate.y0);
        float ix0 = MathF.Round(plate.x0) + HpMultiLayout.CO_INSET * s, ix1 = MathF.Round(plate.x1) - HpMultiLayout.CO_INSET * s;
        var od = new ChatRect(ix0 + HpMultiLayout.CO_TIP * s, y0 + HpMultiLayout.CO_OD_Y0 * s,
                              ix1 - HpMultiLayout.CO_TIP * s, y0 + (HpMultiLayout.CO_OD_Y0 + HpMultiLayout.CO_OD_H) * s);
        var (above, below) = HpMultiLayout.co_room(y0, y1, s);
        var (top, bottom, side, (up, down)) = halo_ring(od, HpMultiLayout.CO_OD_FRAME * s, HpMultiLayout.CO_OD_TIP * s, above, below, s);
        Assert.True(top >= above, $"{w}x{h}: halo top {top} over the plate's blade rim {above}");
        Assert.True(bottom <= below, $"{w}x{h}: halo bottom {bottom} past the plate's end {below}");
        Assert.True(down > 0);
        Assert.True(side < HpMultiLayout.CO_INSET * s);   // the points stay inside the plate
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void a_peers_blades_halo_stays_off_its_blade_and_the_helpers(int w, int h) {
        HpBarPlace p = HpBarLayout.place(w, h, 2, [], od: 1, under: HpMultiLayout.extra_h(HpMultiStyle.Peers, 3, 2, 1))!.Value;
        float s = p.scale;
        HpMultiPlace mp = HpMultiLayout.at(HpMultiStyle.Peers, s, p.main, 3, 2, 1);
        var (above, below) = HpMultiLayout.d_room(mp.main, mp.helpers, s);
        for (int i = 0; i < 3; i++) {
            var (bx0, bx1) = HpMultiLayout.d_blade(mp.main, i, 3, s);
            float y0 = MathF.Round(mp.main.y0);
            var od = new ChatRect(MathF.Round(bx0) + HpMultiLayout.D_TIP * s, y0 + HpMultiLayout.D_OD_Y0 * s,
                                  MathF.Round(bx1) - HpMultiLayout.D_TIP * s, y0 + (HpMultiLayout.D_OD_Y0 + HpMultiLayout.D_OD_H) * s);
            var (top, bottom, _, (up, down)) = halo_ring(od, HpOdLayout.FRAME * s, HpMultiLayout.D_OD_TIP * s, above, below, s);
            Assert.True(top >= above, $"{w}x{h} blade {i}: halo top {top} over the blade rim {above}");
            Assert.True(bottom <= below, $"{w}x{h} blade {i}: halo bottom {bottom} over the helper plates' rim {below}");
            Assert.True(up > 0 && down > 0);
        }
        Assert.Equal(float.NaN, HpMultiLayout.d_room(mp.main, default, s).below);   // no helpers: nothing below
    }

    [Fact]
    public void extra_height_is_zero_when_closed() {
        Assert.Equal(0, HpOdLayout.extra_h(0));
        Assert.Equal(10, HpOdLayout.extra_h(1));
    }

    // ---- colours: FFX's own (TOBtlDrawStatusLimitGauge 0x008960e0, vertex colours, PS2 0x80 = 1.0) ----

    // lane bossodbar2 N4: what a frame draws (the draw code's own choice), not the constants again
    private static (int r, int g, int b) rgb(uint c) => ((int)(c >> 16) & 0xFF, (int)(c >> 8) & 0xFF, (int)c & 0xFF);

    [Fact]
    public void a_gauge_that_is_not_full_draws_the_vanilla_gradient_left_to_right_and_no_glow() {
        foreach (double t in new[] { 0.0, 350, 700, 1047 }) {   // round the pulse: at its brightest too
            OdLook l = HpOdColours.look(0, t);
            Assert.Equal(0, l.glow);
            (int lr, int lg, int lb) = rgb(l.left);
            (int rr, int rg, int rb) = rgb(l.right);
            Assert.NotEqual(l.left, l.right);          // a gradient
            Assert.Equal((255, 0), (lr, lb));          // the yellow end (PS2 0x8000d2ff) is left ...
            Assert.Equal((255, 0), (rr, rb));          // ... the orange end (0x80008aff) right: not swapped, not BBGR
            Assert.True(lg > rg, $"green {lg} then {rg}");
        }
    }

    [Fact]
    public void the_full_colour_and_the_glow_come_in_together_with_the_mix() {
        OdLook off = HpOdColours.look(0, 1000), half = HpOdColours.look(0.5f, 1000), on = HpOdColours.look(1, 1000);
        Assert.Equal(HpPhase.mix(off.left, on.left, 0.5f), half.left);     // each end turns ...
        Assert.Equal(HpPhase.mix(off.right, on.right, 0.5f), half.right);  // ... solid ...
        Assert.Equal(on.left, on.right);
        Assert.Equal(on.glow * 0.5, half.glow, 4);                          // ... and the glow fades in with it
        Assert.InRange(on.glow, 0.5f, 1f);
        // full is the red-orange of the same family: as red as the gradient, less green than its orange end
        Assert.Equal(rgb(off.left).r, rgb(on.left).r);
        Assert.True(rgb(on.left).g < rgb(off.right).g && rgb(on.left).b == 0);
        Assert.True(HpOdColours.look(0.25f, 1000).glow < half.glow && half.glow < on.glow);
    }

    [Fact]
    public void a_spend_takes_the_glow_and_the_full_colour_off_at_once() {
        var an = new HpOdAnim();
        an.update(1f, 0);
        an.update(1f, 3000);
        an.full_mix(true, 3000);                                   // the drawn fill has only just reached the end
        double full_at = 3000 + HpOdAnim.FULL_MS + 10;
        an.update(1f, full_at);
        OdLook full = HpOdColours.look(an.full_mix(true, full_at), full_at);
        Assert.True(full.glow > 0 && full.left == HpOdColours.FULL);
        an.update(0f, full_at + 16);
        OdLook spent = HpOdColours.look(an.full_mix(false, full_at + 16), full_at + 16);
        Assert.Equal(0, spent.glow);
        Assert.NotEqual(spent.left, spent.right);
    }

    [Fact]
    public void the_full_glow_pulses_like_the_game_half_to_full_over_two_seconds() {
        float lo = 1, hi = 0;
        for (double t = 0; t < 4000; t += 10) {
            float g = HpOdColours.glow(t);
            lo = MathF.Min(lo, g);
            hi = MathF.Max(hi, g);
        }
        Assert.Equal(0.5f, lo, 2);
        Assert.Equal(1f, hi, 2);
        double period = 2 * Math.PI / 3 * 1000;   // cos(3 t), t in seconds
        Assert.Equal(HpOdColours.glow(123), HpOdColours.glow(123 + period), 3);
        // no flash: between two frames at 30 fps the glow moves only a little
        for (double t = 0; t < 4000; t += 33.3) { Assert.True(MathF.Abs(HpOdColours.glow(t + 33.3) - HpOdColours.glow(t)) < 0.06f); }
    }

    // ---- the fill animation ----

    [Fact]
    public void the_first_value_shows_at_once_and_a_rise_eases_to_it() {
        var an = new HpOdAnim();
        Assert.Equal(0.3f, an.update(0.3f, 1000), 3);
        float prev = 0.3f;
        for (double t = 1000; t <= 1000 + HpOdAnim.RISE_MS + 50; t += 16) {
            float f = an.update(0.5f, t);
            Assert.True(f >= prev - 1e-5f);
            Assert.True(f - prev <= 0.2f * 16 / 100);   // smooth: no step bigger than a few % per frame
            prev = f;
        }
        Assert.Equal(0.5f, prev, 3);
    }

    [Fact]
    public void a_spend_drains_smoothly_and_a_retarget_mid_rise_starts_from_what_is_drawn() {
        var an = new HpOdAnim();
        an.update(1f, 0);
        float mid = an.update(0f, 100);
        Assert.True(mid > 0.5f);   // the drain has only started: no jump to 0
        float prev = mid;
        for (double t = 100; t <= 100 + HpOdAnim.FALL_MS + 50; t += 16) {
            float f = an.update(0f, t);
            Assert.True(f <= prev + 1e-5f);
            prev = f;
        }
        Assert.Equal(0f, prev, 3);
        an.update(0.4f, 2000);
        float drawn = an.update(0.4f, 2100);
        float next = an.update(0.8f, 2100);   // a new target this frame: the drawn value does not jump
        Assert.Equal(drawn, next, 3);
    }

    [Fact]
    public void reset_shows_the_next_value_at_once() {
        var an = new HpOdAnim();
        an.update(0.1f, 0);
        an.update(0.9f, 10);
        an.reset();
        Assert.Equal(0.6f, an.update(0.6f, 20), 3);
    }

    [Fact]
    public void the_first_update_after_reset_snaps_and_the_later_ones_ease() {
        // a new fight's first frame: the row is where it belongs at once (nothing is on screen to slide from)
        var o = new HpOdOpen();
        Assert.Equal(1f, o.update(true, 5000));
        o.reset();
        Assert.Equal(0f, o.update(false, 9000));
        o.reset();
        Assert.Equal(0f, o.update(false, 12000));
        Assert.Equal(0f, o.update(true, 12000));     // mid-fight, after that first frame, a gauge eases the row open
        Assert.InRange(o.update(true, 12000 + HpOdOpen.OPEN_MS / 2), 0.3f, 0.7f);
        Assert.Equal(1f, o.update(true, 12000 + HpOdOpen.OPEN_MS + 1));
    }

    // ---- which gauge a bar holds, and whether its row is open (review r1 L1) ----

    [Fact]
    public void a_live_gauge_is_drawn_as_it_is_and_keeps_the_row_open() {
        var h = new HpOdHold();
        var g = new OdGauge(40, 100);
        Assert.Equal(new HpOdHoldFrame(g, true), h.update(g, live_bars: true));
        Assert.Equal(new HpOdHoldFrame(g, true), h.update(g, live_bars: false));   // the bars' model may be a frame behind
        Assert.Equal(new HpOdHoldFrame(g with { charge = 41 }, true), h.update(g with { charge = 41 }, true));
    }

    [Fact]
    public void an_ending_bar_keeps_its_last_gauge_and_stays_open_while_the_bars_fade() {
        // review r1 L1, sequence 2: live, then the model has nothing
        var h = new HpOdHold();
        h.update(new OdGauge(70, 100), live_bars: true);
        // the bars' model is gone (a load, the title, the bars switched off, a new fight before its first read) and
        // the game side's gauge with it: the last value stays, so the OD bar fades with the HP bar
        Assert.Equal(new HpOdHoldFrame(new OdGauge(70, 100), true), h.update(default, live_bars: false));
        Assert.Equal(new HpOdHoldFrame(new OdGauge(70, 100), true), h.update(default, live_bars: false));
    }

    [Fact]
    public void a_gauge_cleared_on_a_living_boss_closes_the_row_but_keeps_drawing_while_it_eases_shut() {
        var h = new HpOdHold();
        h.update(new OdGauge(55, 100), live_bars: true);
        // the script took the bar away (property 137 cleared on a living actor) while the fight is still published
        Assert.Equal(new HpOdHoldFrame(new OdGauge(55, 100), false), h.update(default, live_bars: true));
        Assert.Equal(new HpOdHoldFrame(new OdGauge(55, 100), false), h.update(default, live_bars: true));
        // a gauge that comes back reopens the row with its new value
        Assert.Equal(new HpOdHoldFrame(new OdGauge(10, 100), true), h.update(new OdGauge(10, 100), live_bars: true));
    }

    [Fact]
    public void a_row_closed_by_a_clear_while_living_stays_closed_when_the_model_goes_away() {
        // review r1 L1, sequence 1: live, the script clears the bar while the fight is published, the row eases shut,
        // then the bars' model has nothing (the HP bars switched off, the fight over and no longer published). The
        // ending hold took "a gauge was held" for "open", and the shut row opened again for the HP bar's fade
        var h = new HpOdHold();
        h.update(new OdGauge(55, 100), live_bars: true);
        Assert.False(h.update(default, live_bars: true).open);
        for (int i = 0; i < 30; i++) { Assert.Equal(new HpOdHoldFrame(new OdGauge(55, 100), false), h.update(default, live_bars: true)); }
        Assert.Equal(new HpOdHoldFrame(new OdGauge(55, 100), false), h.update(default, live_bars: false));
        Assert.Equal(new HpOdHoldFrame(new OdGauge(55, 100), false), h.update(default, live_bars: false));
        // published again with the script's bar back: the row opens with that gauge, as after any clear
        Assert.Equal(new HpOdHoldFrame(new OdGauge(12, 100), true), h.update(new OdGauge(12, 100), live_bars: true));
    }

    [Fact]
    public void a_bar_that_never_had_a_gauge_holds_nothing_and_reset_forgets() {
        var h = new HpOdHold();
        Assert.Equal(new HpOdHoldFrame(default, false), h.update(default, live_bars: false));
        Assert.Equal(new HpOdHoldFrame(default, false), h.update(default, live_bars: true));
        h.update(new OdGauge(1, 100), live_bars: true);
        Assert.Equal(new HpOdHoldFrame(new OdGauge(1, 100), true), h.update(default, live_bars: false));   // held through an absent model
        h.reset();   // a new fight, or another boss in this bar
        Assert.Equal(new HpOdHoldFrame(default, false), h.update(default, live_bars: false));
    }

    [Fact]
    public void the_full_colour_comes_in_only_once_the_drawn_fill_reaches_the_end() {
        var an = new HpOdAnim();
        an.update(0.8f, 0);
        an.update(1f, 0);
        Assert.Equal(0f, an.full_mix(true, 100));   // still rising
        double t = HpOdAnim.RISE_MS + 10;
        an.update(1f, t);
        float m0 = an.full_mix(true, t);
        an.update(1f, t + HpOdAnim.FULL_MS / 2);
        float m1 = an.full_mix(true, t + HpOdAnim.FULL_MS / 2);
        an.update(1f, t + HpOdAnim.FULL_MS + 10);
        float m2 = an.full_mix(true, t + HpOdAnim.FULL_MS + 10);
        Assert.True(m0 < m1 && m1 < m2);
        Assert.Equal(1f, m2, 3);
        Assert.Equal(0f, an.full_mix(false, t + HpOdAnim.FULL_MS + 20), 3);   // spent: the gradient is back at once
    }

    // ---- open / close ----

    [Fact]
    public void the_row_opens_and_closes_over_open_ms() {
        var o = new HpOdOpen();
        o.update(false, 0);
        Assert.Equal(0f, o.update(true, 0));
        float half = o.update(true, HpOdOpen.OPEN_MS / 2);
        Assert.True(half > 0.3f && half < 0.7f);
        Assert.Equal(1f, o.update(true, HpOdOpen.OPEN_MS + 1));
        Assert.Equal(1f, o.update(false, HpOdOpen.OPEN_MS + 1));
        Assert.Equal(0f, o.update(false, 3 * HpOdOpen.OPEN_MS));
        Assert.Equal(0.5f, HpOdOpen.ease(0.5f), 3);
        Assert.Equal(0f, HpOdOpen.ease(0f));
        Assert.Equal(1f, HpOdOpen.ease(1f));
    }
}
