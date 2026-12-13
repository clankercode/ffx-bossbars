// The boss list the bars key on (shared with ff33.control, which adds its encounter table, superbosses and
// room lists in its own BossIds partial). Monster ids are 0x1000 + mNNN; the names in the comments are the
// game's own monster names, a word or two each, for the reader.

using System.Globalization;

namespace Xertrov.BossBars;

/// <summary>The boss list: monster id (0x1000 + mNNN) -> (rank, stages, arena tier). The rank picks the main
///     boss when a formation holds several listed actors (lower wins: Sin over Genais, Natus over
///     Mortibody). Stages: forms in ONE battle (0 = not known, shown without "/N").</summary>
public static partial class BossIds {
    private static readonly Dictionary<int, (int rank, int stages, bool arena)> TABLE = new() {
        // early story
        [0x1000 + 101] = (1, 0, false),   // Tros
        [0x1000 + 102] = (1, 0, false),   // Sinspawn Geneaux
        [0x1000 + 104] = (1, 0, false),   // Chocobo Eater
        [0x1000 + 109] = (1, 0, false),   // Geosgaeno
        [0x1000 + 110] = (1, 0, false),   // Oblitzerator
        [0x1000 + 111] = (1, 0, false),   // Extractor (Kikai2)
        [0x1000 + 112] = (1, 0, false),   // Kimahri
        [0x1000 + 113] = (1, 0, false),   // Sin (ferry fin)
        [0x1000 + 114] = (1, 0, false),   // Sinspawn Echuilles
        [0x1000 + 117] = (1, 0, false),   // Sinspawn Gui
        [0x1000 + 119] = (1, 0, false),   // Evrae
        [0x1000 + 120] = (1, 0, false),   // Evrae Altana
        [0x1000 + 121] = (1, 0, false),   // Spherimorph (Makaboss)
        [0x1000 + 122] = (1, 0, false),   // Crawler
        [0x1000 + 124] = (1, 0, false),   // Seymour
        [0x1000 + 125] = (2, 0, false),   // Anima (Seymour's)
        [0x1000 + 126] = (1, 0, false),   // Seymour Natus
        [0x1000 + 128] = (1, 0, false),   // Sanctuary Keeper (Ebon1)
        [0x1000 + 129] = (1, 0, false),   // Spectral Keeper
        [0x1000 + 130] = (1, 3, false),   // Yunalesca: three forms in dome06_00
        [0x1000 + 131] = (1, 0, false),   // Seymour Omnis
        [0x1000 + 132] = (1, 2, false),   // Braska's Final Aeon: two forms in sins06_00
        [0x1000 + 134] = (1, 0, false),   // Biran Ronso
        [0x1000 + 135] = (2, 0, false),   // Yenke Ronso
        [0x1000 + 136] = (1, 0, false),   // Sin, Left Fin
        [0x1000 + 137] = (1, 0, false),   // Sin, Right Fin
        [0x1000 + 138] = (1, 0, false),   // Sin
        [0x1000 + 139] = (2, 0, false),   // Sinspawn Genais
        [0x1000 + 140] = (1, 0, false),   // Overdrive Sin
        [0x1000 + 142] = (1, 0, false),   // Seymour Flux
        [0x1000 + 170] = (1, 0, false),   // Tanker
        [0x1000 + 176] = (1, 0, false),   // Yu Yevon
        // Yu Yevon’s aeons (m163–m169) are HP-bar-only, like Sin’s Magus Sisters (m178–m180).
        // optional
        [0x1000 + 99]  = (1, 0, false),   // Ultima Weapon
        [0x1000 + 100] = (1, 0, false),   // Omega Weapon
        [0x1000 + 344] = (1, 0, false),   // Penance
        // lane bosslist3: the story fights the list above left out. Names: `ffx monster list`; formations:
        // `ffx battle list` (research/ffx/2026-12-02-optional-boss-bar-ids.md). Not listed: Wendigo's Guado
        // Guardians m213, the summoners Isaaru m248 and Belgemine m250, Mira m249, Koma Inu m266 (1 HP), the Sinscales.
        [0x1000 + 158] = (1, 0, false),   // Klikk (Baaj Temple)
        [0x1000 + 159] = (1, 0, false),   // Sinspawn Ammes (dream Zanarkand)
        [0x1000 + 212] = (1, 0, false),   // Wendigo (the Lake Macalania road)
        [0x1000 + 229] = (1, 0, false),   // Defender X (the Calm Lands)
        // Isaaru's aeons (Pterya, Grothia, Spathi) share actor IDs with Belgemine's. These rows classify the actors;
        // the room-qualified encounter table below keeps their fight records separate.
        [0x1000 + 254] = (1, 0, false), [0x1000 + 284] = (1, 0, false), [0x1000 + 287] = (1, 0, false),
        // optional
        [0x1000 + 153] = (1, 0, false),   // Lord Ochu (Kilika)
        [0x1000 + 288] = (1, 0, false),   // Yojimbo (the cavern of the Stolen Fayth; Belgemine's at Remiem)
        [0x1000 + 265] = (1, 0, false),   // Anima (Belgemine's; Seymour's is m125)
        [0x1000 + 285] = (1, 0, false), [0x1000 + 286] = (1, 0, false),   // Ixion, Shiva (Belgemine's)
        // Belgemine's Magus Sisters (lmyt01_07): rank 1 each like the Dark sisters; the tracker follows the first in
        // slot order (Mindy)
        [0x1000 + 289] = (1, 0, false), [0x1000 + 290] = (1, 0, false), [0x1000 + 291] = (1, 0, false),
        // Dark Aeons and Monster Arena creations, verified from the build 25501027 archive:
        // research/ffx/2026-12-02-optional-boss-bar-ids.md. Separate battles reuse an actor ID,
        // e.g. Dark Ixion's two encounters and Dark Yojimbo's five; these are not in-battle forms.
        [0x1000 + 334] = (1, 0, false),
        [0x1000 + 335] = (1, 0, false),
        [0x1000 + 336] = (1, 0, false),
        [0x1000 + 337] = (1, 0, false),
        [0x1000 + 338] = (1, 0, false),
        [0x1000 + 339] = (1, 0, false),
        [0x1000 + 340] = (1, 0, false),
        [0x1000 + 341] = (1, 0, false),
        [0x1000 + 342] = (1, 0, false),
        [0x1000 + 343] = (1, 0, false),
        // Arena creations are minor bosses; captured fiends and Ultima Buster's parts are not bosses.
        [0x1000 + 105] = (1, 0, true), [0x1000 + 276] = (1, 0, true), [0x1000 + 277] = (1, 0, true),
        [0x1000 + 279] = (1, 0, true), [0x1000 + 280] = (1, 0, true), [0x1000 + 281] = (1, 0, true),
        [0x1000 + 282] = (1, 0, true), [0x1000 + 283] = (1, 0, true),
        [0x1000 + 292] = (1, 0, true), [0x1000 + 293] = (1, 0, true), [0x1000 + 294] = (1, 0, true),
        [0x1000 + 295] = (1, 0, true), [0x1000 + 296] = (1, 0, true), [0x1000 + 297] = (1, 0, true),
        [0x1000 + 298] = (1, 0, true), [0x1000 + 299] = (1, 0, true), [0x1000 + 300] = (1, 0, true),
        [0x1000 + 301] = (1, 0, true), [0x1000 + 302] = (1, 0, true), [0x1000 + 303] = (1, 0, true),
        [0x1000 + 304] = (1, 0, true), [0x1000 + 305] = (1, 0, true), [0x1000 + 306] = (1, 0, true),
        [0x1000 + 307] = (1, 0, true), [0x1000 + 308] = (1, 0, true), [0x1000 + 309] = (1, 0, true),
        [0x1000 + 310] = (1, 0, true), [0x1000 + 311] = (1, 0, true), [0x1000 + 312] = (1, 0, true),
        [0x1000 + 313] = (1, 0, true), [0x1000 + 314] = (1, 0, true), [0x1000 + 315] = (1, 0, true),
        [0x1000 + 316] = (1, 0, true), [0x1000 + 317] = (1, 0, true), [0x1000 + 318] = (1, 0, true),
    };

    public static bool is_boss(int monster_id) => TABLE.ContainsKey(monster_id);
    public static IEnumerable<int> ids() => TABLE.Keys;
    public static bool is_arena(int monster_id) => TABLE.TryGetValue(monster_id, out var v) && v.arena;
    public static int rank(int monster_id) => TABLE.TryGetValue(monster_id, out var v) ? v.rank : int.MaxValue;
    public static int stages(int monster_id) => TABLE.TryGetValue(monster_id, out var v) ? v.stages : 0;
    public static string key(int monster_id) => "m" + (monster_id - 0x1000).ToString(CultureInfo.InvariantCulture);
}
