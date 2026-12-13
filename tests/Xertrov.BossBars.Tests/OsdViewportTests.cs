// Lane speedclip: the OSD's visible area (OsdViewport.Pure.cs) from the measures the game side
// takes each frame: ImGui's DisplaySize (the client rect), the swapchain backbuffer (the units
// ImGui draws in) and the part of the client that is on the monitor.

namespace Xertrov.BossBars.Tests;

using Xunit;

public class OsdViewportTests {
    [Fact]
    public void Max_s_case_720p_windowed_under_a_title_bar_is_the_on_screen_part_in_backbuffer_units() {
        // live, tmc instance 27 (2026-11-29): 1280x720 display, Resolution 1280x720, title bar 28 px,
        // client 1280x707 at y 28: rows 692..706 are below the screen
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1280, 707, 1280, 720, 1280, 707, 1280, 692));
        Assert.Equal(1280, v.w);
        Assert.Equal(704, v.h);                    // floor(692 * 720 / 707)
        Assert.True(v.clipped);
        Assert.Equal(720f / 707f, v.mouse_sy, 4);  // the mouse (client px) in backbuffer units
        Assert.Equal(1, v.mouse_sx, 4);
        // the game's picture still fills the whole 1280x720 backbuffer (the minimap scales with it)
        Assert.Equal((1280f, 720f), (v.units_w, v.units_h));
    }

    [Fact]
    public void A_client_smaller_than_the_backbuffer_but_on_screen_is_capped_at_the_display() {
        // fix1 M1: DXVK stretches 1280x720 onto a 1280x707 client, but imgui_impl_dx11 sets its D3D
        // viewport to DisplaySize (707 rows) from the top-left: backbuffer rows 707..719 are outside
        // ImGui's clip space, so the OSD ends at 707 (a 720p window with a title bar on a tall monitor)
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1280, 707, 1280, 720, 1280, 707, 1280, 707));
        Assert.Equal(1280, v.w);
        Assert.Equal(707, v.h);
        Assert.True(v.clipped);                    // 13 backbuffer rows cannot be drawn
        (float x, float y) = v.mouse(640, 707);
        Assert.Equal(640, x, 3);
        Assert.Equal(720, y, 3);                   // the mouse still maps client px to backbuffer rows
        Assert.Equal((1280f, 720f), (v.units_w, v.units_h));
    }

    [Fact]
    public void Max_s_case_stays_704_under_the_display_cap() {
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1280, 707, 1280, 720, 1280, 707, 1280, 692));
        Assert.Equal(704, v.h);                    // min(720, 707, floor(692 * 720/707))
    }

    [Fact]
    public void No_display_and_no_backbuffer_is_none() {
        // fix1 L2: the client is known but nothing gives ImGui's units: the drawers' "skip"
        Assert.Equal(OsdViewport.NONE, OsdViewports.of(new OsdViewportInput(0, 0, 0, 0, 1280, 707, 1280, 692)));
        Assert.Equal(OsdViewport.NONE, OsdViewports.of(new OsdViewportInput(1280, 0, 1280, 0, 1280, 707, 1280, 692)));
        Assert.Equal(OsdViewport.NONE, OsdViewports.of_display(0, 0));
    }

    [Fact]
    public void A_client_off_the_top_keeps_its_far_edge_and_starts_at_the_first_visible_row() {
        // fix1 L1: client 1280x707 at screen y -40 on a 1280x1080 screen: rows 0..39 above the screen
        (float vx, float vy, float vw, float vh) = OsdVisible.client_on_screen(0, -40, 1280, 707, 0, 0, 1280, 1080);
        Assert.Equal((0f, 40f, 1280f, 707f), (vx, vy, vw, vh));
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1280, 707, 1280, 720, 1280, 707, vw, vh, vx, vy));
        Assert.Equal(707, v.h);                    // the bottom is still the display's
        Assert.Equal(0, v.x);
        Assert.Equal(MathF.Ceiling(40 * 720f / 707f), v.y);   // the first whole backbuffer row on screen
        Assert.True(v.clipped);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2240, 1260)]
    public void Borderless_or_a_window_that_fits_is_the_display_unchanged(float w, float h) {
        OsdViewport v = OsdViewports.of(new OsdViewportInput(w, h, w, h, w, h, w, h));
        Assert.Equal(w, v.w);
        Assert.Equal(h, v.h);
        Assert.False(v.clipped);
        Assert.Equal(1, v.mouse_sx);
        Assert.Equal(1, v.mouse_sy);
    }

    [Fact]
    public void Without_a_backbuffer_the_visible_client_cuts_the_display() {
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1280, 707, 0, 0, 1280, 707, 1280, 692));
        Assert.Equal(1280, v.w);
        Assert.Equal(692, v.h);
        Assert.True(v.clipped);
        Assert.Equal(1, v.mouse_sy);
    }

    [Fact]
    public void Nothing_measured_is_the_display_size() {
        OsdViewport v = OsdViewports.of_display(1920, 1080);
        Assert.Equal((1920f, 1080f), (v.w, v.h));
        Assert.False(v.clipped);
        Assert.Equal((1920f, 1080f), (v.units_w, v.units_h));
        Assert.Equal(0, OsdViewports.of_display(0, 0).h);
    }

    [Fact]
    public void A_window_off_the_right_edge_cuts_the_width() {
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1920, 1080, 1920, 1080, 1920, 1080, 1700, 1080));
        Assert.Equal(1700, v.w);
        Assert.Equal(1080, v.h);
        Assert.True(v.clipped);
    }

    [Fact]
    public void A_larger_client_than_the_backbuffer_never_reaches_past_the_backbuffer() {
        // a stale backbuffer after a resize up (until ResizeBuffers): ImGui cannot draw past it
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1920, 1080, 1280, 720, 1920, 1080, 1920, 1080));
        Assert.Equal((1280f, 720f), (v.w, v.h));
        Assert.Equal(1280f / 1920f, v.mouse_sx, 4);
        Assert.True(v.clipped);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(-5)]
    [InlineData(0)]
    public void Bad_measures_fall_back(float bad) {
        OsdViewport v = OsdViewports.of(new OsdViewportInput(1280, 720, bad, bad, bad, bad, bad, bad));
        Assert.Equal((1280f, 720f), (v.w, v.h));
        Assert.Equal(1, v.mouse_sy);
    }
}

public class OsdViewportJsonTests {
    [Fact]
    public void Gfx_info_s_osd_object_names_every_measure() {
        var m = new OsdViewportInput(1280, 707, 1280, 720, 1280, 707, 1280, 692);
        var o = OsdViewports.to_json(m, OsdViewports.of(m));
        Assert.Equal(1280, (float)o["w"]!);
        Assert.Equal(704, (float)o["h"]!);
        Assert.Equal(720, (float)o["units"]!["h"]!);
        Assert.Equal(707, (float)o["display"]!["h"]!);
        Assert.Equal(720, (float)o["backbuffer"]!["h"]!);
        Assert.Equal(707, (float)o["client"]!["h"]!);
        Assert.Equal(692, (float)o["visible"]!["h"]!);
        Assert.Equal(1.0184f, (float)o["mouse_scale"]!["y"]!, 3);
        Assert.True((bool)o["clipped"]!);
    }
}

public class OsdVisibleTests {
    [Theory]
    // client x, y, w, h on a monitor (0,0)-(mw,mh) -> visible w, h
    [InlineData(0, 28, 1280, 707, 1280, 720, 1280, 692)]     // instance 27: the title bar pushes 15 rows off
    [InlineData(0, 0, 1920, 1080, 1920, 1080, 1920, 1080)]   // borderless
    [InlineData(0, 0, 2240, 1260, 2240, 1260, 2240, 1260)]
    [InlineData(320, 180, 1280, 720, 1920, 1080, 1280, 720)] // a window inside a bigger monitor
    [InlineData(800, 500, 1280, 720, 1920, 1080, 1120, 580)] // hanging off right and bottom
    [InlineData(0, 2000, 1280, 720, 1920, 1080, 1280, 0)]    // entirely below
    public void The_on_monitor_part_of_the_client(float x, float y, float w, float h, float mw, float mh, float vw, float vh) {
        Assert.Equal((0f, 0f, vw, vh), OsdVisible.client_on_screen(x, y, w, h, 0, 0, mw, mh));
    }

    [Fact]
    public void Unknown_sizes_are_zero() {
        Assert.Equal((0f, 0f, 0f, 0f), OsdVisible.client_on_screen(0, 0, 0, 0, 0, 0, 1920, 1080));
        Assert.Equal((0f, 0f, 0f, 0f), OsdVisible.client_on_screen(0, 0, 1280, 720, 0, 0, 0, 0));
    }

    [Fact]
    public void A_window_spanning_two_monitors_is_not_cut_by_one_of_them() {
        // fix1 L1: two 1920x1080 monitors side by side; the virtual screen is (0,0)-(3840,1080).
        // Client 1280x720 at x 1500: 420 columns on the left monitor, 860 on the right one
        Assert.Equal((0f, 0f, 1280f, 720f), OsdVisible.client_on_screen(1500, 100, 1280, 720, 0, 0, 3840, 1080));
        // a monitor left of the primary (negative virtual-screen origin)
        Assert.Equal((0f, 0f, 1280f, 720f), OsdVisible.client_on_screen(-1000, 100, 1280, 720, -1920, 0, 1920, 1080));
    }

    [Theory]
    // client x, y, w, h on the screen (0,0)-(1920,1080) -> first visible col/row and far edge
    [InlineData(-100, 0, 1280, 720, 100, 0, 1280, 720)]     // off the left edge
    [InlineData(0, -40, 1280, 707, 0, 40, 1280, 707)]       // title bar dragged off the top
    [InlineData(-100, -40, 1280, 720, 100, 40, 1280, 720)]  // both
    [InlineData(-2000, 0, 1280, 720, 1280, 0, 1280, 720)]   // entirely left: nothing visible (x = w)
    public void A_client_off_the_top_or_left_offsets_the_visible_rect(float x, float y, float w, float h,
                                                                      float vx, float vy, float vw, float vh) {
        Assert.Equal((vx, vy, vw, vh), OsdVisible.client_on_screen(x, y, w, h, 0, 0, 1920, 1080));
    }
}
