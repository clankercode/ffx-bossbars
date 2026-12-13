// Lane killfloat: the killing blow on a boss floats its damage (HpBarsModel's HpKill + HpFloat), an overkill floats in
// the overkill look (HpOverkill.Pure.cs), and the bar's end fade waits for the float (HpBarFade keep_ms).

namespace Xertrov.BossBars.Tests;

using Xunit;

public class KillFloatTests {
    private const int YUNALESCA = 0x1000 + 130, SIN = 0x1000 + 138, GENAIS = 0x1000 + 139;

    private static HpBarsModel Fight(int hp, int max, int id = YUNALESCA) {
        var m = new HpBarsModel();
        m.battle_start();
        m.update([new HpBarActor(20, id, hp, max, "Yunalesca")]);
        return m;
    }

    private static List<HpFloatLabel> Labels(HpFloat f, double now) {
        var o = new List<HpFloatLabel>();
        for (int i = 0; i < HpFloat.SLOTS; i++) { if (f.label(i, now, out var l)) { o.Add(l); } }
        return o;
    }

    // ---- the model: a kill the game side reads ----

    [Fact]
    public void a_dead_boss_that_left_the_battle_still_reaches_zero_on_the_bar() {
        // live: HP 0 and in_battle 0 come in the same read; the game side now passes the dead actor (dead = true)
        var m = Fight(300, 60000);
        m.damage(20, 9999);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        HpBarData d = m.data!.main;
        Assert.Equal(0, d.hp);
        Assert.True(d.present);
        Assert.Equal(1, d.kill.seq);
        Assert.Equal(300, d.kill.left);
        Assert.Equal(9999, d.kill.hit);
        Assert.Equal(9999, d.kill.shown);
        // fix1 (Max, research 2026-11-30-overkill-flag.md): no flag, no overkill. Yunalesca's threshold is 10,000, so
        // 9,999 on 300 left is a plain kill
        Assert.False(d.kill.overkill);
    }

    [Fact]
    public void more_damage_than_the_hp_left_is_not_an_overkill_by_itself() {
        var m = Fight(300, 60000);
        m.damage(20, 9999);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null, overkill: false, spent: false)]);
        Assert.False(m.data!.main.kill.overkill);
    }

    [Fact]
    public void the_games_counter_spent_past_the_threshold_is_an_overkill_without_the_flag() {
        // the fallback: a form the battle script replaces in the killing act (MsDamageCheckDeath never ran, no flag)
        var m = Fight(300, 24000);
        m.damage(20, 9999);
        m.update([new HpBarActor(20, YUNALESCA, 48000, 48000, null, overkill: false, spent: true)]);
        HpKill k = m.data!.main.kill;
        Assert.Equal(1, k.seq);
        Assert.True(k.overkill);
        // spent alone is no evidence that a hit caused a new form (the counter keeps its last value)
        var q = Fight(24000, 24000);
        q.update([new HpBarActor(20, YUNALESCA, 48000, 48000, null, spent: true)]);
        Assert.Equal(0, q.data!.main.kill.seq);
    }

    [Fact]
    public void an_exact_kill_is_a_kill_not_an_overkill() {
        var m = Fight(300, 60000);
        m.damage(20, 300);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        HpKill k = m.data!.main.kill;
        Assert.Equal(300, k.shown);
        Assert.False(k.overkill);
    }

    [Fact]
    public void without_a_damage_number_the_kill_shows_the_hp_removed() {
        var m = Fight(1033, 60000);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        HpKill k = m.data!.main.kill;
        Assert.Equal(1033, k.shown);
        Assert.False(k.overkill);
    }

    [Fact]
    public void the_games_overkill_flag_makes_an_overkill() {
        var m = Fight(300, 60000);
        m.damage(20, 300);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null, overkill: true)]);
        Assert.True(m.data!.main.kill.overkill);
    }

    [Fact]
    public void a_form_change_in_the_killing_act_is_a_kill_of_the_old_form() {
        // live: 300 / 24,000 -> 48,000 / 48,000 in one read, the 0 never seen
        var m = Fight(300, 24000);
        m.damage(20, 9999);
        m.update([new HpBarActor(20, YUNALESCA, 48000, 48000, null)]);
        HpBarData d = m.data!.main;
        Assert.Equal(2, d.stage);
        Assert.Equal(1, d.kill.seq);
        Assert.Equal(300, d.kill.left);
        Assert.Equal(9999, d.kill.shown);
    }

    [Fact]
    public void a_new_form_with_no_damage_seen_is_not_a_kill() {
        // fix1 L2: a scripted phase change (or another monster in the latched slot) on an unhurt boss: no phantom float
        var m = Fight(24000, 24000);
        m.update([new HpBarActor(20, YUNALESCA, 48000, 48000, null)]);
        HpBarData d = m.data!.main;
        Assert.Equal(2, d.stage);
        Assert.Equal(0, d.kill.seq);
        // the game's overkill flag alone is evidence enough
        var o = Fight(300, 24000);
        o.update([new HpBarActor(20, YUNALESCA, 48000, 48000, null, overkill: true)]);
        Assert.Equal(1, o.data!.main.kill.seq);
        Assert.True(o.data!.main.kill.overkill);
    }

    [Fact]
    public void a_new_form_or_heal_on_a_dead_bar_is_not_another_kill() {
        // fix1 L3: once the bar reads 0, a new max (a revive, the next form late) or a heal does not count a kill again
        var m = Fight(300, 60000);
        m.damage(20, 9999);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        Assert.Equal(1, m.data!.main.kill.seq);
        m.damage(20, 50);   // a stray number on the dead slot
        m.update([new HpBarActor(20, YUNALESCA, 48000, 48000, null)]);
        Assert.Equal(2, m.data!.main.stage);
        Assert.Equal(1, m.data!.main.kill.seq);
        // a heal on the dead bar (a revive) is "+N", not a kill
        var h = Fight(300, 60000);
        h.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        h.damage(20, 50);
        h.update([new HpBarActor(20, YUNALESCA, 500, 60000, null)]);
        Assert.Equal(1, h.data!.main.kill.seq);
        Assert.Equal(500, h.data!.main.hp);
    }

    [Fact]
    public void damage_before_the_boss_is_latched_is_not_carried_into_its_kill() {
        // fix1 L3: the one clear that matters is at the latch (battle_start always unlatches, so it reaches it)
        var m = new HpBarsModel();
        m.battle_start();
        m.damage(20, 7777);   // a hit seen before the first read latched the bar
        m.update([new HpBarActor(20, YUNALESCA, 10, 60000, "Yunalesca")]);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        Assert.Equal(0, m.data!.main.kill.hit);
        Assert.Equal(10, m.data!.main.kill.shown);
    }

    [Fact]
    public void damage_between_reads_is_summed_and_spent_by_the_change() {
        var m = Fight(5000, 60000);
        m.damage(20, 999);
        m.damage(20, 999);
        m.update([new HpBarActor(20, YUNALESCA, 3002, 60000, null)]);
        Assert.Equal(0, m.data!.main.kill.seq);   // no kill
        // a later kill does not carry the earlier hits
        m.damage(20, 9999);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        Assert.Equal(9999, m.data!.main.kill.hit);
        // another battle forgets numbers seen before it
        m.damage(20, 5);
        m.battle_start();
        m.update([new HpBarActor(20, YUNALESCA, 10, 60000, "Yunalesca")]);
        m.update([new HpBarActor(20, YUNALESCA, 0, 60000, null)]);
        Assert.Equal(0, m.data!.main.kill.hit);
        Assert.Equal(10, m.data!.main.kill.shown);
    }

    [Fact]
    public void a_helper_kill_is_tracked_too() {
        var m = new HpBarsModel();
        m.battle_start();
        m.update([new HpBarActor(20, SIN, 100000, 140000, "Sin"), new HpBarActor(21, GENAIS, 200, 20000, "Genais")]);
        m.damage(21, 1500);
        m.update([new HpBarActor(20, SIN, 100000, 140000, null), new HpBarActor(21, GENAIS, 0, 20000, null)]);
        HpKill k = m.data!.helpers[0].kill;
        Assert.Equal(1500, k.shown);
        Assert.False(k.overkill);
        m.update([new HpBarActor(20, SIN, 100000, 140000, null), new HpBarActor(21, GENAIS, 0, 20000, null, overkill: true)]);
        Assert.False(m.data!.helpers[0].kill.overkill);   // already dead: the same kill, not a new one
    }

    // ---- the float ----

    [Fact]
    public void a_helper_plate_floats_only_its_kill() {
        // fix1 L1: helper plates show an HP count, so their kill floats too (the same float, kills only)
        var f = new HpFloat { kills_only = true };
        f.update(5000, 20000, false, 0);
        f.update(3500, 20000, false, 500);   // a hit: no label on a helper
        Assert.Empty(Labels(f, 600));
        f.update(0, 20000, false, 1000, new HpKill(1, 3500, 3600, false));
        var l = Assert.Single(Labels(f, 1100));
        Assert.Equal(-3600, l.value);
        Assert.Equal(HpFloat.KILL, l.kind);
        var o = new HpFloat { kills_only = true };
        o.update(200, 20000, false, 0);
        o.update(0, 20000, false, 1000, new HpKill(1, 200, 1500, true));
        Assert.Equal(HpFloat.OVERKILL, Assert.Single(Labels(o, 1100)).kind);
    }

    [Fact]
    public void a_kill_floats_its_number_in_the_kill_look() {
        var f = new HpFloat();
        f.update(300, 60000, false, 0);
        f.update(0, 60000, false, 1000, new HpKill(1, 300, 300, false));
        var l = Assert.Single(Labels(f, 1100));
        Assert.Equal(-300, l.value);
        Assert.Equal(HpFloat.KILL, l.kind);
        Assert.Equal(1, l.scale, 1);   // the normal look's size
    }

    [Fact]
    public void an_overkill_floats_the_games_number_bigger_and_flashier() {
        var f = new HpFloat();
        f.update(300, 60000, false, 0);
        f.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true));
        var l = Assert.Single(Labels(f, 1000 + HpOverkillStyles.Default.stamp_ms + 10));
        Assert.Equal(-9999, l.value);
        Assert.Equal(HpFloat.OVERKILL, l.kind);
        Assert.True(l.scale >= HpOverkillStyles.Default.scale_rest - 0.01f);
        Assert.True(l.scale > 1.2f);
        (uint top, _, _) = f.colours(l);
        Assert.Equal(HpOverkillStyles.Default.top, top);
    }

    [Fact]
    public void a_kill_that_brings_the_next_form_still_floats() {
        var f = new HpFloat();
        f.update(300, 24000, false, 0);
        f.update(48000, 48000, false, 1000, new HpKill(1, 300, 9999, true));
        var l = Assert.Single(Labels(f, 1100));
        Assert.Equal(-9999, l.value);
        // the same kill is floated once
        f.update(48000, 48000, true, 1200, new HpKill(1, 300, 9999, true));
        Assert.Single(Labels(f, 1250));
    }

    [Fact]
    public void a_kill_seen_on_the_first_value_does_not_float() {
        // the render side resets per battle: a kill carried by the record it first sees is old news
        var f = new HpFloat();
        f.update(0, 60000, false, 0, new HpKill(3, 300, 9999, false));
        Assert.Empty(Labels(f, 100));
    }

    [Fact]
    public void a_multi_hit_chain_that_kills_mid_chain_reads_as_one_total_promoted_to_the_kill() {
        var f = new HpFloat();
        f.update(3000, 60000, false, 0);
        f.update(2041, 60000, false, 1000);
        f.update(1082, 60000, false, 1080);
        f.update(0, 60000, false, 1160, new HpKill(1, 1082, 959, false));
        var l = Assert.Single(Labels(f, 1200));
        Assert.Equal(-959 - 959 - 1082, l.value);   // no game number on the kill: the HP removed
        Assert.Equal(HpFloat.KILL, l.kind);
        // the chain's last hit was an overkill: the total flashes
        var g = new HpFloat();
        g.update(3000, 60000, false, 0);
        g.update(2041, 60000, false, 1000);
        g.update(0, 60000, false, 1080, new HpKill(1, 2041, 9999, true));
        var o = Assert.Single(Labels(g, 1100));
        Assert.Equal(-959 - 9999, o.value);
        Assert.Equal(HpFloat.OVERKILL, o.kind);
        Assert.InRange(o.kt, 19, 21);   // the flash runs from the kill, not the chain's first hit
    }

    [Fact]
    public void the_bar_holds_until_the_killing_float_has_read() {
        var f = new HpFloat();
        f.update(300, 60000, false, 0);
        f.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true));
        double keep = f.remaining(1000);
        Assert.True(keep >= HpOverkillStyles.Default.dur_ms - 1);
        var fade = new HpBarFade();
        fade.update(true, false, 0);
        fade.update(true, false, HpBarFade.FADE_MS + 1);   // fully in
        double t = 1000;
        float a = 1;
        for (; t < 1000 + keep; t += 16) { a = fade.update(true, true, t, f.remaining(t)); Assert.Equal(1f, a); }
        // then it leaves as before
        for (; t < 1000 + keep + HpBarFade.FADE_MS + 50; t += 16) { a = fade.update(true, true, t, f.remaining(t)); }
        Assert.Equal(0f, a);
        Assert.Equal(0, f.remaining(t));
    }

    [Fact]
    public void the_hold_never_shortens_the_normal_end_hold() {
        var fade = new HpBarFade();
        fade.update(true, false, 0);
        fade.update(true, false, 400);
        Assert.Equal(1f, fade.update(true, true, 1000, 10));
        Assert.Equal(1f, fade.update(true, true, 1000 + HpBarFade.HOLD_MS - 20, 0));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void the_overkill_is_the_same_picture_at_any_frame_rate(int fps) {
        var reference = new HpFloat();
        reference.update(300, 60000, false, 0);
        reference.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true));
        var f = new HpFloat();
        f.update(300, 60000, false, 0);
        double step = 1000.0 / fps;
        bool fed = false;
        for (double t = 0; t < 3200; t += step) {
            if (!fed && t >= 1000) { f.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true)); fed = true; }
            else { f.update(fed ? 0 : 300, 60000, false, t, fed ? new HpKill(1, 300, 9999, true) : default); }
        }
        foreach (double t in new double[] { 1000, 1040, 1100, 1260, 1600, 2300, 2690 }) {
            bool a = reference.label(0, t, out var r);
            bool b = false;
            HpFloatLabel l = default;
            for (int i = 0; i < HpFloat.SLOTS && !b; i++) { b = f.label(i, t, out l); }
            Assert.Equal(a, b);
            if (!a) { continue; }
            Assert.Equal(r.dy, l.dy, 3);
            Assert.Equal(r.a, l.a, 3);
            Assert.Equal(r.scale, l.scale, 3);
        }
    }

    // ---- the overkill look itself ----

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void each_overkill_look_punches_settles_flashes_and_bursts(int i) {
        HpOverkillStyle st = HpOverkillStyles.of(i);
        Assert.True(st.scale_at(0) < st.scale_at(st.stamp_ms * 0.4));
        Assert.Equal(st.scale_peak, st.scale_at(st.stamp_ms * 0.4), 2);
        Assert.Equal(st.scale_rest, st.scale_at(st.stamp_ms + 1), 2);
        Assert.Equal(1f, st.heat(0), 2);
        Assert.Equal(0f, st.heat(st.flash_ms), 2);
        Assert.True(st.bloom(80).a > 0.5f);
        Assert.Equal(0f, st.bloom(80 + st.flash_ms * 3 + 1).a, 2);
        Assert.Equal((0f, 0f), st.shake(st.shake_ms + 1));
        Assert.True(st.particle(0, st.burst_ms * 0.3).a > 0);
        Assert.Equal(0f, st.particle(0, st.burst_ms + 1).a);
        Assert.Equal("OVERKILL", st.tag);
    }

    [Fact]
    public void the_overkill_look_is_chosen_by_setting_or_env() {
        // fix1 (Max): D, the mix of Radiant and Crimson Shatter, is the default; A/B/C stay behind the setting
        Assert.Same(HpOverkillStyles.D, HpOverkillStyles.Default);
        Assert.Same(HpOverkillStyles.D, HpOverkillStyles.of(0));
        Assert.Same(HpOverkillStyles.A, HpOverkillStyles.of(1));
        Assert.Same(HpOverkillStyles.B, HpOverkillStyles.of(2));
        Assert.Same(HpOverkillStyles.C, HpOverkillStyles.of(3));
        Assert.Same(HpOverkillStyles.D, HpOverkillStyles.of(9));
        Assert.Same(HpOverkillStyles.C, HpOverkillStyles.parse(" c "));
        Assert.Same(HpOverkillStyles.D, HpOverkillStyles.parse("d"));
        Assert.Null(HpOverkillStyles.parse("x"));
    }

    // ---- look D (fix1, Max's answer 2026-11-30) ----

    private static readonly HpOverkillStyle D = HpOverkillStyles.D;
    private static readonly HpOverkillWordStyle W = HpOverkillStyles.D.word!;

    [Fact]
    public void d_has_the_crimson_number_a_little_larger_than_before() {
        Assert.Equal(HpOverkillStyles.B.bottom, D.bottom);
        Assert.Equal(HpOverkillStyles.B.top, D.top);
        Assert.True(D.scale_rest > HpOverkillStyles.A.scale_rest);
        Assert.True(D.scale_rest > HpOverkillStyles.B.scale_rest);
        Assert.True(D.ring);   // Radiant's ring and wide bloom
        Assert.True(D.bloom_r >= HpOverkillStyles.B.bloom_r);
    }

    // fix2 (Max's round 2): one smooth curve for the word, no rounding, and the number held about twice a normal float's
    // life (fix3 replaced fix2's spacing, blur and evaporation tests).

    // the count's geometry at 1080p for the word tests: rest top 200.37 (fractional on purpose), baseline offset 21
    private const float REST_TOP = 200.37f, BASE_OFF = 21, NSZ = 25.2f;

    private static float Centre(double kt) => HpOverkillLayout.word_centre(D, W.at(kt), REST_TOP, BASE_OFF, NSZ, 1);

    [Fact]
    public void d_word_spawns_where_the_tag_sat_and_ends_behind_the_number_at_its_size_or_bigger() {
        HpOverkillWord w0 = W.at(0), w1 = W.at(W.fade_from);
        Assert.Equal(0f, w0.travel, 3);
        Assert.True(w1.travel > 0.98f);
        Assert.Equal(D.tag_px, W.px_from, 1);                     // spawns at the tag's size (bigger than A's: easier to read)
        Assert.True(W.px_from > HpOverkillStyles.A.tag_px);
        float number_px = HpHerald.NUM_PX * D.scale_rest;
        Assert.InRange(w1.px * HpOverkillLayout.WORD_CAP, number_px * 0.55f, number_px * 1.1f);
        // spawn: caps sitting 3 units over the stamping number's top (where the classic tag sat)
        float ay0 = REST_TOP + BASE_OFF;
        Assert.Equal(ay0 - NSZ * D.scale_at(0) - 3 - W.px_from * HpOverkillLayout.WORD_CAP / 2, Centre(0), 2);
        // end: on the number's final centre (risen by D.rise, at rest scale): behind it
        Assert.Equal(ay0 - D.rise - NSZ * D.scale_rest * 0.42f, Centre(W.fade_from), 0.6f);
    }

    [Fact]
    public void d_word_rises_on_one_smooth_curve_that_never_goes_back_down_or_overshoots() {
        float end = Centre(W.dur_ms - 1), prev = Centre(0), prev_v = float.MaxValue;
        Assert.True(end < prev - 10);   // it rises (screen y goes up) by a good distance
        // 8 ms steps: float precision at y ~ 200 px is ~1e-5 px, well under a step's change until the curve is flat
        for (double t = 8; t < W.dur_ms; t += 8) {
            float y = Centre(t);
            Assert.True(y <= prev + 1e-4f, $"back down at {t} ms: {prev} -> {y}");
            Assert.True(y >= end - 1e-3f, $"overshoot at {t} ms");
            float v = prev - y;                               // px per step, up
            if (t > 16) { Assert.True(v <= prev_v + 1e-4f, $"speeds up at {t} ms"); }   // ease-out: only slows
            prev_v = v;
            prev = y;
        }
        // it starts at about the number's own speed: the number's fastest rise over its first 600 ms
        var f = new HpFloat { overkill = D };
        f.update(300, 60000, false, 0);
        f.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true));
        float num_v = 0, last = 0;
        for (double t = 1005; t < 1600; t += 5) {   // (at the kill's own instant both alphas are still 0)
            Assert.True(f.label(0, t, out var l));
            if (t > 1005) { num_v = MathF.Max(num_v, (last - l.dy) / 5); }
            last = l.dy;
        }
        float word_v0 = (Centre(0) - Centre(20)) / 20;
        Assert.InRange(word_v0 / num_v, 0.6f, 1.6f);
    }

    // fix3 (Max's round 3): "the kerning should begin increasing much earlier but very slowly ... a constant background
    // increase to kerning at about 5% the rate it does later on", then accelerate where it does now. Spacing is in em of
    // the word's current size (it grows 15 -> 30 px: a fixed gap in units read as tightening while it grew).
    [Fact]
    public void d_spacing_widens_from_the_kill_at_5_percent_of_the_late_rate_then_accelerates_smoothly() {
        float late = W.widen_speed(W.fade_from);
        Assert.True(W.widen_speed(0) > 0, "no background widening at the kill");
        Assert.InRange(W.widen_speed(0) / late, 0.04f, 0.06f);       // ~5% of the late rate, from the kill
        Assert.Equal(W.widen_speed(0), W.widen_speed(W.ls_acc_from - 1), 5);   // constant until the old start point
        Assert.Equal(late, W.widen_speed(W.dur_ms - 1), 5);           // up to speed, kept until the word is gone
        // C1: the rate has no kink (its slope is continuous, 0 at both ends of the ramp)
        double h = 0.5;
        foreach (double t0 in new[] { W.ls_acc_from, W.ls_acc_to }) {
            float before = (W.widen_speed(t0) - W.widen_speed(t0 - h)) / (float)h;
            float after = (W.widen_speed(t0 + h) - W.widen_speed(t0)) / (float)h;
            Assert.True(MathF.Abs(after - before) < 1e-5f, $"rate kinks at {t0}: {before} vs {after}");
        }
        // monotonic and accelerating: the tracking (em) only grows, its speed never falls; the drawn gap (units) too
        float prev = W.at(1).ls_em, prev_v = 0, prev_ls = W.at(1).ls;
        for (double t = 2; t < W.dur_ms; t += 1) {
            HpOverkillWord w = W.at(t);
            Assert.True(w.ls_em > prev, $"tracking stops at {t} ms");
            Assert.True(w.ls > prev_ls, $"gap stops at {t} ms");
            float v = W.widen_speed(t);
            Assert.True(v >= prev_v - 1e-6f, $"spacing slows at {t} ms");
            Assert.Equal(w.ls_em * w.px, w.ls, 3);                    // the gap is the tracking at the current size
            prev_v = v; prev = w.ls_em; prev_ls = w.ls;
        }
        // early widening is there but very slow: under 10% of the total widening before the old start point
        float total = W.widen(W.dur_ms);
        Assert.True(W.widen(300) > 0);
        Assert.True(W.widen(W.ls_acc_from) < 0.1f * total);
        // the integral is the speed's: a numeric check of widen against widen_speed
        double sum = 0;
        for (double t = 0; t < W.dur_ms; t += 0.5) { sum += W.widen_speed(t + 0.25) * 0.5 / 1000; }
        Assert.Equal(total, (float)sum, 3);
    }

    // fix3 (Max: "the blur effect looks a bit tacky (looks much better on 'FINAL FORM') ... reusing the 'burn away'
    // effect from the boss's title"): the haze is gone; what is left is the FINAL FORM watermark's tight soft trace.
    [Fact]
    public void d_blur_is_only_a_tight_final_form_trace() {
        Assert.Equal(0f, W.at(0).halo, 3);
        float settled = W.at(1300).halo;
        Assert.InRange(settled, 3f, W.halo_max);
        Assert.InRange(W.halo_max, 3f, 6f);                          // the watermark's rings reach 4.4 units
        float prev = 0;
        for (double t = 0; t < W.dur_ms; t += 1) {
            float b = W.at(t).halo;
            Assert.True(b >= prev - 1e-4f && b <= W.halo_max + 1e-4f, $"halo {b} at {t} ms");
            prev = b;
        }
    }

    [Fact]
    public void d_word_burns_out_letter_by_letter_on_the_boss_titles_burn() {
        // the burn window is the title's own (stagger + per-glyph), so it reads as the same effect
        Assert.Equal(HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN, W.fade_ms, 3);
        const int n = 8;
        for (int i = 0; i < n; i++) {
            Assert.Equal(new HpGlyph(1, 0, 0), W.glyph(i, n, W.fade_from - 1));     // whole before the burn
            for (double t = W.fade_from; t < W.dur_ms; t += 7) {
                Assert.Equal(HpPhase.burn(i, n, t - W.fade_from), W.glyph(i, n, t));   // the shared HpPhase path
            }
            Assert.True(W.glyph(i, n, W.dur_ms - 1).a < 0.01f, $"glyph {i} not burnt at the end");
        }
        // left to right: the first letter is further gone than the last one mid-burn
        double mid = W.fade_from + W.fade_ms * 0.4;
        Assert.True(W.glyph(0, n, mid).a < W.glyph(n - 1, n, mid).a);
        // while it burns the word as a whole fades and keeps widening
        HpOverkillWord before = W.at(W.fade_from - 5), m = W.at(mid), end = W.at(W.dur_ms - 2);
        Assert.True(m.a < before.a && end.a < m.a);
        Assert.True(end.ls > m.ls && m.ls > before.ls);
        // the burn's colour is the title's heat ramp (shared): gold -> orange -> dark ember
        Assert.Equal(W.rgb_to, HpPhase.burn_rgb(W.rgb_to, 0));
        Assert.Equal(HpPhase.BURN_HOT, HpPhase.burn_rgb(W.rgb_to, HpPhase.BURN_HOT_AT));
        Assert.Equal(HpPhase.BURN_ASH, HpPhase.burn_rgb(W.rgb_to, 1));
        Assert.Equal(default, W.at(W.dur_ms));
    }

    [Fact]
    public void d_number_holds_about_twice_a_normal_damage_float() {
        double normal = HpFloatStyles.A.dur_ms;
        Assert.InRange(D.dur_ms / normal, 1.8, 2.2);
        var f = new HpFloat { overkill = D };
        f.update(300, 60000, false, 0);
        f.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true));
        Assert.True(f.label(0, 1000 + normal * 1.3, out var l) && l.a > 0.5f);   // well past a normal float, still read
        Assert.True(f.label(0, 1000 + D.dur_ms + 10, out l) && l.a == 0);        // gone at 2x (the word still up)
        Assert.True(W.dur_ms > D.dur_ms + W.fade_ms);                // the word outlives it
        // A/B/C keep their own lives (unchanged)
        Assert.Equal(1700, HpOverkillStyles.A.dur_ms);
        Assert.Equal(1700, HpOverkillStyles.B.dur_ms);
        Assert.Equal(1900, HpOverkillStyles.C.dur_ms);
    }

    [Fact]
    public void no_animated_value_is_rounded_fractional_inputs_give_fractional_draw_values() {
        // the curves: a fractional time gives fractional size, spacing, blur, travel, alpha
        HpOverkillWord w = W.at(1234.5);
        foreach (float v in new[] { w.px, w.ls, w.ls_em, w.halo, w.travel, w.a }) { Assert.NotEqual(MathF.Round(v), v); }
        // the word's place: a 0.3 px move of the count moves the word by exactly 0.3 px (no snap)
        float c0 = HpOverkillLayout.word_centre(D, w, 200.37f, BASE_OFF, NSZ, 1);
        float c1 = HpOverkillLayout.word_centre(D, w, 200.67f, BASE_OFF, NSZ, 1);
        Assert.Equal(0.3f, c1 - c0, 4);
        Assert.Equal(1000.5f - 80.25f * D.scale_rest / 2, HpOverkillLayout.word_cx(D, 1000.5f, 80.25f), 4);
        // a glyph: drawn at the whole pixel (ImGui truncates), then every vertex moved to the exact place and scaled
        var g = HpGlyphPlace.at(new System.Numerics.Vector2(410.37f, 150.81f), 0.731f);
        Assert.Equal(410f, g.o0.X); Assert.Equal(150f, g.o0.Y);
        var o = g.apply(g.o0);
        Assert.Equal(410.37f, o.X, 4); Assert.Equal(150.81f, o.Y, 4);
        var v2 = g.apply(g.o0 + new System.Numerics.Vector2(20, 10));
        Assert.Equal(410.37f + 20 * 0.731f, v2.X, 4); Assert.Equal(150.81f + 10 * 0.731f, v2.Y, 4);
        // the number: the shake's fractional x goes back on its vertices too
        var pl = HpFloat.place(80.4f, 300, 100.4f, 1.5f, fx: 0.37f);
        var a = pl.apply(new System.Numerics.Vector2(300 - 0.37f, 100.4f - pl.fy));
        Assert.Equal(300, a.X, 3);
        // consecutive frames of the glide move the word by sub-pixel steps (no holds, no 1 px jumps)
        for (double t = 1500; t < 1600; t += 1000.0 / 60) {
            float d = Centre(t) - Centre(t + 1000.0 / 60);
            Assert.True(d > 0 && d < 0.5f, $"step {d} at {t}");
        }
    }

    [Fact]
    public void d_word_outlives_the_number_and_the_bar_waits_for_it() {
        var f = new HpFloat { overkill = D };
        f.update(300, 60000, false, 0);
        f.update(0, 60000, false, 1000, new HpKill(1, 300, 9999, true));
        double after_number = 1000 + D.dur_ms + 50;
        Assert.True(f.label(0, after_number, out var l));   // still live: the word reads
        Assert.Equal(0f, l.a);                                // the number is gone
        Assert.True(W.at(l.kt).a > 0.1f);
        Assert.True(f.remaining(1000) >= W.dur_ms - 1);       // the bar's end fade waits for the word too
        Assert.False(f.label(0, 1000 + W.dur_ms + 20, out _));
    }

    [Fact]
    public void d_word_shifts_from_gold_into_the_games_orange() {
        Assert.Equal(W.rgb_from, W.at(0.5).rgb);
        Assert.Equal(W.rgb_to, W.at(W.dur_ms * 0.85).rgb);
        uint mid = W.at(W.dur_ms * 0.4).rgb;
        Assert.NotEqual(W.rgb_from, mid);
        Assert.NotEqual(W.rgb_to, mid);
        Assert.True(((W.rgb_to >> 8) & 0xFF) < ((W.rgb_from >> 8) & 0xFF));   // less green: towards orange
    }

    // ---- N3: the overkill draw stays inside the OSD safe area, from the bar's real place ----

    public static IEnumerable<object[]> Looks() {
        foreach ((float w, float h) in new[] { (1920f, 1080f), (2240f, 1260f) }) {
            for (int i = 0; i < HpOverkillStyles.All.Length; i++) { yield return [w, h, i]; }
        }
    }

    private const int BFA = 0x1000 + 132, PAGODA_L = 0x1000 + 174, PAGODA_R = 0x1000 + 173;

    private static HpBarsModel Bfa(int pagoda_hp) {
        var m = new HpBarsModel();
        m.battle_start();
        m.update([new HpBarActor(20, BFA, 60000, 60000, "Braska's Final Aeon"),
                  new HpBarActor(21, PAGODA_L, pagoda_hp, 5000, "Yu Pagoda"), new HpBarActor(22, PAGODA_R, 5000, 5000, "Yu Pagoda")]);
        return m;
    }

    [Fact]
    public void a_pagoda_whose_script_writes_a_new_max_in_the_killing_act_is_killed() {
        // live: Blizzard (9,999) on the left Pagoda at 2 HP read 2/5000, then 9999/9999 in the next read: its script
        // ("stops", then a new larger max) runs within the act, so the bar never reads 0. Like a boss form, a new max with
        // damage seen on the slot is the kill (one seq, the HP it had, the game's number).
        var m = Bfa(2);
        m.damage(21, 9999);
        m.update([new HpBarActor(20, BFA, 60000, 60000, null), new HpBarActor(21, PAGODA_L, 9999, 9999, null),
                  new HpBarActor(22, PAGODA_R, 5000, 5000, null)]);
        HpBarData h = m.data!.helpers[0];
        Assert.Equal(1, h.kill.seq);
        Assert.Equal(2, h.kill.left);
        Assert.Equal(9999, h.kill.hit);
        Assert.Equal(0, m.data!.helpers[1].kill.seq);
        Assert.Equal(1, m.data!.main.stage);   // a helper's new max is no boss form
    }

    [Fact]
    public void a_helpers_new_max_with_no_damage_seen_is_no_kill() {
        // the script's own max write on an unhurt Pagoda (or a heal-up) floats nothing (fix1 L2, as for the main bar)
        var m = Bfa(5000);
        m.update([new HpBarActor(20, BFA, 60000, 60000, null), new HpBarActor(21, PAGODA_L, 9999, 9999, null),
                  new HpBarActor(22, PAGODA_R, 5000, 5000, null)]);
        Assert.Equal(0, m.data!.helpers[0].kill.seq);
    }

    // ---- killsfx fix1 (review r1 L1/L2): the guards of the helper new-max rule ----

    [Fact]
    public void a_pagodas_new_max_with_only_the_overkill_flag_is_a_kill() {
        // the game's overkill flag with no damage number seen counts as damage (the a.overkill half)
        var m = Bfa(2);
        m.update([new HpBarActor(20, BFA, 60000, 60000, null), new HpBarActor(21, PAGODA_L, 9999, 9999, null, overkill: true),
                  new HpBarActor(22, PAGODA_R, 5000, 5000, null)]);
        HpBarData h = m.data!.helpers[0];
        Assert.Equal(1, h.kill.seq);
        Assert.True(h.kill.overkill);
        Assert.Equal(0, h.kill.hit);
    }

    [Fact]
    public void a_dead_pagoda_that_comes_back_with_a_new_max_is_not_killed_again() {
        // the d.hp > 0 guard: a real kill (2 -> 0), then the script's revive with a new max and a hit in the same read
        var m = Bfa(2);
        m.damage(21, 9999);
        m.update([new HpBarActor(20, BFA, 60000, 60000, null), new HpBarActor(21, PAGODA_L, 0, 5000, null),
                  new HpBarActor(22, PAGODA_R, 5000, 5000, null)]);
        Assert.Equal(1, m.data!.helpers[0].kill.seq);
        m.damage(21, 500);
        m.update([new HpBarActor(20, BFA, 60000, 60000, null), new HpBarActor(21, PAGODA_L, 9999, 9999, null),
                  new HpBarActor(22, PAGODA_R, 5000, 5000, null)]);
        Assert.Equal(1, m.data!.helpers[0].kill.seq);
    }

    [Fact]
    public void a_non_pagoda_helpers_new_max_with_damage_is_no_kill() {
        // L1: the new-max kill rule has evidence for Yu Pagodas only; any other helper is killed only by reaching 0
        var m = new HpBarsModel();
        m.battle_start();
        m.update([new HpBarActor(20, SIN, 100000, 140000, "Sin"), new HpBarActor(21, GENAIS, 200, 20000, "Genais")]);
        m.damage(21, 1500);
        m.update([new HpBarActor(20, SIN, 100000, 140000, null), new HpBarActor(21, GENAIS, 24000, 24000, null)]);
        HpBarData h = m.data!.helpers[0];
        Assert.Equal(0, h.kill.seq);
        Assert.Equal(24000, h.max_hp);   // the bar still takes the new max
    }
}
