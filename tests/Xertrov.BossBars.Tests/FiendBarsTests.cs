using System.Numerics;
using Xunit;

namespace Xertrov.BossBars.Tests;

public class FiendBarsTests {
    [Fact]
    public void vertical_separation_releases_the_back_plate_from_the_stack() {
        Span<FiendPlate> bars = [new(0, new(100, 134), 100, 26, 2), new(1, new(100, 134), 100, 26, 1)];
        Span<FiendPlacement> output = stackalloc FiendPlacement[2];
        Span<FiendOffset> offsets = stackalloc FiendOffset[2];
        Assert.Equal(2, FiendBars.place(bars, [], output, 200, 220, 8, 8));
        Assert.Equal(66, output[1].rect.y0);
        offsets[0] = new(0, true);
        offsets[1] = new(-34, true);
        bars[1] = bars[1] with { head = new(100, 184) };
        for (int i = 0; i < 20; i++) {
            Assert.Equal(2, FiendBars.place_frame(bars, [], output, 200, 220, 8, 8, FiendOverlap.Stack,
                FiendHud.MoveUp, .4f, null, offsets, FiendBars.ease(16)));
            Assert.False(FiendBars.intersects(output[0].rect, output[1].rect));
            offsets[1] = new(output[1].rect.y0 - 150, true);
        }
        Assert.InRange(output[1].rect.y0, 149.9f, 150);
    }

    [Fact]
    public void near_rim_easing_cannot_drop_a_plate_when_the_raw_stack_fits() {
        Span<FiendPlate> plates = [new(0, new(100, 134), 100, 26, 2), new(1, new(100, 134), 100, 26, 1)];
        Span<FiendPlacement> output = stackalloc FiendPlacement[2];
        Assert.Equal(1, FiendBars.place_frame(plates[..1], [new(50, 54, 150, 126)], output, 200, 180, 8, 8,
            FiendOverlap.Stack, FiendHud.MoveUp, .4f, null, [], 1));
        Assert.Equal(20, output[0].rect.y0);
        float prior = output[0].rect.y0 - 100;
        Assert.Equal(2, FiendBars.place_frame(plates, [], output, 200, 180, 8, 8,
            FiendOverlap.Stack, FiendHud.MoveUp, .4f, null, [new(prior, true), default], FiendBars.ease(16)));
        Assert.True(output[1].rect.y0 >= 8);
        Assert.True(output[1].rect.y1 + 8 <= output[0].rect.y0);
    }

    [Theory]
    [InlineData("hide", 1, 1f)]
    [InlineData("fade", 2, .4f)]
    public void hud_alpha_follows_eased_rect_and_hidden_plate_cannot_fade_its_neighbour(
        string mode, int count, float first_alpha) {
        Span<FiendPlate> plates = [new(0, new(100, 134), 100, 26, 2), new(1, new(100, 126), 100, 26, 1)];
        Span<FiendPlacement> output = stackalloc FiendPlacement[2];
        Assert.Equal(1, FiendBars.place_frame(plates[..1], [new(50, 100, 150, 126)], output, 200, 180, 8, 8,
            FiendOverlap.Fade, FiendHud.MoveUp, .4f, null, [], 1));
        float prior = output[0].rect.y0 - 100;
        Assert.Equal(count, FiendBars.place_frame(plates, [new(50, 80, 150, 90)], output, 200, 180, 8, 8,
            FiendOverlap.Fade, mode == "hide" ? FiendHud.Hide : FiendHud.Fade, .4f, null, [new(prior, true), default], FiendBars.ease(16)));
        Assert.Equal(first_alpha, output[0].alpha);
        Assert.Equal(count == 1 ? 1 : 0, output[0].slot);
        if (count == 2) { Assert.Equal(.4f, output[1].alpha); }
    }

    [Fact]
    public void stack_keeps_gap_against_eased_plates_when_obstacle_goes_away() {
        Span<FiendPlate> plates = [new(0, new(100, 134), 100, 26, 2), new(1, new(100, 134), 100, 26, 1)];
        Span<FiendPlacement> raw = stackalloc FiendPlacement[2];
        Assert.Equal(1, FiendBars.place(plates[..1], [new(50, 100, 150, 126)], raw, 200, 180, 8, 8));
        float old = raw[0].rect.y0 - 100;
        Assert.Equal(2, FiendBars.place(plates, [], raw, 200, 180, 8, 8));
        float motion = FiendBars.ease(16);
        ChatRect a = FiendBars.resolve(raw[0].rect, 0, old, true, motion, 8, 8, FiendOverlap.Stack,
            FiendHud.MoveUp, [], null, [])!.Value;
        ChatRect b = FiendBars.resolve(raw[1].rect, -34, 0, false, motion, 8, 8, FiendOverlap.Stack,
            FiendHud.MoveUp, [], null, [a])!.Value;
        Assert.InRange(a.y0, 74, 75);
        Assert.True(b.y1 + 8 <= a.y0, $"{b} must clear {a} by eight pixels");
    }

    [Fact]
    public void changing_hp_does_not_allocate_in_snapshot_or_number_formatting() {
        var format = new FiendHpText();
        var published = new FiendBarActor[1];
        FiendProjection projection = new(true, 160, 100, 1);
        for (int i = 0; i < 512; i++) {
            published[0] = FiendBarActor.alive(published[0], "Dual Horn", 1, 1234 + i, 3500, false, projection);
            format.format(1234 + i, 3500, true);
        }
        long begin = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 512; i++) {
            published[0] = FiendBarActor.alive(published[0], "Dual Horn", 1, 1234 + i, 3500, false, projection);
        }
        long after_publish = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 512; i++) { format.format(1234 + i, 3500, true); }
        long after_format = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal((0L, 0L), (after_publish - begin, after_format - after_publish));
        Assert.Equal(1745, published[0].data!.Value.hp);
        Assert.True(format.format(1745, 3500, true).SequenceEqual("1,745"u8));
    }

    [Fact]
    public void unchanged_native_ticks_are_not_a_gap_when_actor_starts_moving() {
        var sample = new FiendSample();
        for (int t = 0; t <= 128; t += 32) { sample.push(new(160, 100), t); }
        sample.push(new(162, 100), 160);
        Assert.Equal(new Vector2(160, 100), sample.at(160));
        Assert.Equal(new Vector2(161, 100), sample.at(176));
        sample.push(new(162, 100), 160); // The same publication rendered again.
        Assert.Equal(new Vector2(161, 100), sample.at(176));
        int before = sample.cut;
        sample.push(new(400, 100), 192);
        Assert.NotEqual(before, sample.cut);
        Assert.Equal(new Vector2(400, 100), sample.at(192));
    }

    [Fact]
    public void still_present_ko_hides_on_fresh_offscreen_projection_but_removed_actor_keeps_anchor() {
        var live = FiendBarActor.alive(default, "Dual Horn", 1, 20, 3500, true, new(true, 160, 100, 1));
        var ko = live.ended(1, true, 50, true, new(false, -1, 100, 1));
        Assert.True(ko.data!.Value.dead);
        Assert.False(ko.on_screen);
        Assert.True(ko.ended(1, false, 0, false, new(true, 180, 100, 1)).on_screen);
        Assert.Equal(160, live.ended(1, true, 50, true).x);
        Assert.True(live.ended(1, true, 50, true).on_screen);
    }

    [Fact]
    public void deselecting_target_only_keeps_plate_during_exit_motion_but_not_at_zero_or_offscreen() {
        var expansion = new FiendExpansion();
        var fade = new HpBarFade();
        expansion.update(true, 0); fade.update(true, false, 0); fade.update(true, false, 300);
        float full = expansion.update(false, 48);
        float alpha = fade.update(false, false, 348);
        Assert.InRange(full, .40f, .45f);
        Assert.InRange(alpha, .83f, .84f);
        Assert.True(FiendBars.draws(true, alpha));
        Assert.False(FiendBars.draws(false, alpha));
        Assert.False(FiendBars.draws(true, fade.update(false, false, 600)));
    }

    [Fact]
    public void projection_interpolates_between_logic_samples_and_snaps_on_a_cut() {
        var s = new FiendSample();
        s.push(new(128, 100), 0);
        s.push(new(144, 116), 32);
        Assert.Equal(new Vector2(128, 100), s.at(32));
        Assert.Equal(new Vector2(136, 108), s.at(48));
        Assert.Equal(new Vector2(144, 116), s.at(64));
        s.push(new(300, 116), 64);
        Assert.Equal(new Vector2(300, 116), s.at(64));
    }

    [Theory]
    [InlineData(256, 208, 256, true)]
    [InlineData(256, 208, -512, false)]
    [InlineData(-1, 208, 256, false)]
    [InlineData(513, 208, 256, false)]
    [InlineData(256, 417, 256, false)]
    public void projection_rejects_offscreen_and_behind_camera(int x, int y, int tx, bool expected) =>
        Assert.Equal(expected, FiendBars.on_screen(x, y, tx));

    [Fact]
    public void front_fiend_keeps_its_anchor_and_back_fiend_clears_both_bar_and_hud() {
        Span<FiendPlate> bars = [new(1, new(500, 495), 100, 26, 495), new(0, new(480, 500), 100, 26, 500)];
        Span<ChatRect> hud = [new(440, 420, 550, 457)];
        Span<FiendPlacement> placed = stackalloc FiendPlacement[2];
        Assert.Equal(2, FiendBars.place(bars, hud, placed, 1000, 600, 8, 8));
        Assert.Equal(0, placed[0].slot);
        Assert.Equal(new ChatRect(430, 466, 530, 492), placed[0].rect);
        Assert.Equal(new ChatRect(450, 386, 550, 412), placed[1].rect);
    }

    [Fact]
    public void insufficient_room_does_not_pin_a_second_bar_onto_the_first() {
        Span<FiendPlate> bars = [new(0, new(100, 46), 100, 26, 46), new(1, new(100, 40), 100, 26, 40)];
        Span<FiendPlacement> placed = stackalloc FiendPlacement[2];
        Assert.Equal(1, FiendBars.place(bars, [], placed, 200, 100, 8, 8));
    }

    [Fact]
    public void visibility_remembers_targeting_or_damage_but_target_only_tracks_the_cursor() {
        var v = new FiendSeen();
        v.observe(120, false);
        Assert.True(v.visible(FiendVisibility.Always, false));
        Assert.False(v.visible(FiendVisibility.AfterHitOrTarget, false));
        v.observe(150, false);
        Assert.False(v.visible(FiendVisibility.AfterHitOrTarget, false));
        v.observe(149, false);
        Assert.True(v.visible(FiendVisibility.AfterHitOrTarget, false));
        Assert.False(v.visible(FiendVisibility.TargetedOnly, false));
        v = default;
        v.observe(120, true);
        Assert.True(v.visible(FiendVisibility.AfterHitOrTarget, false));
        Assert.True(v.visible(FiendVisibility.TargetedOnly, true));
    }

    [Theory]
    [InlineData(3, 4, false)]
    [InlineData(4, 4, true)]
    [InlineData(8, 0, false)]
    public void compact_threshold_counts_at_the_boundary_and_zero_disables(int count, int threshold, bool compact) =>
        Assert.Equal(compact, FiendBars.compact(count, threshold));

    [Fact]
    public void only_eligible_living_fiends_can_acquire_a_bar() {
        Assert.True(FiendBars.eligible(true, true, true, false, 10, 100));
        Assert.False(FiendBars.eligible(true, true, true, true, 10, 100));
        Assert.False(FiendBars.eligible(true, false, true, false, 10, 100));
        Assert.False(FiendBars.eligible(false, true, true, false, 10, 100));
        Assert.False(FiendBars.eligible(true, true, false, false, 10, 100));
        Assert.False(FiendBars.eligible(true, true, true, false, 0, 100));
        Assert.False(FiendBars.eligible(true, true, true, false, 10, 0));
    }

    [Theory]
    [InlineData(120, 1, 1, 1, false)]
    [InlineData(95, .9444444, 1, 1, false)]
    [InlineData(74, .75, .65, 1, false)]
    [InlineData(64, .75, .1841727, .9208633, false)]
    [InlineData(50, .75, .164, .82, true)]
    public void name_fit_squishes_glyphs_before_tightening_shrinking_and_ellipsizing(
        float room, float x, float ls, float size, bool ellipsis) {
        // 90 px of glyphs and ten 1 px gaps at full size; X scaling must not shrink those gaps.
        var fit = FiendBars.fit_name(room, 100, 10, 1);
        Assert.Equal(x, fit.x_scale, 4);
        Assert.Equal(ls, fit.spacing, 4);
        Assert.Equal(size, fit.size_scale, 4);
        Assert.Equal(ellipsis, fit.ellipsis);
    }

    [Fact]
    public void focused_bar_expands_at_the_same_rate_regardless_of_draw_frequency() {
        var slow = new FiendExpansion();
        var fast = new FiendExpansion();
        Assert.Equal(0, slow.update(false, 0));
        Assert.Equal(0, fast.update(false, 0));
        float wide = slow.update(true, 48);
        for (int ms = 8; ms <= 48; ms += 8) { fast.update(true, ms); }
        Assert.Equal(wide, fast.update(true, 48), 5);
        Assert.InRange(wide, .55f, .6f);
        Assert.InRange(slow.update(false, 96), .22f, .26f);
    }

    [Fact]
    public void focus_text_fades_and_rises_on_target_then_fades_and_sinks_on_clear() {
        var expansion = new FiendExpansion();
        var compact = FiendBars.focus_text(expansion.update(false, 0));
        Assert.Equal((0f, 4f, 1f), (compact.alpha, compact.y, compact.compact_alpha));

        var target = FiendBars.focus_text(expansion.update(true, 48));
        Assert.InRange(target.alpha, .55f, .60f);
        Assert.InRange(target.y, 1.6f, 1.8f);
        var full = FiendBars.focus_text(expansion.update(true, 1000));
        Assert.Equal((1f, 0f, 0f), (full.alpha, full.y, full.compact_alpha));

        var release = FiendBars.focus_text(expansion.update(false, 1048));
        Assert.InRange(release.alpha, .40f, .45f);
        Assert.InRange(release.y, 2.2f, 2.4f);
        Assert.Equal(1f, release.alpha + release.compact_alpha);
    }

    [Fact]
    public void fade_options_keep_the_anchor_and_reduce_hud_and_overlap_alpha() {
        Span<FiendPlate> bars = [new(0, new(100, 100), 100, 26, 100), new(1, new(100, 98), 100, 26, 98)];
        Span<ChatRect> hud = [new(60, 50, 140, 110)];
        Span<FiendPlacement> placed = stackalloc FiendPlacement[2];
        Assert.Equal(2, FiendBars.place(bars, hud, placed, 200, 160, 8, 8, FiendOverlap.Fade, FiendHud.Fade, .25f));
        Assert.Equal(66, placed[0].rect.y0);
        Assert.Equal(.25f, placed[0].alpha);
        Assert.Equal(64, placed[1].rect.y0);
        Assert.Equal(.1f, placed[1].alpha, 5);
    }

    [Fact]
    public void a_faded_back_bar_cannot_be_drawn_over_its_front_bar() {
        Span<FiendPlate> bars = [new(0, new(100, 100), 100, 26, 100), new(1, new(100, 98), 100, 26, 98)];
        Span<FiendPlacement> placed = stackalloc FiendPlacement[2];
        Assert.Equal(2, FiendBars.place(bars, [], placed, 200, 160, 8, 8, FiendOverlap.Fade));
        Assert.Equal(1f, placed[0].alpha);
        Assert.Equal(.4f, placed[1].alpha);
    }

    [Fact]
    public void steady_layout_and_render_clock_allocate_nothing() {
        Span<FiendPlate> bars = [new(0, new(100, 110), 100, 26, 110)];
        Span<FiendPlacement> placed = stackalloc FiendPlacement[1];
        var s = new FiendSample();
        s.push(new(100, 110), 0);
        FiendBars.place(bars, [], placed, 200, 150, 8, 8);
        s.at(1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) {
            s.at(i);
            FiendBars.place(bars, [], placed, 200, 150, 8, 8);
        }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
