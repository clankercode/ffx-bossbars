// Lane bossbar3: the boss bar's glass track, pure half (HpGlass.Pure.cs): the setting + env, the copied region, the
// mip level per scale, the tap blend factors (equal weights, scene kept at 1 - a), UVs, and the wash colours.

namespace Xertrov.BossBars.Tests;

using Xunit;

public class HpGlassTests {
    [Theory]
    [InlineData("glass", HpTrackStyle.Glass)]
    [InlineData(" GLASS ", HpTrackStyle.Glass)]
    [InlineData("black", HpTrackStyle.Black)]
    [InlineData("polished-black", HpTrackStyle.Black)]
    public void env_style_parses(string s, HpTrackStyle want) => Assert.Equal(want, HpGlass.parse_style(s));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("frosted")]
    public void unknown_env_style_leaves_the_setting_in_charge(string? s) {
        Assert.Null(HpGlass.parse_style(s));
        Assert.Equal(HpTrackStyle.Glass, HpGlass.style(HpGlass.parse_style(s), setting_glass: true));
        Assert.Equal(HpTrackStyle.Black, HpGlass.style(HpGlass.parse_style(s), setting_glass: false));
    }

    [Fact]
    public void env_style_wins_over_the_setting() {
        Assert.Equal(HpTrackStyle.Black, HpGlass.style(HpTrackStyle.Black, setting_glass: true));
        Assert.Equal(HpTrackStyle.Glass, HpGlass.style(HpTrackStyle.Glass, setting_glass: false));
    }

    [Fact]
    public void tint_env_wins_and_defaults_to_the_setting() {
        Assert.True(HpGlass.tint(HpGlass.parse_bool("on"), false));
        Assert.False(HpGlass.tint(HpGlass.parse_bool("0"), true));
        Assert.True(HpGlass.tint(HpGlass.parse_bool("maybe"), true));
        Assert.False(HpGlass.tint(null, false));
    }

    [Theory]
    [InlineData(720, 1)]
    [InlineData(1080, 2)]
    [InlineData(1260, 2)]
    [InlineData(2160, 3)]
    public void mip_level_tracks_the_scale(int h, int lvl) => Assert.Equal(lvl, HpGlass.level(h / 1080f));

    [Fact]
    public void level_stays_in_the_built_mips() {
        foreach (float s in new[] { 0.01f, 0.35f, 1f, 4f, 100f }) {
            int l = HpGlass.level(s);
            Assert.InRange(l, HpGlass.MIN_LEVEL, HpGlass.MAX_LEVEL);
            Assert.True(l < HpGlass.MIP_LEVELS);
        }
    }

    [Fact]
    public void region_pads_by_two_texels_and_is_cut_to_the_backbuffer() {
        HpGlassRegion r = HpGlass.region(470.4f, 77.2f, 1450.6f, 93.8f, 2, 1920, 1080);
        // 997 x 33 rounds up to the next multiple of 4 (level 2): 1000 x 36
        Assert.Equal(new HpGlassRegion(470 - 8, 77 - 8, 1000, 36), r);
        HpGlassRegion edge = HpGlass.region(-20, 2, 1930, 30, 2, 1920, 1080);
        Assert.Equal(0, edge.x);
        Assert.Equal(0, edge.y);
        Assert.Equal(1920, edge.x + edge.w);
        Assert.True(HpGlass.region(10, 10, 5, 20, 2, 1920, 1080).empty);
        Assert.True(HpGlass.region(10, 10, 50, 20, 2, 0, 0).empty);
        Assert.True(HpGlass.region(2000, 10, 2100, 20, 2, 1920, 1080).empty);
    }

    [Fact]
    public void texture_size_steps_so_small_moves_reuse_it_and_mips_halve_exactly() {
        (int w, int h) = HpGlass.texture_size(997, 33);
        Assert.Equal((1024, 64), (w, h));
        Assert.True(HpGlass.fits(w, h, 1010, 40));
        Assert.False(HpGlass.fits(w, h, 1030, 40));
        foreach ((int rw, int rh) in new[] { (1, 1), (255, 63), (1500, 100), (2000, 130) }) {
            (int tw, int th) = HpGlass.texture_size(rw, rh);
            Assert.True(HpGlass.fits(tw, th, rw, rh));
            Assert.Equal(0, tw % (1 << HpGlass.MAX_LEVEL));
            Assert.Equal(0, th % (1 << HpGlass.MAX_LEVEL));
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.6f)]
    [InlineData(0.05f)]
    public void taps_end_equal_weighted_and_keep_the_scene_at_one_minus_a(float a) {
        // simulate dst' = src_k * f + dst * (1 - f) with distinct src per tap, track each one's final weight
        double[] w = new double[HpGlass.TAPS];
        double scene = 1;
        for (int k = 0; k < HpGlass.TAPS; k++) {
            double f = HpGlass.factor(k, a);
            for (int j = 0; j < k; j++) { w[j] *= 1 - f; }
            scene *= 1 - f;
            w[k] = f;
        }
        foreach (double x in w) { Assert.Equal(a / HpGlass.TAPS, x, 4); }
        Assert.Equal(1 - a, scene, 4);
    }

    [Fact]
    public void factor_is_a_running_average_at_full_alpha_and_zero_when_hidden() {
        Assert.Equal(1f, HpGlass.factor(0, 1), 4);
        Assert.Equal(0.5f, HpGlass.factor(1, 1), 4);
        Assert.Equal(1 / 3f, HpGlass.factor(2, 1), 4);
        Assert.Equal(0.25f, HpGlass.factor(3, 1), 4);
        for (int k = 0; k < HpGlass.TAPS; k++) { Assert.Equal(0f, HpGlass.factor(k, 0)); }
    }

    [Fact]
    public void taps_are_the_four_half_texel_corners() {
        var seen = new HashSet<(float, float)>();
        for (int k = 0; k < HpGlass.TAPS; k++) {
            (float dx, float dy) = HpGlass.tap(k);
            Assert.Equal(0.5f, MathF.Abs(dx));
            Assert.Equal(0.5f, MathF.Abs(dy));
            Assert.True(seen.Add((dx, dy)));
        }
    }

    [Fact]
    public void uv_maps_the_region_origin_to_zero_and_shifts_by_level_texels() {
        var r = new HpGlassRegion(462, 69, 997, 33);
        Assert.Equal((0f, 0f), HpGlass.uv(462, 69, r, 1024, 64, 2));
        (float u, float v) = HpGlass.uv(462 + 512, 69 + 32, r, 1024, 64, 2);
        Assert.Equal(0.5f, u, 5);
        Assert.Equal(0.5f, v, 5);
        (float su, float sv) = HpGlass.uv(462, 69, r, 1024, 64, 2, 0.5f, -0.5f);
        Assert.Equal(2f / 1024, su, 6);   // half a level-2 texel = 2 px
        Assert.Equal(-2f / 64, sv, 6);
    }

    [Fact]
    public void wash_is_the_track_black_untinted_and_leans_to_the_theme_when_tinted() {
        Assert.Equal((HpGlass.TRACK, HpGlass.WASH_A), HpGlass.wash(false, HpTheme.BLOOD.mid));
        (uint rgb, float a) = HpGlass.wash(true, HpTheme.BLOOD.mid);
        Assert.Equal(HpPhase.mix(HpGlass.TRACK, HpTheme.BLOOD.mid, HpGlass.TINT_MIX), rgb);
        Assert.True(((rgb >> 16) & 0xFF) > ((rgb >> 8) & 0xFF) + 20, "a crimson theme tints the glass red");
        Assert.True(HpPhase.luma(rgb) < 80, "the tinted wash stays dark enough for the fill to read over it");
        Assert.InRange(a, 0.3f, 0.75f);
    }

    [Fact]
    public void fallback_wash_is_denser_only_without_the_blur() {
        Assert.Equal(HpGlass.WASH_A, HpGlass.wash_alpha(true, HpGlass.WASH_A));
        Assert.Equal(HpGlass.FALLBACK_WASH_A, HpGlass.wash_alpha(false, HpGlass.WASH_A));
        Assert.Equal(HpGlass.FALLBACK_WASH_A, HpGlass.wash_alpha(false, HpGlass.TINT_A));
        Assert.Equal(0.9f, HpGlass.wash_alpha(false, 0.9f));   // never thinner than the blur's own wash
        Assert.Equal(HpGlass.TINT_A, HpGlass.wash_alpha(true, HpGlass.TINT_A));
    }

    [Fact]
    public void an_off_reason_is_logged_once_until_it_changes() {
        Assert.True(HpGlass.should_log_off("", "GetBuffer failed"));
        Assert.False(HpGlass.should_log_off("GetBuffer failed", "GetBuffer failed"));
        Assert.True(HpGlass.should_log_off("GetBuffer failed", "multisampled backbuffer (4x)"));
        Assert.False(HpGlass.should_log_off("multisampled backbuffer (4x)", ""));   // working again: nothing to say
        Assert.True(HpGlass.should_log_off("", "GetBuffer failed"));                 // and a new failure after that is news
    }

    [Fact]
    public void retries_back_off_and_cap() {
        Assert.Equal(0, HpGlass.retry_delay_ms(0));
        Assert.Equal(1000, HpGlass.retry_delay_ms(1));
        Assert.Equal(2000, HpGlass.retry_delay_ms(2));
        Assert.Equal(4000, HpGlass.retry_delay_ms(3));
        Assert.Equal(HpGlass.RETRY_MAX_MS, HpGlass.retry_delay_ms(40));
        Assert.Equal(HpGlass.RETRY_MAX_MS, HpGlass.retry_delay_ms(int.MaxValue));
    }

    [Fact]
    public void cost_log_is_opt_in() {
        Assert.False(HpGlass.cost_log(null));
        Assert.False(HpGlass.cost_log(""));
        Assert.False(HpGlass.cost_log("0"));
        Assert.True(HpGlass.cost_log("1"));
        Assert.True(HpGlass.cost_log("on"));
    }

    [Fact]
    public void region_size_is_a_multiple_of_the_level_texel_when_it_fits() {
        foreach (int lvl in new[] { 1, 2, 3 }) {
            HpGlassRegion r = HpGlass.region(470.4f, 77.2f, 1450.6f, 93.8f, lvl, 1920, 1080);
            Assert.Equal(0, r.w % (1 << lvl));
            Assert.Equal(0, r.h % (1 << lvl));
            Assert.True(r.x + r.w <= 1920 && r.y + r.h <= 1080);
        }
        // at the backbuffer edge it cannot grow: it stays cut to the backbuffer
        HpGlassRegion edge = HpGlass.region(1900, 1060, 1920, 1080, 3, 1921, 1081);
        Assert.Equal(1921, edge.x + edge.w);
        Assert.Equal(1081, edge.y + edge.h);
    }

    [Fact]
    public void black_track_colour_is_unchanged() => Assert.Equal(HpBarColours.TRACK, HpGlass.TRACK);
}
