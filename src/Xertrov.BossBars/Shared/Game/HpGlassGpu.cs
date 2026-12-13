// Lane bossbar3: the game side of the boss bar's glass track (HpGlass.Pure.cs has the why and the numbers). Render
// thread only: draw_herald calls capture() while the backbuffer still holds the finished game frame (render_imgui runs
// inside Fahrenheit's Present hook, before ImGui.Render; alpha12 src/runtime/imgui.cs h_present), so the copy and the
// mip build are queued on the immediate context ahead of ImGui's own draws.
//
// D3D11 through raw vtables (no TerraFX reference in this mod; indices from mingw-w64 d3d11.h/dxgi.h, verified
// 2026-11-30): device CreateTexture2D 5, CreateShaderResourceView 7, CreateBlendState 20, CreateQuery 24; context
// Begin 27, End 28, GetData 29, OMSetBlendState 35, CopySubresourceRegion 46, GenerateMips 54; swapchain GetBuffer 9;
// texture GetDesc 10; IUnknown Release 2. The device, context and swapchain come from the host (IBarRenderHost.d3d:
// xertrov.bossbars reads the game's own renderer object, g_RenderInterface; ff33.control passes what it already holds).
//
// Resources: one texture (backbuffer format, MIP_LEVELS mips, RENDER_TARGET | SHADER_RESOURCE, GENERATE_MIPS), an SRV
// over all mips (GenerateMips) and one per drawn level (ImGui samples that level alone), one blend state (src *
// blend factor + dst * (1 - factor): the backbuffer's alpha is not colour, so ImGui's alpha blend cannot be used).
// Recreated only when the region outgrows the texture or the backbuffer format changes. The backbuffer is fetched and
// released every frame: holding it would make the game's ResizeBuffers fail.
//
// Cost: GPU timestamps around the copy + mips (non-blocking reads, a ring of 4), CPU ticks around capture(); averaged
// and logged every 10 s while the glass draws, ONLY with FF33_HPBAR_GLASS_COST=1 (the lane's measurement; off by
// default, so no install logs it). A failed try (no device, GetBuffer, MSAA) logs each new reason once and backs off.

namespace Xertrov.BossBars;

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hexa.NET.ImGui;

internal static unsafe class HpGlassGpu {
    private static nint _dev, _ctx, _sc;
    private static bool _bound_tried, _broken;
    private static nint _tex, _srv_all, _blend;
    private static readonly nint[] _srv_lvl = new nint[HpGlass.MIP_LEVELS];
    private static int _tw, _th;
    private static uint _fmt;
    private static HpGlassRegion _region, _last_region;
    private static long _frame = -1;
    private static readonly float[] _factors = new float[HpGlass.TAPS];
    private static Action<string>? _log;

    /// <summary>Why the blur is off ("" while it works); the bar then draws the unblurred fallback.</summary>
    public static string off_reason { get; private set; } = "";

    public static HpGlassRegion region => _region;
    public static (int w, int h) size => (_tw, _th);

    public static void set_logger(Action<string> log) => _log = log;

    /// <summary>The host's D3D11 device, immediate context and swap chain (IBarRenderHost.d3d); asked until all three are set.</summary>
    public static Func<(nint device, nint context, nint swapchain)>? pointers;

    /// <summary>Copies the backbuffer under <paramref name="want"/> and rebuilds its mips, once per frame (a second
    ///     call in the same frame reuses the first copy). False: no blur this frame (off_reason says why).</summary>
    public static bool capture(HpGlassRegion want, long frame) {
        if (frame == _frame) { return !_region.empty; }
        _frame = frame;
        _region = default;
        if (_broken || want.empty) { return false; }
        if (Environment.TickCount64 < _retry_at) { return false; }   // backing off after a failure
        if (!bind()) { return fail(off_reason); }
        long t0 = Stopwatch.GetTimestamp();
        nint bb = 0;
        try {
            Guid iid = IID_ID3D11Texture2D;
            if (((delegate* unmanaged[Stdcall]<nint, uint, Guid*, nint*, int>)vt(_sc)[9])(_sc, 0, &iid, &bb) < 0 || bb == 0) {
                return fail("GetBuffer failed");
            }
            TEX2D_DESC bd;
            ((delegate* unmanaged[Stdcall]<nint, TEX2D_DESC*, void>)vt(bb)[10])(bb, &bd);
            if (bd.SampleCount != 1) { return fail($"multisampled backbuffer ({bd.SampleCount}x)"); }
            HpGlassRegion r = want with {
                w = Math.Min(want.w, (int)bd.Width - want.x), h = Math.Min(want.h, (int)bd.Height - want.y),
            };
            if (r.empty) { return false; }
            if (!ensure(bd.Format, r.w, r.h)) { return false; }
            timing_begin();
            BOX box = new() { left = (uint)r.x, top = (uint)r.y, front = 0, right = (uint)(r.x + r.w), bottom = (uint)(r.y + r.h), back = 1 };
            ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, nint, uint, BOX*, void>)vt(_ctx)[46])(
                _ctx, _tex, 0, 0, 0, 0, bb, 0, &box);
            ((delegate* unmanaged[Stdcall]<nint, nint, void>)vt(_ctx)[54])(_ctx, _srv_all);
            timing_end();
            _region = r;
            _last_region = r;
            off_reason = "";
            _fails = 0;
            _retry_at = 0;
            _logged_reason = "";
            return true;
        }
        catch (Exception e) {
            _broken = true;
            off_reason = $"failed: {e.Message}";
            _log?.Invoke($"HP bar glass: blur off ({e.Message}); the track draws unblurred");
            return false;
        }
        finally {
            if (bb != 0) { release(bb); }
            _cpu_ticks += Stopwatch.GetTimestamp() - t0;
            _cpu_n++;
        }
    }

    // a failed try (no device yet, GetBuffer failing, an MSAA backbuffer) is not repeated every frame: wait 1 s, 2 s, 4 s
    // ... up to 30 s (a resize or device change is picked up by the next try); each new reason is logged once
    private static int _fails;
    private static long _retry_at;
    private static string _logged_reason = "";

    private static bool fail(string reason) {
        string prev = _logged_reason;
        off_reason = reason;
        if (HpGlass.should_log_off(prev, reason)) {
            _log?.Invoke($"HP bar glass: blur off ({reason}); the track draws unblurred");
        }
        _logged_reason = reason;
        _retry_at = Environment.TickCount64 + HpGlass.retry_delay_ms(++_fails);
        return false;
    }

    /// <summary>The SRV of mip <paramref name="lvl"/> as ImGui's texture (0 when not built).</summary>
    public static ImTextureRef texture(int lvl) => new(null, new ImTextureID((void*)_srv_lvl[Math.Clamp(lvl, 0, HpGlass.MIP_LEVELS - 1)]));

    public static bool has_level(int lvl) => lvl >= 0 && lvl < HpGlass.MIP_LEVELS && _srv_lvl[lvl] != 0;

    /// <summary>Queues the blend factor of tap <paramref name="k"/> (set by the callback when ImGui reaches it).</summary>
    public static void tap_callback(ImDrawListPtr dl, int k, float factor) {
        _factors[k] = factor;
        dl.AddCallback((delegate*<ImDrawList*, ImDrawCmd*, void>)(delegate* unmanaged[Cdecl]<ImDrawList*, ImDrawCmd*, void>)&on_tap,
                       (void*)(nint)k);
    }

    /// <summary>Queues the restore of the blend state the backend had before the first tap (saved by that tap's
    ///     callback): ImGui's DX11 backend sets its blend state once per RenderDrawData, so the draws after the glass
    ///     must get it back.</summary>
    public static void restore_callback(ImDrawListPtr dl) =>
        dl.AddCallback((delegate*<ImDrawList*, ImDrawCmd*, void>)(delegate* unmanaged[Cdecl]<ImDrawList*, ImDrawCmd*, void>)&on_restore,
                       null);

    // the backend's blend state while the taps draw (OMGetBlendState adds a reference; on_restore releases it)
    private static nint _saved_bs;
    private static float _saved_f0, _saved_f1, _saved_f2, _saved_f3;
    private static uint _saved_mask;
    private static bool _saved;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void on_tap(ImDrawList* list, ImDrawCmd* cmd) {
        if (_ctx == 0 || _blend == 0) { return; }
        int k = (int)(nint)cmd->UserCallbackData;
        if (!_saved) {
            nint bs = 0;
            float* f4 = stackalloc float[4];
            uint mask = 0;
            ((delegate* unmanaged[Stdcall]<nint, nint*, float*, uint*, void>)vt(_ctx)[91])(_ctx, &bs, f4, &mask);
            _saved_bs = bs;
            _saved_f0 = f4[0]; _saved_f1 = f4[1]; _saved_f2 = f4[2]; _saved_f3 = f4[3];
            _saved_mask = mask;
            _saved = true;
        }
        float f = k >= 0 && k < _factors.Length ? _factors[k] : 0;
        float* bf = stackalloc float[4] { f, f, f, f };
        ((delegate* unmanaged[Stdcall]<nint, nint, float*, uint, void>)vt(_ctx)[35])(_ctx, _blend, bf, 0xFFFFFFFF);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void on_restore(ImDrawList* list, ImDrawCmd* cmd) {
        if (_ctx == 0 || !_saved) { return; }
        float* bf = stackalloc float[4] { _saved_f0, _saved_f1, _saved_f2, _saved_f3 };
        ((delegate* unmanaged[Stdcall]<nint, nint, float*, uint, void>)vt(_ctx)[35])(_ctx, _saved_bs, bf, _saved_mask);
        if (_saved_bs != 0) { release(_saved_bs); }
        _saved_bs = 0;
        _saved = false;
    }

    // ---- setup ----
    private static bool bind() {
        if (_dev != 0 && _ctx != 0 && _sc != 0) { return true; }
        if (_bound_tried) { return false; }
        if (pointers?.Invoke() is { } p) { (_dev, _ctx, _sc) = p; }
        if (_dev == 0 || _ctx == 0 || _sc == 0) {
            off_reason = "no D3D11 device yet";
            return false;   // not bound yet: try again next frame
        }
        _bound_tried = true;
        BLEND_DESC d = default;
        d.rt0.BlendEnable = 1;
        d.rt0.SrcBlend = 14;        // D3D11_BLEND_BLEND_FACTOR
        d.rt0.DestBlend = 15;       // D3D11_BLEND_INV_BLEND_FACTOR
        d.rt0.BlendOp = 1;          // D3D11_BLEND_OP_ADD
        d.rt0.SrcBlendAlpha = 1;    // ZERO: keep the backbuffer's alpha as it was
        d.rt0.DestBlendAlpha = 2;   // ONE
        d.rt0.BlendOpAlpha = 1;
        d.rt0.RenderTargetWriteMask = 0x0F;
        nint bs = 0;
        if (((delegate* unmanaged[Stdcall]<nint, BLEND_DESC*, nint*, int>)vt(_dev)[20])(_dev, &d, &bs) < 0 || bs == 0) {
            _broken = true;
            off_reason = "CreateBlendState failed";
            return false;
        }
        _blend = bs;
        if (_cost_on) { make_queries(); }   // the timestamp queries exist only while the cost log is enabled
        return true;
    }

    private static bool ensure(uint fmt, int rw, int rh) {
        if (_tex != 0 && fmt == _fmt && HpGlass.fits(_tw, _th, rw, rh)) { return true; }
        free_texture();
        (int tw, int th) = HpGlass.texture_size(rw, rh);
        TEX2D_DESC td = new() {
            Width = (uint)tw, Height = (uint)th, MipLevels = HpGlass.MIP_LEVELS, ArraySize = 1, Format = fmt,
            SampleCount = 1, SampleQuality = 0, Usage = 0, BindFlags = 0x8 | 0x20, CPUAccessFlags = 0, MiscFlags = 0x1,
        };
        nint tex = 0;
        if (((delegate* unmanaged[Stdcall]<nint, TEX2D_DESC*, void*, nint*, int>)vt(_dev)[5])(_dev, &td, null, &tex) < 0 || tex == 0) {
            _broken = true;
            off_reason = $"CreateTexture2D failed (format {fmt})";
            _log?.Invoke($"HP bar glass: {off_reason}; the track draws unblurred");
            return false;
        }
        _tex = tex;
        _srv_all = srv(fmt, 0, unchecked((uint)-1));
        for (int l = HpGlass.MIN_LEVEL; l < HpGlass.MIP_LEVELS; l++) { _srv_lvl[l] = srv(fmt, (uint)l, 1); }
        if (_srv_all == 0 || _srv_lvl[HpGlass.MIN_LEVEL] == 0) {
            free_texture();
            _broken = true;
            off_reason = $"CreateShaderResourceView failed (format {fmt})";
            _log?.Invoke($"HP bar glass: {off_reason}; the track draws unblurred");
            return false;
        }
        _tw = tw; _th = th; _fmt = fmt;
        _log?.Invoke($"HP bar glass: scratch texture {tw}x{th}, format {fmt}, {HpGlass.MIP_LEVELS} mips");
        return true;
    }

    private static nint srv(uint fmt, uint most_detailed, uint levels) {
        SRV_DESC d = new() { Format = fmt, ViewDimension = 4, MostDetailedMip = most_detailed, MipLevels = levels };
        nint v = 0;
        return ((delegate* unmanaged[Stdcall]<nint, nint, SRV_DESC*, nint*, int>)vt(_dev)[7])(_dev, _tex, &d, &v) < 0 ? 0 : v;
    }

    private static void free_texture() {
        for (int l = 0; l < _srv_lvl.Length; l++) { if (_srv_lvl[l] != 0) { release(_srv_lvl[l]); _srv_lvl[l] = 0; } }
        if (_srv_all != 0) { release(_srv_all); _srv_all = 0; }
        if (_tex != 0) { release(_tex); _tex = 0; }
        _tw = _th = 0;
    }

    // ---- timing (GPU timestamps, non-blocking) ----
    private const int RING = 4;
    private static readonly nint[] _q_dis = new nint[RING], _q_t0 = new nint[RING], _q_t1 = new nint[RING];
    private static readonly bool[] _q_live = new bool[RING];
    private static int _q_i;
    private static double _gpu_ms_sum;
    private static int _gpu_n;
    private static long _cpu_ticks, _cpu_n, _next_log_ms;

    private static void make_queries() {
        for (int i = 0; i < RING; i++) {
            _q_dis[i] = query(3);   // D3D11_QUERY_TIMESTAMP_DISJOINT
            _q_t0[i] = query(2);    // D3D11_QUERY_TIMESTAMP
            _q_t1[i] = query(2);
        }
    }

    private static nint query(uint kind) {
        uint* d = stackalloc uint[2] { kind, 0 };
        nint q = 0;
        return ((delegate* unmanaged[Stdcall]<nint, uint*, nint*, int>)vt(_dev)[24])(_dev, d, &q) < 0 ? 0 : q;
    }

    // the cost log is opt-in (FF33_HPBAR_GLASS_COST=1): the lane's measuring tool, silent on every other install
    private static readonly bool _cost_on = HpGlass.cost_log(Environment.GetEnvironmentVariable(HpGlass.ENV_COST));

    private static void timing_begin() {
        if (!_cost_on) { return; }
        collect();
        int i = _q_i;
        if (_q_dis[i] == 0 || _q_t0[i] == 0 || _q_t1[i] == 0 || _q_live[i]) { return; }
        ((delegate* unmanaged[Stdcall]<nint, nint, void>)vt(_ctx)[27])(_ctx, _q_dis[i]);
        ((delegate* unmanaged[Stdcall]<nint, nint, void>)vt(_ctx)[28])(_ctx, _q_t0[i]);
    }

    private static void timing_end() {
        if (!_cost_on) { return; }
        int i = _q_i;
        if (_q_dis[i] == 0 || _q_t0[i] == 0 || _q_t1[i] == 0 || _q_live[i]) { return; }
        ((delegate* unmanaged[Stdcall]<nint, nint, void>)vt(_ctx)[28])(_ctx, _q_t1[i]);
        ((delegate* unmanaged[Stdcall]<nint, nint, void>)vt(_ctx)[28])(_ctx, _q_dis[i]);
        _q_live[i] = true;
        _q_i = (i + 1) % RING;
    }

    private static void collect() {
        for (int i = 0; i < RING; i++) {
            if (!_q_live[i]) { continue; }
            DISJOINT dj;
            ulong a, b;
            var get = (delegate* unmanaged[Stdcall]<nint, nint, void*, uint, uint, int>)vt(_ctx)[29];
            if (get(_ctx, _q_dis[i], &dj, (uint)sizeof(DISJOINT), 1) != 0) { continue; }   // S_FALSE: not ready
            _q_live[i] = false;
            if (get(_ctx, _q_t0[i], &a, 8, 1) != 0 || get(_ctx, _q_t1[i], &b, 8, 1) != 0) { continue; }
            if (dj.Disjoint != 0 || dj.Frequency == 0 || b < a) { continue; }
            _gpu_ms_sum += (b - a) * 1000.0 / dj.Frequency;
            _gpu_n++;
        }
        long now = Environment.TickCount64;
        if (now < _next_log_ms) { return; }
        _next_log_ms = now + 10_000;
        if (_cpu_n > 0) {
            double cpu = _cpu_ticks * 1000.0 / Stopwatch.Frequency / _cpu_n;
            string gpu = _gpu_n > 0 ? $"{_gpu_ms_sum / _gpu_n:F3}" : "n/a";
            _log?.Invoke($"HP bar glass cost: GPU copy+mips {gpu} ms, CPU {cpu:F3} ms per frame (avg of {_cpu_n} frames), "
                         + $"region {_last_region.w}x{_last_region.h}, texture {_tw}x{_th}");
        }
        _gpu_ms_sum = 0; _gpu_n = 0; _cpu_ticks = 0; _cpu_n = 0;
    }

    // ---- COM helpers ----
    private static nint* vt(nint o) => *(nint**)o;

    private static void release(nint o) => ((delegate* unmanaged[Stdcall]<nint, uint>)vt(o)[2])(o);

    private static readonly Guid IID_ID3D11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    [StructLayout(LayoutKind.Sequential)]
    private struct TEX2D_DESC {
        public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CPUAccessFlags, MiscFlags;
    }

    // D3D11_SHADER_RESOURCE_VIEW_DESC: Format, ViewDimension, then a 16-byte union (TEXTURE2D uses its first 8)
    [StructLayout(LayoutKind.Sequential)]
    private struct SRV_DESC {
        public uint Format, ViewDimension, MostDetailedMip, MipLevels, pad0, pad1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BOX { public uint left, top, front, right, bottom, back; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RT_BLEND {
        public int BlendEnable, SrcBlend, DestBlend, BlendOp, SrcBlendAlpha, DestBlendAlpha, BlendOpAlpha;
        public byte RenderTargetWriteMask;
        private byte p0, p1, p2;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLEND_DESC {
        public int AlphaToCoverageEnable, IndependentBlendEnable;
        public RT_BLEND rt0, rt1, rt2, rt3, rt4, rt5, rt6, rt7;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISJOINT { public ulong Frequency; public int Disjoint; private int pad; }
}
