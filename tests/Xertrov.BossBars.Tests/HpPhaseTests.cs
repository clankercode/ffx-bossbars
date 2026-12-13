// Lane bosstitles: per-form titles (HpHerald) and the phase transition's timeline (HpPhase.Pure.cs).

namespace Xertrov.BossBars.Tests;

using Xunit;

[Collection("HpHerald.final_style")]
public class HpPhaseTests {
    private const int YUNALESCA = 0x1000 + 130, BFA = 0x1000 + 132, SIN = 0x1000 + 138;

    private static HpBarData Boss(int stage, int stages = 3, int hp = 100, int max = 100, int id = YUNALESCA) =>
        new(4, "Yunalesca", hp, max, stage, stages, monster_id: id);

    // ---- titles ----
    [Fact]
    public void every_form_of_a_multi_form_boss_has_its_own_title() {
        foreach ((int id, int stages) in new[] { (YUNALESCA, BossIds.stages(YUNALESCA)), (BFA, BossIds.stages(BFA)) }) {
            Assert.True(stages > 1);
            var seen = new HashSet<string>();
            for (int st = 1; st <= stages; st++) { Assert.True(seen.Add(HpHerald.title_of(id, st)!), $"{id} form {st} repeats"); }
        }
    }

    [Fact]
    public void every_title_is_short_upper_case_and_unique_per_boss_kind() {
        var all = new Dictionary<string, int>();
        foreach ((int id, string[] t) in HpHerald.titles()) {
            Assert.NotEmpty(t);
            foreach (string e in t) {
                Assert.Equal(e.ToUpperInvariant(), e);
                Assert.InRange(e.Length, 4, HpHerald.TITLE_MAX);
                Assert.DoesNotContain("  ", e);
                // a co-boss group's members share a title (the Magus Sisters, Remiem's;
                // HpGroup knows the groups); no other title is used twice
                if (all.TryGetValue(e, out int other) && HpGroup.of([other, id], ["a", "b"]) == null) {
                    Assert.Fail($"{e}: {other:x} and {id:x}");
                }
                all[e] = id;
            }
        }
        // These major bosses keep their titles.
        foreach (int id in new[] { 0x1000 + 101, 0x1000 + 124, 0x1000 + 142, 0x1000 + 170, 0x1000 + 99, 0x1000 + 344 }) {
            Assert.NotNull(HpHerald.title_of(id));
        }
    }

    [Theory]
    [InlineData(105)] [InlineData(276)] [InlineData(299)] [InlineData(317)]
    public void arena_bars_have_no_epithet_even_at_a_form_change(int monster) {
        int id = 0x1000 + monster;
        Assert.Equal(1, HpBarIds.rank(id, inside_sin: false));
        Assert.Null(HpHerald.title_of(id));
        Assert.Null(HpHerald.epithet(Boss(2, 2, id: id)));
    }

    [Fact]
    public void a_form_past_the_table_reuses_the_last_row() {
        Assert.Equal("THE ENDLESS CALAMITY", HpHerald.title_of(SIN, 2));
        Assert.Equal("MOTHER OF THE CALM", HpHerald.title_of(YUNALESCA, 9));
        Assert.Null(HpHerald.title_of(0x1000 + 1, 1));
    }

    [Fact]
    public void the_final_style_reads_unique_prefix_or_plain() {
        HpHerald.FinalStyle was = HpHerald.final_style;
        try {
            HpHerald.final_style = HpHerald.FinalStyle.Unique;
            Assert.Equal("VESSEL OF YU YEVON", HpHerald.epithet(Boss(2, 2, id: BFA)));
            HpHerald.final_style = HpHerald.FinalStyle.Prefix;
            Assert.Equal("FINAL FORM · VESSEL OF YU YEVON", HpHerald.epithet(Boss(2, 2, id: BFA)));
            Assert.Equal("A FATHER'S LAST PRAYER", HpHerald.epithet(Boss(1, 2, id: BFA)));   // not on earlier forms
            HpHerald.final_style = HpHerald.FinalStyle.Plain;
            Assert.Equal(HpHerald.FINAL_FORM, HpHerald.epithet(Boss(3)));
            Assert.Equal("THE ENDLESS CALAMITY", HpHerald.epithet(Boss(1, 0, id: SIN)));   // one form: never final
        }
        finally { HpHerald.final_style = was; }
    }

    [Theory]
    [InlineData(320f, 298f, 0.667f)]      // review r1 L1: WARDEN OF THE FINAL SUMMONING at 720p on a minimum-width plate
    [InlineData(100f, 1000f, 0.667f)]
    [InlineData(100f, 1000f, 1f)]
    [InlineData(100f, 1000f, 0.5f)]
    public void the_epithet_never_draws_below_the_text_floor(float plate, float w, float s) {
        float k = HpHerald.epithet_draw_scale(plate, w, s);
        float epx = HpHerald.epithet_px(s, k);
        Assert.True(epx >= HpHerald.MIN_TEXT_PX - 1e-4f, $"epithet {epx} px");
        Assert.Equal(System.MathF.Max(HpHerald.MIN_TEXT_PX, HpHerald.EPITHET_PX * s) * k, epx, 4);   // one scale for size, spacing, width
        Assert.InRange(k, 0f, 1f);
    }

    [Fact]
    public void the_epithet_keeps_its_shrink_above_the_floor() {
        Assert.Equal(1f, HpHerald.epithet_draw_scale(980, 400, 1));
        Assert.Equal(HpHerald.epithet_scale(480, 500, 1), HpHerald.epithet_draw_scale(480, 500, 1), 4);   // 1080p: no floor hit
        Assert.Equal(HpHerald.EPITHET_PX * 1.5f, HpHerald.epithet_px(1.5f, 1), 4);
    }

    [Fact]
    public void a_long_title_shrinks_to_keep_clear_of_the_plate_ends() {
        Assert.Equal(1f, HpHerald.epithet_scale(980, 400, 1));
        float k = HpHerald.epithet_scale(480, 500, 1);
        Assert.True(500 * k <= 480 - 2 * HpHerald.EPITHET_MARGIN + 0.01f);
        Assert.Equal(0.6f, HpHerald.epithet_scale(100, 1000, 1));
    }

    // ---- the tracker ----
    [Fact]
    public void a_higher_stage_starts_the_transition_and_the_first_record_does_not() {
        var p = new HpPhase();
        Assert.False(p.update(Boss(1), 0));
        Assert.False(p.active(10));
        Assert.False(p.update(Boss(1, hp: 50), 100));
        Assert.True(p.update(Boss(2, hp: 200, max: 200), 1000));
        Assert.Equal((1, 2), (p.from, p.to));
        Assert.True(p.active(1000));
        Assert.True(p.active(1000 + HpPhaseTimes.END - 1));
        Assert.False(p.active(1000 + HpPhaseTimes.END));
        Assert.False(p.update(Boss(2, hp: 150, max: 200), 1100));   // a hit on the new form starts nothing
        Assert.Equal(100, p.since(1100), 3);
    }

    [Fact]
    public void reaching_zero_hp_starts_the_shatter_once_and_reset_forgets_everything() {
        var p = new HpPhase();
        p.update(Boss(1, hp: 10), 0);
        Assert.False(p.shattering(0));
        p.update(Boss(1, hp: 0), 500);
        Assert.True(p.shattering(500));
        Assert.Equal(0.1f, p.zero_frac, 3);           // the fill it fell from
        p.update(Boss(1, hp: 0), 600);                // still 0: the clock does not restart
        Assert.Equal(200, p.since_zero(700), 3);
        Assert.False(p.shattering(500 + HpPhase.SHATTER_MS));
        p.reset();
        Assert.False(p.update(Boss(3), 800));         // after a reset the first record starts nothing
        Assert.False(p.active(800));
        Assert.False(p.shattering(800));
    }

    [Fact]
    public void a_form_change_without_a_seen_zero_still_shatters_from_the_last_fill() {
        // live loop 1: Yunalesca went 1/24000 -> 48000/48000 within one act; the model never saw 0
        var p = new HpPhase();
        p.update(Boss(1, hp: 30, max: 100), 0);
        p.update(Boss(2, hp: 200, max: 200), 1000);
        Assert.True(p.shattering(1000));
        Assert.Equal(0.3f, p.zero_frac, 3);
        // a 0 seen just before the change keeps its own clock
        var q = new HpPhase();
        q.update(Boss(1, hp: 10, max: 100), 0);
        q.update(Boss(1, hp: 0, max: 100), 500);
        q.update(Boss(2, hp: 200, max: 200), 700);
        Assert.Equal(300, q.since_zero(800), 3);
    }

    [Fact]
    public void a_new_forms_climb_shows_no_lead_preview() {
        var a = new HpBarAnim();
        a.update(24000, 24000, 0);
        a.update(48000, 48000, 100);
        HpBarFrame f = a.update(48000, 48000, 200);
        Assert.Equal(0f, f.lead, 3);
        HpBarFrame g = a.update(48000, 48000, 100 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS / 2);
        Assert.Equal(g.fill, g.lead, 4);
    }

    [Fact]
    public void a_bar_that_opens_at_zero_does_not_shatter() {
        var p = new HpPhase();
        p.update(Boss(1, hp: 0), 0);
        Assert.False(p.shattering(10));
    }

    // ---- the timeline ----
    [Fact]
    public void the_old_title_burns_left_to_right_and_is_gone_before_the_new_strikes() {
        const int n = 19;
        Assert.Equal(1f, HpPhase.burn(0, n, 0).a, 3);
        Assert.Equal(1f, HpPhase.burn(n - 1, n, 100).a, 3);            // the last glyph has not started
        Assert.True(HpPhase.burn(0, n, 150).a < HpPhase.burn(n - 1, n, 150).a);
        for (int i = 0; i < n; i++) {
            HpGlyph g = HpPhase.burn(i, n, HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN);
            Assert.Equal(0f, g.a, 3);
            Assert.Equal(1f, g.heat, 3);
            Assert.Equal(-3f, g.dy, 3);
        }
        Assert.True(HpPhase.burnt(HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN));
        // the burn's middle overlaps the strike's start a little (a cross-fade), never the whole strike
        Assert.True(HpPhaseTimes.STRIKE_AT < HpPhaseTimes.BURN_SPAN + HpPhaseTimes.BURN_LEN);
        Assert.True(HpPhaseTimes.STRIKE_AT > HpPhaseTimes.BURN_LEN);
    }

    [Fact]
    public void the_new_title_strikes_from_the_centre_out_and_settles_in_place_and_colour() {
        const int n = 21;
        double t = HpPhaseTimes.STRIKE_AT + 100;
        Assert.True(HpPhase.strike(n / 2, n, t).a > HpPhase.strike(0, n, t).a);
        Assert.Equal(HpPhase.strike(0, n, t).a, HpPhase.strike(n - 1, n, t).a, 4);   // symmetric
        Assert.Equal(0f, HpPhase.strike(n / 2, n, HpPhaseTimes.STRIKE_AT).a, 3);
        double end = HpPhaseTimes.STRIKE_AT + HpPhaseTimes.STRIKE_SPAN + HpPhaseTimes.STRIKE_LEN * 1.8;
        for (int i = 0; i < n; i++) {
            HpGlyph g = HpPhase.strike(i, n, end);
            Assert.Equal(1f, g.a, 3);
            Assert.Equal(0f, g.dy, 3);
            Assert.Equal(0f, g.heat, 3);
        }
        Assert.Equal(1f, HpPhase.strike(0, 1, HpPhaseTimes.STRIKE_AT + HpPhaseTimes.STRIKE_LEN).a, 3);   // one glyph
    }

    [Fact]
    public void the_spent_gem_flashes_then_cools_to_ash_and_the_next_ignites_after() {
        Assert.Equal((0f, 0f), HpPhase.spend(0));
        (float f, float a) = HpPhase.spend(HpPhaseTimes.ASH_MS * 0.2);
        Assert.True(f > 0.5f && a == 0);
        Assert.Equal((0f, 1f), HpPhase.spend(HpPhaseTimes.ASH_MS));
        Assert.Equal(0f, HpPhase.ignite(HpPhaseTimes.IGNITE_AT).p);
        var mid = HpPhase.ignite(HpPhaseTimes.IGNITE_AT + HpPhaseTimes.IGNITE_MS * 0.35);
        Assert.True(mid.scale > 1.2f, $"swell {mid.scale}");
        var done = HpPhase.ignite(HpPhaseTimes.IGNITE_AT + HpPhaseTimes.IGNITE_MS);
        Assert.Equal(1f, done.p);
        Assert.Equal(1f, done.scale, 3);
        Assert.Equal(0f, done.ring_a, 3);
        Assert.True(HpPhaseTimes.IGNITE_AT < HpPhaseTimes.ASH_MS);   // the next lights as the last dies
    }

    [Fact]
    public void the_flare_runs_inner_to_outer_then_fades_and_the_sweep_glows_only_while_refilling() {
        Assert.Equal((0f, 0f), HpPhase.flare(HpPhaseTimes.FLARE_AT - 1));
        float h1 = HpPhase.flare(HpPhaseTimes.FLARE_AT + 100).head, h2 = HpPhase.flare(HpPhaseTimes.FLARE_AT + 300).head;
        Assert.True(h1 > 0 && h2 > h1 && h2 < 1);
        Assert.Equal(1f, HpPhase.flare(HpPhaseTimes.FLARE_AT + HpPhaseTimes.FLARE_MS).head, 3);
        Assert.Equal(1f, HpPhase.flare(HpPhaseTimes.FLARE_AT + HpPhaseTimes.FLARE_MS).a, 3);
        Assert.Equal(0f, HpPhase.flare(HpPhaseTimes.FLARE_AT + HpPhaseTimes.FLARE_MS + HpPhaseTimes.FLARE_FADE).a, 3);
        Assert.Equal(0f, HpPhase.sweep(HpBarAnim.REFILL_DELAY_MS - 1));
        Assert.Equal(1f, HpPhase.sweep(HpBarAnim.REFILL_DELAY_MS + 10));
        Assert.Equal(0f, HpPhase.sweep(HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS + HpPhaseTimes.SWEEP_FADE), 3);
    }

    [Fact]
    public void the_whole_transition_is_slow_and_epic_but_ends_within_four_seconds() {
        // Max 2026-11-29 on the mock: "the transition is slower ... the healthbar slowly climbs back up"
        Assert.InRange(HpPhaseTimes.END, 2500, 4000);
        Assert.InRange(HpBarAnim.REFILL_MS, 1400, 2200);
        // the order holds: burn, then the gem, then the strike and flare, then the climb, then the surge at full
        Assert.True(HpPhaseTimes.IGNITE_AT < HpPhaseTimes.STRIKE_AT);
        Assert.True(HpPhaseTimes.STRIKE_AT <= HpBarAnim.REFILL_DELAY_MS);
        Assert.Equal(HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS, HpPhaseTimes.SURGE_AT);
    }

    [Fact]
    public void the_surge_at_full_shines_along_the_blade_pulses_the_rim_and_shakes_briefly() {
        double a = HpPhaseTimes.SURGE_AT;
        Assert.True(float.IsNaN(HpPhase.surge(a - 1).shine));
        Assert.Equal(0f, HpPhase.surge(a - 1).pulse);
        var s1 = HpPhase.surge(a + 60);
        var s2 = HpPhase.surge(a + 200);
        Assert.InRange(s1.shine, 0f, 1f);
        Assert.True(s2.shine > s1.shine, "the shine runs left to right");
        Assert.True(HpPhase.surge(a + HpPhaseTimes.SURGE_MS * 0.4).pulse > 0.3f);
        // the shake is small and gone after SHAKE_MS
        for (double t = a; t < a + HpPhaseTimes.SURGE_MS; t += 7) {
            var x = HpPhase.surge(t);
            Assert.InRange(x.dx, -(float)HpPhaseTimes.SHAKE_PX, (float)HpPhaseTimes.SHAKE_PX);
            if (t - a >= HpPhaseTimes.SHAKE_MS) { Assert.Equal((0f, 0f), (x.dx, x.dy)); }
        }
        var end = HpPhase.surge(a + HpPhaseTimes.SURGE_MS);
        Assert.True(float.IsNaN(end.shine));
        Assert.Equal(0f, end.pulse);
        Assert.True(HpPhaseTimes.END >= a + HpPhaseTimes.SURGE_MS);
    }

    [Fact]
    public void each_form_has_its_own_fill_and_the_last_is_the_most_aggressive() {
        // no theme: jade, violet, blood
        var jade = HpPhase.fill(1, 3);
        var violet = HpPhase.fill(2, 3);
        var blood = HpPhase.fill(3, 3);
        Assert.Equal(HpBarColours.fill(HpTier.Normal), jade);
        Assert.Equal(jade, HpPhase.fill(1, 0));
        Assert.NotEqual(jade, violet);
        Assert.NotEqual(violet, blood);
        Assert.Equal(HpTheme.BLOOD, blood);
        static int red(uint c) => (int)(c >> 16) & 0xFF;
        Assert.True(red(blood.mid) > red(violet.mid) && red(blood.mid) > red(jade.mid));
    }

    [Fact]
    public void themed_bosses_start_in_their_colour_and_end_in_blood() {
        Assert.True(HpTheme.themed(130));
        var y1 = HpPhase.fill(1, 3, 130); var y2 = HpPhase.fill(2, 3, 130); var y3 = HpPhase.fill(3, 3, 130);
        Assert.NotEqual(HpTheme.JADE, y1);           // Yunalesca starts purple, not jade (Max)
        Assert.NotEqual(y1, y2);
        Assert.Equal(HpTheme.BLOOD, y3);
        static int blue(uint c) => (int)c & 0xFF;
        static int red(uint c) => (int)(c >> 16) & 0xFF;
        Assert.True(blue(y1.mid) > red(y1.mid) - 0x20 && red(y1.mid) > 0x80);   // purple: red and blue both high
        Assert.Equal(HpTheme.BLOOD, HpPhase.fill(2, 2, 132));                  // BFA ends in blood too
        Assert.NotEqual(HpTheme.BLOOD, HpPhase.fill(1, 1, 138));               // a one-form boss never shows blood
        Assert.Equal(HpPhase.fill(1, 1, 138), HpPhase.fill(1, 1, 136));        // Sin's parts share Sin's theme
        Assert.Equal(HpTheme.JADE, HpPhase.fill(1, 1, 999));                   // the default
        Assert.Equal(HpTheme.VIOLET, HpPhase.fill(2, 3, 999));
        // the game's ids carry 0x1000 (HpHerald.TITLES keys); live loop 3 found the theme missed them
        Assert.True(HpTheme.themed(0x1000 + 130));
        Assert.Equal(y1, HpPhase.fill(1, 3, 0x1000 + 130));
        Assert.Equal(HpTheme.JADE, HpPhase.fill(1, 1, 0x1000 + 999));
    }

    [Fact]
    public void the_refill_sweeps_after_the_delay_and_a_hit_meanwhile_still_lands() {
        var a = new HpBarAnim();
        a.update(24000, 24000, 0);
        a.update(0, 24000, 100);
        a.update(48000, 48000, 1000);                                       // new form
        Assert.Equal(0f, a.update(48000, 48000, 1000 + HpBarAnim.REFILL_DELAY_MS / 2).fill, 3);
        float early = a.update(48000, 48000, 1000 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS * 0.2).fill;
        float mid = a.update(48000, 48000, 1000 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS / 2).fill;
        Assert.InRange(early, 0.01f, 0.1f);                                 // a slow start (ease in-out): it climbs
        Assert.Equal(0.5f, mid, 2);
        // a hit to 0.5 during the delay: the fill never jumps above what is drawn, and ends at 0.5 when the climb ends
        // (review r1 M1: on the climb's clock, not a 0.45 s heal)
        var b = new HpBarAnim();
        b.update(24000, 24000, 0);
        b.update(48000, 48000, 100);
        HpBarFrame f = b.update(24000, 48000, 200);
        Assert.Equal(0f, f.fill, 3);
        Assert.True(b.update(24000, 48000, 200 + HpBarAnim.HEAL_MS + 1).fill < 0.05f);
        Assert.Equal(0.5f, b.update(24000, 48000, 100 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS).fill, 3);
    }

    // ---- review r1 M1: hits and heals during a new form's delay or climb keep the climb's clock and easing ----
    private const double CHG = 1000, DLY = HpBarAnim.REFILL_DELAY_MS, CLM = HpBarAnim.REFILL_MS;

    private static HpBarAnim FormChange() {
        var a = new HpBarAnim();
        a.update(24000, 24000, 0);
        a.update(48000, 48000, CHG);
        return a;
    }

    // the climb still runs: no mint lead over the blade, the count-up on, no chip
    private static void Climbing(HpBarAnim a, HpBarFrame f) {
        Assert.True(a.form_rising);
        Assert.False(a.form_cut);
        Assert.Equal(f.fill, f.lead, 4);
        Assert.Equal(f.fill, f.chip, 4);
    }

    [Fact]
    public void a_hit_during_the_delay_keeps_the_blade_empty_and_the_climb_on_its_clock() {
        var a = FormChange();
        HpBarFrame f = a.update(47000, 48000, CHG + 300);
        Assert.Equal(0f, f.fill, 4);
        Climbing(a, f);
        f = a.update(47000, 48000, CHG + DLY - 1);
        Assert.Equal(0f, f.fill, 3);                                         // still empty through the delay
        Climbing(a, f);
        f = a.update(47000, 48000, CHG + DLY + CLM * 0.2);
        Assert.InRange(f.fill, 0.01f, 0.1f);                                // the slow ease-in start, not a 0.45 s heal
        Climbing(a, f);
        f = a.update(47000, 48000, CHG + DLY + CLM / 2);
        Assert.Equal(47000 / 48000f / 2, f.fill, 2);
        f = a.update(47000, 48000, CHG + DLY + CLM - 1);
        Assert.True(a.form_rising);
        f = a.update(47000, 48000, CHG + DLY + CLM);
        Assert.Equal(47000 / 48000f, f.fill, 4);                            // reaches the moved target on time
        Assert.False(a.form_rising);
        Assert.False(a.form_cut);
    }

    [Fact]
    public void a_hit_mid_climb_keeps_the_climb_continuous_and_lands_on_time() {
        var a = FormChange();
        double mid = CHG + DLY + CLM / 2;
        float before = a.update(48000, 48000, mid).fill;
        HpBarFrame f = a.update(40000, 48000, mid);                          // 1/6 off, still above what is drawn
        Assert.Equal(before, f.fill, 3);                                    // no jump
        Climbing(a, f);
        float later = a.update(40000, 48000, mid + CLM / 4).fill;
        Assert.InRange(later, before + 0.05f, 40000 / 48000f);              // it keeps climbing
        Assert.Equal(HpBarText.count_up(40000, later, 40000 / 48000f), (int)System.Math.Round(40000 * (later / (40000 / 48000f))));
        Assert.True(a.form_rising);
        f = a.update(40000, 48000, CHG + DLY + CLM);
        Assert.Equal(40000 / 48000f, f.fill, 4);
        Assert.False(a.form_rising);
        Assert.False(a.form_cut);
    }

    [Fact]
    public void a_heal_mid_climb_keeps_the_climb_and_shows_no_lead() {
        var a = FormChange();
        double mid = CHG + DLY + CLM / 2;
        a.update(40000, 48000, mid - 400);                                   // a hit first
        float before = a.update(40000, 48000, mid).fill;
        HpBarFrame f = a.update(46000, 48000, mid);                          // then a heal
        Assert.Equal(before, f.fill, 3);
        Climbing(a, f);
        f = a.update(46000, 48000, mid + CLM / 4);
        Climbing(a, f);
        Assert.Equal(46000 / 48000f, a.update(46000, 48000, CHG + DLY + CLM).fill, 4);
        Assert.False(a.form_rising);
        Assert.False(a.form_cut);
    }

    [Fact]
    public void a_ko_mid_climb_drops_at_once_and_cuts_the_climb() {
        var a = FormChange();
        double mid = CHG + DLY + CLM / 2;
        float drawn = a.update(48000, 48000, mid).fill;
        HpBarFrame f = a.update(0, 48000, mid);
        Assert.Equal(0f, f.fill, 4);
        Assert.Equal(drawn, f.chip, 3);                                     // the lost part shows pale, then drains
        Assert.Equal(0f, f.lead, 4);
        Assert.False(a.form_rising);
        Assert.True(a.form_cut);                                            // no surge on an empty blade
        // a KO during the delay (nothing drawn yet) cuts it too
        var b = FormChange();
        b.update(0, 48000, CHG + 300);
        Assert.False(b.form_rising);
        Assert.True(b.form_cut);
        Assert.Equal(0f, b.update(0, 48000, CHG + DLY + CLM).fill, 4);
    }

    [Fact]
    public void a_second_form_change_mid_climb_starts_a_new_climb_from_empty() {
        var a = FormChange();
        double mid = CHG + DLY + CLM / 2;
        a.update(0, 48000, mid - 100);                                       // even after a cut climb
        Assert.True(a.form_cut);
        HpBarFrame f = a.update(60000, 60000, mid);
        Assert.Equal(0f, f.fill, 4);
        Climbing(a, f);
        f = a.update(60000, 60000, mid + DLY - 1);
        Assert.Equal(0f, f.fill, 3);
        Climbing(a, f);
        f = a.update(59000, 60000, mid + DLY + CLM / 2);                     // and a hit in the new climb keeps it too
        Climbing(a, f);
        Assert.Equal(59000 / 60000f, a.update(59000, 60000, mid + DLY + CLM).fill, 4);
        Assert.False(a.form_rising);
        Assert.False(a.form_cut);
    }

    // ---- particles: deterministic and inside their areas ----
    [Fact]
    public void shards_fly_from_the_blade_fall_and_fade_and_are_the_same_every_run() {
        int shown = 0;
        for (int k = 0; k < HpPhaseTimes.SHARD_COUNT; k++) {
            HpShard a = HpPhase.shard(k, 150, 100, 200, 500, 1), b = HpPhase.shard(k, 150, 100, 200, 500, 1);
            Assert.Equal(a, b);
            if (a.a <= 0) { continue; }
            shown++;
            Assert.InRange(a.x, 100 - 20, 300 + 20);
            Assert.True(a.y < 500, "thrown up first");
            Assert.InRange(a.a, 0f, 1f);
        }
        Assert.True(shown >= HpPhaseTimes.SHARD_COUNT / 2);
        for (int k = 0; k < HpPhaseTimes.SHARD_COUNT; k++) { Assert.Equal(0f, HpPhase.shard(k, HpPhase.SHATTER_MS, 100, 200, 500, 1).a); }
        Assert.Equal(0f, HpPhase.shard(0, -1, 100, 200, 500, 1).a);
    }

    [Fact]
    public void embers_rise_off_the_old_title_and_flare_sparks_follow_the_head() {
        int shown = 0;
        for (int k = 0; k < HpPhaseTimes.EMBER_COUNT; k++) {
            HpSpark e = HpPhase.ember(k, 250, 400, 300, 100, 1);
            if (e.a <= 0) { continue; }
            shown++;
            Assert.InRange(e.x, 400 - 6, 700 + 6);
            Assert.True(e.y < 100);
        }
        Assert.True(shown > 3, $"{shown} embers");
        for (int k = 0; k < HpPhaseTimes.EMBER_COUNT; k++) { Assert.Equal(0f, HpPhase.ember(k, 2000, 400, 300, 100, 1).a); }
        float head = HpPhase.flare(HpPhaseTimes.FLARE_AT + 300).head;
        for (int k = 0; k < HpPhaseTimes.FLARE_SPARKS; k++) {
            HpSpark f = HpPhase.flare_spark(k, HpPhaseTimes.FLARE_AT + 300, 0, 1000, 50, 1);
            if (f.a > 0) { Assert.InRange(f.x, 0, head * 1000 + 0.5f); }
        }
    }
}
