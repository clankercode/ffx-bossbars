// Lane hpbars1: the boss HP bar's pure half (HpBars.Pure.cs) - which actors get a bar, the main/helper pick,
// form changes (Yunalesca 3, BFA 2), the chip hold + drain, heal and refill, colour tiers, the HP numbers (shown from
// the first frame, Max 2026-11-29; F7 hpbars.hp_numbers hides them), the fade, and the layout clear of FFX's battle UI
// and our OSD (before and after lane bossstats2 moves it left) at 720p, 1080p and 1260p.

namespace Xertrov.BossBars.Tests;

using Xunit;

public class HpBarsTests {
    private const int YUNALESCA = 0x1000 + 130, OMNIS = 0x1000 + 131, BFA = 0x1000 + 132, SIN = 0x1000 + 138,
                      GENAIS = 0x1000 + 139, YU_YEVON = 0x1000 + 176, VALEFOR_E = 0x1000 + 163, MORTIPHASM = 0x1000 + 106,
                      PAGODA_L = 0x1000 + 174, PAGODA_R = 0x1000 + 173, NISHIDA = 0x1000 + 274, MINDY = 0x1000 + 180,
                      SANDY = 0x1000 + 179, CINDY = 0x1000 + 178, CID = 0x1000 + 149, LEFT_FIN = 0x1000 + 136,
                      SEYMOUR_FLUX = 0x1000 + 142, SINSCALE = 0x1000 + 116;
    private const int DINGO = 0x1000 + 9; // Use the archive's Dingo ID (m009), not the old m005 fixture.

    private static HpBarActor A(int slot, int id, int hp, int max, string? name = null) =>
        new(slot, id, hp, max, name ?? $"m{id - 0x1000}");

    private static HpBarsModel started() { var m = new HpBarsModel(); m.battle_start(); return m; }

    // ---- table ----

    [Fact]
    public void phase_one_bosses_are_listed_but_regular_fiends_and_props_are_not() {
        foreach (int id in new[] { YUNALESCA, OMNIS, BFA, SIN, YU_YEVON, LEFT_FIN, 0x1000 + 137, 0x1000 + 140 }) {
            Assert.Equal(1, HpBarIds.rank(id, false));
        }
        Assert.Equal(2, HpBarIds.rank(GENAIS, false));
        // lane pagodabars (Max 2026-12-01): the Yu Pagodas got bars; the other props still get none
        foreach (int id in new[] { MORTIPHASM, NISHIDA, CID, DINGO, SINSCALE }) {
            Assert.False(HpBarIds.listed(id, true));
        }
    }

    // ---- lane optbars: optional and earlier bosses ----

    [Theory]
    [InlineData(249)] // Mira, nagi05_10
    [InlineData(250)] // Belgemine, lmyt01_05
    public void yojimbo_gets_the_main_bar_without_his_summoner_or_koma_inu(int summoner) {
        var m = started();
        m.update([A(20, 0x1000 + summoner, 10, 10), A(21, 0x1000 + 288, 33000, 33000, "Yojimbo"),
                  A(22, 0x1000 + 266, 1, 1)]);
        Assert.Equal("Yojimbo", m.data?.main.name);
        Assert.Equal(21, m.data!.main.slot);
        Assert.Empty(m.data.co);
        Assert.Empty(m.data.helpers);
    }

    [Theory]
    [InlineData(99)] [InlineData(100)] [InlineData(105)] [InlineData(109)] // Weapons, Neslug, Geosgaeno
    [InlineData(254)] [InlineData(265)] [InlineData(284)] [InlineData(285)] [InlineData(286)] [InlineData(287)]
    [InlineData(276)] [InlineData(277)] [InlineData(279)] [InlineData(281)] [InlineData(282)] [InlineData(283)]
    [InlineData(292)] [InlineData(293)] [InlineData(294)] [InlineData(295)] [InlineData(296)] [InlineData(297)]
    [InlineData(298)] [InlineData(299)] [InlineData(300)] [InlineData(301)] [InlineData(302)] [InlineData(303)]
    [InlineData(304)] [InlineData(305)] [InlineData(306)] [InlineData(307)] [InlineData(308)] [InlineData(309)]
    [InlineData(310)] [InlineData(311)] [InlineData(312)] [InlineData(313)] [InlineData(314)] [InlineData(315)]
    [InlineData(316)] [InlineData(317)] [InlineData(318)] // Arena creations
    [InlineData(334)] [InlineData(335)] [InlineData(336)] [InlineData(337)] [InlineData(338)] [InlineData(339)] [InlineData(340)]
    public void optional_bosses_get_main_bars_without_a_pagoda(int monster) {
        var m = started();
        m.update([A(20, 0x1000 + monster, 20000, 20000)]);
        Assert.Equal(0x1000 + monster, m.data?.main.monster_id);
    }

    [Theory]
    [InlineData(101)] [InlineData(102)] [InlineData(104)] [InlineData(110)] [InlineData(111)]
    [InlineData(112)] [InlineData(113)] [InlineData(114)] [InlineData(117)] [InlineData(119)]
    [InlineData(120)] [InlineData(121)] [InlineData(122)] [InlineData(126)] [InlineData(128)]
    [InlineData(129)] [InlineData(153)] [InlineData(158)] [InlineData(159)] [InlineData(170)]
    [InlineData(212)] [InlineData(229)]
    public void earlier_bosses_get_main_bars(int monster) {
        var m = started();
        m.update([A(20, 0x1000 + monster, 2000, 2000)]);
        Assert.Equal(0x1000 + monster, m.data?.main.monster_id);
    }

    [Theory]
    [InlineData(344, 345, 346)] // Penance
    [InlineData(280, 272, 273)] // Ultima Buster
    public void boss_parts_get_helper_bars_not_co_boss_bars(int boss, int part1, int part2) {
        var m = started();
        m.update([A(20, 0x1000 + boss, 20000, 20000), A(21, 0x1000 + part1, 1000, 1000), A(22, 0x1000 + part2, 1000, 1000)]);
        Assert.Equal(0x1000 + boss, m.data?.main.monster_id);
        Assert.Empty(m.data!.co);
        Assert.Equal(new[] { 21, 22 }, m.data.helpers.Select(h => h.slot));
    }

    // ---- lane pagodabars: the Yu Pagodas' helper bars ----

    [Fact]
    public void the_pagodas_are_listed_inside_sin_only_and_rank_after_the_boss_and_its_helpers() {
        foreach (int id in new[] { PAGODA_L, PAGODA_R }) {
            Assert.Equal(3, HpBarIds.rank(id, inside_sin: true));
            Assert.False(HpBarIds.listed(id, inside_sin: false));
            Assert.True(HpBarIds.is_pagoda(id));
        }
        Assert.True(HpBarIds.rank(PAGODA_L, true) > HpBarIds.rank(CINDY, true));
        Assert.True(HpBarIds.rank(PAGODA_L, true) > HpBarIds.rank(BFA, true));
    }

    [Fact]
    public void a_pagoda_never_takes_the_main_bar() {
        // a read where only the Pagodas are seen (the boss not yet in it) latches nothing; the boss then takes the main bar
        var m = started();
        m.update([A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.Null(m.data);
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.Equal(BFA, m.data!.main.monster_id);
        Assert.Equal(-1, HpBarsModel.pick([A(21, PAGODA_L, 5000, 5000)], inside_sin: true));
    }

    [Fact]
    public void the_pagoda_bars_say_left_and_right_as_the_game_does() {
        // the game names both "Yu Pagoda"; its battle lines say "The left Yu Pagoda moves!" when m174 (slot 21 in
        // sins06_00) acts and "The right ..." for m173 (pt00's events, 2026-12-01: 32/32 and 30/30 pairs)
        Assert.Equal("Yu Pagoda (left)", HpBarIds.bar_name(PAGODA_L, "Yu Pagoda"));
        Assert.Equal("Yu Pagoda (right)", HpBarIds.bar_name(PAGODA_R, "Yu Pagoda"));
        Assert.Equal(0x1000 + 174, PAGODA_L);
        Assert.Equal(HpBarIds.YU_PAGODA_L, PAGODA_L);
        Assert.Equal(HpBarIds.YU_PAGODA_R, PAGODA_R);
    }

    [Fact]
    public void bfa_has_two_stages_and_both_pagodas_as_helpers_left_then_right() {
        // sins06_00 = m132, m174, m173 (ffx battle export); the Pagodas start at 5000 HP (their script, e0)
        var m = started();
        m.update([A(20, BFA, 60000, 60000, "Braska's Final Aeon"), A(21, PAGODA_L, 5000, 5000, "Yu Pagoda"),
                  A(22, PAGODA_R, 5000, 5000, "Yu Pagoda")]);
        Assert.Equal(20, m.data!.main.slot);
        Assert.Equal((1, 2), (m.data.main.stage, m.data.main.stages));
        Assert.Equal(new[] { "Yu Pagoda (left)", "Yu Pagoda (right)" }, m.data.helpers.Select(h => h.name));
        Assert.Equal(new[] { (5000, 5000), (5000, 5000) }, m.data.helpers.Select(h => (h.hp, h.max_hp)));
        Assert.All(m.data.helpers, h => Assert.Equal(0, h.stages));
        // form 2: BFA's new max is a new stage; the Pagodas keep theirs
        m.update([A(20, BFA, 0, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        m.update([A(20, BFA, 120000, 120000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.Equal((2, 2), (m.data.main.stage, m.data.main.stages));
        Assert.Equal(new[] { 21, 22 }, m.data.helpers.Select(h => h.slot));
    }

    [Fact]
    public void a_pagoda_that_stops_and_moves_again_tracks_its_new_max_without_a_stage() {
        // pt00 2026-12-01: a hit of 7488 takes a Pagoda from 5000 to 0 ("stops!"); it comes back at 7488 / 7488
        var m = started();
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        m.damage(21, 7488);
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 0, 5000), A(22, PAGODA_R, 5000, 5000)]);
        HpBarData left = m.data!.helpers[0];
        Assert.True(left.dead);
        Assert.Equal((1, 7488), (left.kill.seq, left.kill.shown));
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 7488, 7488), A(22, PAGODA_R, 5000, 5000)]);
        left = m.data!.helpers[0];
        Assert.Equal((7488, 7488, 1, 0), (left.hp, left.max_hp, left.stage, left.stages));
        Assert.Equal(1, left.kill.seq);                 // coming back is no kill
        Assert.Equal(1, m.data.main.stage);
    }

    [Theory]
    [InlineData(0x1000 + 163)] [InlineData(0x1000 + 164)] [InlineData(0x1000 + 165)] [InlineData(0x1000 + 166)]
    [InlineData(0x1000 + 167)] [InlineData(0x1000 + 168)] [InlineData(0x1000 + 169)]
    public void each_yu_yevon_aeon_fight_shows_the_aeon_and_both_pagodas_not_nishida(int aeon) {
        // sins07_00.._06 = the aeon, m174, m173, m274 Nishida (sins07_06 also m116 Sinscale)
        var m = started();
        m.update([A(20, aeon, 3000, 3000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000), A(23, NISHIDA, 1, 1),
                  A(24, SINSCALE, 100, 100)]);
        Assert.Equal(aeon, m.data!.main.monster_id);
        Assert.Equal(new[] { PAGODA_L, PAGODA_R }, m.data.helpers.Select(h => h.monster_id));
    }

    [Fact]
    public void yu_yevon_shows_both_pagodas_under_his_bar() {
        // sins07_10 = m176, m174, m173
        var m = started();
        m.update([A(20, YU_YEVON, 99999, 99999, "Yu Yevon"), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.Equal(YU_YEVON, m.data!.main.monster_id);
        Assert.Equal(new[] { "Yu Pagoda (left)", "Yu Pagoda (right)" }, m.data.helpers.Select(h => h.name));
    }

    [Fact]
    public void magus_sisters_are_co_bosses_in_slot_order_whatever_the_slots_and_the_pagodas_stay_helpers() {
        // lane multiboss: every sister is rank 1; the first by slot is the main bar (the lead until R7 moves it)
        var m = started();
        m.update([A(20, PAGODA_L, 5000, 5000), A(21, PAGODA_R, 5000, 5000), A(22, CINDY, 2000, 2000), A(23, MINDY, 2000, 2000),
                  A(24, SANDY, 2000, 2000), A(25, NISHIDA, 1, 1)]);
        Assert.Equal(CINDY, m.data!.main.monster_id);
        Assert.Equal(new[] { MINDY, SANDY }, m.data.co.Select(h => h.monster_id));
        Assert.Equal(new[] { PAGODA_L, PAGODA_R }, m.data.helpers.Select(h => h.monster_id));
        Assert.Equal(4, HpBarsModel.MAX_HELPERS);
    }

    [Fact]
    public void live_pagodas_do_not_hold_the_bars_once_the_boss_side_is_down() {
        var m = started();
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        m.update([A(20, BFA, 0, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.False(HpBarFade.ending(m.data!));        // form 1 of 2
        m.update([A(20, BFA, 120000, 120000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        m.update([A(20, BFA, 0, 120000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.True(HpBarFade.ending(m.data!));         // the last form is down: the Pagodas fighting on do not hold it
        var mg = started();
        mg.update([A(20, MINDY, 2000, 2000), A(21, SANDY, 2000, 2000), A(22, CINDY, 2000, 2000), A(23, PAGODA_L, 5000, 5000),
                   A(24, PAGODA_R, 5000, 5000)]);
        mg.update([A(20, MINDY, 0, 2000), A(21, SANDY, 0, 2000), A(22, CINDY, 10, 2000), A(23, PAGODA_L, 5000, 5000),
                   A(24, PAGODA_R, 5000, 5000)]);
        Assert.False(HpBarFade.ending(mg.data!));       // Cindy still fights
        mg.update([A(20, MINDY, 0, 2000), A(21, SANDY, 0, 2000), A(22, CINDY, 0, 2000), A(23, PAGODA_L, 5000, 5000),
                   A(24, PAGODA_R, 5000, 5000)]);
        Assert.True(HpBarFade.ending(mg.data!));
    }

    [Fact]
    public void the_aeon_ids_get_a_bar_only_inside_sin() {
        Assert.False(HpBarIds.listed(VALEFOR_E, inside_sin: false));   // m163 is Sin's variant, not Isaaru's m254 Wing
        Assert.True(HpBarIds.listed(VALEFOR_E, inside_sin: true));
        Assert.False(HpBarIds.listed(MINDY, false));
        Assert.Equal(1, HpBarIds.rank(MINDY, true));
        Assert.Equal(1, HpBarIds.rank(CINDY, true));   // lane multiboss: every sister is a co-boss
    }

    [Fact]
    public void the_last_sin_fight_reads_overdrive_sin_and_others_keep_the_game_name() {
        Assert.Equal("Overdrive Sin", HpBarIds.bar_name(0x1000 + 140, "Sin"));
        Assert.Equal("Sin", HpBarIds.bar_name(SIN, "Sin"));
        Assert.Equal("Yunalesca", HpBarIds.bar_name(YUNALESCA, "Yunalesca"));
        Assert.Equal("", HpBarIds.bar_name(SIN, null));
        var m = started();
        m.update([A(0, 0x1000 + 140, 100, 100, "Sin")]);
        Assert.Equal("Overdrive Sin", m.data!.main.name);
    }

    // ---- model ----

    [Fact]
    public void a_normal_battle_has_no_bars() {
        var m = started();
        m.update([A(20, DINGO, 100, 100)]);
        Assert.Null(m.data);
    }

    [Fact]
    public void seymour_flux_gets_a_main_bar_and_mortiorchis_a_helper() {
        var m = started();
        m.update([A(20, SEYMOUR_FLUX, 70000, 70000), A(21, 0x1000 + 143, 4000, 4000)]);
        Assert.Equal(SEYMOUR_FLUX, m.data?.main.monster_id);
        Assert.Equal(0x1000 + 143, Assert.Single(m.data!.helpers).monster_id);
    }

    [Fact]
    public void sin_aeon_variant_requires_the_pagoda_cue() {
        var m = started();
        m.update([A(20, VALEFOR_E, 3000, 3000)]);
        Assert.Null(m.data);
        m = started();
        m.update([A(20, VALEFOR_E, 1000, 1000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000), A(23, NISHIDA, 1, 1)]);
        Assert.NotNull(m.data);
        Assert.Equal(20, m.data!.main.slot);
        Assert.Equal(new[] { 21, 22 }, m.data.helpers.Select(h => h.slot));   // lane pagodabars: the Pagodas, not Nishida
    }

    [Fact]
    public void the_inside_sin_cue_can_come_from_the_caller_without_the_pagodas_in_the_read() {
        // review r1 N3: the game side finds the Pagoda first and passes only the actors listed for this fight
        var m = started();
        m.update([A(20, MINDY, 2000, 2000), A(21, SANDY, 2000, 2000), A(22, CINDY, 2000, 2000)], inside_sin: true);
        Assert.Equal(20, m.data!.main.slot);
        Assert.Equal(2, m.data.co.Length);
        Assert.Empty(m.data.helpers);
        m = started();
        m.update([A(20, MINDY, 2000, 2000)], inside_sin: false);
        Assert.Null(m.data);
    }

    [Fact]
    public void sin_is_the_main_bar_and_genais_a_helper() {
        var m = started();
        m.update([A(20, GENAIS, 20000, 20000, name: "Sinspawn Genais"), A(21, SIN, 140000, 140000, name: "Sin")]);
        Assert.Equal("Sin", m.data!.main.name);
        Assert.Single(m.data.helpers);
        Assert.Equal("Sinspawn Genais", m.data.helpers[0].name);
    }

    [Fact]
    public void magus_sisters_inside_sin_main_mindy_co_sandy_cindy_helpers_the_pagodas() {
        // the game's names (ffx battle list): m180 Mindy, m179 Sandy, m178 Cindy (sins07_07)
        var m = started();
        m.update([A(20, MINDY, 2000, 2000), A(21, SANDY, 2000, 2000), A(22, CINDY, 2000, 2000),
                  A(23, PAGODA_L, 5000, 5000), A(24, PAGODA_R, 5000, 5000), A(25, NISHIDA, 1, 1)]);
        Assert.Equal(20, m.data!.main.slot);
        Assert.Equal(new[] { 21, 22 }, m.data.co.Select(h => h.slot));
        Assert.Equal(new[] { 23, 24 }, m.data.helpers.Select(h => h.slot));   // the Pagodas only; Nishida no bar
        Assert.Equal(0, m.data.primary);
        Assert.Equal(new[] { 1, 2 }, m.data.row);
    }

    [Fact]
    public void omnis_skips_the_one_hp_mortiphasms_and_bfa_shows_the_pagodas() {
        var m = started();
        m.update([A(20, OMNIS, 80000, 80000), A(21, MORTIPHASM, 1, 1), A(22, MORTIPHASM, 1, 1)]);
        Assert.Equal(20, m.data!.main.slot);
        Assert.Empty(m.data.helpers);
        m = started();
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.Equal(BFA, 0x1000 + 132);
        Assert.Equal(2, m.data!.helpers.Length);
        Assert.Equal(2, m.data.main.stages);
    }

    [Fact]
    public void yunalesca_form_changes_count_up_the_stage_and_hp_tracks() {
        var m = started();
        m.update([A(20, YUNALESCA, 24000, 24000, name: "Yunalesca")]);
        Assert.Equal((1, 3), (m.data!.main.stage, m.data.main.stages));
        Assert.Equal("1/3", HpBarText.stage(m.data.main));
        m.update([A(20, YUNALESCA, 0, 24000)]);
        Assert.True(m.data.main.dead);
        Assert.False(HpBarFade.ending(m.data));         // form 1 of 3 down: the next form comes
        m.update([A(20, YUNALESCA, 48000, 48000)]);
        Assert.Equal(2, m.data.main.stage);
        Assert.Equal(48000, m.data.main.max_hp);
        m.update([A(20, YUNALESCA, 60000, 60000)]);
        m.update([A(20, YUNALESCA, 0, 60000)]);
        Assert.Equal("3/3", HpBarText.stage(m.data.main));
        Assert.True(HpBarFade.ending(m.data));          // the last form is down: the bars hold, then fade
    }

    [Fact]
    public void magus_sisters_the_main_sister_down_first_keeps_the_bars_until_the_others_fall() {
        // review r1 M1: Mindy (the main bar) dies first while Sandy and Cindy fight on: the bars must not end
        var m = started();
        m.update([A(20, MINDY, 2000, 2000), A(21, SANDY, 2000, 2000), A(22, CINDY, 2000, 2000),
                  A(23, PAGODA_L, 5000, 5000), A(24, PAGODA_R, 5000, 5000)]);
        m.update([A(20, MINDY, 0, 2000), A(21, SANDY, 2000, 2000), A(22, CINDY, 1500, 2000)]);
        Assert.True(m.data!.main.dead);
        Assert.False(HpBarFade.ending(m.data));
        m.update([A(20, MINDY, 0, 2000), A(21, SANDY, 0, 2000), A(22, CINDY, 900, 2000)]);
        Assert.False(HpBarFade.ending(m.data));
        // the last sister falls (or leaves the read: absent counts as gone)
        m.update([A(20, MINDY, 0, 2000), A(21, SANDY, 0, 2000)]);
        Assert.False(m.data.co[1].present);
        Assert.True(HpBarFade.ending(m.data));
    }

    [Fact]
    public void sin_down_with_genais_alive_ends_only_with_the_battle() {
        var m = started();
        m.update([A(20, GENAIS, 20000, 20000), A(21, SIN, 140000, 140000)]);
        m.update([A(20, GENAIS, 20000, 20000), A(21, SIN, 0, 140000)]);
        Assert.False(HpBarFade.ending(m.data!));
        m.battle_end();
        Assert.True(HpBarFade.ending(m.data!));
    }

    [Fact]
    public void data_is_a_new_record_only_when_something_shown_changed() {
        var m = started();
        m.update([A(20, YU_YEVON, 99999, 99999)]);
        HpBarsData? d1 = m.data;
        m.update([A(20, YU_YEVON, 99999, 99999)]);
        Assert.Same(d1, m.data);
        m.update([A(20, YU_YEVON, 90000, 99999)]);
        Assert.NotSame(d1, m.data);
    }

    [Fact]
    public void numbers_show_from_the_start_and_the_setting_hides_them() {
        // Max 2026-11-29: the bar is for viewers, no Scan/Sensor gate; F7 hpbars.hp_numbers (default on) turns them off
        var m = started();
        m.update([A(20, OMNIS, 80000, 80000)]);
        Assert.Equal(("80,000", " / 80,000"), HpBarText.numbers(m.data!.main, hp_numbers: true));
        m.update([A(20, OMNIS, 61234, 80000)]);
        Assert.Equal(("61,234", " / 80,000"), HpBarText.numbers(m.data.main, hp_numbers: true));
        Assert.Null(HpBarText.numbers(m.data.main, hp_numbers: false));
    }

    [Fact]
    public void battle_end_keeps_the_bars_not_fighting_and_a_new_battle_clears_them() {
        var m = started();
        m.update([A(20, OMNIS, 80000, 80000)]);
        long b = m.data!.battle;
        m.battle_end();
        Assert.False(m.data!.fighting);
        Assert.True(HpBarFade.ending(m.data));
        m.battle_start();
        Assert.Null(m.data);
        m.update([A(20, OMNIS, 80000, 80000)]);
        Assert.NotEqual(b, m.data!.battle);
        m.drop();
        Assert.Null(m.data);
    }

    [Fact]
    public void an_actor_gone_from_the_read_is_marked_absent() {
        var m = started();
        m.update([A(20, SIN, 140000, 140000), A(21, GENAIS, 20000, 20000)]);
        m.update([A(20, SIN, 140000, 140000)]);
        Assert.False(m.data!.helpers[0].present);
    }

    // ---- animation ----

    [Fact]
    public void a_hit_drops_the_fill_and_holds_the_chip_then_drains() {
        var a = new HpBarAnim();
        a.update(1000, 1000, 0);
        HpBarFrame f = a.update(600, 1000, 100);
        Assert.Equal(0.6f, f.fill, 3);
        Assert.Equal(1.0f, f.chip, 3);
        Assert.Equal(1.0f, a.update(600, 1000, 100 + HpBarAnim.HOLD_MS - 1).chip, 3);
        float mid = a.update(600, 1000, 100 + HpBarAnim.HOLD_MS + HpBarAnim.DRAIN_MS / 2).chip;
        Assert.InRange(mid, 0.75f, 0.85f);
        Assert.Equal(0.6f, a.update(600, 1000, 100 + HpBarAnim.HOLD_MS + HpBarAnim.DRAIN_MS + 1).chip, 3);
    }

    [Fact]
    public void a_second_hit_in_the_hold_keeps_the_chip_top_and_restarts_the_hold() {
        var a = new HpBarAnim();
        a.update(1000, 1000, 0);
        a.update(800, 1000, 100);
        HpBarFrame f = a.update(500, 1000, 400);
        Assert.Equal(1.0f, f.chip, 3);
        Assert.Equal(0.5f, f.fill, 3);
        Assert.Equal(1.0f, a.update(500, 1000, 400 + HpBarAnim.HOLD_MS - 1).chip, 3);
    }

    [Fact]
    public void a_heal_rises_smoothly_with_a_lead_at_the_new_value() {
        var a = new HpBarAnim();
        a.update(400, 1000, 0);
        HpBarFrame f = a.update(700, 1000, 10);
        Assert.Equal(0.4f, f.fill, 3);
        Assert.Equal(0.7f, f.lead, 3);
        float mid = a.update(700, 1000, 10 + HpBarAnim.HEAL_MS / 2).fill;
        Assert.InRange(mid, 0.41f, 0.69f);
        f = a.update(700, 1000, 10 + HpBarAnim.HEAL_MS + 1);
        Assert.Equal(0.7f, f.fill, 3);
        Assert.Equal(f.fill, f.lead, 3);
    }

    [Fact]
    public void a_new_form_refills_from_empty_without_a_chip() {
        var a = new HpBarAnim();
        a.update(24000, 24000, 0);
        a.update(0, 24000, 100);
        HpBarFrame f = a.update(48000, 48000, 2000);
        Assert.Equal(0f, f.fill, 3);
        Assert.Equal(0f, f.chip, 3);
        Assert.Equal(0f, a.update(48000, 48000, 2000 + HpBarAnim.REFILL_DELAY_MS - 1).fill, 3);   // empty while the title burns
        Assert.Equal(1f, a.update(48000, 48000, 2000 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS + 1).fill, 3);
    }

    [Fact]
    public void a_hit_during_a_refill_never_raises_the_fill() {
        // review r1 L1: mid-refill the drawn fill is well under full; a hit to 0.9 must not snap it up to 0.9
        var a = new HpBarAnim();
        a.update(24000, 24000, 0);
        a.update(48000, 48000, 100);                                      // new form: refill from 0 over REFILL_MS
        double mid = 100 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS / 2;
        float before = a.update(48000, 48000, mid).fill;
        Assert.InRange(before, 0.3f, 0.85f);
        HpBarFrame f = a.update(43200, 48000, mid);                       // a hit to 0.9, above the drawn fill
        Assert.True(f.fill <= before + 0.0005f, $"fill rose {before} -> {f.fill}");
        Assert.True(f.chip <= f.fill + 0.0005f, "no chip: nothing drawn was lost");
        // it keeps rising to the new value, never past it
        float later = a.update(43200, 48000, mid + 100).fill;
        Assert.InRange(later, before, 0.9f + 0.0005f);
        Assert.Equal(0.9f, a.update(43200, 48000, mid + HpBarAnim.REFILL_MS + HpBarAnim.HEAL_MS).fill, 3);
    }

    [Fact]
    public void a_hit_below_the_drawn_fill_during_a_heal_drops_there_with_a_chip_from_the_drawn_fill() {
        var a = new HpBarAnim();
        a.update(400, 1000, 0);
        a.update(800, 1000, 10);                                          // heal 0.4 -> 0.8 over HEAL_MS
        double mid = 10 + HpBarAnim.HEAL_MS / 3;
        float drawn = a.update(800, 1000, mid).fill;
        Assert.InRange(drawn, 0.45f, 0.75f);
        HpBarFrame f = a.update(300, 1000, mid);                          // a hit to 0.3, under the drawn fill
        Assert.Equal(0.3f, f.fill, 3);
        Assert.Equal(drawn, f.chip, 3);                                   // the chip starts at what was drawn, not 0.8
        Assert.Equal(0.3f, f.lead, 3);
    }

    [Fact]
    public void the_first_value_shows_at_once_and_reset_starts_over() {
        var a = new HpBarAnim();
        Assert.Equal(0.25f, a.update(250, 1000, 0).fill, 3);
        a.reset();
        HpBarFrame f = a.update(900, 1000, 5);
        Assert.Equal(0.9f, f.fill, 3);
        Assert.Equal(0.9f, f.chip, 3);
    }

    // ---- colours ----

    [Theory]
    [InlineData(1000, 1000, HpTier.Normal)]
    [InlineData(500, 1000, HpTier.Normal)]
    [InlineData(499, 1000, HpTier.Wounded)]      // FFX's own HP digits turn amber below 50% (Max)
    [InlineData(251, 1000, HpTier.Wounded)]
    [InlineData(250, 1000, HpTier.Low)]
    [InlineData(101, 1000, HpTier.Low)]
    [InlineData(100, 1000, HpTier.Critical)]
    [InlineData(1, 1000, HpTier.Critical)]
    [InlineData(0, 1000, HpTier.Dead)]
    [InlineData(500000, 1600000, HpTier.Wounded)]
    [InlineData(800000, 1600000, HpTier.Normal)]
    public void tiers_orange_below_50_red_orange_at_25_red_at_10(int hp, int max, HpTier want) => Assert.Equal(want, HpBarColours.tier(hp, max));

    [Fact]
    public void warm_tiers_get_hotter_and_differ_from_every_theme() {
        static int red(uint c) => (int)(c >> 16) & 0xFF;
        static int green(uint c) => (int)(c >> 8) & 0xFF;
        var w = HpBarColours.fill(HpTier.Wounded); var l = HpBarColours.fill(HpTier.Low); var c = HpBarColours.fill(HpTier.Critical);
        Assert.True(green(w.mid) > green(l.mid) && green(l.mid) > green(c.mid));   // orange -> red-orange -> red
        Assert.True(red(w.mid) >= 0xE0 && red(l.mid) >= 0xE0 && red(c.mid) >= 0xE0);
        foreach (int id in new[] { 0, 130, 131, 132, 136, 138, 140, 163, 176, 180 }) {
            for (int st = 1; st <= 3; st++) {
                var th = HpPhase.fill(st, 3, id);
                Assert.NotEqual(w, th); Assert.NotEqual(l, th); Assert.NotEqual(c, th);
            }
        }
    }

    // ---- final-form tier colours (lane bossbar3a, Max 2026-11-30: "final form bar starts red, but then goes orange
    // below 50%. It should stay the same or go a deeper red (and then even deeper still for critical)") ----

    private static float hue(uint c) {
        float r = (c >> 16) & 0xFF, g = (c >> 8) & 0xFF, b = c & 0xFF;
        float max = MathF.Max(r, MathF.Max(g, b)), min = MathF.Min(r, MathF.Min(g, b));
        if (max == min) { return 0f; }
        float h = 60f * (max == r ? (g - b) / (max - min) : max == g ? 2f + (b - r) / (max - min) : 4f + (r - g) / (max - min));
        return h < 0 ? h + 360f : h;
    }

    private static void assert_red(uint c) => Assert.True(hue(c) >= 345f || hue(c) <= 15f, $"0x{c:X6} hue {hue(c)} is not red");

    [Fact]
    public void the_final_form_stays_blood_then_deepens_the_crimson_through_the_tiers() {
        var normal = HpPhase.tier_fill(HpBarColours.tier(600, 1000), 3, 3, 130);   // 60%: the BLOOD theme, unchanged
        Assert.Equal(HpTheme.BLOOD, normal);
        var wounded = HpPhase.tier_fill(HpBarColours.tier(450, 1000), 3, 3, 130);  // 45%
        var low = HpPhase.tier_fill(HpBarColours.tier(200, 1000), 3, 3, 130);      // 20%
        var critical = HpPhase.tier_fill(HpBarColours.tier(80, 1000), 3, 3, 130);  // 8%
        foreach (var t in new[] { wounded, low, critical }) {
            assert_red(t.top); assert_red(t.mid); assert_red(t.bottom);            // red, never orange
            Assert.True(HpPhase.luma(t.top) > HpPhase.luma(t.mid), $"pale top on 0x{t.mid:X6}");
        }
        Assert.True(HpPhase.luma(normal.mid) > HpPhase.luma(wounded.mid), "Wounded darker than BLOOD");
        Assert.True(HpPhase.luma(wounded.mid) > HpPhase.luma(low.mid), "Low darker than Wounded");
        Assert.True(HpPhase.luma(low.mid) > HpPhase.luma(critical.mid), "Critical darkest");
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(1, 1)]
    public void every_other_form_keeps_todays_tier_colours(int stage, int stages) {
        foreach (int id in new[] { 0, 130 }) {
            foreach (var (hp, tier) in new[] { (600, HpTier.Normal), (450, HpTier.Wounded), (200, HpTier.Low),
                                              (80, HpTier.Critical), (0, HpTier.Dead) }) {
                var want = tier == HpTier.Normal ? HpPhase.fill(stage, stages, id)
                         : HpBarColours.fill(tier == HpTier.Dead ? HpTier.Critical : tier);
                Assert.Equal(want, HpPhase.tier_fill(tier, stage, stages, id));
            }
        }
    }

    [Fact]
    public void dead_on_the_final_form_keeps_todays_critical_colours() {
        Assert.Equal(HpBarColours.fill(HpTier.Critical), HpPhase.tier_fill(HpTier.Dead, 3, 3, 130));
    }

    [Theory]
    [InlineData(48000, 0f, 1f, 0)]
    [InlineData(48000, 0.5f, 1f, 24000)]
    [InlineData(48000, 1f, 1f, 48000)]
    [InlineData(48000, 1.2f, 1f, 48000)]
    [InlineData(30000, 0.25f, 0.5f, 15000)]
    [InlineData(5, 0.5f, 0f, 5)]
    public void the_number_counts_up_with_the_climb(int hp, float fill, float target, int want) =>
        Assert.Equal(want, HpBarText.count_up(hp, fill, target));

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1000, "1,000")]
    [InlineData(48000, "48,000")]
    [InlineData(1234567, "1,234,567")]
    [InlineData(-3, "0")]
    public void format_n0_matches_the_invariant_n0(int n, string want) {
        System.Span<byte> b = stackalloc byte[16];
        int len = HpBarText.format_n0(n, b);
        Assert.Equal(want, System.Text.Encoding.UTF8.GetString(b[..len]));
        if (n >= 0) { Assert.Equal(n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), want); }
    }

    [Fact]
    public void form_rising_is_true_only_during_a_new_forms_climb() {
        var an = new HpBarAnim();
        an.update(24000, 24000, 0);
        Assert.False(an.form_rising);
        an.update(48000, 48000, 1000);
        Assert.True(an.form_rising);
        an.update(48000, 48000, 1000 + HpBarAnim.REFILL_DELAY_MS + HpBarAnim.REFILL_MS + 1);
        Assert.False(an.form_rising);
        an.update(40000, 48000, 9000);
        an.update(48000, 48000, 9100);   // a heal is not a form climb
        Assert.False(an.form_rising);
    }

    // ---- fade ----

    [Fact]
    public void fade_in_hold_after_end_then_fade_out() {
        var f = new HpBarFade();
        Assert.Equal(0f, f.update(true, false, 0));
        Assert.Equal(1f, f.update(true, false, HpBarFade.FADE_MS));
        Assert.Equal(1f, f.update(true, true, 1000));
        Assert.Equal(1f, f.update(true, true, 1000 + HpBarFade.HOLD_MS - 1), 2);
        Assert.Equal(0f, f.update(true, true, 1000 + HpBarFade.HOLD_MS + HpBarFade.FADE_MS + 10));
    }

    // ---- layout ----

    private static bool overlaps(ChatRect a, ChatRect b) => a.x0 < b.x1 && b.x0 < a.x1 && a.y0 < b.y1 && b.y0 < a.y1;

    // The OSD around the bar, in 1080p design units (x s): before lane bossstats2 (rose top-left, the run widget right
    // of it on the minimap line, the boss panel under the run widget) and after it (no rose in battle, the run widget at
    // the left edge on the strip's second row, the same panel directly under it).
    private static ChatRect D(float s, float x0, float y0, float x1, float y1) => new(x0 * s, y0 * s, x1 * s, y1 * s);

    private static ChatRect[] old_osd(float s) => [
        D(s, 17, 84, 137, 211),                                      // compass rose
        D(s, 157, 84, 870, 144),                                     // run widget (clock + whole-run stats)
        D(s, 157, 150, 520, 150 + 156),                              // the v1 boss panel under it (v1 height, 3 rows)
    ];

    private static void clear_of(HpBarPlace p, ReadOnlySpan<ChatRect> obstacles, int helpers) {
        for (int i = 0; i < helpers; i++) {
            ChatRect hr = HpBarLayout.helper(p, i);
            Assert.True(hr.x0 >= p.main.x0 - 0.01f && hr.x1 <= p.main.x1 + 0.01f, $"helper {i} {hr} inside the plate's width {p.main}");
        }
        foreach (ChatRect o in obstacles) {
            Assert.False(overlaps(p.main, o), $"plate {p.main} vs {o}");
            if (helpers > 0) { Assert.False(overlaps(p.helpers, o), $"helpers {p.helpers} vs {o}"); }
        }
    }

    [Fact]
    public void the_1080p_rects_with_nothing_around_match_the_notes() {
        // lane epicbar: the Herald banner + blade is the mock's x 470..1450, y 170..272 (the blade 247..263); helpers
        // (256 wide since bossodbar round 3's mini blades, 8 apart, 30 tall since multiboss dropped their OD line) under
        // its centre, 8 px from the notch tips to the rim
        HpBarPlace p = HpBarLayout.place(1920, 1080, 0, [])!.Value;
        Assert.Equal(new ChatRect(470, 170, 1450, 272), round(p.main));
        HpBarPlace q = HpBarLayout.place(1920, 1080, 3, [])!.Value;
        Assert.Equal(new ChatRect(568, 278, 1352, 308), round(q.helpers));
        Assert.Equal(new ChatRect(832, 278, 1088, 308), round(HpBarLayout.helper(q, 1)));
        Assert.Equal(247, p.main.y0 + HpHerald.BLADE_Y0, 1);
        Assert.Equal(263, p.main.y0 + HpHerald.BLADE_Y1, 1);
    }

    private static ChatRect round(ChatRect r) => new(MathF.Round(r.x0), MathF.Round(r.y0), MathF.Round(r.x1), MathF.Round(r.y1));

    [Fact]
    public void an_off_centre_gap_a_hair_narrower_than_the_need_places_without_throwing() {
        // r2 L1: the gap check allows need - 0.01; Math.Clamp(min > max) threw and switched the whole OSD off
        var wide = new ChatRect(24, 126, 1000, 240);
        float g0 = 1000 + HpBarLayout.OBSTACLE_GAP, g1 = HpBarLayout.CTB_X0 * 1920 - HpBarLayout.OBSTACLE_GAP;
        HpBarPlace? p = HpBarLayout.place(1920, 1080, 0, [wide], min_w: (g1 - g0) + 0.005f);
        Assert.NotNull(p);
        Assert.True(p!.Value.main.x0 >= g0 - 0.01f);
    }

    [Fact]
    public void no_room_in_the_band_even_off_centre_drops_the_bar_below() {
        var huge = new ChatRect(24, 126, 1300, 240);
        HpBarPlace q = HpBarLayout.place(1920, 1080, 0, [huge])!.Value;
        Assert.True(q.main.y0 >= 240 + HpBarLayout.OBSTACLE_GAP - 0.01f);
        Assert.Equal(960, (q.main.x0 + q.main.x1) / 2, 1);
    }

    [Fact]
    public void a_measured_text_wider_than_the_centred_room_counts_as_the_minimum() {
        // a left obstacle leaves 2 x 300 = 600 centred; the texts need 700: the plate goes off-centre at 700+
        var left = new ChatRect(24, 126, 648, 240);
        HpBarPlace p = HpBarLayout.place(1920, 1080, 0, [left], min_w: 700)!.Value;
        Assert.True(p.main.x1 - p.main.x0 >= 700 - 0.01f);
        Assert.True(p.main.x0 >= 660 - 0.01f);
        Assert.Equal(600, HpBarLayout.place(1920, 1080, 0, [left])!.Value.main is var m ? m.x1 - m.x0 : 0, 1);
    }

    [Fact]
    public void helper_plates_shrink_to_the_plate_width() {
        // the narrowest plate with three helpers: the row stays inside the plate, the helpers share its width
        float s = 1;
        var left = new ChatRect(24, 126, 960 - HpBarLayout.MIN_W / 2 - HpBarLayout.OBSTACLE_GAP, 240);
        HpBarPlace p = HpBarLayout.place(1920, 1080, 3, [left])!.Value;
        Assert.Equal(HpBarLayout.MIN_W * s, p.main.x1 - p.main.x0, 1);
        clear_of(p, [left], 3);
        Assert.Equal(p.main.x1, HpBarLayout.helper(p, 2).x1, 1);
    }

    [Theory]
    [InlineData(-12, 0)]
    [InlineData(0, 0)]
    [InlineData(17, 17)]
    [InlineData(40, 32)]
    public void helper_gap_clamps_at_either_edge_before_and_during_od(int requested, int gap) {
        HpBarPlace p = HpBarLayout.place(1920, 1080, 1, [], helper_gap: requested)!.Value;
        Assert.Equal(271 + gap, p.helpers.y0 + 1, 2);
        Assert.Equal(new ChatRect(832, 281 + gap, 1088, 311 + gap),
            HpBarLayout.at(p, p.main, 1, od: 1, helper_gap: requested).helpers);
    }

    [Theory]
    [InlineData(0f, 8)]
    [InlineData(1f, 17)]
    public void guardians_keep_their_anchor_on_the_frame_anima_joins(float od, int gap) {
        // Seymour has two helper plates before and after Anima joins. At co=0 the row has not eased
        // toward layout C yet, so it must start at the same position on the same eased main plate.
        var single = HpBarLayout.place(1920, 1080, 2, [], od: od, helper_gap: gap)!.Value;
        var multi = HpBarLayout.place_multi(1920, 1080, 2, [], HpMultiStyle.LeadRow, 1, od)!.Value;
        var before = HpBarLayout.at(single, single.main, 2, od, gap);
        var joining = HpBarLayout.at(multi, single.main, 2, od, gap);
        Assert.Equal(before.helpers, joining.helpers);
    }

    [Fact]
    public void moving_the_plate_carries_the_helper_row() {
        HpBarPlace p = HpBarLayout.place(1920, 1080, 2, [])!.Value;
        var eased = new ChatRect(500, 170, 1300, 222);
        HpBarPlace q = HpBarLayout.at(p, eased, 2);
        Assert.Equal(eased, q.main);
        Assert.Equal(640, q.helpers.x0, 1);
        Assert.Equal(278, q.helpers.y0, 1);
        Assert.Equal(904, HpBarLayout.helper(q, 1).x0, 1);
    }

    [Fact]
    public void a_narrower_plate_applies_at_once_and_a_wider_one_eases() {
        var m = new HpBarMotion();
        var wide = new ChatRect(470, 170, 1450, 222);
        var narrow = new ChatRect(607, 170, 1313, 222);    // a widget appears in the band
        Assert.Equal(wide, m.update(wide, 0));
        Assert.Equal(narrow, m.update(narrow, 16));         // out of its way in the same frame
        ChatRect mid = m.update(wide, 32);                  // it goes: grow back smoothly
        Assert.True(mid.x0 < narrow.x0 && mid.x0 > wide.x0, $"{mid}");
        Assert.Equal(wide, m.update(wide, 2000));
    }

    [Fact]
    public void the_run_widget_and_panel_hold_as_obstacles_while_the_help_bar_hides_them() {
        // Max 2026-11-29: the bar must not grow when the player's turn brings up FFX's help bar (which hides the run
        // widget and the boss panel) and shrink again after the action
        var held = new HpBarHeldObstacles();
        var run = new ChatRect(157, 84, 870, 144);
        var panel = new ChatRect(157, 150, 520, 260);
        Assert.Equal((run, panel), held.update(run, panel, help_up: false));
        Assert.Equal((run, panel), held.update(null, null, help_up: true));    // hidden by the help bar: still there
        HpBarPlace? up = HpBarLayout.place(1920, 1080, 0, [run, panel]);
        HpBarPlace? down = HpBarLayout.place(1920, 1080, 0, [run, panel]);
        Assert.Equal(down!.Value.main, up!.Value.main);
        Assert.Equal((run, panel), held.update(run, panel, help_up: false));
        // the help bar down and the widgets gone (no run any more): they stop counting at once
        Assert.Equal(((ChatRect?)null, (ChatRect?)null), held.update(null, null, help_up: false));
        Assert.Equal(((ChatRect?)null, (ChatRect?)null), held.update(null, null, help_up: true));
    }
}
