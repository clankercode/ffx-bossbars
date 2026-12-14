// Standalone timed-hide export (backed by OsdAlpha): lets other mods temporarily hide the boss bar, fiend plates and
// native Overdrive suppression (for clean screenshots, etc.). Every hold fades out and back in over OsdAlpha.FADE_MS
// (250 ms) and is clamped to 0..OsdAlpha.MAX_HOLD_MS (15 000 ms) so no call can hide the bars indefinitely (indefinite
// hiding stays the hpbars.enabled setting).

namespace Xertrov.BossBars;

public sealed class BarHide {
    private readonly OsdAlpha _alpha = new();
    private readonly Func<double> _clock;
    private float _frame_alpha = 1f;

    public BarHide(Func<double> clock) => _clock = clock;

    /// <summary>Hides the bars for <paramref name="ms"/> milliseconds (clamped to 0..15 000 ms; non-finite values fall
    ///     back to 5 000 ms). Returns a token to pass to <see cref="release"/>.</summary>
    public long hide(double ms) => _alpha.hold(_clock(), ms);

    /// <summary>Ends a live hold early. Returns true if <paramref name="token"/> matched an active hold.</summary>
    public bool release(long token) => _alpha.release(token, _clock());

    /// <summary>Latches this frame's alpha on the render thread and returns it (0..1).</summary>
    public float begin_frame(double now_ms) => _frame_alpha = _alpha.frame(now_ms);

    /// <summary>The last latched frame's alpha (0..1).</summary>
    public float alpha => _frame_alpha;

    /// <summary>Thread-safe snapshot for the native Overdrive filter (does not advance the frame counter).</summary>
    public (bool holding, float alpha) snapshot() => _alpha.snapshot(_clock());
}
