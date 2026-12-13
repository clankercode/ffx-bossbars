// Lane speedclip (Max 2026-11-29): "the time speed control buttons in bottom left can come up off
// the bottom of the window". The pure half of the OSD's visible area.
//
// Why ImGui's DisplaySize is not the visible area (impl.md, measured on tmc instance 27,
// 1280x720 virtual display, SM_WINDOW 1280x720):
//   - Fahrenheit's Win32 backend sets io.DisplaySize from GetClientRect every frame
//     (alpha12 src/runtime/imgui.cs h_present -> ImGuiImplWin32.NewFrame), but the DX11 backend
//     draws ImGui units 1:1 into the swapchain's backbuffer, which keeps the game's Resolution
//     (1280x720). DXVK then stretches that backbuffer onto the client area. With a title bar the
//     client is 1280x707, so ImGui y 692 (the group's top at DisplaySize 707) shows at client row
//     692 * 707/720 = 679.5 (measured 679), and the mouse, in client px, is off by the same ratio.
//   - The window manager puts the 707-row client under a 28 px title bar on a 720-row display:
//     client rows 692..706 are below the screen. Those rows are lost whatever ImGui draws there.
//   - fix1 M1 (review r1): imgui_impl_dx11 sets its D3D viewport to DisplaySize (x
//     FramebufferScale, 1 here) from the top-left, so only backbuffer rows 0..DisplaySize.y can be
//     drawn at all; a squeezed 720p window that fits on a tall monitor (client 1280x707) can draw
//     rows 0..706 only.
// So the OSD's bottom/right edges come from the backbuffer (the units ImGui draws in), cut to
// the part of the client that is on screen, mapped back into backbuffer units, and to
// DisplaySize, the backend's drawable range: extent = min(back, display, floor(visible * k)).

namespace Xertrov.BossBars;

/// <summary>What the game side measured for one frame. Any size may be 0 (unknown): the
///     viewport then falls back to the next source, and to DisplaySize at the end.</summary>
/// <param name="display_w">ImGui's io.DisplaySize (the client rect, Fahrenheit's Win32 backend).</param>
/// <param name="back_w">The swapchain backbuffer (IDXGISwapChain::GetDesc), the units ImGui draws in.</param>
/// <param name="client_w">GetClientRect's size (what DXVK stretches the backbuffer onto).</param>
/// <param name="visible_w">The far edge of the client px that are on screen, counted from the
///     client's top-left (ClientToScreen + the virtual screen's rect); the client size when all of
///     it is on screen.</param>
/// <param name="visible_x">The first client column/row on screen (0 unless the client starts
///     left of or above the virtual screen).</param>
public readonly record struct OsdViewportInput(
    float display_w, float display_h,
    float back_w, float back_h,
    float client_w, float client_h,
    float visible_w, float visible_h,
    float visible_x = 0, float visible_y = 0);

/// <summary>The OSD's area in ImGui units: (0, 0) to (w, h) is drawn on the screen; edge-anchored
///     panels (the speed buttons, the input display's corners, the chat log, the call strip) lay out
///     on it. (<see cref="units_w"/>, <see cref="units_h"/>) is the whole frame ImGui draws into
///     (the backbuffer, which the game's own picture fills): things that line up with the game's
///     picture (the minimap) scale with it. <see cref="mouse_sx"/>/<see cref="mouse_sy"/> turn
///     ImGui's mouse (client px) into ImGui units (backbuffer / client; 1 when they match).
///     (<see cref="x"/>, <see cref="y"/>): the first ImGui unit on screen (0 unless the client
///     starts off the screen's left or top edge; gfx_info only: top/left-anchored panels still
///     anchor at 0).</summary>
public readonly record struct OsdViewport(float w, float h, float mouse_sx, float mouse_sy, bool clipped,
                                          float units_w = 0, float units_h = 0, float x = 0, float y = 0) {
    public static readonly OsdViewport NONE = new(0, 0, 1, 1, false);

    /// <summary>ImGui's mouse position in the OSD's units. ImGui's "no mouse" (-FLT_MAX, the
    ///     mouse off the window) and other non-finite values pass through unscaled: scaled by
    ///     720/707 it overflowed to -inf, which no JSON answer can carry (fix1, live).</summary>
    public (float x, float y) mouse(float mx, float my) => (scale(mx, mouse_sx), scale(my, mouse_sy));

    private static float scale(float v, float k) {
        float r = v * k;
        return float.IsFinite(r) ? r : v;
    }
}

public static class OsdViewports {
    /// <summary>gfx_info's osd object: {w, h} the OSD's visible area in ImGui units, units {w, h}
    ///     the frame ImGui draws in (the backbuffer), display {w, h} ImGui's DisplaySize (the client
    ///     rect), client {w, h}, visible {w, h} (the client px on the monitor), mouse_scale {x, y},
    ///     clipped (the visible area is smaller than the display or the backbuffer: off screen, or
    ///     the backbuffer taller or wider than ImGui's display), x/y the first unit on screen.
    ///     0 = not measured.</summary>
    public static System.Text.Json.Nodes.JsonObject to_json(in OsdViewportInput m, in OsdViewport v) {
        static System.Text.Json.Nodes.JsonObject wh(float w, float h) => new() { ["w"] = w, ["h"] = h };
        return new() {
            ["w"] = v.w, ["h"] = v.h, ["x"] = v.x, ["y"] = v.y,
            ["units"] = wh(v.units_w, v.units_h),
            ["display"] = wh(m.display_w, m.display_h),
            ["backbuffer"] = wh(m.back_w, m.back_h),
            ["client"] = wh(m.client_w, m.client_h),
            ["visible"] = new System.Text.Json.Nodes.JsonObject {
                ["x"] = m.visible_x, ["y"] = m.visible_y, ["w"] = m.visible_w, ["h"] = m.visible_h,
            },
            ["mouse_scale"] = new System.Text.Json.Nodes.JsonObject {
                ["x"] = MathF.Round(v.mouse_sx, 4), ["y"] = MathF.Round(v.mouse_sy, 4),
            },
            ["clipped"] = v.clipped,
        };
    }

    /// <summary>The visible OSD area for one frame's measures (see the file header).</summary>
    public static OsdViewport of(in OsdViewportInput m) {
        // fix1 L2: no size for ImGui's units on an axis (no display, no backbuffer): the drawers' skip
        if (!ok(units(m.display_w, m.back_w)) || !ok(units(m.display_h, m.back_h))) { return OsdViewport.NONE; }
        (float w, float sx, float x, bool cw) = axis(m.display_w, m.back_w, m.client_w, m.visible_w, m.visible_x);
        (float h, float sy, float y, bool ch) = axis(m.display_h, m.back_h, m.client_h, m.visible_h, m.visible_y);
        return new OsdViewport(w, h, sx, sy, cw || ch, units(m.display_w, m.back_w), units(m.display_h, m.back_h), x, y);
    }

    /// <summary>Just ImGui's display size (no measures: tests, or before the first read).</summary>
    public static OsdViewport of_display(float display_w, float display_h) =>
        of(new OsdViewportInput(display_w, display_h, 0, 0, 0, 0, 0, 0));

    private static bool ok(float v) => v > 0 && float.IsFinite(v);

    private static float units(float display, float back) => ok(back) ? back : ok(display) ? display : 0;

    private static (float extent, float mouse_scale, float start, bool clipped) axis(float display, float back, float client,
                                                                                  float visible, float visible_start) {
        // the units ImGui draws in: the backbuffer when known, else the display size (of() checked one is)
        float units = ok(back) ? back : display;
        // ImGui units per client px (DXVK stretches the backbuffer onto the client)
        float k = ok(back) && ok(client) ? back / client : 1;
        float extent = units;
        if (ok(visible) && ok(client) && visible < client) {
            extent = MathF.Min(extent, MathF.Floor(visible * k));
        }
        // fix1 M1: never past ImGui's display size: the DX11 backend's viewport is DisplaySize rows
        if (ok(display)) { extent = MathF.Min(extent, display); }
        float start = ok(visible_start) && ok(client) ? MathF.Min(MathF.Ceiling(visible_start * k), extent) : 0;
        bool clipped = start > 0 || ok(display) && extent < display - 0.5f || ok(back) && extent < back - 0.5f;
        return (extent, k, start, clipped);
    }
}

public static class OsdVisible {
    /// <summary>The part of a client area (its top-left at screen (<paramref name="x"/>,
    ///     <paramref name="y"/>), size <paramref name="w"/> x <paramref name="h"/>) that is on the
    ///     screen rect (fix1 L1: the virtual screen, the union of every monitor, so a window across
    ///     two monitors is not cut by one of them), in the client's own px: (vx, vy) the first
    ///     column/row on screen, (vw, vh) the column/row after the last one on screen (vx = vw when
    ///     none is). Live, instance 27: client 1280x707 at (0, 28) on a 1280x720 screen -> (0, 0,
    ///     1280, 692).</summary>
    public static (float vx, float vy, float vw, float vh) client_on_screen(float x, float y, float w, float h,
                                                                           float scr_l, float scr_t, float scr_r, float scr_b) {
        if (!(w > 0) || !(h > 0) || !(scr_r > scr_l) || !(scr_b > scr_t)) { return (0, 0, 0, 0); }
        float vw = Math.Clamp(scr_r - x, 0, w), vh = Math.Clamp(scr_b - y, 0, h);
        float vx = Math.Clamp(scr_l - x, 0, vw), vy = Math.Clamp(scr_t - y, 0, vh);
        if (vw <= 0) { vx = vw = 0; }
        if (vh <= 0) { vy = vh = 0; }
        return (vx, vy, vw, vh);
    }
}
