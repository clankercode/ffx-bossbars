// Lane epicbar (Max 2026-11-29): the boss HP bar's "Herald" look (gallery option A, ~/served-html/ff33/epic-bossbar/,
// mock.html drawA). Pure half: the epithet table, the form gems, the final-form switch, the banner and blade geometry
// in design units (1080p px, relative to the plate's top-left), the convex-polygon band clip the blade's fills use,
// the ember sparks (fixed tables, no per-frame allocation) and the font faces' metrics. The draw is in
// McpOsd.HpBars.cs; the model, animation, colours and the free-space layout stay in HpBars.Pure.cs.
//
// Layout (design units, from the plate's top; the mock at 1080p: plate top 170, x 470..1450):
//   epithet  Cinzel 700 15.6 px, letter-spacing 5, baseline 19     (one per form, lane bosstitles; crimson on the last form)
//   rules    y 45, from the name's ends +26 out to RULE_END_INSET from the plate's ends, gold fading out, a diamond
//            and a curl at the inner end
//   name     Cinzel 700 36 px, letter-spacing 3.6, baseline 58, silver gradient top to bottom
//   numbers  Barlow Semi Condensed 700 21 / 600 15, baseline 70, right edge NUM_INSET in from the plate's right
//   blade    y 77..93, points TIP long at each end; notches below it to 101; gem seat centred on its top edge
//   helpers  a row centred under the blade

namespace Xertrov.BossBars;

using System.Numerics;

/// <summary>A form gem's state: forms already beaten (ash), the current form (gold; crimson on the final form),
///     forms still to come (an outline).</summary>
public enum HpGem : byte { Spent, Current, Sealed }

/// <summary>A font face's metrics per em, from its hhea table: ImGui's size is the ascent-to-descent height
///     (ChatLayout.FONT_EM's rule), so a CSS px size draws at css x em; the baseline sits asc x css below the top.</summary>
public readonly record struct HpFace(float em, float asc) {
    /// <summary>ImGui's size for a CSS px size.</summary>
    public float size(float css_px) => css_px * em;

    /// <summary>The text's top for a baseline at <paramref name="baseline"/>.</summary>
    public float top(float baseline, float css_px) => baseline - css_px * asc;
}

public static class HpHerald {
    // ---- the faces (resources/fonts, SIL OFL 1.1; hhea ascender/descender per 1000 em) ----
    /// <summary>Cinzel 700 (a static instance of the variable Cinzel.ttf at wght 700): 976 / -372.</summary>
    public static readonly HpFace CINZEL = new(1.348f, 0.976f);
    /// <summary>Barlow Semi Condensed Bold / SemiBold: 1000 / -200.</summary>
    public static readonly HpFace BARLOW = new(1.2f, 1.0f);
    /// <summary>Rubik 600 (a static instance of the variable Rubik.ttf at wght 600): 935 / -250.</summary>
    public static readonly HpFace RUBIK = new(1.185f, 0.935f);
    /// <summary>Noto Sans (Fahrenheit's default font; the fallback when ours did not load): 1069 / -293.</summary>
    public static readonly HpFace NOTO = new(1.362f, 1.069f);

    // ---- the banner and blade (design units, from the plate's top-left) ----
    // the epithet is 20% bigger than epicbar's 13 px (Max 2026-11-29)
    public const float EPITHET_BASE = 19, EPITHET_PX = 15.6f, EPITHET_LS = 5f;
    public const float RULE_Y = 45, RULE_NAME_GAP = 26, RULE_END_INSET = 60, RULE_MIN = 30;
    public const float NAME_BASE = 58, NAME_PX = 36, NAME_LS = 3.6f;
    /// <summary>The name's silver ramp (top to bottom: white, NAME_MID at .55, NAME_LOW at .8, NAME_BOTTOM at 1). Lane
    ///     nametint (Max 2026-11-30, gallery ~/served-html/ff33/nametint option B): the lower two stops lean toward the
    ///     form's theme, a subtle tint in the name with no extra draws (the fill's vertex colours only).</summary>
    public const uint NAME_MID = 0xE6E9F6, NAME_LOW = 0xC8CDE6, NAME_BOTTOM = 0xAEB5D6;
    public const float NAME_LOW_TINT = 0.22f, NAME_BOTTOM_TINT = 0.42f;

    /// <summary>The name's .8 and 1 stops for a theme (<paramref name="top"/>, <paramref name="mid"/> of the form's fill):
    ///     NAME_LOW toward the theme's top by NAME_LOW_TINT, NAME_BOTTOM toward its mid by NAME_BOTTOM_TINT.</summary>
    public static (uint low, uint bottom) name_tint(uint top, uint mid) =>
        (HpPhase.mix(NAME_LOW, top, NAME_LOW_TINT), HpPhase.mix(NAME_BOTTOM, mid, NAME_BOTTOM_TINT));
    /// <summary>The name shrinks to fit beside the numbers down to this scale; the plate's minimum width keeps it.</summary>
    public const float NAME_MIN_SCALE = 0.8f, NAME_GAP = 24;
    public const float NUM_BASE = 70, NUM_PX = 21, MAX_PX = 15, NUM_INSET = 10, NUM_LS = 0.4f;
    public const float BLADE_Y0 = 77, BLADE_Y1 = 93, TIP = 16, RIM = 3, NOTCH_H = 5, NOTCH_GAP = 3;
    public const float GEM_GAP = 30, GEM_R = 6.5f, GEM_R_CURRENT = 8;
    public const float SPARK_RISE = 20;
    /// <summary>Text below this many pixels gets this size instead (the 720p floor).</summary>
    public const float MIN_TEXT_PX = 10;

    // ---- helper plates (design units, from the helper plate's top-left) ----
    // Style B: the name and HP sit over the ink body and a subtle tier wash. The 5 px lip carries the fill
    // gradient and lead edge; there is no separate helper OD line. HELPER_INSET keeps the rim inside the plate.
    public const float NOTCH_BOTTOM = BLADE_Y1 + NOTCH_GAP + NOTCH_H;
    public const float HELPER_INSET = 4, HELPER_BAR_Y0 = 3, HELPER_BAR_H = 24, HELPER_TIP = 11, HELPER_RIM = 2,
                       HELPER_RIM_TOP = HELPER_BAR_Y0 - HELPER_RIM, HELPER_LIP_H = 5,
                       HELPER_TEXT_PAD = 1, HELPER_NAME_PX = 14, HELPER_NAME_LS = 1, HELPER_HP_PX = 17,
                       HELPER_NAME_BASE = HELPER_BAR_Y0 + 13.6f, HELPER_NAME_GAP = 7, HELPER_HP_LS = 0.3f;

    /// <summary>Tighten letter-spacing, then shrink; fade an unusually long name if it still does not fit.</summary>
    public const float HELPER_NAME_LS_MIN = 0.2f, HELPER_NAME_MIN_SCALE = 0.82f, HELPER_NAME_FADE = 14;

    /// <summary>How a helper name fits <paramref name="room"/> pixels: its letter-spacing (pixels) and its size scale.
    ///     <paramref name="glyphs_w"/> is the glyph advances at full size without spacing, <paramref name="gaps"/> the
    ///     gaps between glyphs. Full spacing when it fits; else less spacing; else smaller, never below the minimum.</summary>
    public static (float ls, float k) helper_name_fit(float room, float glyphs_w, int gaps, float s) {
        float ls_max = HELPER_NAME_LS * s, ls_min = HELPER_NAME_LS_MIN * s;
        gaps = Math.Max(0, gaps);
        if (glyphs_w + gaps * ls_max <= room || glyphs_w <= 0) { return (ls_max, 1); }
        if (gaps > 0 && glyphs_w + gaps * ls_min <= room) { return ((room - glyphs_w) / gaps, 1); }
        float k = Math.Clamp(room / (glyphs_w + gaps * ls_min), HELPER_NAME_MIN_SCALE, 1);
        return (ls_min * k, k);
    }

    /// <summary>The title table (lane bosstitles, Max 2026-11-29: "unique (sub)titles for each stage"): monster id
    ///     (0x1000 + mNNN) -> one epithet per form (index 0 = form 1), upper case, short, in-world, English. A boss with
    ///     fewer rows than forms reuses its last row. Sources per row: notes/bosstitles/impl.md (all ours except the
    ///     Magus Sisters' group name). Story bosses without a bar yet have their row ready for when bars reach them.</summary>
    private static readonly Dictionary<int, string[]> TITLES = new() {
        [0x1000 + 130] = ["FIRST HIGH SUMMONER", "WARDEN OF THE FINAL SUMMONING", "MOTHER OF THE CALM"], // Yunalesca
        [0x1000 + 132] = ["A FATHER'S LAST PRAYER", "VESSEL OF YU YEVON"],         // Braska's Final Aeon
        [0x1000 + 136] = ["THE CALAMITY RISES"],      // Sin, Left Fin
        [0x1000 + 137] = ["THE CALAMITY TURNS"],      // Sin, Right Fin
        [0x1000 + 138] = ["THE ENDLESS CALAMITY"],    // Sin
        [0x1000 + 140] = ["THE CALAMITY UNLEASHED"],  // Overdrive Sin
        [0x1000 + 131] = ["MAESTER UNBOUND"],         // Seymour Omnis
        [0x1000 + 176] = ["THE SPIRAL OF DEATH"],     // Yu Yevon
        // Yu Yevon's aeons inside Sin (valfare_e .. yojinbou_e)
        [0x1000 + 163] = ["WINGS IN THRALL"], [0x1000 + 164] = ["FLAME IN THRALL"], [0x1000 + 165] = ["THUNDER IN THRALL"],
        [0x1000 + 166] = ["ICE IN THRALL"], [0x1000 + 167] = ["KING IN THRALL"], [0x1000 + 168] = ["SORROW IN THRALL"],
        [0x1000 + 169] = ["BLADE IN THRALL"],
        [0x1000 + 180] = ["THE MAGUS SISTERS"], [0x1000 + 179] = ["THE MAGUS SISTERS"], [0x1000 + 178] = ["THE MAGUS SISTERS"],
        // story and optional bosses (one form each; no bar yet)
        [0x1000 + 170] = ["WARDEN OF THE HIGHWAY"],          // Tanker
        // lane bosslist3: four of these rows sat on the ids the old BossIds comments named (101 "Geosgaeno",
        // 109 "Klikk", 113 "Echuilles", 114 "Ammes"). `ffx monster list` gives 101 Tros, 109 Geosgaeno, 113 Sin,
        // 114 Echuilles, so each row is on its own boss and Tros and the ferry fin have their own.
        [0x1000 + 159] = ["FIRST SPAWN OF SIN"],             // Sinspawn Ammes
        [0x1000 + 109] = ["DWELLER IN THE DROWNED RUINS"],   // Geosgaeno
        [0x1000 + 158] = ["BANE OF THE SALVAGE CREW"],       // Klikk
        [0x1000 + 114] = ["SPAWN OF THE OPEN SEA"],          // Sinspawn Echuilles
        [0x1000 + 101] = ["TERROR OF THE FLOODED HALL"],     // Tros
        [0x1000 + 113] = ["THE CALAMITY STIRS"],             // Sin, the ferry fin
        [0x1000 + 102] = ["SCOURGE OF KILIKA"],              // Sinspawn Geneaux
        [0x1000 + 110] = ["WRECKER OF THE STADIUM"],         // Oblitzerator
        [0x1000 + 104] = ["BANE OF THE HIGHROAD"],           // Chocobo Eater
        [0x1000 + 117] = ["RUIN OF OPERATION MI'IHEN"],      // Sinspawn Gui
        [0x1000 + 111] = ["HUNTER OF THE MOONFLOW"],         // Extractor
        [0x1000 + 121] = ["THE SHIFTING SPHERE"],            // Spherimorph
        [0x1000 + 122] = ["SIEGE MACHINA"],                  // Crawler
        [0x1000 + 124] = ["MAESTER OF THE GUADO"],           // Seymour
        [0x1000 + 119] = ["GUARDIAN OF THE SKIES"],          // Evrae
        [0x1000 + 120] = ["THE GUARDIAN UNDYING"],           // Evrae Altana
        [0x1000 + 126] = ["MAESTER RETURNED"],               // Seymour Natus
        [0x1000 + 112] = ["THE SILENT GUARDIAN"],            // Kimahri
        [0x1000 + 134] = ["PRIDE OF THE RONSO"],             // Biran Ronso
        // lane multiboss (Max 2026-12-02): the co-bosses' own rows; a co-boss fight's epithet line and layout D's
        // header come from HpGroup below
        [0x1000 + 135] = ["PRIDE OF THE RONSO"],             // Yenke Ronso
        [0x1000 + 125] = ["BOUND IN SORROW"],                // Anima (Seymour's)
        // the single Dark Aeons (m334-m340): Max's own lines, locked 2026-12-04 (lane darktitles2). Dark Ixion's row is
        // his first encounter's line and the fallback when the battle's id was not read; his second encounter has its own
        // (ENCOUNTERS)
        [0x1000 + 334] = ["SHADOW OVER BESAID"], [0x1000 + 335] = ["FURY OF THE BURNING SANDS"], [0x1000 + 336] = ["THUNDER STALLION"],
        [0x1000 + 337] = ["QUEEN OF ENDLESS WINTER"], [0x1000 + 338] = ["DEVOURER OF DREAMS"], [0x1000 + 339] = ["SORROW UNBOUND"],
        [0x1000 + 340] = ["IF YOU HAVE TO ASK"],
        // a Dark sister alone (Max 2026-12-04, "the delta set"): m341 Dark Cindy, m342 Dark Sandy, m343 Dark Mindy. The
        // group fight keeps HpGroup.DARK_SUBTITLE
        [0x1000 + 341] = ["THE DELTA'S ANCHOR"], [0x1000 + 342] = ["THE DELTA'S EDGE"], [0x1000 + 343] = ["THE DELTA'S SPARK"],
        [0x1000 + 291] = ["BELGEMINE'S LAST CHALLENGE"], [0x1000 + 289] = ["BELGEMINE'S LAST CHALLENGE"],
        [0x1000 + 290] = ["BELGEMINE'S LAST CHALLENGE"],     // Belgemine's Mindy, Sandy, Cindy
        [0x1000 + 142] = ["MAESTER ASCENDANT"],              // Seymour Flux
        [0x1000 + 128] = ["KEEPER OF THE SACRED PATH"],      // Sanctuary Keeper
        [0x1000 + 129] = ["KEEPER OF THE DOME"],             // Spectral Keeper
        [0x1000 + 99]  = ["RELIC OF A LOST AGE"],            // Ultima Weapon
        [0x1000 + 100] = ["THE LAST WEAPON"],                // Omega Weapon
        [0x1000 + 344] = ["THE FINAL TRIAL"],                // Penance
        // lane bosslist3 (Max 2026-12-04): the rest of the list, one form each
        [0x1000 + 153] = ["ELDER OF THE KILIKA WOODS"],      // Lord Ochu
        [0x1000 + 212] = ["BRUTE OF THE GUADO GUARD"],       // Wendigo
        [0x1000 + 229] = ["THE CALM LANDS' ROGUE MACHINA"],  // Defender X
        // Isaaru's and Belgemine's aeons use separate records but keep these shared, actor-based epithets.
        [0x1000 + 254] = ["WINGS OF A RIVAL SUMMONER"],      // Pterya, Valefor
        [0x1000 + 284] = ["FLAME OF A RIVAL SUMMONER"],      // Grothia, Ifrit
        [0x1000 + 285] = ["THUNDER OF A RIVAL SUMMONER"],    // Belgemine's Ixion
        [0x1000 + 286] = ["ICE OF A RIVAL SUMMONER"],        // Belgemine's Shiva
        [0x1000 + 287] = ["MAJESTY OF A RIVAL SUMMONER"],    // Spathi, Bahamut
        [0x1000 + 288] = ["THE BLADE FOR HIRE"],             // Yojimbo: the cavern, Remiem
        [0x1000 + 265] = ["SORROW OF A RIVAL SUMMONER"],     // Belgemine's Anima
    };

    public const string FINAL_FORM = "FINAL FORM";
    public static readonly byte[] FINAL_FORM_BYTES = System.Text.Encoding.UTF8.GetBytes(FINAL_FORM);
    /// <summary>The FINAL FORM watermark behind the name on a final form (Max on bt_final): Cinzel, large, soft.</summary>
    public const float WATERMARK_PX = 54, WATERMARK_LS = 14, WATERMARK_BASE = 64;
    public const int TITLE_MAX = 32;

    /// <summary>How the last form of a multi-form boss reads (gallery bt_final): its own title (crimson), FINAL FORM
    ///     before it, or FINAL FORM alone (epicbar's).</summary>
    public enum FinalStyle : byte { Unique, Prefix, Plain }

    public static FinalStyle final_style = FinalStyle.Unique;

    /// <summary>
    ///     Encounter lines (lane darktitles2, Max 2026-12-04): a monster fought as separate battles that are not in-battle
    ///     forms (BossStats: one stage), so its row in <see cref="TITLES"/> cannot tell them apart. Keyed by the monster id
    ///     and the game's battle id (MsGetBattleScene: battle field &lt;&lt; 16 | formation, the id its script reads; the
    ///     mod puts it on battle_start as <c>battle_scene</c> when it reads). In such a battle the line replaces the row's; a
    ///     battle whose id was not read, or has no line here, keeps the row's. Facts (which id is which encounter):
    ///     research/ffx/2026-12-03-dark-yojimbo-streak.md §5.
    /// </summary>
    private static readonly Dictionary<(int monster_id, int scene), string> ENCOUNTERS = new() {
        [(0x1000 + 336, 0x012F0047)] = "LIGHTNING STRIKES TWICE",   // Dark Ixion, the re-encounter (Kami03_71); the first (Kami03_70) is his row
    };

    /// <summary>The boss's epithet on form <paramref name="stage"/> (1-based; past the table's rows: the last row) in the
    ///     battle <paramref name="scene"/> (the game's battle id; 0: not read; <see cref="ENCOUNTERS"/>), or null (no row:
    ///     the banner shows the name alone).</summary>
    public static string? title_of(int monster_id, int stage = 1, int scene = 0) {
        if (BossIds.is_arena(monster_id)) { return null; }
        if (ENCOUNTERS.TryGetValue((monster_id, scene), out string? own)) { return own; }
        return TITLES.TryGetValue(monster_id, out string[]? t) ? t[Math.Clamp(stage, 1, t.Length) - 1] : null;
    }

    /// <summary>The boss's form-1 epithet (null: none).</summary>
    public static string? epithet_of(int monster_id) => title_of(monster_id, 1);

    /// <summary>Every row (tests).</summary>
    public static IEnumerable<(int id, string[] titles)> titles() => TITLES.Select(kv => (kv.Key, kv.Value));

    /// <summary>Every encounter line with its monster id (tests).</summary>
    public static IEnumerable<(int id, string title)> encounter_titles() => ENCOUNTERS.Select(kv => (kv.Key.monster_id, kv.Value));

    /// <summary>A boss with forms on its last one: the rules, rim and epithet go crimson.</summary>
    public static bool final_form(HpBarData d) => d.stages > 1 && d.stage >= d.stages;

    /// <summary>The line over the name for record <paramref name="d"/>: its form's, or its encounter's where the
    ///     monster's battles differ (the record's <c>scene</c>).</summary>
    public static string? epithet(HpBarData d) => epithet(d.monster_id, d.stage, d.stages, d.scene);

    /// <summary>The line over the name on form <paramref name="stage"/> of <paramref name="stages"/> in the battle
    ///     <paramref name="scene"/> (the game's battle id; 0: not read).</summary>
    public static string? epithet(int monster_id, int stage, int stages, int scene = 0) {
        if (BossIds.is_arena(monster_id)) { return null; }
        string? t = title_of(monster_id, stage, scene);
        if (!(stages > 1 && stage >= stages)) { return t; }
        return final_style switch {
            FinalStyle.Plain => FINAL_FORM,
            FinalStyle.Prefix => t == null ? FINAL_FORM : FINAL_FORM + " \u00B7 " + t,
            _ => t ?? FINAL_FORM,
        };
    }

    /// <summary>The epithet's scale on a plate <paramref name="plate_w"/> wide: 1, or smaller so a long title keeps
    ///     EPITHET_MARGIN x s clear of each end. The draw uses <see cref="epithet_draw_scale"/>, which keeps the 720p text
    ///     floor.</summary>
    public static float epithet_scale(float plate_w, float epithet_w, float s) =>
        epithet_w <= 0 ? 1 : Math.Clamp((plate_w - 2 * EPITHET_MARGIN * s) / epithet_w, 0.6f, 1f);

    public const float EPITHET_MARGIN = 40;

    /// <summary>The epithet's draw scale (review r1 L1): <see cref="epithet_scale"/>, but never so small that the drawn
    ///     size (<see cref="epithet_px"/>) goes below MIN_TEXT_PX. The draw uses this one k for the size, the letter
    ///     spacing and the measured width, so the title stays centred (on a minimum-width 720p plate it may then reach a
    ///     little into the margin).</summary>
    public static float epithet_draw_scale(float plate_w, float epithet_w, float s) =>
        MathF.Max(epithet_scale(plate_w, epithet_w, s), MIN_TEXT_PX / MathF.Max(MIN_TEXT_PX, EPITHET_PX * s));

    /// <summary>The epithet's drawn size in px at scale <paramref name="s"/> and shrink <paramref name="k"/>: the 720p
    ///     floor first (as every text), then the shrink.</summary>
    public static float epithet_px(float s, float k) => MathF.Max(MIN_TEXT_PX, EPITHET_PX * s) * k;

    /// <summary>Gem <paramref name="i"/> (1-based) of <paramref name="stages"/> while the boss is on form
    ///     <paramref name="stage"/>.</summary>
    public static HpGem gem(int i, int stage, int stages) =>
        i < stage ? HpGem.Spent : i == stage ? HpGem.Current : HpGem.Sealed;

    /// <summary>The gems show only for a boss with more than one known form.</summary>
    public static bool has_gems(HpBarData d) => d.stages > 1;

    private static readonly float[] NOTCHES_FORMS = [0.25f, 0.75f], NOTCHES_PLAIN = [0.25f, 0.5f, 0.75f];

    /// <summary>Quarter notches under the blade (the half notch gives way to the gem seat).</summary>
    public static ReadOnlySpan<float> notches(bool gems) => gems ? NOTCHES_FORMS : NOTCHES_PLAIN;

    /// <summary>Gem <paramref name="i"/>'s centre x (1-based), centred on <paramref name="cx"/>.</summary>
    public static float gem_x(float cx, int i, int stages, float s) => cx + (i - 1 - (stages - 1) / 2f) * GEM_GAP * s;

    /// <summary>The gem seat's half-width (the lozenge behind the gems).</summary>
    public static float seat_half(int stages, float s) => (GEM_GAP * (stages - 1) / 2 + 20) * s;

    /// <summary>The plate's narrowest (pixels): the name at NAME_MIN_SCALE centred, NAME_GAP, then the numbers right
    ///     of it, NUM_INSET from the plate's right end; never under MIN_W. <paramref name="name_w"/> and
    ///     <paramref name="nums_w"/> are measured at full size (nums 0 when the numbers are off).</summary>
    public static float need_w(float name_w, float nums_w, float s) {
        float half = NAME_MIN_SCALE * name_w / 2 + (nums_w > 0 ? NAME_GAP * s + nums_w + NUM_INSET * s : 0);
        return Math.Max(HpBarLayout.MIN_W * s, 2 * half);
    }

    /// <summary>The name's scale on a plate <paramref name="plate_w"/> wide: 1, or smaller so the name clears the
    ///     numbers, never below NAME_MIN_SCALE.</summary>
    public static float name_scale(float plate_w, float name_w, float nums_w, float s) {
        if (name_w <= 0) { return 1; }
        float room = plate_w / 2 - (nums_w > 0 ? NAME_GAP * s + nums_w + NUM_INSET * s : 0);
        return Math.Clamp(room / (name_w / 2), NAME_MIN_SCALE, 1);
    }

    /// <summary>The blade's hexagon inside x0..x1 (pixels), y0..y1, tip length t; <paramref name="grow"/> &gt; 0 gives
    ///     the rim around it (the mock's outer shape: grow 3, tips 4 further out).</summary>
    public static void blade(Span<Vector2> o, float x0, float x1, float y0, float y1, float t, float grow = 0) {
        float m = (y0 + y1) / 2, g = grow, gt = grow * 4 / 3;
        o[0] = new(x0 - gt, m);
        o[1] = new(x0 + t - g / 3, y0 - g);
        o[2] = new(x1 - t + g / 3, y0 - g);
        o[3] = new(x1 + gt, m);
        o[4] = new(x1 - t + g / 3, y1 + g);
        o[5] = new(x0 + t - g / 3, y1 + g);
    }

    /// <summary>The blade's half-height at <paramref name="x"/> (pixels): <paramref name="half_h"/> between the tips,
    ///     narrowing to 0 at each point (x0, x1), 0 outside. The fill's lead-edge marker is drawn this tall so it stays
    ///     inside the blade in the tips and is gone at full HP (r1 L1).</summary>
    public static float half_at(float x0, float x1, float x, float t, float half_h) =>
        t <= 0 ? (x >= x0 && x <= x1 ? half_h : 0) : half_h * Math.Clamp(Math.Min(x - x0, x1 - x) / t, 0, 1);

    /// <summary>The part of convex polygon <paramref name="poly"/> with a &lt;= x &lt;= b, into <paramref name="o"/>
    ///     (at least poly.Length + 2 long); returns its vertex count (0: empty).</summary>
    public static int band(ReadOnlySpan<Vector2> poly, float a, float b, Span<Vector2> o) {
        if (b <= a) { return 0; }
        Span<Vector2> tmp = stackalloc Vector2[poly.Length + 2];
        int n = clip_x(poly, a, keep_right: true, tmp);
        return n < 3 ? 0 : clip_x(tmp[..n], b, keep_right: false, o) is var m && m >= 3 ? m : 0;
    }

    /// <summary>The part of convex polygon <paramref name="poly"/> with y0 &lt;= y &lt;= y1, into <paramref name="o"/>
    ///     (at least poly.Length + 2 long); returns its vertex count (0: empty). The ember is drawn as such strips, one
    ///     per gradient segment, because a recoloured polygon only blends linearly between its own vertices (r1 N2).</summary>
    public static int band_y(ReadOnlySpan<Vector2> poly, float y0, float y1, Span<Vector2> o) {
        if (y1 <= y0) { return 0; }
        Span<Vector2> tmp = stackalloc Vector2[poly.Length + 2];
        int n = clip(poly, y0, keep_above: true, y: true, tmp);
        return n < 3 ? 0 : clip(tmp[..n], y1, keep_above: false, y: true, o) is var m && m >= 3 ? m : 0;
    }

    private static int clip_x(ReadOnlySpan<Vector2> a, float xc, bool keep_right, Span<Vector2> o) =>
        clip(a, xc, keep_right, y: false, o);

    // Sutherland-Hodgman against one vertical (x = c) or horizontal (y = c) line, keeping the side >= c (keep_above)
    // or <= c
    private static int clip(ReadOnlySpan<Vector2> a, float c, bool keep_above, bool y, Span<Vector2> o) {
        int n = 0;
        for (int i = 0; i < a.Length; i++) {
            Vector2 p = a[i], q = a[(i + 1) % a.Length];
            float pc = y ? p.Y : p.X, qc = y ? q.Y : q.X;
            bool pi = keep_above ? pc >= c : pc <= c, qi = keep_above ? qc >= c : qc <= c;
            if (pi) { o[n++] = p; }
            if (pi != qi) {
                float t = (c - pc) / (qc - pc);
                o[n++] = y ? new Vector2(p.X + t * (q.X - p.X), c) : new Vector2(c, p.Y + t * (q.Y - p.Y));
            }
        }
        return n;
    }

    /// <summary>The rule's inner and outer x on one side (sign -1 left, +1 right) of a plate centred on cx,
    ///     <paramref name="half_w"/> wide each side, beside a name <paramref name="name_half"/> wide each side; null when
    ///     the rule would be shorter than RULE_MIN.</summary>
    public static (float inner, float outer)? rule(float cx, float half_w, float name_half, int sign, float s) {
        float a = name_half + RULE_NAME_GAP * s, b = half_w - RULE_END_INSET * s;
        return b - a < RULE_MIN * s ? null : (cx + sign * a, cx + sign * b);
    }
}

/// <summary>One ember spark this frame: centre, radius, alpha (0..1), hot (pale yellow) or warm (orange).</summary>
public readonly record struct HpSpark(float x, float y, float r, float a, bool hot);

/// <summary>
///     The chip's sparks (the mock's ~14 embers): COUNT sparks, each with a fixed x along the chip, period, phase, size
///     and brightness from the mock's deterministic generator (seed 7, x16807 mod 2^31-1). Each rises SPARK_RISE x s
///     over its period from the blade's top edge and fades in then out, drifting a little sideways. Static tables:
///     sampling allocates nothing.
/// </summary>
public static class HpSparks {
    public const int COUNT = 14;
    private static readonly float[] U = new float[COUNT], PERIOD = new float[COUNT], PHASE = new float[COUNT],
                                    R = new float[COUNT], A = new float[COUNT], DRIFT = new float[COUNT];
    private static readonly bool[] HOT = new bool[COUNT];

    static HpSparks() {
        long seed = 7;
        float rnd() { seed = seed * 16807 % 2147483647; return seed / 2147483647f; }
        for (int i = 0; i < COUNT; i++) {
            U[i] = rnd();
            PERIOD[i] = 700 + 600 * rnd();
            PHASE[i] = rnd();
            R[i] = 0.8f + 1.8f * rnd();
            A[i] = 0.45f + 0.55f * rnd();
            DRIFT[i] = (rnd() - 0.5f) * 6;
            HOT[i] = rnd() > 0.5f;
        }
    }

    /// <summary>Spark <paramref name="i"/> at <paramref name="now_ms"/> over a chip from x0 to x1 whose top edge is at
    ///     <paramref name="y_top"/> (pixels; s the scale).</summary>
    public static HpSpark at(int i, double now_ms, float x0, float x1, float y_top, float s) {
        double t = now_ms / PERIOD[i] + PHASE[i];
        float p = (float)(t - Math.Floor(t));                     // 0..1 through its life
        float fade = Math.Min(1, p * 5) * (1 - p);                 // quick in, slow out
        float x = x0 + U[i] * (x1 - x0) + DRIFT[i] * p * s;
        float y = y_top - (2 + p * HpHerald.SPARK_RISE) * s;
        return new HpSpark(x, y, R[i] * s, A[i] * fade, HOT[i]);
    }
}

/// <summary>A co-boss fight's titles: <c>title</c> / <c>subtitle</c> head layout D; <c>epithet</c> is layout C's
///     epithet line (the fight's existing epithet where it had one, else the group title).</summary>
public readonly record struct HpGroupTitle(string title, string subtitle, string epithet);

/// <summary>
///     The group titles (Max 2026-12-02, design.md "Group titles"; all final): one row per co-boss fight, found by any
///     of its monster ids. Dark Magus split groups: two sisters read "DARK X & DARK Y" with the same subtitle; one is a
///     single bar (no group title; her epithet is her own THE DELTA'S ... line, HpHerald's table).
/// </summary>
public static class HpGroup {
    /// <summary>Layout C keeps the personal epithet for Seymour and Anima; the other groups share a line.</summary>
    public static string? lead_epithet(HpBarData boss, HpGroupTitle? titles) =>
        (group(boss.monster_id) == SEYMOUR ? null : titles?.epithet) ?? HpHerald.epithet(boss);

    private const int MAGUS_SIN = 1, RONSO = 2, SEYMOUR = 3, DARK = 4, REMIEM = 5;

    private static int group(int monster_id) => (monster_id - 0x1000) switch {
        178 or 179 or 180 => MAGUS_SIN,
        134 or 135 => RONSO,
        124 or 125 => SEYMOUR,
        341 or 342 or 343 => DARK,
        289 or 290 or 291 => REMIEM,
        _ => 0,
    };

    public const string DARK_SUBTITLE = "THE DARK TRINITY ASCENDS";

    /// <summary>The titles for the co-bosses <paramref name="names"/> / <paramref name="ids"/> (main + co, the bars'
    ///     names), or null when the fight has no group row.</summary>
    public static HpGroupTitle? of(ReadOnlySpan<int> ids, ReadOnlySpan<string> names) {
        if (ids.Length == 0) { return null; }
        int g = group(ids[0]);
        for (int i = 1; i < ids.Length; i++) { if (group(ids[i]) != g) { return null; } }
        switch (g) {
            case MAGUS_SIN: return new("THE MAGUS SISTERS", "FINAL AEONS", "THE MAGUS SISTERS");
            case RONSO: return new("BIRAN & YENKE", "PRIDE OF THE RONSO", "PRIDE OF THE RONSO");
            case SEYMOUR: return new("SEYMOUR & ANIMA", "BOUND IN SORROW", "MAESTER OF THE GUADO");
            case REMIEM: return new("MAGUS SISTERS", "BELGEMINE'S LAST CHALLENGE", "BELGEMINE'S LAST CHALLENGE");
            case DARK:
                if (ids.Length >= 3) { return new("DARK MAGUS SISTERS", DARK_SUBTITLE, "DARK MAGUS SISTERS"); }
                if (ids.Length == 2) {
                    string t = $"{names[0].ToUpperInvariant()} & {names[1].ToUpperInvariant()}";
                    return new(t, DARK_SUBTITLE, "DARK MAGUS SISTERS");
                }
                return null;
            default: return null;
        }
    }

    /// <summary>The titles of <paramref name="d"/>'s co-bosses (null: a single bar or no row).</summary>
    public static HpGroupTitle? of(HpBarsData d) {
        if (!d.multi) { return null; }
        int n = d.boss_count;
        Span<int> ids = stackalloc int[n];
        string[] names = new string[n];
        for (int i = 0; i < n; i++) { ids[i] = d.boss(i).monster_id; names[i] = d.boss(i).name; }
        return of(ids, names);
    }
}
