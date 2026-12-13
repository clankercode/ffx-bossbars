using Xunit;

namespace Xertrov.BossBars.Tests;

public class NativeEnemyOdTests {
    private const int Yojimbo = 0x1120, Anima = 0x107D;

    [Theory]
    [InlineData(true, 21, Yojimbo, 3, 41, 1033, true, false)]
    [InlineData(true, 20, Anima,   3, 41, 1033, true, false)]
    [InlineData(false, 22, Yojimbo, 3, 41, 1033, true, false)] // same monster, another slot
    [InlineData(false, 21, Anima,   3, 41, 1033, true, false)] // slot changed actors
    [InlineData(false, 21, Yojimbo, 4, 41, 1033, true, false)] // new battle
    [InlineData(false, 21, Yojimbo, 3, 43, 1033, true, false)] // too many updates
    [InlineData(false, 21, Yojimbo, 3, 40, 1120, true, false)] // stale even when update count stalls
    [InlineData(false, 21, Yojimbo, 3, 39, 1033, true, false)] // clock from an older update
    [InlineData(false, 21, Yojimbo, 3, 41, 1033, false, false)] // bars disabled
    [InlineData(false, 21, Yojimbo, 3, 41, 1033, true, true)] // screenshot / overlay hidden
    public void Only_recent_drawn_actor_in_this_battle_replaces_vanilla(bool skip, int slot, int id, long battle,
        long frame, double now, bool enabled, bool hidden) {
        var actors = NativeEnemyOd.mark(0, 21, Yojimbo);
        actors = NativeEnemyOd.mark(actors, 20, Anima);
        Assert.Equal(skip, new NativeEnemyOd(3, 40, 1000, actors).skip(slot, id, battle, frame, now, enabled, hidden));
    }

    [Theory]
    [InlineData(1f, 0.89f, false)]
    [InlineData(0.95f, 0.94f, false)]
    [InlineData(1f, 0.9f, true)]
    public void Replacement_stamp_requires_opaque_combined_alpha(float row, float global, bool replaces) {
        var actors = NativeEnemyOd.mark(0, 21, Yojimbo, false, row, global);
        Assert.Equal(replaces, new NativeEnemyOd(3, 40, 1000, actors).skip(21, Yojimbo, 3, 41, 1033, true, false));
    }

    [Fact]
    public void Hold_start_invalidates_even_an_opaque_stamp_before_another_present() {
        var alpha = new OsdAlpha();
        var stamp = new NativeEnemyOd(3, 40, 1000, NativeEnemyOd.mark(0, 21, Yojimbo));
        long token = alpha.hold(1010, 5000);
        Assert.Equal((true, 1f), alpha.snapshot(1010));
        stamp = stamp.for_native_draw(alpha.snapshot(1010));
        Assert.False(stamp.skip(21, Yojimbo, 3, 41, 1010, true, false));
        alpha.release(token, 1010);
        Assert.False(stamp.for_native_draw(alpha.snapshot(1011)).skip(21, Yojimbo, 3, 41, 1011, true, false));
    }

    [Fact]
    public void Fade_in_before_opaque_does_not_use_a_recent_present() {
        var alpha = new OsdAlpha();
        long token = alpha.hold(600, 5000);
        alpha.release(token, 1000);
        var stamp = new NativeEnemyOd(3, 40, 1100, NativeEnemyOd.mark(0, 21, Yojimbo));
        Assert.False(stamp.for_native_draw(alpha.snapshot(1130)).skip(21, Yojimbo, 3, 41, 1130, true, false));
        var fresh = NativeEnemyOd.from_present(3, 44, 1240, NativeEnemyOd.mark(0, 21, Yojimbo), alpha.frame(1240));
        Assert.True(fresh.for_native_draw(alpha.snapshot(1250)).skip(21, Yojimbo, 3, 45, 1250, true, false));
    }

    [Fact]
    public void Zero_alpha_present_publishes_empty_even_with_actor_bits() {
        var actors = NativeEnemyOd.mark(0, 21, Yojimbo);
        var stamp = NativeEnemyOd.from_present(3, 40, 1000, actors, 0f);
        Assert.Equal(default, stamp);
        Assert.False(stamp.skip(21, Yojimbo, 3, 41, 1033, true, false));
    }

    [Fact]
    public void Unlisted_actor_and_empty_present_never_replace_vanilla() {
        Assert.False(default(NativeEnemyOd).skip(21, Yojimbo, 0, 0, 0, true, false));
        const int dingo = 0x1009;
        var visible = NativeEnemyOd.mark(0, 20, dingo);
        Assert.False(new NativeEnemyOd(3, 40, 1000, visible).skip(20, dingo, 3, 41, 1033, true, false));
    }
}
