// Timed-hide export API tests (BarHide.Pure.cs + BossBarsModule wiring + README docs).

namespace Xertrov.BossBars.Tests;

using Xunit;

public class BarHideTests {
    private const double F = OsdAlpha.FADE_MS;

    [Fact]
    public void hold_expires_on_its_own_and_fades_back_in() {
        double t = 1000;
        var h = new BarHide(() => t);
        Assert.Equal(1f, h.begin_frame(t));

        long token = h.hide(3000);
        Assert.True(token > 0);
        Assert.True(h.snapshot().holding);

        // fades out over 250 ms
        t = 1000 + F / 2;
        float mid = h.begin_frame(t);
        Assert.InRange(mid, 0.01f, 0.99f);
        Assert.Equal(mid, h.alpha);

        t = 1000 + F;
        Assert.Equal(0f, h.begin_frame(t));
        Assert.False(OsdAlphaDraw.drawn(h.alpha));

        // stays hidden until 3000 ms elapse
        t = 3999;
        Assert.Equal(0f, h.begin_frame(t));
        Assert.True(h.snapshot().holding);

        // expires at t = 4000 and fades back in over 250 ms
        t = 4000;
        Assert.False(h.snapshot().holding);
        t = 4000 + F / 2;
        Assert.InRange(h.begin_frame(t), 0.01f, 0.99f);
        t = 4000 + F;
        Assert.Equal(1f, h.begin_frame(t));
        Assert.Equal((false, 1f), h.snapshot());
    }

    [Fact]
    public void release_fades_back_in_and_rejects_duplicate_or_unknown_tokens() {
        double t = 0;
        var h = new BarHide(() => t);
        h.begin_frame(t);

        long token = h.hide(5000);
        t = F;
        Assert.Equal(0f, h.begin_frame(t));

        t = 1000;
        Assert.True(h.release(token));
        Assert.False(h.release(token));     // already released
        Assert.False(h.release(999_999));   // unknown token
        Assert.False(h.snapshot().holding);

        Assert.Equal(0f, h.begin_frame(t));
        t = 1000 + F / 2;
        Assert.InRange(h.begin_frame(t), 0.01f, 0.99f);
        t = 1000 + F;
        Assert.Equal(1f, h.begin_frame(t));
    }

    [Fact]
    public void overlapping_holds_stay_hidden_until_all_end() {
        double t = 0;
        var h = new BarHide(() => t);
        h.begin_frame(t);

        long first = h.hide(2000);
        t = 500;
        long second = h.hide(4000);
        Assert.NotEqual(first, second);

        t = 600;
        Assert.Equal(0f, h.begin_frame(t));
        Assert.True(h.release(first));

        // second still holds until t = 4500
        t = 2500;
        Assert.True(h.snapshot().holding);
        Assert.Equal(0f, h.begin_frame(t));

        Assert.True(h.release(second));
        t = 2500 + F;
        Assert.Equal(1f, h.begin_frame(t));
    }

    [Fact]
    public void duration_is_clamped_and_can_never_hide_indefinitely() {
        double t = 0;
        var h = new BarHide(() => t);
        h.begin_frame(t);

        // above MAX_HOLD_MS (15 000 ms) clamps to 15 000 ms
        h.hide(600_000);
        t = OsdAlpha.MAX_HOLD_MS - 1;
        Assert.True(h.snapshot().holding);
        t = OsdAlpha.MAX_HOLD_MS;
        Assert.False(h.snapshot().holding);
        t = OsdAlpha.MAX_HOLD_MS + F;
        Assert.Equal(1f, h.begin_frame(t));

        // non-finite values cannot hide forever
        var inf = new BarHide(() => t);
        t = 0;
        inf.hide(double.PositiveInfinity);
        t = OsdAlpha.DEFAULT_HOLD_MS;
        Assert.False(inf.snapshot().holding);

        var nan = new BarHide(() => t);
        t = 0;
        nan.hide(double.NaN);
        t = OsdAlpha.DEFAULT_HOLD_MS;
        Assert.False(nan.snapshot().holding);

        // zero and negative durations do not hold
        var zero = new BarHide(() => t);
        t = 0;
        zero.hide(0);
        zero.hide(-500);
        Assert.False(zero.snapshot().holding);
        Assert.Equal(1f, zero.begin_frame(t));
    }

    [Fact]
    public void native_od_filter_honours_hide_snapshot_immediately() {
        double t = 1000;
        var h = new BarHide(() => t);
        var present = new NativeEnemyOd(1, 10, t, NativeEnemyOd.mark(0, 20, 0x1055));
        // visible: native OD stays suppressed
        Assert.Equal(present, present.for_native_draw(h.snapshot()));

        // hide starts: snapshot reports holding immediately, clearing suppression before next Present
        long token = h.hide(3000);
        Assert.Equal(default, present.for_native_draw(h.snapshot()));

        // once released and faded back in, suppression may resume on a new Present
        t = 1500;
        h.release(token);
        t = 1500 + F;
        Assert.Equal(present, present.for_native_draw(h.snapshot()));
    }

    [Fact]
    public void module_exposes_hide_and_release_and_applies_alpha_to_all_draws() {
        string c = File.ReadAllText(Path.Combine(Repo.Src, "BossBarsModule.cs"));
        Assert.Contains("public long hide(double ms)", c);
        Assert.Contains("public bool release(long token)", c);
        Assert.Contains("_hide.begin_frame(", c);
        Assert.Contains("OsdAlphaDraw.drawn(", c);
        Assert.Contains("BarDraw.fade(dl,", c);
        Assert.Contains("publish_native_od_present(draw_pass, now, ga)", c);
        Assert.Contains("public float alpha => _hide.alpha;", c);
        Assert.Contains("public (bool holding, float alpha) alpha_snapshot() => _hide.snapshot();", c);
    }

    [Fact]
    public void readme_documents_the_hide_export_for_other_mods() {
        string readme = File.ReadAllText(Path.Combine(Repo.Root, "README.md"));
        Assert.Contains("## For other mods", readme);
        Assert.Contains("FhApi.Mods.get_mods()", readme);
        Assert.Contains("\"xertrov.bossbars\"", readme);
        Assert.Contains("MethodImplOptions.NoInlining", readme);
        Assert.Contains("FhModuleHandle<", readme);
        Assert.Contains(".hide(", readme);
        Assert.Contains(".release(", readme);
        Assert.Contains("15 000", readme);
        Assert.Contains("2 presented frames", readme);
        Assert.Contains("ff33.control", readme);
    }
}
