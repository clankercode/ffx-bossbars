// Lane bosscolors (Max 2026-12-04: "make sure that all the bosses have appropriate colors set"): every boss bar has a
// theme, and no theme can be taken for the warm low-HP tiers or the final form's BLOOD. Why each colour:
// notes/bosscolors/impl.md; the r1 lows (the jade helper plates beside a boss, each Dark Aeon darker than its aeon):
// notes/bosscolors2/impl.md.

namespace Xertrov.BossBars.Tests;

using Xunit;

public class HpThemeTests {
    private const int M = 0x1000;

    /// <summary>Helper plates (rank 2/3: Geneaux's tentacles, Gui's head and arms, Negator, Mortibody, Genais, the Guado
    ///     Guardians, Mortiorchis, the Yu Pagodas, Ultima Buster's parts, Penance's arms) draw the jade/warm tier colours
    ///     (McpOsd.HpBars.cs draw_ink_plate reads HpBarColours.fill, never HpTheme), so a theme on them would never show.
    ///     A new helper must be added here on purpose, and to HELPER_FIGHTS below beside the boss it shares a fight
    ///     with.</summary>
    private static readonly HashSet<int> HELPERS = [
        M + 103,                                      // Geneaux's tentacles
        M + 160, M + 161,                             // Gui's head and arms
        M + 123,                                      // the Negator beside the Crawler
        M + 127,                                      // the Mortibody beside Seymour Natus
        M + 139,                                      // the Sinspawn Genais beside Sin
        M + 141,                                      // the Guado Guardians beside Seymour
        M + 143,                                      // the Mortiorchis beside Seymour Flux
        HpBarIds.YU_PAGODA_L, HpBarIds.YU_PAGODA_R,   // inside Sin: BFA, the aeons, the Magus Sisters, Yu Yevon
        M + 272, M + 273,                             // Ultima Buster's parts
        M + 345, M + 346,                             // Penance's arms
    ];

    /// <summary>The fights that show helper plates: (fight, the rank-1 bosses, the helpers beside them). Sources: the
    ///     bar table's formation notes (HpBarIds) and, for the Yu Pagodas, notes/pagodabars/impl.md (sins06_00,
    ///     sins07_00..07, sins07_10). A helper plate at full HP is the Normal tier's jade (HpBarColours.fill); its
    ///     lower tiers are the warm ones every theme already keeps clear of (WARM). So each boss here must read apart
    ///     from jade (bosscolors r1 L2: the co-boss rows never saw these pairings, and Sin's Sandy sat 0.064 from the
    ///     Yu Pagoda plates).</summary>
    private static readonly (string fight, int[] bosses, int[] helpers)[] HELPER_FIGHTS = [
        ("Geneaux and its tentacles", [102], [103]),
        ("Gui and its head and arms", [117], [160, 161]),
        ("Crawler and the Negator", [122], [123]),
        ("Seymour, Anima and the Guado Guardians", [124, 125], [141]),
        ("Seymour Natus and the Mortibody", [126], [127]),
        ("Sin and the Sinspawn Genais", [138], [139]),
        ("Seymour Flux and the Mortiorchis", [142], [143]),
        ("Braska's Final Aeon and the Yu Pagodas", [132], [173, 174]),
        ("Yu Yevon's aeons and the Yu Pagodas", [163, 164, 165, 166, 167, 168, 169], [173, 174]),
        ("Sin's Magus Sisters and the Yu Pagodas", [178, 179, 180], [173, 174]),
        ("Yu Yevon and the Yu Pagodas", [176], [173, 174]),
        ("Ultima Buster and its parts", [280], [272, 273]),
        ("Penance and its arms", [344], [345, 346]),
    ];

    /// <summary>Bosses that stay within NEAR_COBOSS of the jade helper plate, each with its reason. An entry is live only
    ///     while the distance is still under the line: once the theme moves clear, the theory asks for its removal.</summary>
    private static readonly Dictionary<int, string> JADE_HELPER_OK = new() {
        [138] = "Sin's ABYSS is the bosstitles theme the ferry fin shares too (the_existing_story_themes_stay pins it): "
                + "Sin's fins and core are that teal, and the Genais plate is small and sits apart",
    };

    /// <summary>The colours a full-HP theme must never be taken for: the final form's crimson and its deeper low-HP
    ///     stops (HpPhase.tier_fill), and the warm Wounded/Low/Critical tiers every other form drops to.</summary>
    private static readonly (string name, uint mid)[] WARM = [
        ("BLOOD", HpTheme.BLOOD.mid),
        ("final Wounded", HpPhase.tier_fill(HpTier.Wounded, 2, 2).mid),
        ("final Low", HpPhase.tier_fill(HpTier.Low, 2, 2).mid),
        ("final Critical", HpPhase.tier_fill(HpTier.Critical, 2, 2).mid),
        ("Wounded", HpBarColours.fill(HpTier.Wounded).mid),
        ("Low", HpBarColours.fill(HpTier.Low).mid),
        ("Critical", HpBarColours.fill(HpTier.Critical).mid),
    ];

    /// <summary>OKLab distance under which two mids read as the same colour on the bar.</summary>
    private const double NEAR_WARM = 0.12, NEAR_COBOSS = 0.10, NEAR_DARK = 0.08;

    /// <summary>The Dark Aeons (kernel ids m334-m343): (aeon, its bar's id, the Dark bar's id). Anima is the one id per
    ///     aeon (m125 and m265 share CHAINED_WINE); the sisters are their own rows.</summary>
    private static readonly (string aeon, int aeon_id, int dark_id)[] DARK_PAIRS = [
        ("Valefor", 254, 334), ("Ifrit", 284, 335), ("Ixion", 285, 336), ("Shiva", 286, 337), ("Bahamut", 287, 338),
        ("Anima", 265, 339), ("Yojimbo", 288, 340), ("Cindy", 178, 341), ("Sandy", 179, 342), ("Mindy", 180, 343),
    ];

    /// <summary>The Dark Aeons whose bar is not a darker take on their aeon, each with its reason. They still read as
    ///     their own colour (NEAR_DARK). An entry is live only while the Dark bar is not darker: the Fact below asks for
    ///     its removal once it is.</summary>
    private static readonly Dictionary<int, string> DARK_OWN_LOOK = new() {
        [339] = "Dark Anima's hide is a lighter green-grey than Anima's crimson-black: GRAVE_MOSS follows the Dark model "
                + "(notes/bosscolors/impl.md)",
    };

    public static IEnumerable<object[]> Helper_fights() => HELPER_FIGHTS.Select(f => new object[] { f.fight, f.bosses, f.helpers });

    public static IEnumerable<object[]> Dark_pairs() => DARK_PAIRS.Select(p => new object[] { p.aeon, p.aeon_id, p.dark_id });

    [Fact]
    public void every_main_and_co_boss_bar_has_a_theme_and_every_helper_is_a_known_exemption() {
        var missing = new List<string>();
        foreach (int id in HpBarIds.ids()) {
            int rank = HpBarIds.rank(id, inside_sin: true);
            if (rank == 1 && !HpTheme.themed(id)) { missing.Add($"m{id - M}"); }
            if (rank > 1) { Assert.True(HELPERS.Contains(id), $"m{id - M} is a helper bar: add it to HELPERS (tier colours) or give it rank 1"); }
        }
        Assert.True(missing.Count == 0, "boss bars on the default jade: " + string.Join(", ", missing));
        foreach (int id in HELPERS) { Assert.True(HpBarIds.rank(id, inside_sin: true) > 1, $"m{id - M} is no longer a helper"); }
    }

    [Fact]
    public void no_theme_reads_as_blood_or_a_warm_low_hp_tier() {
        foreach ((int id, var forms) in HpTheme.all()) {
            foreach (var f in forms) {
                foreach ((string name, uint warm) in WARM) {
                    double d = Distance(f.mid, warm);
                    Assert.True(d >= NEAR_WARM, $"m{id} mid #{f.mid:X6} is {d:F3} from {name} #{warm:X6}");
                }
                // nothing in the orange/amber/brown hue band of the warm tiers (OKLCH hue 10..110 degrees)
                (double l, double c, double h) = Lch(f.mid);
                Assert.False(h is > 10 and < 110, $"m{id} mid #{f.mid:X6} hue {h:F0} sits in the warm tiers' band");
                // reads on the dark glass, and saturated enough to look meant
                Assert.True(l >= 0.48 && Hsl_l(f.mid) >= 0.35, $"m{id} mid #{f.mid:X6} too dark (L {l:F2})");
                Assert.True(c >= 0.08, $"m{id} mid #{f.mid:X6} too grey (C {c:F3})");
                // the shape every palette has: a light top, the mid, a deep bottom
                Assert.True(HpPhase.luma(f.top) > HpPhase.luma(f.mid) && HpPhase.luma(f.mid) > HpPhase.luma(f.bottom),
                            $"m{id}: top/mid/bottom out of order");
            }
        }
    }

    [Theory]
    [InlineData("Seymour + Anima", new[] { 124, 125 })]
    [InlineData("Biran + Yenke", new[] { 134, 135 })]
    [InlineData("Sin's Magus Sisters", new[] { 178, 179, 180 })]
    [InlineData("Belgemine's Magus Sisters", new[] { 289, 290, 291 })]
    [InlineData("the Dark Magus Sisters", new[] { 341, 342, 343 })]
    public void bosses_in_one_fight_have_clearly_different_colours(string fight, int[] ids) {
        for (int i = 0; i < ids.Length; i++) {
            for (int j = i + 1; j < ids.Length; j++) {
                uint a = HpPhase.fill(1, 1, M + ids[i]).mid, b = HpPhase.fill(1, 1, M + ids[j]).mid;
                double d = Distance(a, b);
                Assert.True(d >= NEAR_COBOSS, $"{fight}: m{ids[i]} #{a:X6} and m{ids[j]} #{b:X6} only {d:F3} apart");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Helper_fights))]
    public void a_boss_and_the_helper_plates_in_its_fight_have_clearly_different_colours(string fight, int[] bosses, int[] helpers) {
        uint jade = HpBarColours.fill(HpTier.Normal).mid;   // what a helper plate shows at full HP
        foreach (int h in helpers) { Assert.Contains(M + h, HELPERS); }
        foreach (int b in bosses) {
            Assert.Equal(1, HpBarIds.rank(M + b, inside_sin: true));
            // every form before the last carries the theme (BFA: form 1); the final form is BLOOD, far from jade
            int stages = HpBarIds.stages(M + b);
            for (int stage = 1, last = Math.Max(1, stages); stage <= last; stage++) {
                uint mid = HpPhase.fill(stage, stages, M + b).mid;
                double d = Distance(mid, jade);
                if (JADE_HELPER_OK.TryGetValue(b, out var why)) {
                    Assert.True(d < NEAR_COBOSS, $"m{b} #{mid:X6} is now {d:F3} from the jade helper plate: drop it from JADE_HELPER_OK ({why})");
                    continue;
                }
                Assert.True(d >= NEAR_COBOSS, $"{fight}: m{b} #{mid:X6} only {d:F3} from the jade helper plate #{jade:X6}");
            }
        }
    }

    [Fact]
    public void every_helper_is_in_a_fight_row_and_every_jade_exemption_is_live() {
        var placed = HELPER_FIGHTS.SelectMany(f => f.helpers).ToArray();
        foreach (int h in HELPERS) { Assert.Contains(h - M, placed); }   // a new helper must be put beside its boss
        foreach (var f in HELPER_FIGHTS) { Assert.Empty(f.bosses.Intersect(f.helpers)); }
        foreach (int b in JADE_HELPER_OK.Keys) {
            Assert.True(HELPER_FIGHTS.Any(f => f.bosses.Contains(b)), $"m{b} in JADE_HELPER_OK shares no fight with a helper plate");
        }
    }

    [Fact]
    public void each_magus_sister_keeps_her_colour_family_in_every_fight() {
        // kernel ids (groups.md): Sin's m178 Cindy, m179 Sandy, m180 Mindy; Belgemine's m290 Cindy, m289 Sandy, m291 Mindy;
        // the Dark sisters m341 Cindy, m342 Sandy, m343 Mindy (a deeper shade of the same hue family)
        Assert.Equal(HpPhase.fill(1, 1, M + 178), HpPhase.fill(1, 1, M + 290));
        Assert.Equal(HpPhase.fill(1, 1, M + 179), HpPhase.fill(1, 1, M + 289));
        Assert.Equal(HpPhase.fill(1, 1, M + 180), HpPhase.fill(1, 1, M + 291));
        foreach ((int light, int dark) in new[] { (178, 341), (179, 342), (180, 343) }) {
            (double ll, _, double lh) = Lch(HpPhase.fill(1, 1, M + light).mid);
            (double dl, _, double dh) = Lch(HpPhase.fill(1, 1, M + dark).mid);
            Assert.True(dl < ll, $"Dark m{dark} is not deeper than m{light}");
            Assert.True(Math.Abs(((dh - lh + 540) % 360) - 180) < 25, $"Dark m{dark} left m{light}'s hue family");
        }
    }

    [Theory]
    [MemberData(nameof(Dark_pairs))]
    public void each_dark_aeon_is_a_darker_take_on_its_aeon(string aeon, int aeon_id, int dark_id) {
        // bosscolors r1 L3: Yojimbo and Dark Yojimbo were 0.046 apart, and the Dark one read bluer, not darker
        uint a = HpPhase.fill(1, 1, M + aeon_id).mid, d = HpPhase.fill(1, 1, M + dark_id).mid;
        double de = Distance(a, d);
        Assert.True(de >= NEAR_DARK, $"Dark {aeon}: m{dark_id} #{d:X6} only {de:F3} from m{aeon_id} #{a:X6}");
        if (DARK_OWN_LOOK.TryGetValue(dark_id, out var _)) { return; }   // its own look, on purpose
        (double al, _, _) = Lch(a);
        (double dl, _, _) = Lch(d);
        Assert.True(dl < al, $"Dark {aeon} (m{dark_id} L {dl:F3}) is not darker than {aeon} (m{aeon_id} L {al:F3})");
    }

    [Fact]
    public void every_dark_aeon_has_its_aeon_and_every_own_look_exception_is_live() {
        int[] darks = DARK_PAIRS.Select(p => p.dark_id).ToArray();
        Assert.Equal(darks.Length, darks.Distinct().Count());
        // the Dark Aeon block of the kernel ids (m334-m343): a theme row there needs its aeon here
        Assert.Equal(darks.Order().ToArray(), HpTheme.all().Select(r => r.id).Where(id => id is >= 334 and <= 343).Order().ToArray());
        foreach (var (_, aeon_id, dark_id) in DARK_PAIRS) {
            Assert.True(HpTheme.themed(M + aeon_id) && HpTheme.themed(M + dark_id), $"m{aeon_id}/m{dark_id} lost its theme");
        }
        foreach (int dark in DARK_OWN_LOOK.Keys) {
            int aeon_id = DARK_PAIRS.First(p => p.dark_id == dark).aeon_id;
            // live only while the Dark bar really is not darker than its aeon
            (double al, _, _) = Lch(HpPhase.fill(1, 1, M + aeon_id).mid);
            (double dl, _, _) = Lch(HpPhase.fill(1, 1, M + dark).mid);
            Assert.True(dl >= al, $"m{dark} is darker than m{aeon_id} now: drop it from DARK_OWN_LOOK");
        }
    }

    [Fact]
    public void one_aeon_has_one_colour_whoever_summons_it() {
        Assert.Equal(HpPhase.fill(1, 1, M + 125), HpPhase.fill(1, 1, M + 265));   // Seymour's and Belgemine's Anima
    }

    [Fact]
    public void the_existing_story_themes_stay() {
        Assert.Equal((0xE2B4FFu, 0xA85CECu, 0x4E1C86u), HpPhase.fill(1, 3, M + 130));
        Assert.Equal((0xB4A0FFu, 0x6236E8u, 0x220E80u), HpPhase.fill(2, 3, M + 130));
        Assert.Equal(HpTheme.BLOOD, HpPhase.fill(3, 3, M + 130));
        Assert.Equal((0xB0D8FFu, 0x3C8CF0u, 0x123E8Au), HpPhase.fill(1, 2, M + 132));
        Assert.Equal(HpTheme.BLOOD, HpPhase.fill(2, 2, M + 132));
        Assert.Equal((0x96F2E6u, 0x1FB2A4u, 0x0A5652u), HpPhase.fill(1, 1, M + 138));
        Assert.Equal(HpPhase.fill(1, 1, M + 138), HpPhase.fill(1, 1, M + 113));     // the ferry fin is Sin too
    }

    // ---- OKLab (Björn Ottosson's), enough for distances between bar colours ----
    private static (double l, double a, double b) Lab(uint c) {
        static double lin(uint v) { double u = v / 255.0; return u <= 0.04045 ? u / 12.92 : Math.Pow((u + 0.055) / 1.055, 2.4); }
        double r = lin((c >> 16) & 0xFF), g = lin((c >> 8) & 0xFF), b = lin(c & 0xFF);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    private static double Distance(uint x, uint y) {
        var (l1, a1, b1) = Lab(x);
        var (l2, a2, b2) = Lab(y);
        return Math.Sqrt((l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2));
    }

    private static (double l, double c, double h) Lch(uint x) {
        var (l, a, b) = Lab(x);
        return (l, Math.Sqrt(a * a + b * b), (Math.Atan2(b, a) * 180 / Math.PI + 360) % 360);
    }

    private static double Hsl_l(uint c) {
        double r = ((c >> 16) & 0xFF) / 255.0, g = ((c >> 8) & 0xFF) / 255.0, b = (c & 0xFF) / 255.0;
        return (Math.Max(r, Math.Max(g, b)) + Math.Min(r, Math.Min(g, b))) / 2;
    }
}
