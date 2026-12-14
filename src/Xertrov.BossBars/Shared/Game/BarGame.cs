// The game reads the bars share: battle state and id, the enemy test, monster names, the overkill flag, the battle
// help band and the guarded reader. FFX.exe build 25501027; offsets are VA - 0x400000. Sources: research/ffx in
// ff33 (battle-scene, help-banner, overkill-flag, boss-overdrive-gauge notes); each one is cited where it is read.
// Display only: nothing here writes game memory.

using System.Runtime.InteropServices;
using Fahrenheit.FFX;
using Fahrenheit.FFX.Battle;

namespace Xertrov.BossBars;

/// <summary>Game addresses and reads for the bars. Game thread unless said otherwise.</summary>
public static unsafe class BarGame {
    public const int BTL_ACTOR_COUNT = 0x1F;                   // actors 0-0x1e at g_BtlChrTop
    public const int CHR_SHOWN = 0x10;                         // u8: MsCalcCursorPos projects only these
    public const int CHR_TARGET_X = 0xF3C, CHR_COUNTER_Y = 0xF40, FIEND_HEAD_X = 0xF44, CHR_NUMBER_Y = 0xF48;
    public const int CHR_OVERKILL = 0xF5F;                     // u8: the game's own overkill flag
    public const int CHR_OVERKILL_HP = 0xF60;                  // i32: the overkill threshold counter
    public const int CHR_PARSED_CMD = 0xF5C;                   // u16: MsParseCommand / MsCalcCommand's resolved command id
    public const int CHR_LAST_ATTACKER = 0xDED;                // u8: AfterDamageProcess's attacker (target's own slot after poison)
    public const int CHR_OD_PRESENT = 0x15, CHR_OD_SCALE = 0x40;   // MsGetChrLimitBarFlag (0x00795250) inputs
    public const uint SUB_HP_STYLE_POISON = 0x82;               // MsPoisonProcess's MsSubHP style: no attacker

    public const nint OFF_NO_OVERKILL = 0xD2A914;              // g_BtlNoOverkill (VA 0x0112A914)
    public const nint OFF_BTL_STATUS = 0xD2A8E0;               // g_BtlStatus i8: not 0 in battle
    public const nint OFF_BTL_END_FORCED = 0xD2C9F1;           // g_BtlEndForced u8: the kept end status (valid from 0x18)
    public const nint OFF_BTL_END_GAME_OVER = 0xD2C9F4;        // g_BtlEndGameOver u8: 1 on the game-over path
    public const nint OFF_ATEL_BTL_END_ST = 0xF26B48;          // g_AtelBattleEndStatus +0 u32: bit 9 = loss allowed
    public const nint OFF_BTL_SCENE_FIELD = 0xD2A9F0;          // ptr -> i16 battle field id (MsGetBattleScene)
    public const nint OFF_BTL_SCENE_GROUP = 0xD2A9FC;          // ptr -> u8 formation (MsGetBattleScene)
    public const nint OFF_BTL_HELP_OPEN = 0x0133c93c - 0x400000;   // u8 g_BtlHelpWinOpen
    public const nint OFF_SAVE_MENU = 0x0113079c - 0x400000;   // u32 g_SaveMenu (config bits)
    public const uint CONFIG_HELP_BIT = 0x400;
    public const nint OFF_AUTO_BATTLE = 0x0133d6e0 - 0x400000; // i32 auto battle (1 = on)
    public const nint OFF_BTL_WINDOW_OPEN = 0x1FCC08C;         // u32 g_BtlWindowOpen: actors with an open window
    public const nint OFF_BTL_ACTION_DEPTH = 0x1FCC092;        // i8 g_BtlActionDepth: top record, -1 = none
    public const nint OFF_BTL_WIN_RECORDS = 0xF3C950;          // 8 x 0xF0 window records
    public const int BTL_WIN_RECORD_SIZE = 0xF0;
    public const nint OFF_BTL_TARGET_MASK = 0xF3D178;          // u32 g_BtlTargetSelMask
    public const byte WIN_KIND_TARGET = 1, WIN_STATE_STEADY = 4;   // a window record's kind / state bytes
    public const int MAX_WIN_DEPTH = 7;
    public const nint OFF_SUB_HP = 0x38E230;                   // MsSubHP
    public const nint OFF_DRAW_ENEMY_LIMIT = 0x4933C0;         // TOBtlDrawEnemyLimit
    public const nint OFF_CHR_LIMIT_FLAG = 0x395250;           // MsGetChrLimitBarFlag
    public const nint OFF_RENDER_INTERFACE = 0x894F00;         // g_RenderInterface 0x00c94f00 (the D3D11 renderer object)
    public const int RI_DEVICE = 0x6C, RI_CONTEXT = 0x70, RI_SWAPCHAIN = 0x74, RI_BACK_W = 0x78, RI_BACK_H = 0x7C;

    /// <summary>g_BtlStatus through Fahrenheit's battle struct (0 outside a battle, 1/2 while it runs).</summary>
    public static int battle_state() => Globals.Battle.btl->battle_state;

    /// <summary>The raw bytes the game-over decision reads on the game thread (research/ffx/2026-11-23-game-over.md).</summary>
    public static GameOverFacts game_over_facts(int bs) => new(
        battle_state:    bs,
        end_forced:      FhUtil.get_at<byte>(OFF_BTL_END_FORCED),
        atel_end_status: FhUtil.get_at<uint>(OFF_ATEL_BTL_END_ST),
        end_game_over:   FhUtil.get_at<byte>(OFF_BTL_END_GAME_OVER));

    /// <summary>MsGetBattleScene 0x00782970: (u8)*g_BtlSceneGroup + (i16)*g_BtlSceneField &lt;&lt; 16 while g_BtlStatus is
    ///     set, else null. Guarded reads, any thread.</summary>
    public static int? battle_scene_now() {
        try {
            var mem = new BarMem();
            nint status = (nint)FhUtil.ptr_at<byte>(OFF_BTL_STATUS);
            if (!mem.readable(status, 1) || mem.u8(status) == 0) { return null; }
            nint field_slot = (nint)FhUtil.ptr_at<byte>(OFF_BTL_SCENE_FIELD), group_slot = (nint)FhUtil.ptr_at<byte>(OFF_BTL_SCENE_GROUP);
            if (!mem.readable(field_slot, 4) || !mem.readable(group_slot, 4)) { return null; }
            nint field = (nint)mem.u32(field_slot), group = (nint)mem.u32(group_slot);
            if (field == 0 || !mem.readable(field, 2) || !mem.readable(group, 1)) { return null; }
            return ((short)mem.u16(field) << 16) | mem.u8(group);
        }
        catch (Exception) { return null; }
    }

    /// <summary>A monster actor: kind byte Chr+0x4FD is 5, or neither party (3) nor aeon (4) in an enemy slot.</summary>
    public static bool is_enemy(Chr* c, int slot) {
        byte kind = ((byte*)c)[0x4FD];
        return kind == 5 || (kind != 3 && kind != 4 && slot >= 0x14);
    }

    /// <summary>The monster's overkill flag Chr+0xF5F is set and readable.</summary>
    public static bool overkill_flagged(Chr* c) {
        var g = new BarMem();
        return g.readable((nint)c + CHR_OVERKILL, 1) && g.u8((nint)c + CHR_OVERKILL) != 0;
    }

    /// <summary>The command id MsParseCommand / MsCalcCommand stored on the acting actor (Chr+0xF5C), or -1 if unreadable.</summary>
    public static int parsed_command(Chr* c) {
        var g = new BarMem();
        return g.readable((nint)c + CHR_PARSED_CMD, 2) ? g.u16((nint)c + CHR_PARSED_CMD) : -1;
    }

    /// <summary>FFX's battle HELP band is drawn (open, the config's help bit on, no auto battle). Callers gate on
    ///     battle_state first.</summary>
    public static bool battle_help_band_up() =>
        FhUtil.get_at<byte>(OFF_BTL_HELP_OPEN) == 1
        && (FhUtil.get_at<uint>(OFF_SAVE_MENU) & CONFIG_HELP_BIT) != 0
        && FhUtil.get_at<int>(OFF_AUTO_BATTLE) != 1;

    /// <summary>The battle's command window is open and its top record is a steady target list: the target mask
    ///     (bit = actor slot), else 0.</summary>
    public static (bool menu, uint targets) battle_targets() {
        bool menu = FhUtil.get_at<uint>(OFF_BTL_WINDOW_OPEN) != 0;
        if (!menu) { return (false, 0); }
        sbyte depth = FhUtil.get_at<sbyte>(OFF_BTL_ACTION_DEPTH);
        if (depth is < 0 or > MAX_WIN_DEPTH) { return (true, 0); }
        nint rec = OFF_BTL_WIN_RECORDS + depth * BTL_WIN_RECORD_SIZE;
        if (FhUtil.get_at<byte>(rec + 2) != WIN_KIND_TARGET || FhUtil.get_at<byte>(rec + 1) != WIN_STATE_STEADY) { return (true, 0); }
        return (true, FhUtil.get_at<uint>(OFF_BTL_TARGET_MASK));
    }

    /// <summary>Told about a decoder throw in <see cref="decode_name"/> (where, exception, the raw bytes); the host logs
    ///     it (ff33.control: its TextDecodeFailures log, as before the move; the standalone: once per exception type).
    ///     Set once at init.</summary>
    public static Action<string, Exception, byte[]>? on_decode_failure;

    /// <summary>Decodes a game-encoded name (ChrRam.name) to text; "" when nothing decodes. Only the prefix the
    ///     decoder can walk is decoded (TextBytes.decodable_prefix); a throw keeps the partial name and is handed to
    ///     <see cref="on_decode_failure"/>.</summary>
    public static string decode_name(ReadOnlySpan<byte> raw) {
        int len = raw.IndexOf((byte)0);
        if (len < 0) { len = raw.Length; }
        if (len == 0) { return ""; }
        raw = raw[..len];
        raw = raw[..TextBytes.decodable_prefix(raw)];
        if (raw.Length == 0) { return ""; }
        Span<byte> dst = stackalloc byte[256];
        dst.Clear();
        int n;
        try { n = FhEncoding.decode(raw, dst); }
        catch (Exception e) {
            on_decode_failure?.Invoke("decode_name", e, raw.ToArray());
            n = TextBytes.partial_output(dst);
        }
        if (n <= 0) { return ""; }
        return Encoding.UTF8.GetString(dst[..n]).Replace("{END}", "").Replace("{BREAK}", " ").Trim();
    }

    /// <summary>The game's D3D11 device, immediate context and swap chain from its renderer object (0 until it has
    ///     made them). Read on the render thread.</summary>
    public static (nint device, nint context, nint swapchain) d3d() {
        byte* ri = FhUtil.ptr_at<byte>(OFF_RENDER_INTERFACE);
        return (*(nint*)(ri + RI_DEVICE), *(nint*)(ri + RI_CONTEXT), *(nint*)(ri + RI_SWAPCHAIN));
    }

    /// <summary>The swap chain's back-buffer size as the renderer keeps it (+0x78/+0x7c; updated on ResizeBuffers).</summary>
    public static (int w, int h) back_buffer() {
        byte* ri = FhUtil.ptr_at<byte>(OFF_RENDER_INTERFACE);
        return (*(int*)(ri + RI_BACK_W), *(int*)(ri + RI_BACK_H));
    }
}

/// <summary>A guarded reader: every read is checked against the page table (VirtualQuery, cached per instance) so a
///     transient or partly committed structure reads as 0 instead of faulting. One instance per read pass.</summary>
public sealed unsafe class BarMem {
    [StructLayout(LayoutKind.Sequential)]
    private struct MBI {
        public nint BaseAddress; public nint AllocationBase; public uint AllocationProtect;
        public nint RegionSize; public uint State; public uint Protect; public uint Type;
    }
    [DllImport("kernel32.dll")]
    private static extern nint VirtualQuery(nint addr, ref MBI mbi, nint length);

    private const uint MEM_COMMIT = 0x1000, PAGE_GUARD = 0x100, PAGE_SIZE = 0x1000;
    // RO, RW, WC, EXEC_READ, EXEC_RW, EXEC_WC; PAGE_EXECUTE (0x10) alone and PAGE_NOACCESS (0x01) are not readable
    private const uint READABLE_PROTECT = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80;
    private const ulong USER_TOP = 0x80000000;   // exclusive on the win-x86 target

    private readonly Dictionary<nint, bool> _pages = new();

    private bool page_ok(nint page) {
        if (_pages.TryGetValue(page, out bool cached)) { return cached; }
        var mbi = new MBI();
        bool ok = VirtualQuery(page, ref mbi, (nint)sizeof(MBI)) != 0 && mbi.State == MEM_COMMIT
                  && (mbi.Protect & PAGE_GUARD) == 0 && (mbi.Protect & 0xFF & READABLE_PROTECT) != 0;
        _pages[page] = ok;
        return ok;
    }

    /// <summary>All <paramref name="len"/> bytes at <paramref name="at"/> are readable (at most two pages).</summary>
    public bool readable(nint at, int len) {
        ulong start = (ulong)(nuint)at;
        if (len <= 0 || start >= USER_TOP) { return false; }
        ulong end = start + (uint)len;
        if (end > USER_TOP) { return false; }
        uint first = (uint)start & ~(PAGE_SIZE - 1);
        int count = (int)((end - 1 - first) / PAGE_SIZE) + 1;
        if (count > 2) { return false; }
        for (int i = 0; i < count; i++) {
            if (!page_ok((nint)(first + (uint)i * PAGE_SIZE))) { return false; }
        }
        return true;
    }

    public byte u8(nint at) => readable(at, 1) ? *(byte*)at : (byte)0;
    public ushort u16(nint at) => readable(at, 2) ? *(ushort*)at : (ushort)0;
    public uint u32(nint at) => readable(at, 4) ? *(uint*)at : 0;
}
