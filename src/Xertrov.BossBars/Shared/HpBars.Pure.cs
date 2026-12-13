// Boss HP bars for the stream (lanes hpbars1 and optbars). Pure half: which actors get a bar (HpBarIds),
// the battle model the game side feeds (HpBarsModel: main bar,
// helper bars, form changes), the per-bar animation (HpBarAnim: chip hold + drain, smooth heal and refill), the
// colour tiers, the texts (name, form n/N, current / max HP) and the layout (HpBarLayout: centred under FFX's battle
// help bar, as wide as the free space each side of the centre line allows; gallery round 2 pick T2).
// The bar is for viewers (Max 2026-11-29): the fill and the current/max numbers show from the first frame, before
// any Scan/Sensor; F7 hpbars.hp_numbers turns the numbers off. Agents get nothing from it (no MCP readout, hidden in
// agent screenshots by default); the agent readouts keep the Scan/Sensor rule.
// The game side (HpBars.cs) reads the enemy actors; McpOsd.cs draws.
//
// The boss allowlist does not cover ordinary enemies (the separate anchored plates design).

namespace Xertrov.BossBars;

using System.Globalization;

/// <summary>An actor's part in a fight's bars.</summary>
public enum HpBarRole : byte { None, Main, Helper }

/// <summary>
///     The bar table: monster id (0x1000 + mNNN) -> rank (1 = a main bar, 2 = a helper bar beside a rank-1 boss,
///     3 = a helper bar ranked after those: the Yu Pagodas) and whether the row holds only inside Sin (a formation that
///     also holds a Yu Pagoda, m173/m174). Sources: `ffx battle export` of each formation (notes/hpbars/impl1.md,
///     research/ffx/2026-11-28-hidden-enemy-actors.md). An actor with no row gets no bar (props such as the
///     Mortiphasms, Nishida and Cid included). Lane pagodabars (Max 2026-12-01): the two Yu Pagodas get helper bars in
///     every fight inside Sin (BFA, the seven aeons, the Magus Sisters, Yu Yevon); they never take the main bar.
/// </summary>
public static class HpBarIds {
    /// <summary>The left and right Yu Pagoda. The game names both "Yu Pagoda"; its battle lines name the side: "The left
    ///     Yu Pagoda moves!" follows m174's turn (slot 21 in sins06_00), "The right ..." m173's (pt00's events
    ///     2026-12-01, 32 of 32 and 30 of 30; notes/pagodabars/impl.md). [verified, log]</summary>
    public const int YU_PAGODA_L = 0x1000 + 174, YU_PAGODA_R = 0x1000 + 173;

    private static readonly Dictionary<int, (int rank, bool inside_sin)> TABLE = new() {
        [0x1000 + 130] = (1, false),   // Yunalesca, dome06_00 (3 forms)
        [0x1000 + 136] = (1, false),   // Sin, Left Fin, ssbt00_00 (+ Cid m149, no bar)
        [0x1000 + 137] = (1, false),   // Sin, Right Fin, ssbt01_00
        [0x1000 + 138] = (1, false),   // Sin, ssbt02_00
        [0x1000 + 139] = (2, false),   // Sinspawn Genais, beside Sin in ssbt02_00: helper bar
        [0x1000 + 140] = (1, false),   // Overdrive Sin, ssbt03_00
        [0x1000 + 131] = (1, false),   // Seymour Omnis, sins03_00 (+ Mortiphasm m106 x4, 1 HP props: no bar)
        [0x1000 + 132] = (1, false),   // Braska's Final Aeon, sins06_00 (2 forms; + Yu Pagodas)
        [0x1000 + 176] = (1, false),   // Yu Yevon, sins07_10
        // Yu Yevon's aeons, sins07_00.._06. Isaaru and Belgemine use distinct actor IDs; keep these Sin-only.
        [0x1000 + 163] = (1, true), [0x1000 + 164] = (1, true), [0x1000 + 165] = (1, true), [0x1000 + 166] = (1, true),
        [0x1000 + 167] = (1, true), [0x1000 + 168] = (1, true), [0x1000 + 169] = (1, true),
        // the Magus Sisters, sins07_07 (m180, m179, m178 in slot order): co-bosses (lane multiboss, Max 2026-12-02: every
        // sister is rank 1; the first in slot order leads the bar until the primary rule moves it)
        [0x1000 + 180] = (1, true), [0x1000 + 179] = (1, true), [0x1000 + 178] = (1, true),
        // lane pagodabars: the Yu Pagodas, after the boss and its own helpers (only inside Sin, where they always are)
        [YU_PAGODA_L] = (3, true), [YU_PAGODA_R] = (3, true),
        // lane multiboss (design.md "Which fights", `ffx battle list`, verified 2026-12-02): the co-boss fights
        [0x1000 + 134] = (1, false), [0x1000 + 135] = (1, false),   // Biran, Yenke Ronso, mtgz01_10
        [0x1000 + 124] = (1, false), [0x1000 + 125] = (1, false),   // Seymour, Anima (joins when summoned), mcyt06_00
        [0x1000 + 141] = (2, false),                                // Guado Guardian x2 beside Seymour (only mcyt06_00)
        // Belgemine's Magus Sisters, lmyt01_07 (Belgemine m250: no bar); ids distinct from Sin's, so no scope
        [0x1000 + 291] = (1, false), [0x1000 + 289] = (1, false), [0x1000 + 290] = (1, false),
        // optbars: earlier story bosses and Lord Ochu (local battle/monster tables, 2026-12-02 audit)
        [0x1000 + 101] = (1, false), // Tros
        [0x1000 + 102] = (1, false), [0x1000 + 103] = (2, false), // Geneaux and tentacles
        [0x1000 + 104] = (1, false), // Chocobo Eater
        [0x1000 + 109] = (1, false), // Geosgaeno (both encounters)
        [0x1000 + 110] = (1, false), // Oblitzerator; the Crane is not an enemy to defeat
        [0x1000 + 111] = (1, false), // Extractor
        [0x1000 + 112] = (1, false), // Kimahri; no bar for the weapon actor
        [0x1000 + 113] = (1, false), [0x1000 + 114] = (1, false), // Sin (ferry fin) and Echuilles, separate fights
        [0x1000 + 117] = (1, false), [0x1000 + 160] = (2, false), [0x1000 + 161] = (2, false), // Gui, head, arms
        [0x1000 + 119] = (1, false), [0x1000 + 120] = (1, false), // Evrae and Evrae Altana (no escape locks or urns)
        [0x1000 + 121] = (1, false), // Spherimorph
        [0x1000 + 122] = (1, false), [0x1000 + 123] = (2, false), // Crawler and Negator
        [0x1000 + 126] = (1, false), [0x1000 + 127] = (2, false), // Natus and Mortibody
        [0x1000 + 128] = (1, false), [0x1000 + 129] = (1, false), // Sanctuary and Spectral Keepers; no mines
        [0x1000 + 142] = (1, false), [0x1000 + 143] = (2, false), // Flux and Mortiorchis
        [0x1000 + 153] = (1, false), // Lord Ochu
        [0x1000 + 158] = (1, false), [0x1000 + 159] = (1, false), // Klikk and Ammes
        [0x1000 + 170] = (1, false), // Tanker
        [0x1000 + 212] = (1, false), // Wendigo; its ordinary guards also appear in other battles
        [0x1000 + 229] = (1, false), // Defender X
        // Isaaru and Belgemine (also cave Yojimbo): the enemy aeons, not their summoners or companions.
        [0x1000 + 254] = (1, false), [0x1000 + 265] = (1, false),
        [0x1000 + 284] = (1, false), [0x1000 + 285] = (1, false), [0x1000 + 286] = (1, false),
        [0x1000 + 287] = (1, false), [0x1000 + 288] = (1, false),
        // Weapons and Penance with its regenerating arms.
        [0x1000 + 99] = (1, false), [0x1000 + 100] = (1, false),
        [0x1000 + 344] = (1, false), [0x1000 + 345] = (2, false), [0x1000 + 346] = (2, false),
        [0x1000 + 272] = (2, false), [0x1000 + 273] = (2, false), // Ultima Buster's parts
    };

    /// <summary>The actor's rank in a fight (int.MaxValue: no bar). <paramref name="inside_sin"/>: the formation
    ///     holds a Yu Pagoda.</summary>
    public static int rank(int monster_id, bool inside_sin) {
        // Bars can override the shared boss roster (e.g. co-boss rank and Sin-only scope),
        // or add helper actors and presentation-only set pieces.
        if (TABLE.TryGetValue(monster_id, out var v)) { return !v.inside_sin || inside_sin ? v.rank : int.MaxValue; }
        return BossIds.rank(monster_id);
    }

    public static bool listed(int monster_id, bool inside_sin) => rank(monster_id, inside_sin) != int.MaxValue;

    /// <summary>Every actor id with a bar row here or in BossIds (lane bosscolors: each needs a colour theme).</summary>
    public static IEnumerable<int> ids() => TABLE.Keys.Union(BossIds.ids());

    public static bool is_pagoda(int monster_id) => monster_id is YU_PAGODA_L or YU_PAGODA_R;

    /// <summary>Bar names that differ from the game's own name (Max 2026-12-01: the last Sin fight reads "Overdrive Sin",
    ///     the name guides use, so the two Sin bars tell apart; the game calls both "Sin").</summary>
    private static readonly Dictionary<int, string> NAMES = new() {
        [0x1000 + 140] = "Overdrive Sin",
        // lane pagodabars: the game's name plus the side its own battle lines give ("The left Yu Pagoda moves!")
        [YU_PAGODA_L] = "Yu Pagoda (left)",
        [YU_PAGODA_R] = "Yu Pagoda (right)",
    };

    /// <summary>The name the bar shows for <paramref name="monster_id"/>: the table's, else the game's
    ///     <paramref name="game_name"/> ("" when null).</summary>
    public static string bar_name(int monster_id, string? game_name) =>
        NAMES.TryGetValue(monster_id, out var n) ? n : game_name ?? "";

    /// <summary>Forms in one battle (BossIds' count: Yunalesca 3, BFA 2; 0 = one form / unknown).</summary>
    public static int stages(int monster_id) => BossIds.stages(monster_id);
}

/// <summary>One enemy actor in battle as the game side reads it. <paramref name="overkill"/> (lane killfloat): the
///     game's overkill flag, Chr+0xF5F (MsDamageCheckDeath sets it as it books the OVERKILL popup).
///     <paramref name="spent"/> (fix1): the game's own overkill compare done by the mod: the counter Chr+0xF60 (reset
///     to the threshold Chr+0x5A4 per command, less each HP hit) at or below 0 with a threshold and no
///     g_BtlNoOverkill; the fallback for a form the script replaces in the killing act, where the flag is never set
///     (research/ffx/2026-11-30-overkill-flag.md).</summary>
public readonly record struct HpBarActor(int slot, int monster_id, int hp, int max_hp, string? name, bool overkill = false,
                                         bool spent = false, bool targetable = true);

/// <summary>
///     Lane killfloat: the last killing hit on a bar. <c>seq</c> counts kills on the bar (0: none yet; the render side
///     floats each new seq once), <c>left</c> the HP the bar showed before it, <c>hit</c> the damage the game booked on
///     the slot in that read (MsSubHP's numbers, e.g. 9,999 on 300 left; 0: none seen), <c>flag</c> the game's overkill
///     (its flag, or its counter spent past the monster's threshold; never the damage vs the HP left, fix1, Max). A kill is the HP reaching 0, or (main bar) a new form: the game writes the next form's max HP within the
///     killing act, so the 0 between is never seen.
/// </summary>
public readonly record struct HpKill(int seq, int left, int hit, bool flag) {
    /// <summary>The number the float shows: the game's damage when it was seen and is at least the HP removed, else
    ///     the HP removed.</summary>
    public int shown => hit >= left ? hit : left;

    /// <summary>The game's own overkill (fix1, Max 2026-11-30): its flag or its threshold counter; more damage than the
    ///     HP left is not one by itself (an overkill is damage past the monster's Overkill threshold).</summary>
    public bool overkill => flag;
}

/// <summary>One bar's numbers (immutable; game thread builds it, render thread reads it). <paramref name="scene"/>: the
///     game's battle id the fight runs under (set at <see cref="HpBarsModel.battle_start"/>, 0 when it was not read);
///     a boss whose battles differ (Dark Ixion) finds its own line by it (lane darktitles2).</summary>
public sealed record HpBarData(int slot, string name, int hp, int max_hp, int stage, int stages,
                               bool present = true, int monster_id = 0, HpKill kill = default, int scene = 0) {
    public bool dead => hp <= 0;
}

/// <summary>A boss fight's bars. <paramref name="battle"/> changes per battle (the render side resets its animation);
///     <paramref name="fighting"/> false after the battle ended (the bars fade).
///     Lane multiboss (Max 2026-12-02, design.md): <paramref name="co"/> holds the other rank-1 actors of a co-boss
///     fight (the Magus Sisters, Biran and Yenke, Seymour and Anima), in slot order after <paramref name="main"/> (the
///     first by slot, which keys the fight's latch: kill cues, the phase and the resets). <paramref name="primary"/>
///     is the index into <see cref="boss"/> (main + co) of the co-boss the big bar shows (HpPrimary: R7, the biggest
///     threat, damped); <paramref name="row"/> the indices the co-boss row shows, in plate order (an outgoing primary
///     takes the incoming one's plate). One rank-1 actor: co is empty, primary 0, row empty, as before.</summary>
public sealed record HpBarsData(long battle, HpBarData main, HpBarData[] helpers, bool fighting) {
    public HpBarData[] co { get; init; } = [];
    public int primary { get; init; }
    public int[] row { get; init; } = [];

    /// <summary>main, then co (index 0 = main).</summary>
    public HpBarData boss(int i) => i <= 0 ? main : co[i - 1];

    public int boss_count => 1 + co.Length;

    /// <summary>The co-boss the big bar shows.</summary>
    public HpBarData lead => boss(primary);

    /// <summary>Two or more rank-1 actors: the co-boss layout.</summary>
    public bool multi => co.Length > 0;
}

/// <summary>
///     The fight model (game thread). battle_start opens a battle; the first update that sees a listed actor latches
///     the main bar (lowest rank, then lowest slot; never a Yu Pagoda), the co-bosses (lane multiboss: the other
///     targetable rank-1 actors beside a rank-1 main, by slot) and up to MAX_HELPERS helper bars (the other listed
///     actors, by rank, then slot: a boss's own helpers before the Pagodas); later updates re-read those slots. A
///     rank-1 actor that turns targetable later joins the co-bosses (Anima when Seymour summons her). A new max HP on
///     the main slot is a new form: the stage goes up (the render side refills). battle_end keeps the bars (fighting
///     false) so they can fade; drop clears them. <see cref="data"/> is a new record only when something shown changed.
///     The primary (the co-boss on the big bar) follows HpPrimary (R7) over the shown damage each co-boss dealt
///     (<see cref="dealt"/>, fed from BattleThreat's attacker of each shown hit).
/// </summary>
public sealed class HpBarsModel {
    /// <summary>A Sin fight's helpers (Genais), the Guado Guardians, both Yu Pagodas (lane pagodabars).</summary>
    public const int MAX_HELPERS = 4;
    /// <summary>Main + co-bosses (the Magus Sisters are 3).</summary>
    public const int MAX_BOSSES = 4;
    /// <summary>Battle slots whose damage is summed (enemy slots are 20..27).</summary>
    public const int SLOTS = 32;
    private readonly int[] _dmg = new int[SLOTS];
    private readonly double[] _threat = new double[SLOTS];   // shown damage each enemy slot dealt the party (R7)
    private readonly HpPrimary _primary = new();
    private long _battle;
    private int _scene;   // the game's battle id (0: not read); the fight's bars carry it for their lines
    private bool _open, _sin;
    private HpBarData? _main;
    private HpBarData[] _co = [], _helpers = [];
    private int[] _row = [];

    public HpBarsData? data { get; private set; }

    public bool open => _open;

    /// <summary>The main bar's slot (-1: nothing latched; the game side then reads every enemy).</summary>
    public int main_slot => _main?.slot ?? -1;

    /// <summary>The latched fight is inside Sin (the game side reads joining co-bosses with it).</summary>
    public bool inside_sin => _sin;

    /// <summary>A shown hit on the party by enemy slot <paramref name="from_slot"/> (BattleThreat's attacker):
    ///     the R7 score. <paramref name="joint"/> (a Delta Attack, HpJoint): the damage is split equally over the
    ///     living co-bosses. Heals and hits by others count nothing.</summary>
    public void dealt(int from_slot, int amount, bool joint = false) {
        if (!_open || from_slot < 0 || from_slot >= SLOTS || amount <= 0) { return; }
        if (joint && _main != null && is_boss_slot(from_slot)) {
            int living = 0;
            for (int i = 0; i <= _co.Length; i++) { if (alive(boss(i))) { living++; } }
            if (living > 0) {
                for (int i = 0; i <= _co.Length; i++) {
                    HpBarData b = boss(i);
                    if (alive(b) && b.slot is >= 0 and < SLOTS) { _threat[b.slot] += amount / (double)living; }
                }
                return;
            }
        }
        _threat[from_slot] += amount;
    }

    /// <summary>The R7 score of slot <paramref name="slot"/> (tests).</summary>
    public double threat(int slot) => slot is >= 0 and < SLOTS ? _threat[slot] : 0;

    private HpBarData boss(int i) => i == 0 ? _main! : _co[i - 1];

    private bool is_boss_slot(int slot) {
        if (_main?.slot == slot) { return true; }
        foreach (HpBarData c in _co) { if (c.slot == slot) { return true; } }
        return false;
    }

    private static bool alive(HpBarData d) => d.present && d.hp > 0;

    /// <summary>Lane killfloat: a damage number the game showed on <paramref name="slot"/> (MsSubHP's amount); summed
    ///     until the next read that sees the slot's HP change, so a kill carries the game's number, not the clamped HP.</summary>
    public void damage(int slot, int amount) {
        if (slot < 0 || slot >= SLOTS || amount <= 0) { return; }
        _dmg[slot] = (int)Math.Min(int.MaxValue, (long)_dmg[slot] + amount);
    }

    // _dmg is cleared in one place, the latch (update, _main == null): battle_start and drop both unlatch, so nothing
    // summed before a battle or after a drop reaches a bar (fix1 L3; test damage_before_the_boss_is_latched_...).
    /// <summary>Opens a battle. <paramref name="scene"/> is the game's battle id (the mod's `battle_scene`, 0 when it
    ///     was not read): the bars carry it, so a boss whose battles differ without being forms (Dark Ixion) reads its
    ///     own line (lane darktitles2).</summary>
    public void battle_start(int scene = 0) {
        _battle++;
        _scene = scene;
        _open = true;
        _main = null;
        _co = [];
        _row = [];
        _helpers = [];
        Array.Clear(_threat);
        data = null;
    }

    public void battle_end() {
        if (!_open) { return; }
        _open = false;
        if (data != null) { data = data with { fighting = false }; }
    }

    public void drop() {
        _open = false;
        _scene = 0;
        _main = null;
        _co = [];
        _row = [];
        _helpers = [];
        Array.Clear(_threat);
        data = null;
    }

    /// <summary>A rank-1 actor beside the rank-1 main: a co-boss (never a Yu Pagoda).</summary>
    public static bool co_candidate(in HpBarActor a, bool inside_sin) =>
        a.max_hp > 1 && !HpBarIds.is_pagoda(a.monster_id) && HpBarIds.rank(a.monster_id, inside_sin) == 1;

    /// <summary>Picks the main bar's index in <paramref name="enemies"/> (-1: none): the best rank, a targetable actor
    ///     before one not yet on the field (lane multiboss: Anima before her summon never takes the main bar), then the
    ///     lowest slot.</summary>
    public static int pick(ReadOnlySpan<HpBarActor> enemies, bool inside_sin) {
        int best = -1, best_rank = int.MaxValue;
        for (int i = 0; i < enemies.Length; i++) {
            HpBarActor a = enemies[i];
            if (a.max_hp <= 1 || HpBarIds.is_pagoda(a.monster_id)) { continue; }   // a Pagoda is only ever a helper
            int r = HpBarIds.rank(a.monster_id, inside_sin);
            if (r == int.MaxValue) { continue; }
            if (best < 0 || r < best_rank) { best = i; best_rank = r; continue; }
            if (r > best_rank) { continue; }
            HpBarActor b = enemies[best];
            if (a.targetable != b.targetable ? a.targetable : a.slot < b.slot) { best = i; }
        }
        return best;
    }

    public static bool has_pagoda(ReadOnlySpan<HpBarActor> enemies) {
        foreach (HpBarActor a in enemies) { if (HpBarIds.is_pagoda(a.monster_id)) { return true; } }
        return false;
    }

    /// <summary>One read of the battle's enemy actors (those in battle now; slots not passed count as absent).
    ///     <paramref name="inside_sin"/>: the formation holds a Yu Pagoda, when the caller found that without passing the
    ///     Pagodas themselves (the game side, review r1 N3); otherwise taken from <paramref name="enemies"/>.</summary>
    /// <param name="now">the game clock in ms (the primary rule's hold; 0 when the caller has none: tests of other
    ///     rules)</param>
    public void update(ReadOnlySpan<HpBarActor> enemies, bool inside_sin = false, double now = 0) {
        if (!_open) { return; }
        bool changed = false;
        if (_main == null) {
            bool sin = inside_sin || has_pagoda(enemies);
            int m = pick(enemies, sin);
            if (m < 0) { return; }
            _sin = sin;
            HpBarActor a = enemies[m];
            int stages = HpBarIds.stages(a.monster_id);
            _main = new HpBarData(a.slot, HpBarIds.bar_name(a.monster_id, a.name), Math.Max(0, a.hp), a.max_hp, 1, stages,
                                  monster_id: a.monster_id, scene: _scene);
            // lane multiboss: the other targetable rank-1 actors beside a rank-1 main are co-bosses (slot order); one
            // not yet targetable (Anima before the summon) joins later (join below)
            bool lead1 = HpBarIds.rank(a.monster_id, sin) == 1;
            var co = new List<HpBarData>();
            var helpers = new List<HpBarData>();
            for (int i = 0; i < enemies.Length; i++) {
                HpBarActor h = enemies[i];
                if (i == m || h.max_hp <= 1 || !HpBarIds.listed(h.monster_id, sin)) { continue; }
                if (lead1 && co_candidate(h, sin)) {
                    if (h.targetable && co.Count < MAX_BOSSES - 1) { co.Add(bar_of(h)); }
                    continue;
                }
                helpers.Add(bar_of(h));
            }
            co.Sort((x, y) => x.slot.CompareTo(y.slot));
            _co = co.ToArray();
            // by rank, then slot (lane pagodabars: a boss's own helpers before the Pagodas), then the first MAX_HELPERS
            helpers.Sort((x, y) => HpBarIds.rank(x.monster_id, sin) != HpBarIds.rank(y.monster_id, sin)
                ? HpBarIds.rank(x.monster_id, sin).CompareTo(HpBarIds.rank(y.monster_id, sin)) : x.slot.CompareTo(y.slot));
            _helpers = helpers.Count > MAX_HELPERS ? helpers.GetRange(0, MAX_HELPERS).ToArray() : helpers.ToArray();
            Array.Clear(_dmg);
            _primary.reset(now);
            _row = HpPrimary.initial_row(_co.Length);
            changed = true;
        }
        else {
            HpBarData? next = observe(_main, enemies, form: true);
            if (next != null) { _main = next; changed = true; }
            HpBarData[]? cs = null;
            for (int i = 0; i < _co.Length; i++) {
                HpBarData? c = observe(_co[i], enemies, form: false);
                if (c == null) { continue; }
                cs ??= (HpBarData[])_co.Clone();
                cs[i] = c;
            }
            if (cs != null) { _co = cs; changed = true; }
            if (join(enemies)) { changed = true; }
            HpBarData[]? hs = null;
            for (int i = 0; i < _helpers.Length; i++) {
                HpBarData? h = observe(_helpers[i], enemies, form: false);
                if (h == null) { continue; }
                hs ??= (HpBarData[])_helpers.Clone();
                hs[i] = h;
            }
            if (hs != null) { _helpers = hs; changed = true; }
        }
        if (step_primary(now)) { changed = true; }
        if (changed) {
            data = new HpBarsData(_battle, _main!, _helpers, _open) { co = _co, primary = _primary.index, row = _row };
        }
    }

    private HpBarData bar_of(in HpBarActor h) =>
        new(h.slot, HpBarIds.bar_name(h.monster_id, h.name), Math.Max(0, h.hp), h.max_hp, 1, 0, monster_id: h.monster_id, scene: _scene);

    // a rank-1 actor that turned targetable after the latch (Anima's summon): it joins the co-bosses (the row opens)
    private bool join(ReadOnlySpan<HpBarActor> enemies) {
        if (_main == null || HpBarIds.rank(_main.monster_id, _sin) != 1) { return false; }
        bool joined = false;
        foreach (HpBarActor a in enemies) {
            if (!a.targetable || a.hp <= 0 || !co_candidate(a, _sin) || is_boss_slot(a.slot)) { continue; }
            if (_co.Length >= MAX_BOSSES - 1) { break; }
            bool helper = false;
            foreach (HpBarData h in _helpers) { if (h.slot == a.slot) { helper = true; break; } }
            if (helper) { continue; }
            var co = new List<HpBarData>(_co) { bar_of(a) };
            co.Sort((x, y) => x.slot.CompareTo(y.slot));
            int added = co.FindIndex(c => c.slot == a.slot) + 1;   // its index in main + co
            _co = co.ToArray();
            // the indices after the newcomer move up one; it takes the row's end
            _primary.inserted(added);
            int[] row = new int[_row.Length + 1];
            for (int i = 0; i < _row.Length; i++) { row[i] = _row[i] >= added ? _row[i] + 1 : _row[i]; }
            row[^1] = added;
            _row = row;
            joined = true;
        }
        return joined;
    }

    // the R7 rule over this read: true when the primary changed (the row swaps the two)
    private bool step_primary(double now) {
        if (_main == null || _co.Length == 0) { return false; }
        int n = 1 + _co.Length;
        Span<double> score = stackalloc double[n];
        Span<bool> live = stackalloc bool[n];
        for (int i = 0; i < n; i++) {
            HpBarData b = boss(i);
            score[i] = b.slot is >= 0 and < SLOTS ? _threat[b.slot] : 0;
            live[i] = alive(b);
        }
        int was = _primary.index;
        int now_ = _primary.step(score, live, now);
        if (now_ == was) { return false; }
        _row = HpPrimary.swap_row(_row, was, now_);
        return true;
    }

    // the bar's new numbers, or null when nothing shown changed
    private HpBarData? observe(HpBarData d, ReadOnlySpan<HpBarActor> enemies, bool form) {
        foreach (HpBarActor a in enemies) {
            if (a.slot != d.slot) { continue; }
            int hp = Math.Max(0, a.hp);
            int stage = d.stage, stages = d.stages, max = d.max_hp;
            bool new_max = false;
            if (a.max_hp > 1 && a.max_hp != d.max_hp) {
                max = a.max_hp;
                new_max = true;
                if (form) { stage++; if (stages > 0 && stage > stages) { stages = stage; } }
            }
            if (hp == d.hp && max == d.max_hp && d.present && stage == d.stage) { return null; }
            int slot = d.slot is >= 0 and < SLOTS ? d.slot : -1;
            int dealt = slot >= 0 ? _dmg[slot] : 0;
            if (slot >= 0 && (hp != d.hp || max != d.max_hp)) { _dmg[slot] = 0; }
            HpKill kill = d.kill;
            // a kill: the HP reached 0 from above, or the main bar's next form came within the killing act. A new form
            // counts only with damage seen on the slot (a number or the game's overkill flag, fix1 L2): a scripted phase
            // change on an unhurt boss, or another monster taking the slot, floats nothing. A dead bar (hp 0) is never
            // killed again by a new max or a heal (a revive is "+N"). Lane killsfx: a Yu Pagoda's new max counts the same
            // way (no stage): BFA's script writes the Pagoda's next, larger max within the act that kills it, so its bar
            // never reads 0 (live sins06_00, instance 22, 2026-12-02: 2/5000 -> 9999/9999 on a 9,999 Blizzard). Pagodas
            // only (review r1 L1): that one observation is the evidence; no other helper is known to change its max, so
            // any other helper is killed only by reaching 0.
            bool new_max_kills = new_max && (form || HpBarIds.is_pagoda(d.monster_id));
            if (d.hp > 0 && (hp <= 0 || (new_max_kills && (dealt > 0 || a.overkill)))) {
                kill = new HpKill(d.kill.seq + 1, d.hp, dealt, a.overkill || a.spent);
            }
            return d with { hp = hp, max_hp = max, stage = stage, stages = stages, present = true, kill = kill };
        }
        return d.present ? d with { present = false } : null;
    }
}

/// <summary>What one bar draws this frame: the fill, the pale chip behind it (the just-lost part), the mint lead in
///     front of it (a heal or refill still catching up). Fractions of the bar, 0..1, chip &gt;= fill, lead &gt;= fill.</summary>
public readonly record struct HpBarFrame(float fill, float chip, float lead, float target);

/// <summary>
///     One bar's animation (render thread, render clock). A hit: the fill drops at once and the lost part stays pale
///     (the chip) for HOLD_MS after the LAST hit, then drains over DRAIN_MS (R1 B1). A heal: the fill rises smoothly
///     over HEAL_MS with a mint lead at the new value. A new form (a new max HP): the fill stays empty for
///     REFILL_DELAY_MS, then refills over REFILL_MS. The first value seen shows at once.
/// </summary>
public sealed class HpBarAnim {
    public const double HOLD_MS = 600, DRAIN_MS = 500, HEAL_MS = 450;
    /// <summary>A new form's refill (lane bosstitles): the blade stays empty for REFILL_DELAY_MS while the old title
    ///     burns out and the spent gem goes ash, then sweeps full over REFILL_MS (the numbers show at once).</summary>
    public const double REFILL_DELAY_MS = 900, REFILL_MS = 1700;
    private bool _seen;
    private int _max;
    private float _target, _fill_from, _chip_from;
    private double _rise_start, _rise_ms, _rise_delay, _hold_until;
    private bool _form_rise;   // a new form's refill: eased in and out (it climbs slowly, Max), not the heal's ease-out
    private bool _form_cut;

    public void reset() { _seen = false; _form_cut = false; }

    /// <summary>A new form's climb is still running (the numbers count up with it).</summary>
    public bool form_rising => _form_rise && _rise_ms > 0;

    /// <summary>The last form climb was cut short: a hit took the blade below what was drawn (a KO, or a big hit early
    ///     in the climb). The draw then plays no sweep head and no surge at full (review r1 M1). A new form clears it.</summary>
    public bool form_cut => _form_cut;

    public HpBarFrame update(int hp, int max_hp, double now) {
        float t = max_hp > 0 ? Math.Clamp(hp / (float)max_hp, 0f, 1f) : 0f;
        if (!_seen) {
            _seen = true;
            _max = max_hp;
            _target = t;
            _fill_from = t;
            _rise_ms = 0;
            _chip_from = t;
            _hold_until = now;
        }
        else if (max_hp != _max) {
            // a new form: refill from empty, no chip
            _max = max_hp;
            _fill_from = 0;
            _rise_start = now;
            _rise_delay = REFILL_DELAY_MS;
            _rise_ms = REFILL_MS;
            _form_rise = true;
            _form_cut = false;
            _target = t;
            _chip_from = t;
            _hold_until = now;
        }
        else if (t != _target && _form_rise && climbing(now) is float at) {
            // review r1 M1: a hit or heal during a new form's delay or climb. Still at or above what is drawn: only the
            // target moves; the climb keeps its clock and its easing (the count-up stays on it, the surge fires when it
            // reaches the new target, no mint lead). Below what is drawn, or 0 (a KO): drop there at once; the climb is cut.
            if (t > 0 && t >= at) { retarget(t, at, now); }
            else {
                _target = t;
                _rise_ms = 0;
                _form_cut = true;
                _chip_from = at;
                _hold_until = now + HOLD_MS;
            }
        }
        else if (t < _target) {
            // a hit (review r1 L1): measure from what is drawn now, not from a heal's or refill's goal
            float drawn = fill(now);
            bool was_rising = _rise_ms > 0;
            if (t < drawn) {
                // below the drawn fill: drop there; the chip starts at the drawn top (no chip shows during a rise)
                float c = was_rising ? drawn : Math.Max(chip(now), drawn);
                _target = t;
                _rise_ms = 0;
                _chip_from = c;
                _hold_until = now + HOLD_MS;
            }
            else {
                // still above the drawn fill: keep rising from it, to the lower value; nothing drawn was lost
                _fill_from = drawn;
                _rise_start = now;
                _rise_delay = 0;
                _form_rise = false;
                _rise_ms = HEAL_MS;
                _target = t;
                _chip_from = t;
                _hold_until = now;
            }
        }
        else if (t > _target) {
            _fill_from = fill(now);
            _rise_start = now;
            _rise_delay = 0;
            _form_rise = false;
            _rise_ms = HEAL_MS;
            _target = t;
            _chip_from = t;
            _hold_until = now;
        }
        float f = fill(now);
        bool rising = _rise_ms > 0;   // a heal or refill: no chip, the lead shows where it goes
        // a new form's climb has no lead (live loop 1: the mint preview filled the empty blade during the delay)
        return new HpBarFrame(f, rising ? f : Math.Max(f, chip(now)), rising && !_form_rise ? _target : f, _target);
    }

    /// <summary>The drawn fill when a form climb (its delay included) still runs, else null.</summary>
    private float? climbing(double now) {
        float f = fill(now);
        return _rise_ms > 0 ? f : null;
    }

    /// <summary>Aims the running climb at <paramref name="t"/> without a jump: the start value is solved so that the
    ///     curve passes through the drawn fill now, on the same clock (from + (t - from) x e = drawn).</summary>
    private void retarget(float t, float drawn, double now) {
        double e = ease(progress(now));
        _fill_from = e < 0.9999 ? (float)((drawn - t * e) / (1 - e)) : t;
        _target = t;
        _chip_from = t;
        _hold_until = now;
    }

    private double progress(double now) => Math.Clamp((now - _rise_start - _rise_delay) / _rise_ms, 0, 1);

    private double ease(double q) => _form_rise ? (q < 0.5 ? 4 * q * q * q : 1 - Math.Pow(-2 * q + 2, 3) / 2)   // ease in-out: a slow climb
                                                : 1 - Math.Pow(1 - q, 3);                                       // ease-out

    private float fill(double now) {
        if (_rise_ms <= 0) { return _target; }
        double p = (now - _rise_start - _rise_delay) / _rise_ms;
        if (p >= 1) { _rise_ms = 0; return _target; }
        double e = ease(Math.Max(0, p));
        return Math.Clamp((float)(_fill_from + (_target - _fill_from) * e), 0f, 1f);
    }

    private float chip(double now) {
        if (_chip_from <= _target) { return _target; }
        if (now < _hold_until) { return _chip_from; }
        double p = (now - _hold_until) / DRAIN_MS;
        if (p >= 1) { _chip_from = _target; return _target; }
        return (float)(_chip_from + (_target - _chip_from) * p);
    }
}

public enum HpTier : byte { Normal, Wounded, Low, Critical, Dead }

public static class HpBarColours {
    /// <summary>Lane bosstitles (Max 2026-11-29: "FFX turns HP orange below 50%"): Wounded (FFX's amber-orange) below
    ///     50%, Low (red-orange) at 25% or less, Critical (red, pulsing) at 10% or less, Dead at 0. FFX's own party HP
    ///     digits turn amber below 50% (measured live: white at 55%, ~#E0A800 at 45%, 20% and 8%; notes/bosstitles/impl.md).</summary>
    public static HpTier tier(int hp, int max_hp) {
        if (hp <= 0) { return HpTier.Dead; }
        if (max_hp <= 0) { return HpTier.Normal; }
        long h = (long)hp * 100;
        return h <= 10L * max_hp ? HpTier.Critical : h <= 25L * max_hp ? HpTier.Low
             : h < 50L * max_hp ? HpTier.Wounded : HpTier.Normal;
    }

    // 0xRRGGBB, top / middle / bottom of the fill. Normal is the default theme (jade); bosses with a theme use
    // HpPhase.fill. The warm tiers win over every theme (readability first).
    public static (uint top, uint mid, uint bottom) fill(HpTier t) => t switch {
        HpTier.Wounded => (0xFFD27A, 0xF0A21E, 0xA25E06),
        HpTier.Low => (0xFFA070, 0xEC5A1C, 0x8E2A06),
        HpTier.Critical or HpTier.Dead => (0xFFB4A8, 0xFF2A22, 0x8A0A08),
        _ => (0x9AF5C8, 0x3CC489, 0x1F8A5B),
    };

    /// <summary>Critical's pulse (0..1, ~1.4 Hz): the red fill brightens and dims so it reads apart from a crimson
    ///     final-form theme.</summary>
    public static float critical_pulse(double now) => 0.5f + 0.5f * MathF.Sin((float)(now * Math.PI * 2 / 700));

    public const uint CHIP_TOP = 0xFFF6D8, CHIP_BOTTOM = 0xF0D58C, LEAD = 0x7EF7D6, TRACK = 0x05070B;
}

/// <summary>The bar's texts.</summary>
public static class HpBarText {
    /// <summary>"14,001" + " / 24,000" (Max 2026-11-29: shown before any Scan/Sensor; the bar is for viewers);
    ///     null when F7 hpbars.hp_numbers is off or the max is unknown.</summary>
    public static (string hp, string max)? numbers(HpBarData d, bool hp_numbers) =>
        hp_numbers && d.max_hp > 0
            ? (d.hp.ToString("N0", CultureInfo.InvariantCulture), " / " + d.max_hp.ToString("N0", CultureInfo.InvariantCulture))
            : null;

    /// <summary>The HP shown while a new form's blade climbs (chief: the numbers must not read full before the blade):
    ///     the real HP scaled by how far the climb has got.</summary>
    public static int count_up(int hp, float fill, float target) =>
        target <= 0 ? hp : (int)Math.Clamp(Math.Round(hp * (double)Math.Clamp(fill / target, 0f, 1f)), 0, hp);

    /// <summary>Writes <paramref name="n"/> as "48,000" (N0, invariant) into <paramref name="buf"/> without
    ///     allocating; returns the length (0 when the buffer is too small).</summary>
    public static int format_n0(int n, Span<byte> buf) {
        if (n < 0) { n = 0; }
        Span<byte> tmp = stackalloc byte[16];
        int len = 0, digits = 0;
        do {
            if (digits > 0 && digits % 3 == 0) { tmp[len++] = (byte)','; }
            tmp[len++] = (byte)('0' + n % 10);
            n /= 10;
            digits++;
        } while (n > 0);
        if (len > buf.Length) { return 0; }
        for (int i = 0; i < len; i++) { buf[i] = tmp[len - 1 - i]; }
        return len;
    }

    /// <summary>"2/3" for a boss with known forms, "" otherwise (Max 2026-11-29: the form count is public).</summary>
    public static string stage(HpBarData d) =>
        d.stages > 1 ? $"{d.stage.ToString(CultureInfo.InvariantCulture)}/{d.stages.ToString(CultureInfo.InvariantCulture)}" : "";
}

/// <summary>The bars' fade: 0 -> 1 over FADE_MS while <c>want</c>, back to 0 after. The main boss KO'd on its last
///     form (or the battle over) holds HOLD_MS (the chip drains to empty), then fades.</summary>
public sealed class HpBarFade {
    public const double FADE_MS = 300, HOLD_MS = 1500;
    private double _alpha, _last = double.NaN, _hide_at = double.NaN;

    public void reset() { _alpha = 0; _last = _hide_at = double.NaN; }

    /// <param name="keep_ms">lane killfloat: how long a damage float on the bar still reads (HpFloat.remaining); an
    ///     ending bar holds at least that long, so the killing hit's float never pops with the bar.</param>
    public float update(bool show, bool ending, double now, double keep_ms = 0) {
        double dt = double.IsNaN(_last) ? 0 : Math.Max(0, now - _last);
        _last = now;
        bool want;
        if (!show) { want = false; _hide_at = double.NaN; }
        else if (!ending) { want = true; _hide_at = double.NaN; }
        else {
            if (double.IsNaN(_hide_at)) { _hide_at = now + HOLD_MS; }
            if (keep_ms > 0 && now + keep_ms > _hide_at) { _hide_at = now + keep_ms; }
            want = now < _hide_at;
        }
        _alpha = Math.Clamp(_alpha + (want ? dt : -dt) / FADE_MS, 0, 1);
        return (float)_alpha;
    }

    /// <summary>The bars are ending: the battle closed, or the main boss is down on its last (or only) form and every
    ///     helper is down or gone too (review r1 M1: the Magus Sisters can lose the main sister first while the other
    ///     two fight on). The Yu Pagodas never hold the bars (lane pagodabars): they fight on until the battle ends, so the
    ///     fight is over for the bar when the boss side is down. Why not promote a live helper to the main bar: the plate would swap names and sizes mid-fight
    ///     and lose the main sister's KO from view; a dead main plate with live helper plates under it reads right.</summary>
    public static bool ending(HpBarsData d) {
        if (!d.fighting) { return true; }
        if (!d.main.dead || (d.main.stages > 1 && d.main.stage < d.main.stages)) { return false; }
        // lane multiboss: a co-boss still fighting holds the bars (the fallen primary's KO hands the bar on)
        foreach (HpBarData c in d.co) { if (c.present && !c.dead) { return false; } }
        foreach (HpBarData h in d.helpers) { if (h.present && !h.dead && !HpBarIds.is_pagoda(h.monster_id)) { return false; } }
        return true;
    }
}

/// <summary>Where the bars go this frame (pixels). <paramref name="helper_w"/>: one helper plate's width (HELPER_W x
///     scale, less when the plate is too narrow for the row).</summary>
public readonly record struct HpBarPlace(ChatRect main, ChatRect helpers, float scale, float helper_w);

/// <summary>
///     The bars' geometry in design units (1080p pixels; scale = display height / 1080, the strip's rule). The main
///     plate's top is HELP_GAP below FFX's battle help bar (BarUi.BATTLE_HELP_BAR_Y1: InputDisplayZones.BATTLE_HELP_BAR, 8-15% of the height).
///     Max 2026-11-29: the plate stays centred and takes its width from the free space each side of the centre line.
///     The obstacles that reach into the bars' band (the run widget and the boss panel; lane epicbar fix1, Max
///     2026-11-29: not FFX's Sensor/Info window, which the bar may cover) give the free half-width on each side:
///     left_free = cx - (max x1 left of centre + gap), right_free = (min x0 right of centre - gap) - cx, also bounded by the screen margin and the CTB list (x &gt;= CTB_X0). Width =
///     min(2 min(left_free, right_free), MAX_W). So the plate grows when lane bossstats2 moves the run widget and boss
///     panel to the left edge. If even the minimum (MIN_W, or the measured texts) does not fit centred, the plate goes
///     off-centre into the widest free gap in the band, as near the centre as it can; failing that, it drops below the
///     obstacles. Helper plates sit in a row under its centre and shrink to stay inside the plate's width.
/// </summary>
public static class HpBarLayout {
    /// <summary>The plate's height: lane epicbar's Herald banner (epithet, name, rules, numbers) over the blade and its
    ///     notches (HpHerald's geometry; the mock's y 170..272 at 1080p).</summary>
    public const float H = 102, HELP_GAP = 8;
    /// <summary>The widest plate (the enemybars gallery's T2 at 1080p, x 470-1450) and the narrowest one that keeps
    ///     the longest phase-1 line, "Braska's Final Aeon 2/2" and "120,000 / 120,000", on one line (the draw side also
    ///     passes the measured texts' width, which wins when wider).</summary>
    public const float MAX_W = 980, MIN_W = 480, TEXT_GAP = 24;
    /// <summary>Helper plate and horizontal spacing in design units.</summary>
    public const float HELPER_W = 256, HELPER_H = 30, HELPER_GAP = 8;
    public const int HELPER_GAP_DEFAULT = 8, HELPER_GAP_MIN = 0, HELPER_GAP_MAX = 32;

    // Plate-relative origin: the configured gap starts at the last edge above and ends at the rim, not its box.
    private static float helper_y(float od, int helper_gap) =>
        HpHerald.NOTCH_BOTTOM + (HpOdLayout.BOTTOM - HpHerald.NOTCH_BOTTOM) * Math.Clamp(od, 0, 1)
        + Math.Clamp(helper_gap, HELPER_GAP_MIN, HELPER_GAP_MAX) - HpHerald.HELPER_RIM_TOP;

    public const float OBSTACLE_GAP = 12;
    /// <summary>The CTB list's left edge as a fraction of the width (x 1630 at 1920; gallery R2.1).</summary>
    public const float CTB_X0 = 1630f / 1920f;

    public static float top(float display_h) =>
        BarUi.BATTLE_HELP_BAR_Y1 * display_h + HELP_GAP * BarUi.scale(display_h);

    public static float helpers_width(float s, int n) => n <= 0 ? 0 : (n * HELPER_W + (n - 1) * HELPER_GAP) * s;

    /// <summary>The bars for <paramref name="helpers"/> helper plates around <paramref name="obstacles"/> (pixels), or
    ///     null when they fit nowhere. <paramref name="min_w"/>: the measured texts' width in pixels (0: MIN_W only).
    ///     <paramref name="od"/>: the OD row's open factor, 0..1. The helper row moves down under it.</summary>
    /// <param name="under">lane multiboss: the bars' height under the main plate (design units) when it is not the
    ///     helper row's (HpMultiLayout.extra_h: a co-boss row, layout D); NaN: the helper row's.</param>
    public static HpBarPlace? place(float display_w, float display_h, int helpers, ReadOnlySpan<ChatRect> obstacles,
                                    float min_w = 0, float od = 0, float under = float.NaN,
                                    int helper_gap = HELPER_GAP_DEFAULT) {
        float s = BarUi.scale(display_h);
        float gap = OBSTACLE_GAP * s, cx = display_w / 2;
        float left = BarUi.MARGIN_X * s, right = CTB_X0 * display_w - gap;
        float need = Math.Max(MIN_W * s, min_w), max = Math.Max(MAX_W * s, need);
        float total_h = float.IsNaN(under)
            ? (helpers > 0 ? helper_y(od, helper_gap) + HELPER_H : H + HpOdLayout.extra_h(od)) * s
            : (H + Math.Max(0, under)) * s;
        float y = top(display_h);
        for (int guard = 0; guard < 8; guard++) {
            if (y + total_h > display_h) { return null; }
            // the free half-widths each side of the centre line, from what reaches into the band
            float lmax = left, rmin = right, below = y;
            bool straddle = false, any = false;
            foreach (ChatRect o in obstacles) {
                if (!(o.y0 < y + total_h + gap && o.y1 + gap > y)) { continue; }
                if (o.x1 + gap <= left || o.x0 - gap >= right) { continue; }
                any = true;
                below = Math.Max(below, o.y1 + gap);
                if (o.x1 <= cx) { lmax = Math.Max(lmax, o.x1 + gap); }
                else if (o.x0 >= cx) { rmin = Math.Min(rmin, o.x0 - gap); }
                else { straddle = true; }
            }
            float half = Math.Min(cx - lmax, rmin - cx);
            if (!straddle && 2 * half >= need - 0.01f) {
                float w = Math.Min(2 * half, max);
                return at(s, new ChatRect(cx - w / 2, y, cx + w / 2, y + H * s), helpers, od, helper_gap);
            }
            // off-centre: the widest free gap in the band, the plate as near the centre as it fits
            if (best_gap(obstacles, y, y + total_h, gap, left, right, out float g0, out float g1) && g1 - g0 >= need - 0.01f) {
                float x0 = Math.Max(g0, Math.Min(cx - need / 2, g1 - need));   // not Clamp: g1 - need may sit a hair below g0 (r2 L1)
                return at(s, new ChatRect(x0, y, x0 + need, y + H * s), helpers, od, helper_gap);
            }
            if (!any) { return null; }
            y = below;   // last: below what is in the way
        }
        return null;
    }

    /// <summary>As <see cref="place"/>, with the full co-boss layout (rows and OD) included in the obstacle test.</summary>
    public static HpBarPlace? place_multi(float w, float h, int helpers, ReadOnlySpan<ChatRect> obstacles,
                                          HpMultiStyle style, int co, float od, float min_w = 0) =>
        place(w, h, helpers, obstacles, min_w, od, HpMultiLayout.extra_h(style, co, helpers, od));

    // the widest x interval in [left, right] that no obstacle reaching into [y0, y1] (plus gap) covers
    private static bool best_gap(ReadOnlySpan<ChatRect> obstacles, float y0, float y1, float gap, float left, float right,
                                 out float g0, out float g1) {
        g0 = g1 = 0;
        float best = -1;
        // candidate starts: the left edge and every obstacle's right end; each runs to the nearest obstacle after it
        for (int i = -1; i < obstacles.Length; i++) {
            float a = i < 0 ? left : obstacles[i].x1 + gap;
            if (i >= 0 && !(obstacles[i].y0 < y1 + gap && obstacles[i].y1 + gap > y0)) { continue; }
            if (a < left || a >= right) { continue; }
            float b = right;
            bool covered = false;
            foreach (ChatRect o in obstacles) {
                if (!(o.y0 < y1 + gap && o.y1 + gap > y0)) { continue; }
                if (o.x0 - gap <= a && o.x1 + gap > a) { covered = true; break; }
                if (o.x0 - gap > a) { b = Math.Min(b, o.x0 - gap); }
            }
            if (covered || b - a <= best) { continue; }
            best = b - a;
            g0 = a;
            g1 = b;
        }
        return best > 0;
    }

    /// <summary>Repositions the helper row with the (possibly eased) main plate, shrinking it to fit if needed.</summary>
    public static HpBarPlace at(HpBarPlace p, ChatRect main, int helpers, float od = 0,
                                int helper_gap = HELPER_GAP_DEFAULT) =>
        at(p.scale, main, helpers, od, helper_gap);

    private static HpBarPlace at(float s, ChatRect main, int helpers, float od, int helper_gap) {
        if (helpers <= 0) { return new HpBarPlace(main, default, s, 0); }
        float pw = main.x1 - main.x0;
        float hw = Math.Min(HELPER_W * s, (pw - (helpers - 1) * HELPER_GAP * s) / helpers);
        float row = helpers * hw + (helpers - 1) * HELPER_GAP * s;
        // Start the co-boss transition from the same anchor as the single-boss row.
        float hx = main.x0 + (pw - row) / 2;
        float hy = main.y0 + helper_y(od, helper_gap) * s;
        return new HpBarPlace(main, new ChatRect(hx, hy, hx + row, hy + HELPER_H * s), s, hw);
    }

    /// <summary>Helper plate <paramref name="i"/> inside the helpers' row.</summary>
    public static ChatRect helper(HpBarPlace p, int i) {
        float x0 = p.helpers.x0 + i * (p.helper_w + HELPER_GAP * p.scale);
        return new ChatRect(x0, p.helpers.y0, x0 + p.helper_w, p.helpers.y1);
    }
}

/// <summary>The main plate's motion (render clock): a width or place change eases (BarUi.advance: 250 ms), except a
///     plate that must get out of the way (narrower inside its old span, or a new row) moves at once, so it never
///     slides over a widget that appears.</summary>
public sealed class HpBarMotion {
    private ChatRect? _box;
    private double _last = double.NaN;

    public void reset() { _box = null; _last = double.NaN; }

    public ChatRect update(ChatRect target, double now) {
        double dt = double.IsNaN(_last) ? 0 : now - _last;
        _last = now;
        if (_box is not { } cur || Math.Abs(cur.y0 - target.y0) > 0.5f || (target.x0 >= cur.x0 && target.x1 <= cur.x1)) {
            _box = target;
        }
        else {
            ChatRect next = BarUi.advance(cur, target, dt);
            _box = Math.Abs(next.x0 - target.x0) < 0.25f && Math.Abs(next.x1 - target.x1) < 0.25f ? target : next;
        }
        return _box.Value;
    }
}

/// <summary>
///     The OSD widgets the bar steps around, held steady through the turn (Max 2026-11-29: the bar grew when FFX's help
///     bar came up with the player's turn, because the run widget and boss panel hide while it shows, then shrank again
///     when they came back). While the help bar is up, the last drawn run widget and boss panel rects still count as
///     obstacles; with the help bar down, only what is drawn counts (so a widget really gone, e.g. no run, frees the
///     room at the next frame without the help bar).
/// </summary>
public sealed class HpBarHeldObstacles {
    private ChatRect? _run, _panel;

    /// <summary>This frame's obstacles from the run widget and boss panel (null: not drawn).</summary>
    public (ChatRect? run, ChatRect? panel) update(ChatRect? run_drawn, ChatRect? panel_drawn, bool help_up) {
        if (!help_up) {
            _run = run_drawn;
            _panel = panel_drawn;
            return (run_drawn, panel_drawn);
        }
        if (run_drawn != null) { _run = run_drawn; }
        if (panel_drawn != null) { _panel = panel_drawn; }
        return (_run, _panel);
    }

    public void reset() { _run = _panel = null; }
}
