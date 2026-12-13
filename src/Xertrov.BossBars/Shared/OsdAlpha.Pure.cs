// Lane shotclean (Max 2026-12-01): ONE global alpha for every piece of UI ff33 draws (call strip, run clock + stats,
// boss panel, HP bars, damage/kill floats, battle-load pill, fps pill, compass, speed + Skip buttons and their toast,
// chat bubbles, input display). "when screenshot hides our UI, it should hide all of our UI" and "fade it all out/in
// please (so we have global control of alpha, essentially). fade and unfade time can be like 250ms."
//
// The value lives here (OsdAlpha: holds, a safety timeout, a 250 ms eased fade on the REAL clock, latched once per
// ImGui frame); OsdAlphaHost (OsdAlphaHost.cs, render thread) owns the shared instance and multiplies every draw
// path's new vertices by it. A screenshot is a hold: fade 1 -> 0, wait until a frame at 0 was presented, capture,
// release (fade 0 -> 1 runs after the screenshot answered). A hold that is never released ends by itself (hold_ms).
//
// The pieces fade in place: nothing re-lays out or steps aside while the alpha is below 1 (the input display stays an
// obstacle for the chat, the run pill keeps its slot), so the fade back shows exactly what was there before.

namespace Xertrov.BossBars;


public sealed class OsdAlpha {
    /// <summary>Fade out and fade in, each (Max: "like 250ms"); real milliseconds, not game-speed scaled.</summary>
    public const double FADE_MS = 250;
    /// <summary>A hold's default safety timeout and its cap.</summary>
    public const double DEFAULT_HOLD_MS = 5000, MAX_HOLD_MS = 15_000;
    /// <summary>At or below this the UI counts as gone (a frame drawn at it counts toward the capture wait).</summary>
    public const float ZERO = 0.002f;

    private readonly object _lock = new();
    private readonly Dictionary<long, double> _holds = new();   // token -> until (ms)
    private long _next = 1;
    private float _value = 1f;          // the alpha of the last frame
    private float _from = 1f;           // where the running ramp started
    private float _to = 1f;             // its target
    private double _ramp_start = double.NegativeInfinity;
    private int _zero_frames;

    /// <summary>The last latched frame's alpha (0..1).</summary>
    public float value { get { lock (_lock) { return _value; } } }

    /// <summary>Frames latched at alpha 0 since start (the capture waits for two more than when it asked).</summary>
    public int zero_frames { get { lock (_lock) { return _zero_frames; } } }

    /// <summary>A hold hides the UI until it is released or <paramref name="hold_ms"/> passes; returns its token. The
    ///     fade out starts at <paramref name="now_ms"/>.</summary>
    public long hold(double now_ms, double hold_ms) {
        lock (_lock) {
            prune(now_ms);
            long id = _next++;
            double ms = double.IsFinite(hold_ms) ? Math.Clamp(hold_ms, 0, MAX_HOLD_MS) : DEFAULT_HOLD_MS;
            if (ms <= 0) { return id; }   // a zero-length hold is over at once
            _holds[id] = now_ms + ms;
            retarget(0f, now_ms);
            return id;
        }
    }

    /// <summary>Ends one hold (false: unknown or already ended). The last one's end starts the fade back at
    ///     <paramref name="now_ms"/>.</summary>
    public bool release(long token, double now_ms) {
        lock (_lock) {
            prune(now_ms);
            if (!_holds.Remove(token)) { return false; }
            if (_holds.Count == 0) { retarget(1f, now_ms); }
            return true;
        }
    }

    public void release_all(double now_ms) {
        lock (_lock) {
            if (_holds.Count == 0) { return; }
            _holds.Clear();
            retarget(1f, now_ms);
        }
    }

    /// <summary>Atomically read current state, without advancing the Present counter.</summary>
    public (bool holding, float alpha) snapshot(double now_ms) {
        lock (_lock) {
            prune(now_ms);
            return (_holds.Count > 0, at(now_ms));
        }
    }

    /// <summary>Any live hold (the UI is fading out or gone).</summary>
    public bool holding(double now_ms) { lock (_lock) { prune(now_ms); return _holds.Count > 0; } }

    /// <summary>Held and fully faded: a capture now shows no ff33 UI.</summary>
    public bool hidden(double now_ms) { lock (_lock) { prune(now_ms); return _holds.Count > 0 && at(now_ms) <= ZERO; } }

    /// <summary>The alpha for a frame drawn at <paramref name="now_ms"/> (render thread, once per frame): eases toward
    ///     0 while any hold lives, toward 1 otherwise; a ramp that changes direction starts from where it is.</summary>
    public float frame(double now_ms) {
        lock (_lock) {
            prune(now_ms);
            _value = at(now_ms);
            if (_value <= ZERO) { _value = 0; _zero_frames++; }
            return _value;
        }
    }

    /// <summary>Starts a ramp toward <paramref name="target"/> at <paramref name="at_ms"/> from the value there.</summary>
    private void retarget(float target, double at_ms) {
        if (target == _to) { return; }
        _from = at(at_ms);
        _to = target;
        _ramp_start = at_ms;
    }

    private float at(double now_ms) {
        // the ramp covers only the distance left, so a reversal half-way takes half the time
        double span = Math.Abs(_to - _from) * FADE_MS;
        if (span <= 0) { return _to; }
        float t = (float)Math.Clamp((now_ms - _ramp_start) / span, 0, 1);
        return _from + (_to - _from) * ease(t);
    }

    /// <summary>Drops expired holds; when the last one expires the fade back starts at ITS end time (a frame
    ///     that comes late still sees the fade where it would be).</summary>
    private void prune(double now_ms) {
        if (_holds.Count == 0) { return; }
        List<long>? gone = null;
        double last_end = double.NegativeInfinity;
        foreach (KeyValuePair<long, double> kv in _holds) {
            if (now_ms >= kv.Value) { (gone ??= []).Add(kv.Key); last_end = Math.Max(last_end, kv.Value); }
        }
        if (gone == null) { return; }
        foreach (long k in gone) { _holds.Remove(k); }
        if (_holds.Count == 0) { retarget(1f, last_end); }
    }

    /// <summary>Smoothstep: no jump at either end of the fade.</summary>
    public static float ease(float t) {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}

/// <summary>The vertex side of the global alpha: ImGui packs colours as 0xAABBGGRR, so only the top byte changes.</summary>
public static class OsdAlphaDraw {
    public static uint scale(uint col, float a) {
        if (a >= 1f) { return col; }
        uint alpha = (uint)Math.Clamp((int)MathF.Round((col >> 24) * Math.Max(0, a)), 0, 255);
        return (col & 0x00FFFFFF) | (alpha << 24);
    }

    public static void scale(Span<uint> cols, float a) {
        if (a >= 1f) { return; }
        for (int i = 0; i < cols.Length; i++) { cols[i] = scale(cols[i], a); }
    }

    /// <summary>Worth drawing at all (above the zero threshold).</summary>
    public static bool drawn(float a) => a > OsdAlpha.ZERO * 2;
}
