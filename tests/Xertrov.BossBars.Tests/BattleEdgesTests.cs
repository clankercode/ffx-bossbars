// review r1 N4: the standalone's g_BtlStatus edge derivation (BossBarsModule.drain_edges -> BattleEdges.step).

namespace Xertrov.BossBars.Tests;

using Xunit;

public class BattleEdgesTests {
    [Theory]
    [InlineData(0, 0, false, false)]    // field, still field
    [InlineData(0, 1, true, false)]     // a battle opens
    [InlineData(0, 2, true, false)]     // any non-0 status is a battle
    [InlineData(1, 1, false, false)]    // battle goes on
    [InlineData(1, 2, false, false)]    // status changes inside a battle: no edge
    [InlineData(1, 0, false, true)]     // the battle ends
    [InlineData(2, 0, false, true)]
    public void transitions(int last, int now, bool start, bool end) {
        BattleEdge e = BattleEdges.step(last, now, drop: false);
        Assert.Equal((false, start, end), (e.drop, e.start, e.end));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void the_first_pass_makes_no_edge(int now) {
        BattleEdge e = BattleEdges.step(-1, now, drop: false);
        Assert.False(e.start);
        Assert.False(e.end);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void a_drop_is_reported_on_any_pass_and_does_not_hide_the_edge(int last, int now) {
        BattleEdge with = BattleEdges.step(last, now, drop: true);
        BattleEdge without = BattleEdges.step(last, now, drop: false);
        Assert.True(with.drop);
        Assert.Equal((without.start, without.end), (with.start, with.end));
    }

    [Fact]
    public void a_whole_battle_gives_one_start_and_one_end() {
        int[] statuses = [0, 0, 1, 1, 2, 1, 0, 0];
        int last = -1, starts = 0, ends = 0;
        foreach (int now in statuses) {
            BattleEdge e = BattleEdges.step(last, now, false);
            if (e.start) { starts++; }
            if (e.end) { ends++; }
            last = now;
        }
        Assert.Equal((1, 1), (starts, ends));
    }

    [Fact]
    public void game_over_ends_the_battle_at_the_wipe_edge_once() {
        (int bs, bool go)[] frames = [
            (0, false), (1, false), (2, false),
            (0x17, false),
            (0x18, true),   // wipe decided: end fires here
            (0x19, true),   // still game over: no second end
            (0x1e, true),   // game-over screen waiting for confirm
            (0, false),     // battle closes after confirm: already ended
        ];
        int last = -1, starts = 0, ends = 0, ended_at = -1;
        bool last_go = false;
        for (int i = 0; i < frames.Length; i++) {
            var (bs, go) = frames[i];
            BattleEdge e = BattleEdges.step(last, bs, drop: false, last_go, go);
            if (e.start) { starts++; }
            if (e.end) { ends++; ended_at = i; }
            last = bs;
            last_go = go;
        }
        Assert.Equal((1, 1, 4), (starts, ends, ended_at));
    }

    [Fact]
    public void scripted_loss_ends_only_when_the_battle_closes() {
        GameOverFacts[] frames = [
            new(0, 0, 0x10001, 0),
            new(1, 0, 0x201, 0),
            new(0x18, 1, 0x201, 0),   // scripted loss: bit 9 set -> not a game over
            new(0x1b, 1, 0x201, 0),
            new(0, 1, 0x10001, 0),    // battle closes -> normal end
        ];
        int last = -1, ended_at = -1;
        bool last_go = false;
        for (int i = 0; i < frames.Length; i++) {
            bool go = GameOverRule.decided(frames[i]);
            BattleEdge e = BattleEdges.step(last, frames[i].battle_state, drop: false, last_go, go);
            if (e.end) { ended_at = i; }
            last = frames[i].battle_state;
            last_go = go;
        }
        Assert.Equal(4, ended_at);
    }

    [Fact]
    public void the_first_pass_mid_game_over_makes_no_edge() {
        BattleEdge e = BattleEdges.step(-1, 0x1e, drop: false, last_game_over: false, game_over: true);
        Assert.False(e.start);
        Assert.False(e.end);
    }

    [Fact]
    public void the_module_drops_before_it_starts() {
        // the module acts on the edge in this order, so a load straight into a battle clears the old one first
        string c = File.ReadAllText(Path.Combine(Repo.Src, "BossBarsModule.cs"));
        int body = c.IndexOf("void IBarFeedHost.drain_edges(", StringComparison.Ordinal);
        Assert.True(body > 0);
        int drop = c.IndexOf("if (e.drop) { feed.drop(); }", body, StringComparison.Ordinal);
        int start = c.IndexOf("if (e.start)", body, StringComparison.Ordinal);
        int end = c.IndexOf("if (e.end)", body, StringComparison.Ordinal);
        Assert.True(drop > 0 && drop < start && start < end, "drain_edges must act drop, then start, then end");
        Assert.Contains("GameOverRule.decided(game_over_facts(bs))", c[body..start]);
        Assert.Contains("BattleEdges.step(_last_state, bs, drop, _last_game_over, go)", c[body..start]);
        Assert.Contains("_last_game_over = go;", c[body..start]);
    }
}
