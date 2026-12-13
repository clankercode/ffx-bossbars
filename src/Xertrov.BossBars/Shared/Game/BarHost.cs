// The seam between the shared bars (BarRenderer, BarFeed) and the mod that hosts them: xertrov.bossbars' own module
// (BossBarsModule.cs) or ff33.control (its McpOsdModule draws, its ControlModule feeds). Only these interfaces cross
// it, so the shared code names no type of either host. ff33's extras (the boss music cues, the global screenshot
// alpha, its viewport measure) come in through them; the standalone passes plain defaults.

using System.Numerics;
using Hexa.NET.ImGui;

namespace Xertrov.BossBars;

/// <summary>The boss music cues a host may play (ff33's BossSfxModule). Render thread, from the bar's own events.</summary>
public interface IBarSfx {
    /// <summary>A new battle or boss: nothing left over plays.</summary>
    void reset();
    /// <summary>The primary changed form (<paramref name="final"/>: its last one).</summary>
    void transition(double now, bool final, int monster_id);
    /// <summary>A form climb cut short (a KO): drop the surge.</summary>
    void cut();
    /// <summary>Plays the cues due at <paramref name="now"/>.</summary>
    void tick(double now);
    /// <summary>A boss defeat or a helper kill in <paramref name="bars"/> (the kill floats' seqs).</summary>
    void kills(HpBarsData? bars, double now);
}

/// <summary>What the renderer asks its host each frame. Render thread.</summary>
public interface IBarRenderHost {
    /// <summary>The render clock in ms (the same clock the host passes to the draw calls).</summary>
    double now_ms { get; }
    /// <summary>The OSD alpha this frame (1: normal; ff33 fades it for agent screenshots).</summary>
    float alpha { get; }
    /// <summary>The native-draw view of that alpha (any thread): is a screenshot hold on, and the alpha.</summary>
    (bool holding, float alpha) alpha_snapshot();
    /// <summary>The last measured frame sizes (display, backbuffer) for the glass track's capture.</summary>
    OsdViewportInput viewport { get; }
    /// <summary>The music cues, or null (the standalone has none).</summary>
    IBarSfx? sfx { get; }
    /// <summary>The D3D11 device, immediate context and swap chain (0 while not known yet).</summary>
    (nint device, nint context, nint swapchain) d3d();
}

/// <summary>What the feed asks its host. Game thread unless said otherwise.</summary>
public interface IBarFeedHost {
    /// <summary>The renderer that draws these bars, or null while it is not up (any thread).</summary>
    BarRenderer? renderer { get; }
    /// <summary>Fahrenheit's save/load screen is open (any thread).</summary>
    bool save_menu_open { get; }
    /// <summary>The feed clock in ms (the clock of the times passed to threat_step / on_party_damage).</summary>
    double now_ms { get; }
    /// <summary>Hands the battle edges seen since the last call to the feed (battle_start / battle_end / drop), in order.</summary>
    void drain_edges(BarFeed feed);
    /// <summary>Hands the actions, turns and party damage seen since the last call to the feed (threat_step /
    ///     on_party_damage), in order. Called only while a bar is open.</summary>
    void drain_threat(BarFeed feed);
}

/// <summary>The one OSD scale and the drawing helpers the bars share with ff33's other OSD pieces.</summary>
public static unsafe class BarDraw {
    /// <summary>0xRRGGBB plus an alpha to ImGui's ABGR.</summary>
    public static uint col(uint rgb, float alpha) {
        uint a = (uint)Math.Clamp((int)MathF.Round(alpha * 255f), 0, 255);
        return (a << 24) | ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF);
    }

    public static float width(ImFontPtr font, float size, ReadOnlySpan<byte> t) {
        if (t.Length == 0) { return 0; }
        fixed (byte* p = t) { return font.CalcTextSizeA(size, float.MaxValue, 0f, p, p + t.Length).X; }
    }

    public static void text(ImDrawListPtr dl, ImFontPtr font, float size, float x, float y, uint c, ReadOnlySpan<byte> t) {
        if (t.Length == 0) { return; }
        fixed (byte* p = t) { dl.AddText(font, size, new Vector2(MathF.Round(x), MathF.Round(y)), c, p, p + t.Length); }
    }

    public static float ascent(ImFontPtr font, float size) => ImGui.GetFontBaked(font, size).Ascent;

    /// <summary>Fades vertices since <paramref name="first"/> to 0 over the last <paramref name="soft"/> px before
    ///     <paramref name="clip_x"/> (a soft edge instead of a hard cut through a glyph).</summary>
    public static void soften_right(ImDrawListPtr dl, int first, float clip_x, float soft) {
        var v = dl.VtxBuffer;
        for (int i = first; i < v.Size; i++) {
            ref ImDrawVert x = ref v.Data[i];
            float f = BarClip.alpha(x.Pos.X, clip_x, soft);
            if (f >= 1) { continue; }
            uint a = (uint)MathF.Round((x.Col >> 24) * f);
            x.Col = (x.Col & 0x00FFFFFF) | (a << 24);
        }
    }

    /// <summary>Multiplies the alpha of every vertex added since <paramref name="first"/> by <paramref name="a"/>.</summary>
    public static void fade(ImDrawListPtr dl, int first, float a) {
        if (a >= 1f) { return; }
        var v = dl.VtxBuffer;
        for (int i = Math.Max(0, first); i < v.Size; i++) {
            uint c = v.Data[i].Col;
            uint al = (uint)Math.Clamp((int)MathF.Round((c >> 24) * a), 0, 255);
            v.Data[i].Col = (c & 0x00FFFFFF) | (al << 24);
        }
    }
}
