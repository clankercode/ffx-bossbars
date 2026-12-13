// The bars' drawing half (render thread): the boss HP bar (BarRenderer.HpBars.cs), the fiend plates
// (BarRenderer.FiendBars.cs) and the native-OD hand-off (BarRenderer.NativeOd.cs). The host calls draw_hp_bars and
// draw_fiend_bars from its render_imgui with the feed, the obstacles and the display size; IBarRenderHost brings the
// clock, the OSD alpha, the measured viewport, any music cues and the D3D11 pointers for the glass track.

namespace Xertrov.BossBars;

public sealed unsafe partial class BarRenderer {
    private readonly IBarRenderHost _host;
    private readonly BarSettings? _settings;
    private readonly FhLogger _logger;

    /// <param name="fonts_dir">resources/fonts of the mod that ships the faces (null: ImGui's default font).</param>
    public BarRenderer(IBarRenderHost host, BarSettings? settings, FhLogger logger, string? fonts_dir) {
        _host = host;
        _settings = settings;
        _logger = logger;
        _fonts_dir = fonts_dir;
    }

    /// <summary>Lane epicbar: the bar keeps one width across the player's turn (the obstacles it last drew around).</summary>
    public (ChatRect? run, ChatRect? panel) held_obstacles(ChatRect? run_drawn, ChatRect? panel_drawn, bool help_up) =>
        _hp_held.update(run_drawn, panel_drawn, help_up);

    /// <summary>The native OD gauges this frame drew over (reset by the host at the start of render_imgui).</summary>
    public void begin_frame() => _native_od_drawn = 0;
}
