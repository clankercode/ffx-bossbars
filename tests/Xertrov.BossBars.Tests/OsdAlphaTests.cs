// Lane shotclean (Max 2026-12-01): "when screenshot hides our UI, it should hide all of our UI" and "fade it all
// out/in please (so we have global control of alpha) ... fade and unfade time can be like 250ms". One global alpha
// for every piece of ff33 UI; the screenshot's hide is a hold on it (fade 1 -> 0, then the capture, then 0 -> 1).
// Pure halves: OsdAlpha (the clock-driven value + holds + safety timeout), OsdShotArgs (the wire args),
// OsdAlphaDraw (the vertex alpha multiply), and source checks that every draw path reads the one value.

namespace Xertrov.BossBars.Tests;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

public class OsdAlphaTests {
    private const double F = OsdAlpha.FADE_MS;

    [Fact]
    public void fade_is_250_ms_each_way() => Assert.Equal(250, F);

    [Fact]
    public void native_snapshot_updates_without_counting_a_present() {
        var a = new OsdAlpha();
        long game_over = a.hold(0, 2000);
        long shot = a.hold(10, 1000);
        Assert.True(a.release(shot, F));
        Assert.Equal((true, 0f), a.snapshot(F + 16));
        Assert.Equal(0, a.zero_frames);
        Assert.True(a.release(game_over, F + 20));
        Assert.Equal((false, 1f), a.snapshot(2 * F + 20));
    }

    [Fact]
    public void starts_fully_visible_with_no_hold() {
        var a = new OsdAlpha();
        Assert.Equal(1f, a.frame(0));
        Assert.False(a.holding(0));
        Assert.False(a.hidden(0));
    }

    [Fact]
    public void a_hold_fades_out_over_250_ms_on_the_real_clock_then_stays_at_zero() {
        var a = new OsdAlpha();
        a.frame(1000);
        long id = a.hold(1000, 4000);
        Assert.True(id > 0);
        Assert.Equal(1f, a.frame(1000), 3);
        float mid = a.frame(1000 + F / 2);
        Assert.InRange(mid, 0.01f, 0.99f);
        Assert.True(a.frame(1000 + F * 0.9) < mid);              // monotone down
        Assert.Equal(0f, a.frame(1000 + F));
        Assert.True(a.hidden(1000 + F));
        Assert.Equal(0f, a.frame(3000));
    }

    [Fact]
    public void release_fades_back_in_from_where_it_is_and_never_jumps() {
        var a = new OsdAlpha();
        a.frame(0);
        long id = a.hold(0, 4000);
        a.frame(F);                                              // at 0
        Assert.True(a.release(id, 2 * F));
        Assert.Equal(0f, a.frame(2 * F));
        float up = a.frame(2.5 * F);
        Assert.InRange(up, 0.01f, 0.99f);
        Assert.Equal(1f, a.frame(3 * F));
        Assert.False(a.holding(3 * F));

        // released half-way down: comes back up from that value (no step)
        var b = new OsdAlpha();
        b.frame(0);
        long j = b.hold(0, 4000);
        float half = b.frame(F / 2);
        b.release(j, F / 2);
        float next = b.frame(F / 2 + 1);
        Assert.True(Math.Abs(next - half) < 0.05f, $"{half} -> {next}");
        Assert.True(next >= half);
    }

    [Fact]
    public void the_safety_timeout_fades_back_by_itself() {
        var a = new OsdAlpha();
        a.frame(0);
        a.hold(0, 1000);                                         // a client that dies mid-shot
        Assert.Equal(0f, a.frame(900));
        Assert.True(a.holding(999));
        Assert.False(a.holding(1000));
        float back = a.frame(1000 + F / 2);
        Assert.InRange(back, 0.01f, 0.99f);
        Assert.Equal(1f, a.frame(1000 + F));
    }

    [Fact]
    public void hold_ms_is_clamped_so_a_stuck_hold_cannot_last_forever() {
        var a = new OsdAlpha();
        a.hold(0, 1e12);
        Assert.False(a.holding(OsdAlpha.MAX_HOLD_MS));
        var b = new OsdAlpha();
        b.hold(0, -5);
        Assert.False(b.holding(0));
    }

    [Fact]
    public void two_overlapping_holds_keep_it_hidden_until_both_end() {
        var a = new OsdAlpha();
        a.frame(0);
        long x = a.hold(0, 4000), y = a.hold(10, 4000);
        Assert.NotEqual(x, y);
        a.frame(F + 10);
        Assert.True(a.release(x, F + 20));
        Assert.Equal(0f, a.frame(F + 30));                       // y still holds
        Assert.True(a.release(y, F + 40));
        Assert.Equal(1f, a.frame(2 * F + 40));
        Assert.False(a.release(y, 3 * F));                       // already gone
    }

    [Fact]
    public void release_all_drops_every_hold() {
        var a = new OsdAlpha();
        a.hold(0, 4000);
        a.hold(0, 4000);
        a.release_all(10);
        Assert.False(a.holding(10));
    }

    [Fact]
    public void frames_presented_at_zero_are_counted_for_the_capture_wait() {
        var a = new OsdAlpha();
        a.frame(0);
        a.hold(0, 4000);
        int z0 = a.zero_frames;
        a.frame(F / 2);
        Assert.Equal(z0, a.zero_frames);                          // still fading: not a clean frame
        a.frame(F);
        a.frame(F + 16);
        Assert.Equal(z0 + 2, a.zero_frames);
    }

    [Fact]
    public void value_is_the_last_frame_alpha_and_frame_is_latched_per_frame() {
        var a = new OsdAlpha();
        a.frame(0);
        a.hold(0, 4000);
        float v = a.frame(F / 2);
        Assert.Equal(v, a.value);
    }

    [Fact]
    public void a_long_gap_between_frames_still_ends_at_the_target() {
        var a = new OsdAlpha();
        a.frame(0);
        long id = a.hold(0, 60_000);
        Assert.Equal(0f, a.frame(10_000));                        // one frame after a long stall
        a.release(id, 10_000);
        Assert.Equal(1f, a.frame(20_000));
    }

    [Fact]
    public void eased_curve_is_symmetric_and_bounded() {
        Assert.Equal(0f, OsdAlpha.ease(0));
        Assert.Equal(1f, OsdAlpha.ease(1));
        Assert.Equal(0.5f, OsdAlpha.ease(0.5f), 3);
        Assert.Equal(0f, OsdAlpha.ease(-1));
        Assert.Equal(1f, OsdAlpha.ease(2));
    }
}

public class OsdAlphaDrawTests {
    [Theory]
    [InlineData(0xFF123456u, 1f, 0xFF123456u)]
    [InlineData(0xFF123456u, 0f, 0x00123456u)]
    [InlineData(0x80ABCDEFu, 0.5f, 0x40ABCDEFu)]
    [InlineData(0x00ABCDEFu, 0.5f, 0x00ABCDEFu)]
    public void scale_multiplies_only_the_alpha_byte(uint col, float a, uint want) =>
        Assert.Equal(want, OsdAlphaDraw.scale(col, a));

    [Fact]
    public void scale_span_scales_every_colour_after_first() {
        uint[] cols = [0xFF000001, 0xFF000002, 0x80000003];
        OsdAlphaDraw.scale(cols.AsSpan(1), 0.5f);
        Assert.Equal(0xFF000001u, cols[0]);
        Assert.Equal(0x80000002u, cols[1]);
        Assert.Equal(0x40000003u, cols[2]);
    }

    [Fact]
    public void drawn_is_false_at_zero_alpha() {
        Assert.False(OsdAlphaDraw.drawn(0f));
        Assert.False(OsdAlphaDraw.drawn(0.001f));
        Assert.True(OsdAlphaDraw.drawn(0.01f));
    }
}
