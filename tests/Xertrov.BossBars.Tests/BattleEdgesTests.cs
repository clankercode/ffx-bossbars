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
    public void the_module_drops_before_it_starts() {
        // the module acts on the edge in this order, so a load straight into a battle clears the old one first
        string c = File.ReadAllText(Path.Combine(Repo.Src, "BossBarsModule.cs"));
        int body = c.IndexOf("void IBarFeedHost.drain_edges(", StringComparison.Ordinal);
        Assert.True(body > 0);
        int drop = c.IndexOf("if (e.drop) { feed.drop(); }", body, StringComparison.Ordinal);
        int start = c.IndexOf("if (e.start)", body, StringComparison.Ordinal);
        int end = c.IndexOf("if (e.end)", body, StringComparison.Ordinal);
        Assert.True(drop > 0 && drop < start && start < end, "drain_edges must act drop, then start, then end");
        Assert.Contains("BattleEdges.step(", c[body..start]);
    }
}
