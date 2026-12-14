// The game's own game-over decision (FFX build 25501027; ff33 research/ffx/2026-11-23-game-over.md):
//   MsBattleProcess_Status (0x007917d0) runs the battle's end from g_BtlStatus (0x0112a8e0, Fahrenheit's
//   btl->battle_state). At state 0x17 -> 0x18 it keeps the end status in g_BtlEndForced (0x0112c9f1): 1 = the party
//   cannot fight, 2 = victory, 3 = party escape (able members, none in battle), 4 = monsters gone, 5/6 = forced/soft
//   reset. End 1 with g_AtelBattleEndStatus (0x01326b48) bit 9 CLEAR is a game over (state 0x18 sets g_BtlEndGameOver
//   at 0x0112c9f4 and the game-over music 0x8c); end 1 with bit 9 SET is a scripted loss the story allows.
//
// Shared with ff33.control (which extends GameOverRule with cause() in its own partial).

namespace Xertrov.BossBars;

/// <summary>The raw values the game-over decision reads, one game update.</summary>
public readonly record struct GameOverFacts(
    int  battle_state,      // g_BtlStatus (btl->battle_state), 0 outside battle
    int  end_forced,        // g_BtlEndForced: the kept end status (valid from state 0x18)
    uint atel_end_status,   // g_AtelBattleEndStatus +0: bit 9 set = this battle may be lost
    int  end_game_over);    // g_BtlEndGameOver: 1 once state 0x18 chose the game-over path

public static partial class GameOverRule {
    /// <summary>g_BtlEndForced (VA 0x0112C9F1, u8): the kept end status, valid from state 0x18.</summary>
    public const nint OFF_BTL_END_FORCED = 0xD2C9F1;
    /// <summary>g_BtlEndGameOver (VA 0x0112C9F4, u8): 1 once state 0x18 chose the game-over path.</summary>
    public const nint OFF_BTL_END_GAME_OVER = 0xD2C9F4;
    /// <summary>g_AtelBattleEndStatus +0 (VA 0x01326B48, u32): bit 9 (0x200) set = this battle may be lost.</summary>
    public const nint OFF_ATEL_BTL_END_ST = 0xF26B48;

    /// <summary>The first battle-end state at which g_BtlEndForced holds the end status.</summary>
    public const int STATE_END_KEPT = 0x18;
    /// <summary>The last state of the end machine (the battle is freed after it).</summary>
    public const int STATE_END_LAST = 0x21;
    public const int END_PARTY_GONE = 1;
    /// <summary>Members count as able, none of them is in battle (Chr+0xDC8): MsGetBattleEndStatus's
    ///     other party end, the party's escape. The battle ends on it without a game over.</summary>
    public const int END_NONE_IN_BATTLE = 3;
    public const uint STATUS_LOSS_ALLOWED = 0x200;   // g_AtelBattleEndStatus bit 9

    /// <summary>True when the game has decided this battle ends in a game over.</summary>
    public static bool decided(GameOverFacts f) {
        if (f.battle_state == 0) { return false; }
        // the game's own flag: set at state 0x18 exactly on the game-over path,
        // cleared by MsBattleExe at the next battle start (stale only outside battle)
        if (f.end_game_over != 0 && f.battle_state >= STATE_END_KEPT) { return true; }
        // the same test AtelBattleEndCallback applies, readable from state 0x18 on (the
        // flag can lag while state 0x18 waits on the script camera / sound)
        return f.battle_state is >= STATE_END_KEPT and <= STATE_END_LAST
            && f.end_forced == END_PARTY_GONE
            && (f.atel_end_status & STATUS_LOSS_ALLOWED) == 0;
    }

    /// <summary>A scripted loss: end 1 with the loss allowed (bit 9). Must not count as a game over.</summary>
    public static bool scripted_loss(GameOverFacts f) =>
        f.battle_state is >= STATE_END_KEPT and <= STATE_END_LAST
        && f.end_forced == END_PARTY_GONE
        && (f.atel_end_status & STATUS_LOSS_ALLOWED) != 0;
}
