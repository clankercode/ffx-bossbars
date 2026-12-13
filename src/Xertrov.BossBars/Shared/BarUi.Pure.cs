// The few ff33 OSD layout constants the bars lay out with (ff33.control's McpOsd.Pure.cs OsdLayout, ChatOverlay.Pure.cs
// ChatLayout and InputDisplay.Pure.cs InputDisplayZones keep their own copies; ff33's BarUiPinTests pins them equal).

namespace Xertrov.BossBars;

public static class BarUi {
    /// <summary>The OSD's scale at a display height: 1 at 1080 px, never below 0.35 (OsdLayout.scale).</summary>
    public static float scale(float display_h) => display_h > 0 ? Math.Max(0.35f, display_h / 1080f) : 1f;

    /// <summary>The OSD's left/right margin in design units (OsdLayout.MARGIN_X).</summary>
    public const float MARGIN_X = 24;

    /// <summary>The bottom of FFX's battle help bar as a fraction of the display height (InputDisplayZones.BATTLE_HELP_BAR.y1).</summary>
    public const float BATTLE_HELP_BAR_Y1 = 0.15f;

    /// <summary>ImGui font size per CSS px (ChatLayout.FONT_EM, live 2026-11-23).</summary>
    public const float FONT_EM = 1.362f;

    /// <summary>A box eased toward its target: exponential ease-out that closes 99% of the gap in 250 ms (ff33's run
    ///     clock motion uses the same step).</summary>
    public static ChatRect advance(ChatRect current, ChatRect target, double dt_ms) {
        float remaining = (float)Math.Exp(-Math.Max(0, dt_ms) * Math.Log(100) / 250);
        static float axis(float from, float to, float k) => to + (from - to) * k;
        return new ChatRect(axis(current.x0, target.x0, remaining), axis(current.y0, target.y0, remaining),
                            axis(current.x1, target.x1, remaining), axis(current.y1, target.y1, remaining));
    }
}
