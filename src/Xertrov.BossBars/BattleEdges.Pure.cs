// The standalone's battle edges from g_BtlStatus (0 = no battle, non-0 = a battle running) and the game-over decision
// (GameOverRule.decided), one pass per game update. ff33.control does not use this: it takes its edges from its own
// event ring (battle_start / battle_end / game_over).

namespace Xertrov.BossBars;

/// <summary>What one edge pass does, in this order: drop (a load or the title since the last pass), start, end.</summary>
public readonly record struct BattleEdge(bool drop, bool start, bool end);

public static class BattleEdges {
    /// <summary>One pass. <paramref name="last"/> is g_BtlStatus at the previous pass (-1 before the first pass),
    ///     <paramref name="now"/> this pass's, <paramref name="drop"/> whether a load or the title came since,
    ///     <paramref name="last_game_over"/> / <paramref name="game_over"/> whether the game had decided a game over
    ///     on the previous / this pass (a scripted loss leaves it false).
    ///     The first pass makes no edge: a battle already running is opened by the feed's own actor read.
    ///     A game-over edge ends the battle at once; the later return to state 0 does not emit a second end.</summary>
    public static BattleEdge step(int last, int now, bool drop, bool last_game_over = false, bool game_over = false) {
        bool first = last < 0;
        bool start = !first && last == 0 && now != 0;
        bool end = !first && ((!last_game_over && game_over) || (!last_game_over && last != 0 && now == 0));
        return new BattleEdge(drop, start, end);
    }
}
