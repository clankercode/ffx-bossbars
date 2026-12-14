// The game-over rule shared with ff33.control (GameOver.Pure.cs):
// in battle from state 0x18 on, end 1 kept with g_AtelBattleEndStatus bit 9 clear, or g_BtlEndGameOver set.
// A scripted loss (bit 9 set) must not count as a game over.

namespace Xertrov.BossBars.Tests;

using Xunit;

public class GameOverTests {
    private static GameOverFacts F(int bs, int end = 0, uint st = 0x10001, int go = 0) => new(bs, end, st, go);

    [Fact]
    public void normal_battle_states_are_not_game_over() {
        Assert.False(GameOverRule.decided(F(1)));
        Assert.False(GameOverRule.decided(F(2, end: 0)));
        Assert.False(GameOverRule.decided(F(0x17, end: 0)));
        Assert.False(GameOverRule.decided(F(0x17, end: 1)));     // before state 0x18: end not kept yet
        Assert.False(GameOverRule.decided(F(1, end: 1, go: 1))); // stale flags before the end
    }

    [Fact]
    public void end_one_without_bit_nine_from_state_0x18_is_game_over() {
        Assert.True(GameOverRule.decided(F(0x18, end: 1)));
        Assert.True(GameOverRule.decided(F(0x1e, end: 1, go: 1)));
        Assert.True(GameOverRule.decided(F(0x21, end: 1)));
        Assert.False(GameOverRule.scripted_loss(F(0x18, end: 1)));
    }

    [Fact]
    public void game_over_flag_alone_decides_from_state_0x18_on() {
        Assert.True(GameOverRule.decided(F(0x18, end: 0, go: 1)));
        Assert.True(GameOverRule.decided(F(0x19, end: 0, go: 1)));
        Assert.False(GameOverRule.decided(F(0x17, end: 0, go: 1)));
    }

    [Fact]
    public void scripted_loss_with_bit_nine_set_is_not_game_over() {
        GameOverFacts f = F(0x18, end: 1, st: 0x10001 | GameOverRule.STATUS_LOSS_ALLOWED);
        Assert.False(GameOverRule.decided(f));
        Assert.True(GameOverRule.scripted_loss(f));

        GameOverFacts later = F(0x1b, end: 1, st: GameOverRule.STATUS_LOSS_ALLOWED);
        Assert.False(GameOverRule.decided(later));
        Assert.True(GameOverRule.scripted_loss(later));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]   // victory
    [InlineData(3)]   // escape (members able, none in battle)
    [InlineData(4)]   // monsters gone
    [InlineData(5)]   // forced end
    [InlineData(6)]   // soft reset
    public void non_wipe_end_codes_are_not_game_over(int end) {
        GameOverFacts f = F(0x18, end: end);
        Assert.False(GameOverRule.decided(f));
        Assert.False(GameOverRule.scripted_loss(f));
    }

    [Fact]
    public void outside_battle_is_never_game_over_even_with_stale_flags() {
        Assert.False(GameOverRule.decided(F(0, end: 1, go: 1)));
        Assert.False(GameOverRule.scripted_loss(F(0, end: 1, st: GameOverRule.STATUS_LOSS_ALLOWED)));
    }

    [Fact]
    public void state_past_end_last_without_flag_is_not_game_over() {
        Assert.False(GameOverRule.decided(F(0x22, end: 1, go: 0)));
        Assert.False(GameOverRule.scripted_loss(F(0x22, end: 1, st: GameOverRule.STATUS_LOSS_ALLOWED)));
    }
}
