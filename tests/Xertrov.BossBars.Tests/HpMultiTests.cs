// Lane multiboss (Max 2026-12-02, notes/multiboss/design.md): co-boss fights on the epic boss bar. Which actors are
// co-bosses, Anima joining, the R7 primary (the gallery's 40 s Magus Sisters log swaps 3 times), Delta Attack's split,
// the swap motion, layout C's row and layout D's blades, the group titles, and the end/kill rules with co-bosses.

namespace Xertrov.BossBars.Tests;

using System.Collections.Generic;
using System.Linq;

using Xunit;

public class HpMultiTests {
    private const int MINDY = 0x1000 + 180, SANDY = 0x1000 + 179, CINDY = 0x1000 + 178, PAGODA_L = 0x1000 + 174,
                      PAGODA_R = 0x1000 + 173, BIRAN = 0x1000 + 134, YENKE = 0x1000 + 135, SEYMOUR = 0x1000 + 124,
                      ANIMA = 0x1000 + 125, GUADO = 0x1000 + 141, R_MINDY = 0x1000 + 291, R_SANDY = 0x1000 + 289,
                      R_CINDY = 0x1000 + 290, D_MINDY = 0x1000 + 343, D_SANDY = 0x1000 + 342, D_CINDY = 0x1000 + 341,
                      BFA = 0x1000 + 132, YUNALESCA = 0x1000 + 130;

    private static HpBarActor A(int slot, int id, int hp, int max, string? name = null, bool targetable = true) =>
        new(slot, id, hp, max, name ?? $"m{id - 0x1000}", targetable: targetable);

    private static HpBarsModel started() { var m = new HpBarsModel(); m.battle_start(); return m; }

    // ---- which actors are co-bosses ----

    [Fact]
    public void the_co_boss_fights_are_rank_one_and_the_guado_guardians_rank_two() {
        foreach (int id in new[] { BIRAN, YENKE, SEYMOUR, ANIMA, R_MINDY, R_SANDY, R_CINDY, D_MINDY, D_SANDY, D_CINDY }) {
            Assert.Equal(1, HpBarIds.rank(id, false));
        }
        foreach (int id in new[] { MINDY, SANDY, CINDY }) { Assert.Equal(1, HpBarIds.rank(id, true)); }
        Assert.Equal(2, HpBarIds.rank(GUADO, false));
    }

    [Fact]
    public void biran_and_yenke_are_two_co_bosses_with_no_helpers() {
        var m = started();
        m.update([A(20, BIRAN, 1200, 1200), A(21, YENKE, 1200, 1200)]);
        Assert.Equal(BIRAN, m.data!.main.monster_id);
        Assert.Equal([YENKE], m.data.co.Select(c => c.monster_id));
        Assert.Empty(m.data.helpers);
        Assert.True(m.data.multi);
        Assert.Equal(2, m.data.boss_count);
        Assert.Equal(BIRAN, m.data.lead.monster_id);   // start of battle: slot order
        Assert.Equal([1], m.data.row);
    }

    [Fact]
    public void a_single_rank_one_boss_keeps_the_old_shape() {
        var m = started();
        m.update([A(20, BFA, 60000, 60000), A(21, PAGODA_L, 5000, 5000), A(22, PAGODA_R, 5000, 5000)]);
        Assert.False(m.data!.multi);
        Assert.Empty(m.data.co);
        Assert.Empty(m.data.row);
        Assert.Equal(0, m.data.primary);
        Assert.Equal(2, m.data.helpers.Length);
        m.update([A(20, YUNALESCA, 24000, 24000)]);
        Assert.Same(m.data.main, m.data.lead);
    }

    [Fact]
    public void the_dark_magus_split_groups_give_one_two_or_three_bosses() {
        var m = started();
        m.update([A(20, D_MINDY, 999999, 999999)]);
        Assert.False(m.data!.multi);
        m = started();
        m.update([A(20, D_SANDY, 999999, 999999), A(21, D_CINDY, 999999, 999999)]);
        Assert.Equal(2, m.data!.boss_count);
        m = started();
        m.update([A(22, D_CINDY, 999999, 999999), A(20, D_MINDY, 999999, 999999), A(21, D_SANDY, 999999, 999999)]);
        Assert.Equal([20, 21, 22], Enumerable.Range(0, 3).Select(i => m.data!.boss(i).slot));
    }

    [Fact]
    public void remiems_sisters_keep_their_own_max_hp_on_equal_plates() {
        var m = started();
        m.update([A(20, R_MINDY, 13000, 13000), A(21, R_SANDY, 26000, 26000), A(22, R_CINDY, 40000, 40000)]);
        Assert.Equal([13000, 26000, 40000], Enumerable.Range(0, 3).Select(i => m.data!.boss(i).max_hp));
        Assert.Empty(m.data!.helpers);
    }

    [Fact]
    public void seymour_alone_then_anima_joins_when_she_turns_targetable_and_the_guado_are_helpers() {
        var m = started();
        // Anima is in the formation from the start, hidden until Seymour summons her
        m.update([A(20, SEYMOUR, 6000, 6000), A(21, GUADO, 1000, 1000), A(22, GUADO, 1000, 1000),
                  A(23, ANIMA, 18000, 18000, targetable: false)]);
        Assert.Equal(SEYMOUR, m.data!.main.monster_id);
        Assert.False(m.data.multi);
        Assert.Equal([21, 22], m.data.helpers.Select(h => h.slot));
        m.update([A(20, SEYMOUR, 5000, 6000), A(21, GUADO, 0, 1000), A(22, GUADO, 0, 1000),
                  A(23, ANIMA, 18000, 18000, targetable: false)]);
        Assert.False(m.data.multi);
        m.update([A(20, SEYMOUR, 5000, 6000), A(21, GUADO, 0, 1000), A(22, GUADO, 0, 1000), A(23, ANIMA, 18000, 18000)]);
        Assert.True(m.data.multi);
        Assert.Equal([ANIMA], m.data.co.Select(c => c.monster_id));
        Assert.Equal(0, m.data.primary);   // Seymour keeps the big bar until a lead is clear
        Assert.Equal([1], m.data.row);
        Assert.Equal(SEYMOUR, m.data.main.monster_id);
    }

    [Fact]
    public void a_hidden_co_boss_never_takes_the_main_bar_even_in_a_lower_slot() {
        var m = started();
        m.update([A(20, ANIMA, 18000, 18000, targetable: false), A(21, SEYMOUR, 6000, 6000)]);
        Assert.Equal(SEYMOUR, m.data!.main.monster_id);
        Assert.False(m.data.multi);
        m.update([A(20, ANIMA, 18000, 18000), A(21, SEYMOUR, 6000, 6000)]);
        Assert.Equal([ANIMA], m.data.co.Select(c => c.monster_id));
        // the join put Anima before Seymour's index? No: main stays index 0 (the latch); Anima is index 1
        Assert.Equal(SEYMOUR, m.data.lead.monster_id);
    }

    [Fact]
    public void a_dead_actor_that_is_still_targetable_does_not_join() {
        var m = started();
        m.update([A(20, SEYMOUR, 6000, 6000), A(23, ANIMA, 18000, 18000, targetable: false)]);
        m.update([A(20, SEYMOUR, 6000, 6000), A(23, ANIMA, 0, 18000)]);
        Assert.False(m.data!.multi);
    }

    // ---- R7: the primary ----

    // the gallery's slice (~/served-html/ff33/multiboss/swaprule.html EV): a sister's act carries the damage it showed;
    // delta = Delta Attack (9000 split three ways); hits on the sisters move nothing under R7
    private static readonly (double t, string k, char w, int d)[] EV = [
        (1.5, "act", 'S', 1800), (3.2, "hit", 'C', 0), (4.4, "hit", 'C', 0), (6.0, "act", 'M', 2400), (7.6, "hit", 'M', 0),
        (9.8, "act", 'C', 3100), (11.0, "hit", 'S', 0), (12.1, "aoe", ' ', 0), (13.8, "act", 'S', 1500), (15.2, "hit", 'S', 0),
        (16.0, "hit", 'M', 0), (17.5, "act", 'M', 2600), (19.0, "delta", ' ', 9000), (21.4, "hit", 'M', 0),
        (22.6, "hit", 'M', 0), (24.0, "act", 'C', 2200), (25.3, "hit", 'M', 0), (26.1, "ko", 'M', 0), (28.0, "act", 'S', 2000),
        (29.6, "hit", 'C', 0), (31.0, "hit", 'C', 0), (32.2, "act", 'C', 2800), (34.0, "hit", 'S', 0), (35.5, "act", 'S', 1900),
        (37.2, "hit", 'S', 0), (38.5, "act", 'C', 2500),
    ];

    [Fact]
    public void the_gallery_log_swaps_three_times_m_to_c_c_to_m_and_the_ko_promotes_c() {
        var m = started();
        var slot = new Dictionary<char, int> { ['M'] = 20, ['S'] = 21, ['C'] = 22 };
        var hp = new Dictionary<char, int> { ['M'] = 2000, ['S'] = 2000, ['C'] = 2000 };
        HpBarActor[] read() => [A(20, MINDY, hp['M'], 2000), A(21, SANDY, hp['S'], 2000), A(22, CINDY, hp['C'], 2000),
                                A(23, PAGODA_L, 5000, 5000), A(24, PAGODA_R, 5000, 5000)];
        m.update(read(), now: 0);
        var swaps = new List<(double t, int slot)>();
        int last = m.data!.lead.slot;
        foreach (var (t, k, w, d) in EV) {
            if (k == "act") { m.dealt(slot[w], d); }
            else if (k == "delta") { m.dealt(slot['M'], d, joint: true); }
            else if (k == "ko") { hp[w] = 0; }
            m.update(read(), now: t * 1000);
            if (m.data!.lead.slot != last) { last = m.data.lead.slot; swaps.Add((t, last)); }
        }
        Assert.Equal([(9.8, 22), (17.5, 20), (26.1, 22)], swaps);
    }

    [Fact]
    public void the_lead_must_beat_the_primary_by_a_quarter_and_the_primary_holds_six_seconds() {
        var p = new HpPrimary();
        p.reset(0);
        bool[] live = [true, true, true];
        Assert.Equal(0, p.step([1000, 1240, 0], live, 7000));    // 24 % lead: not enough
        Assert.Equal(0, p.step([1000, 1250, 0], live, 7000));    // exactly 25 %: not past it
        Assert.Equal(1, p.step([1000, 1251, 0], live, 7000));
        Assert.Equal(7000, p.since);
        Assert.Equal(1, p.step([5000, 1251, 0], live, 12999));   // held only 5.999 s
        Assert.Equal(0, p.step([5000, 1251, 0], live, 13000));
    }

    [Fact]
    public void ties_and_an_all_zero_start_keep_the_slot_order_primary() {
        var p = new HpPrimary();
        p.reset(0);
        Assert.Equal(0, p.step([0, 0, 0], [true, true, true], 60000));
        Assert.Equal(0, p.step([0, 500, 500], [true, true, true], 1000));   // inside the hold
        // a tie among the challengers: the lowest index takes it
        Assert.Equal(1, p.step([100, 500, 500], [true, true, true], 7000));
        Assert.Equal(1, p.step([100, 500, 500], [true, true, true], 20000));
    }

    [Fact]
    public void the_primarys_ko_promotes_the_top_living_scorer_at_once() {
        var p = new HpPrimary();
        p.reset(0);
        Assert.Equal(2, p.step([9000, 100, 200], [false, true, true], 10));   // no hold, no lead needed
        Assert.Equal(10, p.since);
        // a KO of a non-primary moves nothing
        Assert.Equal(2, p.step([9000, 100, 200], [false, false, true], 20));
        // all down: the last primary stays (its KO shows)
        Assert.Equal(2, p.step([9000, 100, 200], [false, false, false], 30));
    }

    [Fact]
    public void the_model_ko_of_a_non_primary_keeps_the_bar_and_of_the_primary_hands_it_on() {
        var m = started();
        HpBarActor[] r(int a, int b, int c) => [A(20, MINDY, a, 2000), A(21, SANDY, b, 2000), A(22, CINDY, c, 2000)];
        m.update(r(2000, 2000, 2000), inside_sin: true, now: 0);
        m.dealt(22, 500);
        m.update(r(2000, 0, 2000), inside_sin: true, now: 1000);   // Sandy down
        Assert.Equal(0, m.data!.primary);
        m.update(r(0, 0, 2000), inside_sin: true, now: 1500);       // Mindy (primary) down: Cindy at once
        Assert.Equal(CINDY, m.data!.lead.monster_id);
        Assert.Equal([1, 0], m.data.row);   // Mindy took Cindy's plate; Sandy's plate stays put
    }

    [Fact]
    public void delta_attack_splits_over_the_living_co_bosses_only() {
        var m = started();
        HpBarActor[] r(int a) => [A(20, MINDY, a, 2000), A(21, SANDY, 2000, 2000), A(22, CINDY, 2000, 2000)];
        m.update(r(2000), inside_sin: true);
        m.dealt(21, 9000, joint: true);
        Assert.Equal([3000.0, 3000.0, 3000.0], new[] { m.threat(20), m.threat(21), m.threat(22) });
        m.update(r(0), inside_sin: true);
        m.dealt(22, 9000, joint: true);
        Assert.Equal([3000.0, 7500.0, 7500.0], new[] { m.threat(20), m.threat(21), m.threat(22) });
        // a joint flag on a hit from a non-boss slot (a Pagoda): its own score only
        m.dealt(23, 400, joint: true);
        Assert.Equal(400, m.threat(23));
        Assert.Equal(7500, m.threat(22));
    }

    [Fact]
    public void scores_reset_with_the_battle_and_count_nothing_while_closed() {
        var m = started();
        m.update([A(20, BIRAN, 1200, 1200), A(21, YENKE, 1200, 1200)]);
        m.dealt(21, 800);
        Assert.Equal(800, m.threat(21));
        m.battle_end();
        m.dealt(21, 800);
        Assert.Equal(800, m.threat(21));
        m.battle_start();
        Assert.Equal(0, m.threat(21));
        m.dealt(21, -5);
        Assert.Equal(0, m.threat(21));
    }

    [Fact]
    public void the_delta_attack_ids_are_the_kernels_three_records() {
        Assert.True(HpJoint.is_joint(0x4000 + 221));
        Assert.True(HpJoint.is_joint(0x4000 + 262));
        Assert.True(HpJoint.is_joint(0x6000 + 230));
        Assert.False(HpJoint.is_joint(0x4000 + 230));
        Assert.False(HpJoint.is_joint(0));
    }

    [Fact]
    public void swap_row_gives_the_outgoing_primary_the_incoming_ones_plate() {
        Assert.Equal([1, 2], HpPrimary.initial_row(2));
        Assert.Equal([0, 2], HpPrimary.swap_row([1, 2], 0, 1));
        Assert.Equal([0, 1], HpPrimary.swap_row([2, 1], 0, 2));
        Assert.Empty(HpPrimary.initial_row(0));
    }

    [Theory]
    [InlineData("enemy", 300, 20)]
    [InlineData(null, 300, 20)]
    [InlineData("party", -300, 20)]
    [InlineData("party", 0, 20)]
    [InlineData("party", 300, 2)]
    [InlineData("party", 300, 28)]
    public void only_positive_monster_damage_to_the_party_scores(string? side, int amount, int attacker) {
        var feed = new HpThreatFeed();
        Assert.Null(feed.step("damage", 100, side, amount, attacker));
    }

    [Theory]
    [InlineData("action_used", 1002)]
    [InlineData("turn_start", 1002)]
    [InlineData(null, 91000)]
    public void joint_credit_ends_at_the_next_action_turn_or_timeout(string? edge, double lastHit) {
        var feed = new HpThreatFeed();
        feed.step("action_used", 1000, cmd: 0x60E6);
        Assert.Equal((27, 300, true), feed.step("damage", lastHit - 1, "party", 300, 27));
        if (edge != null) { feed.step(edge, lastHit); }
        Assert.Equal((20, 400, false), feed.step("damage", lastHit, "party", 400, 20));
    }

    [Fact]
    public void delta_hits_at_57_seconds_still_split_between_all_living_sisters() {
        var m = started();
        m.update([A(20, D_MINDY, 2000, 2000), A(21, D_SANDY, 2000, 2000), A(22, D_CINDY, 2000, 2000)]);
        var feed = new HpThreatFeed();
        feed.step("action_used", 1000, cmd: 0x4106);
        var hit = feed.step("damage", 58_000, "party", 9000, 22)!.Value;
        m.dealt(hit.slot, hit.amount, hit.joint);
        Assert.Equal([3000.0, 3000.0, 3000.0], new[] { m.threat(20), m.threat(21), m.threat(22) });
    }

    [Theory]
    [InlineData(HpJoint.DELTA_1A, true)]
    [InlineData(HpJoint.DELTA_1B, true)]
    [InlineData(HpJoint.DELTA_2, true)]
    [InlineData(0x4001, false)]
    [InlineData(-1, false)]
    public void direct_hit_command_id_splits_delta_attack_without_action_events(int cmd, bool expected_joint) {
        var m = started();
        m.update([A(20, D_MINDY, 2000, 2000), A(21, D_SANDY, 2000, 2000), A(22, D_CINDY, 2000, 2000)]);
        var feed = new HpThreatFeed();
        var hit = feed.step("damage", 5000, "party", 9000, 22, cmd)!.Value;
        Assert.Equal(expected_joint, hit.joint);
        m.dealt(hit.slot, hit.amount, hit.joint);
        if (expected_joint) {
            Assert.Equal([3000.0, 3000.0, 3000.0], new[] { m.threat(20), m.threat(21), m.threat(22) });
        }
        else {
            Assert.Equal([0.0, 0.0, 9000.0], new[] { m.threat(20), m.threat(21), m.threat(22) });
        }
    }

    [Fact]
    public void standalone_damage_hook_passes_parsed_command_of_attacker() {
        string c = File.ReadAllText(Path.Combine(Repo.Src, "BossBarsModule.cs"));
        int hook = c.IndexOf("private void h_sub_hp(", StringComparison.Ordinal);
        Assert.True(hook > 0);
        Assert.Contains("feed.on_party_damage(now_ms, amount, who, parsed_command(chrs + who))", c[hook..]);
    }

    // ---- lane bossodbar2 (multiboss review r2) ----

    [Fact]
    public void battle_start_closes_the_delta_window() {
        // r2 N1: a cast whose hits never came (escape, game over: no turn event follows) must not share credit with
        // the next battle's hits
        var feed = new HpThreatFeed();
        feed.step("action_used", 1000, cmd: 0x4106);
        Assert.Equal((27, 300, true), feed.step("damage", 2000, "party", 300, 27));
        feed.step("battle_start", 3000);
        Assert.Equal((27, 400, false), feed.step("damage", 3100, "party", 400, 27));
        Assert.Equal((27, 500, false), feed.step("damage", 3200, "party", 500, 27));
        // before that boundary the window lingers: the end of a battle sends no action or turn
        feed.step("action_used", 4000, cmd: 0x4106);
        Assert.Null(feed.step("game_over", 5000));
        Assert.Null(feed.step("battle_end", 5100));
        Assert.Equal((27, 600, true), feed.step("damage", 5200, "party", 600, 27));
    }

    [Fact]
    public void the_group_title_counts_the_formation_not_the_sisters_still_standing() {
        // r2 N3, design.md: the split groups are the one- and two-sister formations (kino01_71, kino05_70, kino05_71,
        // kino01_72). A full trio is that fight to the end, so it keeps its title with one sister left (intended).
        var m = started();
        HpBarActor[] trio(int mindy, int sandy, int cindy) => [A(20, D_MINDY, mindy, 2000, "Dark Mindy"), A(21, D_SANDY, sandy, 2000, "Dark Sandy"),
                                                               A(22, D_CINDY, cindy, 2000, "Dark Cindy")];
        m.update(trio(2000, 2000, 2000));
        var whole = new HpGroupTitle("DARK MAGUS SISTERS", HpGroup.DARK_SUBTITLE, "DARK MAGUS SISTERS");
        Assert.Equal(whole, HpGroup.of(m.data!));
        m.update(trio(0, 0, 2000));                    // two down: the trio's title stays
        Assert.Equal(whole, HpGroup.of(m.data!));
        Assert.Equal(D_CINDY, m.data!.lead.monster_id);  // the survivor has the big bar
        Assert.Equal("DARK MAGUS SISTERS", HpGroup.lead_epithet(m.data.lead, HpGroup.of(m.data)));
        m.update([A(22, D_CINDY, 2000, 2000, "Dark Cindy")]);   // the fallen leave the battle: same
        Assert.Equal(whole, HpGroup.of(m.data!));
        // a pair split group keeps both names when one falls
        m = started();
        m.update([A(20, D_SANDY, 2000, 2000, "Dark Sandy"), A(21, D_CINDY, 2000, 2000, "Dark Cindy")]);
        m.update([A(20, D_SANDY, 0, 2000, "Dark Sandy"), A(21, D_CINDY, 2000, 2000, "Dark Cindy")]);
        Assert.Equal(new HpGroupTitle("DARK SANDY & DARK CINDY", HpGroup.DARK_SUBTITLE, "DARK MAGUS SISTERS"), HpGroup.of(m.data!));
        Assert.Equal("DARK MAGUS SISTERS", HpGroup.lead_epithet(m.data!.lead, HpGroup.of(m.data)));
        // a lone sister of a split group is a single bar with her own epithet
        m = started();
        m.update([A(20, D_CINDY, 2000, 2000, "Dark Cindy")]);
        Assert.Null(HpGroup.of(m.data!));
        Assert.Equal("THE DELTA'S ANCHOR", HpGroup.lead_epithet(m.data!.lead, HpGroup.of(m.data)));
    }

    [Fact]
    public void any_action_closes_the_delta_window_and_so_does_any_turn() {
        // r2 N4, pinned as it is (HpThreatFeed's summary says why). Every action_used closes it, whoever acts: a
        // party member's Attack, as a counter inside the cast would be, is one.
        var feed = new HpThreatFeed();
        feed.step("action_used", 1000, cmd: 0x60E6);
        Assert.Equal((27, 300, true), feed.step("damage", 2000, "party", 300, 27));
        feed.step("action_used", 2500, cmd: 0x0001);
        Assert.Equal((27, 400, false), feed.step("damage", 2600, "party", 400, 27));
        // the turn of whoever acts next closes it too, a party member's turn included
        feed.step("action_used", 3000, cmd: 0x60E6);
        Assert.Equal((27, 500, true), feed.step("damage", 3100, "party", 500, 27));
        feed.step("turn_start", 3300);
        Assert.Equal((27, 600, false), feed.step("damage", 3400, "party", 600, 27));
        // a new Delta action opens it again
        feed.step("action_used", 4000, cmd: 0x4106);
        Assert.Equal((27, 700, true), feed.step("damage", 4100, "party", 700, 27));
    }

    // ---- the swap motion ----

    [Fact]
    public void a_swap_fades_out_then_in_over_400_ms_with_the_fill_crossfading() {
        var s = new HpSwap();
        Assert.False(s.frame(0).running);
        s.start(0, 1, promo: false, 1000);
        HpSwapFrame a = s.frame(1000), mid = s.frame(1200), end = s.frame(1400);
        Assert.Equal(1, a.out_a, 3);
        Assert.Equal(0, a.in_a, 3);
        Assert.Equal(0, mid.out_a, 3);       // 50 %: the gap between out (45 %) and in (55 %)
        Assert.Equal(0, mid.in_a, 3);
        Assert.Equal(0.5f, mid.mix, 3);
        Assert.Equal(HpSwap.DRIFT, mid.out_dy, 3);
        Assert.Equal(1, mid.sweep, 3);       // a normal swap never sweeps
        Assert.False(end.running);
        Assert.False(s.active(1400));
        Assert.True(s.active(1399));
    }

    [Fact]
    public void a_ko_promotion_holds_the_ko_then_sweeps_the_new_fill_up_from_empty() {
        var s = new HpSwap();
        s.start(0, 2, promo: true, 0);
        Assert.Equal(1700, s.total);
        HpSwapFrame hold = s.frame(700);
        Assert.Equal(1, hold.out_a, 3);      // the KO still shows
        Assert.Equal(0, hold.sweep, 3);
        HpSwapFrame early = s.frame(800 + 0.25 * 900);
        Assert.Equal(0, early.sweep, 3);     // the sweep starts at 30 %
        HpSwapFrame late = s.frame(800 + 0.9 * 900);
        Assert.InRange(late.sweep, 0.9f, 1f);
        Assert.False(s.frame(1700).running);
    }

    [Fact]
    public void a_ko_promotion_keeps_the_big_overkill_at_full_alpha_for_its_remaining_life() {
        var big = new HpFloat();
        big.update(100, 100, false, 0);
        big.update(0, 100, false, 100, new HpKill(1, 100, 9999, true));
        double now = 300, remaining = big.remaining(now);
        Assert.True(remaining > 2000);
        var swap = new HpSwap();
        swap.start(20, 21, promo: true, now, remaining);
        Assert.Equal(1f, swap.frame(now + remaining - 1).out_a);
        Assert.Equal(0f, swap.frame(now + remaining - 1).sweep);
        Assert.False(swap.active(now + remaining + 900));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void a_kill_is_not_replayed_when_its_plate_changes_size(bool bigFirst) {
        var big = new HpFloat();
        var small = new HpFloat { kills_only = true };
        void feed(int hp, double now, HpKill kill, bool useBig) {
            big.update(hp, 100, false, now, kill, show_kill: useBig);
            small.update(hp, 100, false, now, kill, show_kill: !useBig);
        }
        feed(100, 0, default, bigFirst);
        var first = new HpKill(1, 100, 9999, true);
        feed(0, 100, first, bigFirst);
        HpFloat firstSurface = bigFirst ? big : small, secondSurface = bigFirst ? small : big;
        Assert.True(firstSurface.remaining(100) > 2000);
        Assert.Equal(0, secondSurface.remaining(100));
        feed(0, 1500, first, !bigFirst);
        Assert.Equal(0, secondSurface.remaining(1500));
        feed(100, 4000, first, !bigFirst); // a revival and a second kill can use the other surface
        feed(0, 5000, first with { seq = 2 }, !bigFirst);
        Assert.True(secondSurface.remaining(5000) > 2000);
    }

    [Fact]
    public void layout_d_lights_the_new_primary_and_dims_the_old_over_300_ms() {
        var s = new HpSwap();
        Assert.Equal(1, s.light(0, 0, 0));
        Assert.Equal(0, s.light(1, 0, 0));
        s.start(0, 1, false, 1000);
        Assert.Equal(0.5f, s.light(1, 1, 1150), 3);
        Assert.Equal(0.5f, s.light(0, 1, 1150), 3);
        Assert.Equal(1, s.light(1, 1, 1300), 3);
        Assert.Equal(0, s.light(0, 1, 1300), 3);
        Assert.Equal(0, s.light(2, 1, 1150));
    }

    // ---- layouts ----

    private static HpMultiPlace placed(float w, float h, HpMultiStyle st, int co, int helpers, float od = 0) {
        float below = HpMultiLayout.extra_h(st, co, helpers, od);
        HpBarPlace p = HpBarLayout.place(w, h, helpers, [], od: od, under: below)!.Value;
        return HpMultiLayout.at(st, p.scale, p.main, co, helpers, od);
    }

    private static ChatRect round(ChatRect r) =>
        new(MathF.Round(r.x0), MathF.Round(r.y0), MathF.Round(r.x1), MathF.Round(r.y1));

    [Fact]
    public void layout_c_at_1080p_puts_two_half_width_plates_under_the_bar_and_the_pagodas_centred_under_them() {
        HpMultiPlace p = placed(1920, 1080, HpMultiStyle.LeadRow, 2, 2);
        Assert.Equal(new ChatRect(470, 170, 1450, 272), round(p.main));
        Assert.Equal(new ChatRect(470, 280, 1450, 330), round(p.co));                 // CO_TOP 8, CO_H 50
        Assert.Equal(new ChatRect(470, 280, 952, 330), round(HpMultiLayout.co_plate(p, 0)));   // (980 - 16) / 2 = 482
        Assert.Equal(new ChatRect(968, 280, 1450, 330), round(HpMultiLayout.co_plate(p, 1)));
        Assert.Equal(new ChatRect(700, 340, 1220, 370), round(p.helpers));            // 2 x 256 + 8, centred on 960
        Assert.Equal(new ChatRect(964, 340, 1220, 370), round(HpMultiLayout.helper(p, 1)));
    }

    [Fact]
    public void layout_c_one_co_boss_is_centred_and_the_od_row_pushes_the_row_down() {
        HpMultiPlace p = placed(1920, 1080, HpMultiStyle.LeadRow, 1, 0, od: 1);
        ChatRect c = HpMultiLayout.co_plate(p, 0);
        Assert.Equal(960, (c.x0 + c.x1) / 2, 2);
        Assert.Equal(482, c.x1 - c.x0, 2);
        Assert.Equal(272 + 9 + HpMultiLayout.CO_TOP, p.co.y0, 2);
        // the OD row's bottom frame stays clear of the co row
        Assert.True(p.main.y0 + HpOdLayout.Y0 + HpOdLayout.H + HpOdLayout.FRAME < p.co.y0);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2240, 1260)]
    public void layout_c_and_d_fit_on_screen_and_inside_the_plate_with_three_co_bosses_and_two_helpers(int w, int h) {
        foreach (HpMultiStyle st in new[] { HpMultiStyle.LeadRow, HpMultiStyle.Peers }) {
            HpMultiPlace p = placed(w, h, st, 2, 2, od: 1);
            Assert.True(p.helpers.y1 <= h);
            Assert.True(p.helpers.x0 >= p.main.x0 - 0.01f && p.helpers.x1 <= p.main.x1 + 0.01f);
            Assert.Equal((p.main.x0 + p.main.x1) / 2, (p.helpers.x0 + p.helpers.x1) / 2, 2);
            float s = p.scale;
            Assert.Equal(HpBarLayout.HELPER_H * s, p.helpers.y1 - p.helpers.y0, 2);
            if (st == HpMultiStyle.LeadRow) {
                Assert.True(p.helpers.y0 >= p.co.y1);
                Assert.True(HpMultiLayout.co_plate(p, 1).x1 <= p.main.x1 + 0.01f);
            }
            else {
                Assert.Equal(default, p.co);
                // the OD lines under D's blades end above the helpers
                Assert.True(p.main.y0 + (HpMultiLayout.D_OD_Y0 + HpMultiLayout.D_OD_H + HpOdLayout.FRAME) * s <= p.helpers.y0 + 0.01f);
                var (x0, x1) = HpMultiLayout.d_blade(p.main, 0, 3, s);
                var (y0, y1) = HpMultiLayout.d_blade(p.main, 2, 3, s);
                Assert.Equal(p.main.x0, x0, 2);
                Assert.Equal(p.main.x1, y1, 2);
                Assert.Equal(x1 - x0, y1 - y0, 2);
            }
        }
    }

    [Fact]
    public void four_helpers_shrink_to_fit_a_narrow_plate_and_stay_centred() {
        var main = new ChatRect(500, 100, 1000, 202);
        HpMultiPlace p = HpMultiLayout.at(HpMultiStyle.LeadRow, 1, main, 1, 4, 0);
        Assert.True(p.helper_w < HpBarLayout.HELPER_W);
        Assert.Equal(500, p.helpers.x0, 2);
        Assert.Equal(1000, p.helpers.x1, 2);
    }

    [Fact]
    public void the_bars_height_grows_with_the_co_row_and_the_helpers() {
        float c0 = HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 0, 0, 0);
        float c1 = HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 1, 0, 0);
        float c2 = HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 1, 2, 0);
        float c3 = HpMultiLayout.extra_h(HpMultiStyle.LeadRow, 1, 2, 1);
        Assert.Equal(0, c0);
        Assert.Equal(HpMultiLayout.CO_TOP + HpMultiLayout.CO_H, c1);
        Assert.Equal(c1 + HpMultiLayout.CO_HELPER_GAP + HpBarLayout.HELPER_H, c2);
        Assert.Equal(c2 + 9, c3, 3);
        Assert.True(HpMultiLayout.extra_h(HpMultiStyle.Peers, 2, 0, 1) > HpMultiLayout.extra_h(HpMultiStyle.Peers, 2, 0, 0));
    }

    [Theory]
    [InlineData(1, "THE DELTA'S SPARK")]
    [InlineData(2, "DARK MAGUS SISTERS")]
    [InlineData(3, "DARK MAGUS SISTERS")]
    public void layout_c_reserves_the_delta_line_for_a_lone_sister(int count, string want) {
        var m = started();
        HpBarActor[] sisters = [A(20, D_MINDY, 1000, 1000), A(21, D_SANDY, 1000, 1000), A(22, D_CINDY, 1000, 1000)];
        m.update(sisters[..count]);
        Assert.Equal(want, HpGroup.lead_epithet(m.data!.lead, HpGroup.of(m.data)));
    }

    [Fact]
    public void layout_c_keeps_seymour_and_animas_individual_epithets() {
        var m = started();
        m.update([A(20, SEYMOUR, 1000, 1000), A(21, ANIMA, 1000, 1000)]);
        var group = HpGroup.of(m.data!);
        Assert.Equal("MAESTER OF THE GUADO", HpGroup.lead_epithet(m.data!.main, group));
        Assert.Equal("BOUND IN SORROW", HpGroup.lead_epithet(m.data.co[0], group));
    }

    // ---- titles ----

    [Fact]
    public void the_group_titles_are_maxs() {
        HpGroupTitle? g(params int[] ids) => HpGroup.of(ids, ids.Select(i => $"Dark m{i - 0x1000}").ToArray());
        Assert.Equal(new HpGroupTitle("SEYMOUR & ANIMA", "BOUND IN SORROW", "MAESTER OF THE GUADO"), g(SEYMOUR, ANIMA));
        Assert.Equal(new HpGroupTitle("DARK MAGUS SISTERS", "THE DARK TRINITY ASCENDS", "DARK MAGUS SISTERS"),
                     g(D_MINDY, D_SANDY, D_CINDY));
        Assert.Equal("BIRAN & YENKE", g(BIRAN, YENKE)!.Value.title);
        Assert.Equal("THE MAGUS SISTERS", g(MINDY, SANDY, CINDY)!.Value.title);
        Assert.Equal("BELGEMINE'S LAST CHALLENGE", g(R_MINDY, R_SANDY, R_CINDY)!.Value.subtitle);
        Assert.Equal(new HpGroupTitle("DARK M342 & DARK M341", "THE DARK TRINITY ASCENDS", "DARK MAGUS SISTERS"), g(D_SANDY, D_CINDY));
        Assert.Null(g(D_MINDY));
        Assert.Null(g(SEYMOUR, BIRAN));   // mixed groups: none
        Assert.Equal("THE DELTA'S SPARK", HpHerald.epithet_of(D_MINDY));
        Assert.Equal("BOUND IN SORROW", HpHerald.epithet_of(ANIMA));
    }

    [Fact]
    public void a_lone_dark_sister_has_her_own_delta_line_and_the_group_keeps_the_trinity_line() {
        // ids: m341 Dark Cindy, m342 Dark Sandy, m343 Dark Mindy (formation order Mindy, Sandy, Cindy)
        Assert.Equal("THE DELTA'S ANCHOR", HpHerald.epithet_of(D_CINDY));
        Assert.Equal("THE DELTA'S EDGE", HpHerald.epithet_of(D_SANDY));
        Assert.Equal("THE DELTA'S SPARK", HpHerald.epithet_of(D_MINDY));
        Assert.Equal("THE DARK TRINITY ASCENDS", HpGroup.DARK_SUBTITLE);
        Assert.Equal("THE DARK TRINITY ASCENDS", HpGroup.of([D_MINDY, D_SANDY, D_CINDY], ["a", "b", "c"])!.Value.subtitle);
        Assert.Equal("THE DARK TRINITY ASCENDS", HpGroup.of([D_SANDY, D_CINDY], ["Dark Sandy", "Dark Cindy"])!.Value.subtitle);
    }

    [Fact]
    public void a_model_read_finds_its_group_from_the_bars() {
        var m = started();
        m.update([A(20, BIRAN, 1200, 1200, "Biran Ronso"), A(21, YENKE, 1200, 1200, "Yenke Ronso")]);
        Assert.Equal("PRIDE OF THE RONSO", HpGroup.of(m.data!)!.Value.subtitle);
        m = started();
        m.update([A(20, BFA, 60000, 60000)]);
        Assert.Null(HpGroup.of(m.data!));
    }

    // ---- the end and the kill cues with co-bosses ----

    [Fact]
    public void the_bars_end_only_when_every_co_boss_is_down() {
        var m = started();
        m.update([A(20, BIRAN, 1200, 1200), A(21, YENKE, 1200, 1200)]);
        m.update([A(20, BIRAN, 0, 1200), A(21, YENKE, 1200, 1200)]);
        Assert.False(HpBarFade.ending(m.data!));
        m.update([A(20, BIRAN, 1200, 1200), A(21, YENKE, 0, 1200)]);   // a revive of the main (Biran) while Yenke falls
        Assert.False(HpBarFade.ending(m.data!));
        m.update([A(20, BIRAN, 0, 1200), A(21, YENKE, 0, 1200)]);
        Assert.True(HpBarFade.ending(m.data!));
    }
}
