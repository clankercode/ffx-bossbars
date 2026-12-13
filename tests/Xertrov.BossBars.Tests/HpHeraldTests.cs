// Lane epicbar: the Herald look's pure parts (HpHerald.Pure.cs): epithets, gems per stage, the final-form switch, the
// banner's geometry and minimum width, the blade's band clip, and the sparks' budget (no per-frame allocation).

namespace Xertrov.BossBars.Tests;

using System.Numerics;
using Xunit;

[Collection("HpHerald.final_style")]
public class HpHeraldTests {
    private static HpBarData Boss(int id, int stage, int stages, int hp = 100, int max = 100, string name = "Yunalesca") =>
        new(4, name, hp, max, stage, stages, monster_id: id);

    private const int YUNALESCA = 0x1000 + 130, MINDY = 0x1000 + 180, SANDY = 0x1000 + 179, CINDY = 0x1000 + 178,
                      BFA = 0x1000 + 132, SIN = 0x1000 + 138;

    [Theory]
    [InlineData(163, "WINGS")]
    [InlineData(164, "FLAME")]
    [InlineData(165, "THUNDER")]
    [InlineData(166, "ICE")]
    [InlineData(167, "KING")]
    [InlineData(168, "SORROW")]
    [InlineData(169, "BLADE")]
    public void yu_yevons_aeons_keep_sin_only_bars_and_their_epithets(int id, string title) {
        Assert.Equal(1, HpBarIds.rank(0x1000 + id, inside_sin: true));
        Assert.Equal(int.MaxValue, HpBarIds.rank(0x1000 + id, inside_sin: false));
        Assert.Equal(title + " IN THRALL", HpHerald.epithet_of(0x1000 + id));
    }

    [Fact]
    public void every_main_bar_boss_has_a_short_upper_case_epithet() {
        foreach (int id in new[] { YUNALESCA, 0x1000 + 136, 0x1000 + 137, SIN, 0x1000 + 140, 0x1000 + 131, BFA, 0x1000 + 176,
                                   0x1000 + 163, 0x1000 + 169, MINDY }) {
            string? e = HpHerald.epithet_of(id);
            Assert.NotNull(e);
            Assert.Equal(e!.ToUpperInvariant(), e);
            Assert.InRange(e.Length, 4, HpHerald.TITLE_MAX);
        }
        Assert.Equal("FIRST HIGH SUMMONER", HpHerald.epithet_of(YUNALESCA));
        Assert.Equal("THE MAGUS SISTERS", HpHerald.epithet_of(MINDY));
        Assert.Null(HpHerald.epithet_of(0x1000 + 1));   // no row: the name alone
    }

    // Max's locked lines (2026-12-04, lane darktitles2); ids checked against research/ffx/2026-12-02-optional-boss-bar-ids.md.
    // Dark Ixion's row is his first encounter's line and the one for a battle whose id was not read: his second
    // encounter has its own (dark_ixions_line_follows_the_battle_id)
    [Theory]
    [InlineData(334, "SHADOW OVER BESAID")]         // Dark Valefor
    [InlineData(335, "FURY OF THE BURNING SANDS")]  // Dark Ifrit
    [InlineData(336, "THUNDER STALLION")]           // Dark Ixion
    [InlineData(337, "QUEEN OF ENDLESS WINTER")]    // Dark Shiva
    [InlineData(338, "DEVOURER OF DREAMS")]         // Dark Bahamut
    [InlineData(339, "SORROW UNBOUND")]             // Dark Anima
    [InlineData(340, "IF YOU HAVE TO ASK")]         // Dark Yojimbo
    public void each_dark_aeon_has_its_locked_epithet_within_the_title_width(int mid, string expected) {
        string? e = HpHerald.epithet_of(0x1000 + mid);
        Assert.Equal(expected, e);
        Assert.InRange(e!.Length, 4, HpHerald.TITLE_MAX);
        // the widest existing epithet (Yunalesca's second form) is the fit reference
        Assert.True(e.Length <= HpHerald.title_of(YUNALESCA, 2)!.Length);
    }

    // ---- lane darktitles2: Dark Ixion's two encounters share actor m336 and are not in-battle forms (one stage), so the
    // row cannot tell them apart. The game's battle id does (BattleScene.cs, MsGetBattleScene; the `battle_scene` of
    // battle_start): 0x012F0046 is the scripted first encounter (Kami03_70), 0x012F0047 the re-encounter (Kami03_71),
    // research/ffx/2026-12-03-dark-yojimbo-streak.md §5 ----
    private const int IXION = 0x1000 + 336, IXION_FIRST = 0x012F0046, IXION_SECOND = 0x012F0047;

    [Theory]
    [InlineData(IXION_FIRST, "THUNDER STALLION")]          // the first encounter: his row
    [InlineData(IXION_SECOND, "LIGHTNING STRIKES TWICE")]  // the second: its own line
    [InlineData(0, "THUNDER STALLION")]                    // the battle's id was not read: the row is the fallback
    [InlineData(IXION_SECOND + 1, "THUNDER STALLION")]     // a battle id with no line for him: the fallback too
    public void dark_ixions_line_follows_the_battle_id(int scene, string want) {
        Assert.Equal(want, HpHerald.title_of(IXION, 1, scene));
        Assert.Equal(want, HpHerald.epithet(new HpBarData(4, "Dark Ixion", 1200000, 1200000, 1, 0, monster_id: IXION, scene: scene)));
        // the id picks a listed monster's line only: another boss in such a battle keeps its own
        Assert.Equal("FIRST HIGH SUMMONER", HpHerald.title_of(YUNALESCA, 1, scene));
    }

    [Fact]
    public void the_battles_id_reaches_the_bar_and_stays_with_that_battle() {
        var m = new HpBarsModel();
        m.battle_start(IXION_SECOND);
        m.update([new HpBarActor(4, IXION, 1300000, 1300000, "Dark Ixion")]);
        Assert.Equal(IXION_SECOND, m.data!.main.scene);
        Assert.Equal("LIGHTNING STRIKES TWICE", HpHerald.epithet(m.data.main));
        Assert.Equal("LIGHTNING STRIKES TWICE", HpGroup.lead_epithet(m.data.main, HpGroup.of(m.data)));   // what the banner draws
        m.update([new HpBarActor(4, IXION, 900000, 1300000, null)]);   // a later read carries it
        Assert.Equal("LIGHTNING STRIKES TWICE", HpHerald.epithet(m.data!.main));
        m.battle_end();
        Assert.Equal("LIGHTNING STRIKES TWICE", HpHerald.epithet(m.data!.main));   // the bars fade on their line
        // the next battle, its id not read: nothing of the last one carries over
        m.battle_start();
        m.update([new HpBarActor(4, IXION, 1200000, 1200000, "Dark Ixion")]);
        Assert.Equal(0, m.data!.main.scene);
        Assert.Equal("THUNDER STALLION", HpHerald.epithet(m.data.main));
        m.drop();
        m.battle_start(IXION_FIRST);
        m.update([new HpBarActor(4, IXION, 1200000, 1200000, "Dark Ixion")]);
        Assert.Equal("THUNDER STALLION", HpHerald.epithet(m.data!.main));
    }

    [Fact]
    public void an_encounter_line_keeps_the_title_rules_and_is_nobody_elses() {
        var taken = new HashSet<string>(HpHerald.titles().SelectMany(t => t.titles));
        foreach ((int id, string e) in HpHerald.encounter_titles()) {
            Assert.Equal(e.ToUpperInvariant(), e);
            Assert.InRange(e.Length, 4, HpHerald.TITLE_MAX);
            Assert.DoesNotContain("  ", e);
            Assert.True(taken.Add(e), $"{e}: also a form's line, or twice among the encounters");
            Assert.NotNull(HpHerald.title_of(id));   // the row the line falls back on when the battle's id was not read
        }
    }

    // lane bosslist3
    [Theory]
    [InlineData(158, "BANE OF THE SALVAGE CREW")]      // Klikk
    [InlineData(159, "FIRST SPAWN OF SIN")]            // Sinspawn Ammes
    [InlineData(109, "DWELLER IN THE DROWNED RUINS")]  // Geosgaeno
    [InlineData(114, "SPAWN OF THE OPEN SEA")]         // Sinspawn Echuilles
    [InlineData(101, "TERROR OF THE FLOODED HALL")]    // Tros
    [InlineData(113, "THE CALAMITY STIRS")]            // Sin, the ferry fin
    [InlineData(153, "ELDER OF THE KILIKA WOODS")]     // Lord Ochu
    [InlineData(212, "BRUTE OF THE GUADO GUARD")]      // Wendigo
    [InlineData(229, "THE CALM LANDS' ROGUE MACHINA")]  // Defender X
    [InlineData(254, "WINGS OF A RIVAL SUMMONER")]     // Isaaru's Pterya, Belgemine's Valefor
    [InlineData(284, "FLAME OF A RIVAL SUMMONER")]     // Grothia, Ifrit
    [InlineData(285, "THUNDER OF A RIVAL SUMMONER")]   // Belgemine's Ixion
    [InlineData(286, "ICE OF A RIVAL SUMMONER")]       // Belgemine's Shiva
    [InlineData(287, "MAJESTY OF A RIVAL SUMMONER")]   // Spathi, Bahamut
    [InlineData(288, "THE BLADE FOR HIRE")]            // Yojimbo: the cavern, Belgemine
    [InlineData(265, "SORROW OF A RIVAL SUMMONER")]    // Belgemine's Anima
    public void the_remaining_bosses_have_their_epithet_on_the_right_monster(int mid, string expected) {
        // lane bosslist3. Four of these rows existed under the ids the old BossIds comments named (101 "Geosgaeno",
        // 109 "Klikk", 113 "Echuilles", 114 "Ammes"); `ffx monster list` shows those ids are Tros, Geosgaeno, Sin
        // and Echuilles, so each row sits on its own boss now and Tros and the ferry fin have their own.
        string? e = HpHerald.epithet_of(0x1000 + mid);
        Assert.Equal(expected, e);
        Assert.InRange(e!.Length, 4, HpHerald.TITLE_MAX);
        Assert.True(e.Length <= HpHerald.title_of(YUNALESCA, 2)!.Length);   // the fit reference
    }

    [Fact]
    public void the_model_carries_the_monster_id_so_the_banner_finds_the_epithet() {
        var m = new HpBarsModel();
        m.battle_start();
        m.update([new HpBarActor(4, YUNALESCA, 24000, 24000, "Yunalesca")]);
        Assert.Equal(YUNALESCA, m.data!.main.monster_id);
        Assert.Equal("FIRST HIGH SUMMONER", HpHerald.epithet(m.data.main));
        var mg = new HpBarsModel();
        mg.battle_start();
        mg.update([new HpBarActor(4, MINDY, 2000, 2000, "Mindy"), new HpBarActor(5, SANDY, 2000, 2000, "Sandy"),
                   new HpBarActor(6, CINDY, 2000, 2000, "Cindy"), new HpBarActor(7, 0x1000 + 174, 65535, 65535, "Yu Pagoda")]);
        Assert.Equal(MINDY, mg.data!.main.monster_id);
        Assert.Equal([SANDY, CINDY], mg.data.co.Select(h => h.monster_id));   // lane multiboss: co-bosses
        Assert.Equal([0x1000 + 174], mg.data.helpers.Select(h => h.monster_id));   // the Pagoda (pagodabars)
    }

    [Theory]
    [InlineData(1, new[] { HpGem.Current, HpGem.Sealed, HpGem.Sealed })]
    [InlineData(2, new[] { HpGem.Spent, HpGem.Current, HpGem.Sealed })]
    [InlineData(3, new[] { HpGem.Spent, HpGem.Spent, HpGem.Current })]
    public void gems_per_stage_spent_current_sealed(int stage, HpGem[] want) {
        for (int i = 1; i <= 3; i++) { Assert.Equal(want[i - 1], HpHerald.gem(i, stage, 3)); }
    }

    [Fact]
    public void the_final_form_switches_the_epithet_and_only_a_boss_with_forms_has_one() {
        Assert.False(HpHerald.final_form(Boss(YUNALESCA, 1, 3)));
        Assert.False(HpHerald.final_form(Boss(YUNALESCA, 2, 3)));
        Assert.True(HpHerald.final_form(Boss(YUNALESCA, 3, 3)));
        Assert.Equal("WARDEN OF THE FINAL SUMMONING", HpHerald.epithet(Boss(YUNALESCA, 2, 3)));
        Assert.Equal("MOTHER OF THE CALM", HpHerald.epithet(Boss(YUNALESCA, 3, 3)));
        Assert.True(HpHerald.final_form(Boss(BFA, 2, 2)));
        // one form (Sin) or unknown forms: never "final", no gems
        Assert.False(HpHerald.final_form(Boss(SIN, 1, 0)));
        Assert.False(HpHerald.final_form(Boss(SIN, 1, 1)));
        Assert.False(HpHerald.has_gems(Boss(SIN, 1, 0)));
        Assert.Equal("THE ENDLESS CALAMITY", HpHerald.epithet(Boss(SIN, 1, 0)));
    }

    [Fact]
    public void a_form_change_seen_by_the_model_reaches_the_final_form() {
        var m = new HpBarsModel();
        m.battle_start();
        m.update([new HpBarActor(4, YUNALESCA, 24000, 24000, "Yunalesca")]);
        m.update([new HpBarActor(4, YUNALESCA, 48000, 48000, "Yunalesca")]);
        Assert.False(HpHerald.final_form(m.data!.main));
        m.update([new HpBarActor(4, YUNALESCA, 60000, 60000, "Yunalesca")]);
        Assert.True(HpHerald.final_form(m.data!.main));
        Assert.Equal(HpGem.Spent, HpHerald.gem(2, m.data.main.stage, m.data.main.stages));
    }

    [Fact]
    public void notches_give_way_to_the_gem_seat() {
        Assert.Equal([0.25f, 0.75f], HpHerald.notches(true).ToArray());
        Assert.Equal([0.25f, 0.5f, 0.75f], HpHerald.notches(false).ToArray());
    }

    [Fact]
    public void gems_are_centred_30_apart_inside_their_seat() {
        Assert.Equal(930, HpHerald.gem_x(960, 1, 3, 1), 3);
        Assert.Equal(960, HpHerald.gem_x(960, 2, 3, 1), 3);
        Assert.Equal(990, HpHerald.gem_x(960, 3, 3, 1), 3);
        Assert.Equal(945, HpHerald.gem_x(960, 1, 2, 1), 3);
        float half = HpHerald.seat_half(3, 1);
        Assert.True(990 + HpHerald.GEM_R_CURRENT * 0.8f < 960 + half - 10, "the last gem sits inside the seat's flat top");
    }

    [Fact]
    public void the_banner_fits_the_plate_height_at_every_size() {
        // everything drawn in the plate stays between its top and H: the epithet's cap top, the blade, the notch ticks
        Assert.True(HpHerald.EPITHET_BASE - HpHerald.EPITHET_PX * HpHerald.CINZEL.asc >= 0);
        Assert.True(HpHerald.NAME_BASE < HpHerald.BLADE_Y0 - HpHerald.RIM);
        Assert.True(HpHerald.NUM_BASE < HpHerald.BLADE_Y0 - HpHerald.RIM);
        Assert.True(HpHerald.BLADE_Y1 + HpHerald.NOTCH_GAP + HpHerald.NOTCH_H <= HpBarLayout.H);
        Assert.Equal(102, HpBarLayout.H);
    }

    [Fact]
    public void the_minimum_width_keeps_the_name_clear_of_the_numbers() {
        float s = 1;
        // "BRASKA'S FINAL AEON" in Cinzel 36 + 3.6 spacing is about 560 px; "120,000 / 120,000" about 150
        float name_w = 560, nums_w = 150;
        float need = HpHerald.need_w(name_w, nums_w, s);
        Assert.True(need >= HpBarLayout.MIN_W);
        float ns = HpHerald.name_scale(need, name_w, nums_w, s);
        Assert.Equal(HpHerald.NAME_MIN_SCALE, ns, 3);
        // at that width the scaled name's right end + the gap stays left of the numbers' left end
        float name_right = need / 2 + ns * name_w / 2, nums_left = need - HpHerald.NUM_INSET - nums_w;
        Assert.True(name_right + HpHerald.NAME_GAP <= nums_left + 0.01f, $"{name_right} vs {nums_left}");
        // the widest plate shows it at full size
        Assert.Equal(1, HpHerald.name_scale(HpBarLayout.MAX_W, name_w, nums_w, s), 3);
        // numbers off: only the name counts
        Assert.Equal(HpBarLayout.MIN_W, HpHerald.need_w(300, 0, s), 3);
    }

    [Fact]
    public void the_rules_run_from_the_name_out_and_vanish_when_too_short() {
        var r = HpHerald.rule(960, 490, 140, -1, 1)!.Value;
        Assert.Equal(960 - 140 - HpHerald.RULE_NAME_GAP, r.inner, 3);
        Assert.Equal(960 - 490 + HpHerald.RULE_END_INSET, r.outer, 3);
        var q = HpHerald.rule(960, 490, 140, 1, 1)!.Value;
        Assert.Equal(960 + 140 + HpHerald.RULE_NAME_GAP, q.inner, 3);
        Assert.Null(HpHerald.rule(960, 240, 160, 1, 1));   // a narrow plate with a long name: no rule
    }

    [Fact]
    public void the_band_clip_cuts_the_blade_at_the_fill_and_keeps_the_tip() {
        Span<Vector2> blade = stackalloc Vector2[6], o = stackalloc Vector2[8];
        HpHerald.blade(blade, 470, 1450, 247, 263, 16);
        // a fill to x 700: the left tip, the top and bottom edges cut at 700
        int n = HpHerald.band(blade, 469, 700, o);
        Assert.Equal(5, n);
        float minx = float.MaxValue, maxx = float.MinValue;
        for (int i = 0; i < n; i++) { minx = MathF.Min(minx, o[i].X); maxx = MathF.Max(maxx, o[i].X); }
        Assert.Equal(470, minx, 3);
        Assert.Equal(700, maxx, 3);
        // a sliver inside the tip narrows to the point
        n = HpHerald.band(blade, 470, 474, o);
        Assert.InRange(n, 3, 8);
        for (int i = 0; i < n; i++) { Assert.InRange(o[i].Y, 251, 259); }
        // an empty band
        Assert.Equal(0, HpHerald.band(blade, 800, 800, o));
        Assert.Equal(0, HpHerald.band(blade, 1500, 1600, o));
    }

    [Fact]
    public void the_lead_edge_is_as_tall_as_the_blade_at_its_x_and_gone_at_full_hp() {
        // r1 L1: blade 470..1450, tips 16 long, half-height 8. At full HP fx = x1 (the point): no marker at all
        Assert.Equal(0, HpHerald.half_at(470, 1450, 1450, 16, 8));
        Assert.Equal(8, HpHerald.half_at(470, 1450, 900, 16, 8));
        Assert.Equal(8, HpHerald.half_at(470, 1450, 1434, 16, 8));
        Assert.Equal(4, HpHerald.half_at(470, 1450, 1442, 16, 8), 3);
        Assert.Equal(2, HpHerald.half_at(470, 1450, 474, 16, 8), 3);
        Assert.Equal(0, HpHerald.half_at(470, 1450, 1460, 16, 8));
        // never taller than the blade itself at that x
        Span<Vector2> blade = stackalloc Vector2[6], o = stackalloc Vector2[8];
        HpHerald.blade(blade, 470, 1450, 247, 263, 16);
        for (float x = 1430; x < 1450; x += 0.5f) {
            int n = HpHerald.band(blade, x - 0.01f, x + 0.01f, o);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < n; i++) { lo = MathF.Min(lo, o[i].Y); hi = MathF.Max(hi, o[i].Y); }
            Assert.True(255 - HpHerald.half_at(470, 1450, x, 16, 8) >= lo - 0.05f, $"x {x}");
            Assert.True(255 + HpHerald.half_at(470, 1450, x, 16, 8) <= hi + 0.05f, $"x {x}");
        }
    }

    [Fact]
    public void band_y_cuts_the_ember_into_horizontal_strips() {
        Span<Vector2> blade = stackalloc Vector2[6], o = stackalloc Vector2[8];
        HpHerald.blade(blade, 470, 1450, 247, 263, 16);
        int n = HpHerald.band_y(blade, 249.4f, 258.2f, o);
        Assert.InRange(n, 4, 8);
        for (int i = 0; i < n; i++) { Assert.InRange(o[i].Y, 249.4f - 0.001f, 258.2f + 0.001f); }
        Assert.Equal(0, HpHerald.band_y(blade, 250, 250, o));
        Assert.Equal(0, HpHerald.band_y(blade, 270, 280, o));
    }

    [Fact]
    public void the_rim_is_the_blade_grown_by_three_with_tips_four_out() {
        Span<Vector2> rim = stackalloc Vector2[6];
        HpHerald.blade(rim, 470, 1450, 247, 263, 16, 3);
        Assert.Equal(new Vector2(466, 255), rim[0]);
        Assert.Equal(new Vector2(1454, 255), rim[3]);
        Assert.Equal(244, rim[1].Y, 3);
        Assert.Equal(266, rim[4].Y, 3);
    }

    [Fact]
    public void sparks_stay_over_the_chip_rise_and_fade_and_allocate_nothing() {
        Assert.Equal(14, HpSparks.COUNT);
        float x0 = 1000, x1 = 1200, top = 247;
        for (double t = 0; t < 3000; t += 37) {
            for (int i = 0; i < HpSparks.COUNT; i++) {
                HpSpark sp = HpSparks.at(i, t, x0, x1, top, 1);
                Assert.InRange(sp.x, x0 - 4, x1 + 4);
                Assert.InRange(sp.y, top - HpHerald.SPARK_RISE - 2.01f, top - 1.99f);
                Assert.InRange(sp.a, 0, 1);
                Assert.InRange(sp.r, 0.8f, 2.6f);
            }
        }
        // the budget: sampling every spark for a frame allocates nothing (static tables, struct results)
        float sum = 0;
        void frames() {
            sum = 0;
            for (int f = 0; f < 600; f++) {
                for (int i = 0; i < HpSparks.COUNT; i++) { sum += HpSparks.at(i, f * 16.7, x0, x1, top, 1).a; }
            }
        }
        Action body = frames;
        body();
        Assert.Equal(0, AllocWindow.bytes(() => body));
        Assert.True(sum > 0);
    }

    [Fact]
    public void each_spark_fades_in_from_nothing_peaks_mid_rise_and_fades_out_at_the_top() {
        // r1 N1: one spark's life, sampled every ms over more than two periods (700-1300 ms): at the start of its rise
        // (lowest y) and at its top (highest) it is near invisible; it peaks in between
        for (int i = 0; i < HpSparks.COUNT; i++) {
            float lo_y = float.MinValue, hi_y = float.MaxValue, a_lo = 0, a_hi = 0, a_max = 0, y_max = 0;
            for (double t = 0; t < 3000; t += 1) {
                HpSpark sp = HpSparks.at(i, t, 0, 100, 250, 1);
                if (sp.y > lo_y) { lo_y = sp.y; a_lo = sp.a; }
                if (sp.y < hi_y) { hi_y = sp.y; a_hi = sp.a; }
                if (sp.a > a_max) { a_max = sp.a; y_max = sp.y; }
            }
            Assert.True(a_max > 0.3f, $"spark {i} peak {a_max}");
            Assert.True(a_lo < 0.1f * a_max, $"spark {i} at its start {a_lo} vs peak {a_max}");
            Assert.True(a_hi < 0.1f * a_max, $"spark {i} at its top {a_hi} vs peak {a_max}");
            Assert.InRange(y_max, hi_y + 1, lo_y - 1);
        }
    }

    [Fact]
    public void sparks_differ_from_each_other_and_move_over_time() {
        HpSpark a0 = HpSparks.at(0, 0, 0, 100, 50, 1), b0 = HpSparks.at(1, 0, 0, 100, 50, 1);
        Assert.NotEqual(a0.x, b0.x);
        HpSpark a1 = HpSparks.at(0, 200, 0, 100, 50, 1);
        Assert.NotEqual(a0.y, a1.y);
    }

    [Fact]
    public void face_metrics_put_the_baseline_ascent_below_the_top() {
        Assert.Equal(36 * 1.348f, HpHerald.CINZEL.size(36), 3);
        Assert.Equal(58 - 36 * 0.976f, HpHerald.CINZEL.top(58, 36), 3);
        Assert.Equal(21 * 1.2f, HpHerald.BARLOW.size(21), 3);
    }

    // ---- lane nametint: the boss name's lower stops lean toward the form's theme (Max's pick B) ----
    [Fact]
    public void name_tint_moves_the_lower_stops_toward_the_theme() {
        (uint top, uint mid, uint _) = HpTheme.BLOOD;
        (uint low, uint bottom) = HpHerald.name_tint(top, mid);
        Assert.Equal(HpPhase.mix(HpHerald.NAME_LOW, top, HpHerald.NAME_LOW_TINT), low);
        Assert.Equal(HpPhase.mix(HpHerald.NAME_BOTTOM, mid, HpHerald.NAME_BOTTOM_TINT), bottom);
        // the red channel rises toward crimson, blue falls: the stop really moved toward the theme
        Assert.True(((bottom >> 16) & 0xFF) > ((HpHerald.NAME_BOTTOM >> 16) & 0xFF));
        Assert.True((bottom & 0xFF) < (HpHerald.NAME_BOTTOM & 0xFF));
        Assert.InRange(HpHerald.NAME_LOW_TINT, 0.1f, 0.3f);
        Assert.InRange(HpHerald.NAME_BOTTOM_TINT, 0.3f, 0.5f);
    }

    [Fact]
    public void name_tint_of_the_silver_itself_is_todays_ramp() {
        (uint low, uint bottom) = HpHerald.name_tint(HpHerald.NAME_LOW, HpHerald.NAME_BOTTOM);
        Assert.Equal(HpHerald.NAME_LOW, low);
        Assert.Equal(0xAEB5D6u, bottom);
        Assert.Equal(0xAEB5D6u, HpHerald.NAME_BOTTOM);
        Assert.Equal(0xE6E9F6u, HpHerald.NAME_MID);
    }

    [Fact]
    public void name_tint_differs_per_theme() {
        var seen = new HashSet<uint>();
        foreach (var (t, m, _) in new[] { HpTheme.JADE, HpTheme.VIOLET, HpTheme.BLOOD }) {
            Assert.True(seen.Add(HpHerald.name_tint(t, m).bottom));
        }
    }
}
