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

    /// <summary>FFX's battle help bar (InputDisplayZones.BATTLE_HELP_BAR), fractions of the display.</summary>
    public static readonly BarZone BATTLE_HELP_BAR = new(0.07f, 0.08f, 0.92f, BATTLE_HELP_BAR_Y1);
    /// <summary>The battle command menu with its sub-windows (InputDisplayZones.BATTLE_COMMAND_MENU).</summary>
    public static readonly BarZone BATTLE_COMMAND_MENU = new(0.03f, 0.74f, 0.52f, 0.96f);
    /// <summary>The Overdrive / Trigger tabs above the command menu (InputDisplayZones.BATTLE_OVERDRIVE_TAB).</summary>
    public static readonly BarZone BATTLE_OVERDRIVE_TAB = new(141f / 1920f, 742f / 1080f, 506f / 1920f, 807f / 1080f);
}

/// <summary>A screen area as fractions of the display (0..1 on both axes).</summary>
public readonly record struct BarZone(float x0, float y0, float x1, float y1) {
    public ChatRect at(float w, float h) => new(x0 * w, y0 * h, x1 * w, y1 * h);
}

/// <summary>Alpha of text at <paramref name="x"/> clipped at <paramref name="clip_x"/>: 1 up to <paramref name="soft"/> px
///     before the edge, then linear down to 0 at it (ff33's OsdChipClip).</summary>
public static class BarClip {
    public static float alpha(float x, float clip_x, float soft) {
        if (x >= clip_x) { return 0; }
        if (!(soft > 0) || x <= clip_x - soft) { return 1; }
        return (clip_x - x) / soft;
    }
}
