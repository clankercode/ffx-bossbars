// Visible-area measurement for the OSD (OsdViewport.Pure.cs has the why and the maths). Shared by xertrov.bossbars
// and ff33.control (OsdArea delegates here). Render thread: asks for the swapchain from BarGame.d3d() (no reflection)
// and the game window's HWND (DXGI_SWAP_CHAIN_DESC.OutputWindow, with EnumWindows / FindWindow fallback).
//
// Refreshed every REFRESH_MS (each is a few Win32/COM calls; the window moves or resizes rarely):
//   - backbuffer: IDXGISwapChain::GetDesc (vtable 12) on the game's swapchain (safe on the render thread between
//     Presents, inside h_present's module loop).
//   - client: GetClientRect on the game's window.
//   - visible: the client rect's on-screen part (ClientToScreen + virtual screen metrics: the union of all monitors).
// Any failure leaves that measure at 0 and OsdViewports.of falls back to DisplaySize.

using System.Numerics;
using System.Runtime.InteropServices;
using Hexa.NET.ImGui;

namespace Xertrov.BossBars;

public static unsafe class BarViewport {
    public const long REFRESH_MS = 250;
    private const string WINDOW_CLASS = "PhyreFrameworkClass";

    private static long _next_ms;
    private static OsdViewportInput _measured;
    private static OsdViewport _view = OsdViewport.NONE;
    private static nint _hwnd;
    private static long _hwnd_next_ms;

    /// <summary>The last frame's viewport (any thread; torn reads are harmless: floats).</summary>
    public static OsdViewport last => _view;

    /// <summary>The last measures (glass track capture and ff33's gfx_info osd object).</summary>
    public static OsdViewportInput measured => _measured;

    /// <summary>This frame's viewport. Render thread only (reads ImGui's IO).</summary>
    public static OsdViewport now() {
        Vector2 d = ImGui.GetIO().DisplaySize;
        long t = Environment.TickCount64;
        OsdViewportInput m = _measured;
        if (t >= _next_ms) {
            _next_ms = t + REFRESH_MS;
            m = measure(d.X, d.Y, t);
        }
        else {
            m = m with { display_w = d.X, display_h = d.Y };
        }
        _measured = m;
        OsdViewport v = OsdViewports.of(m);
        _view = v;
        return v;
    }

    /// <summary>The visible size as a Vector2, the drop-in for DisplaySize.</summary>
    public static Vector2 size() {
        OsdViewport v = now();
        return new Vector2(v.w, v.h);
    }

    private static OsdViewportInput measure(float dw, float dh, long t) {
        float bw = 0, bh = 0, cw = 0, ch = 0, vx = 0, vy = 0, vw = 0, vh = 0;
        try {
            nint sc = BarGame.d3d().swapchain;
            if (sc != 0) {
                DXGI_SWAP_CHAIN_DESC desc;
                var get_desc = (delegate* unmanaged[Stdcall]<nint, DXGI_SWAP_CHAIN_DESC*, int>)(*(nint**)sc)[12];
                if (get_desc(sc, &desc) >= 0) {
                    bw = desc.Width;
                    bh = desc.Height;
                    if (desc.OutputWindow != 0) { _hwnd = desc.OutputWindow; }
                }
            }
        }
        catch (Exception) { bw = bh = 0; }
        try {
            nint hwnd = _hwnd;
            if (hwnd == 0 && t >= _hwnd_next_ms) {
                _hwnd_next_ms = t + 5000;
                hwnd = _hwnd = game_window();
            }
            if (hwnd != 0 && GetClientRect(hwnd, out RECT rc) && rc.right > 0 && rc.bottom > 0) {
                cw = rc.right;
                ch = rc.bottom;
                POINT o = default;
                int sl = GetSystemMetrics(SM_XVIRTUALSCREEN), st = GetSystemMetrics(SM_YVIRTUALSCREEN);
                int sw = GetSystemMetrics(SM_CXVIRTUALSCREEN), sh = GetSystemMetrics(SM_CYVIRTUALSCREEN);
                if (ClientToScreen(hwnd, ref o) && sw > 0 && sh > 0) {
                    (vx, vy, vw, vh) = OsdVisible.client_on_screen(o.x, o.y, cw, ch, sl, st, sl + sw, st + sh);
                }
            }
        }
        catch (Exception) { cw = ch = vx = vy = vw = vh = 0; }
        return new OsdViewportInput(dw, dh, bw, bh, cw, ch, vw, vh, vx, vy);
    }

    /// <summary>The game's main window: the process's largest visible top-level window, else the PhyreFrameworkClass
    ///     window, else 0. Used as a fallback when DXGI_SWAP_CHAIN_DESC.OutputWindow is not yet known, and by ff33's
    ///     ShotWindow.</summary>
    public static nint game_window() {
        uint us = (uint)Environment.ProcessId;
        nint best = 0;
        int best_area = 0;
        EnumWindows((hwnd, _) => {
            if (GetWindowThreadProcessId(hwnd, out uint pid) == 0 || pid != us) { return true; }
            if (!IsWindowVisible(hwnd)) { return true; }
            if (!GetClientRect(hwnd, out RECT rc) || rc.right <= 0 || rc.bottom <= 0) { return true; }
            int area = checked(rc.right * rc.bottom);
            if (area > best_area) { best_area = area; best = hwnd; }
            return true;
        }, nint.Zero);
        return best != 0 ? best : FindWindow(WINDOW_CLASS, null);
    }

    // DXGI_SWAP_CHAIN_DESC (dxgi.h), x86 layout: DXGI_MODE_DESC (Width, Height, RefreshRate{Num, Den},
    // Format, ScanlineOrdering, Scaling), DXGI_SAMPLE_DESC{Count, Quality}, BufferUsage, BufferCount,
    // OutputWindow, Windowed, SwapEffect, Flags
    [StructLayout(LayoutKind.Sequential)]
    private struct DXGI_SWAP_CHAIN_DESC {
        public uint Width, Height, RefreshNum, RefreshDen, Format, ScanlineOrdering, Scaling;
        public uint SampleCount, SampleQuality, BufferUsage, BufferCount;
        public nint OutputWindow;
        public int Windowed;
        public uint SwapEffect, Flags;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, nint lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint hwnd, ref POINT p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindow(string? cls, string? title);
    private const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
}
