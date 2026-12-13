namespace Xertrov.BossBars;

// Last completed overlay draw. Eight 16-bit monster IDs keyed by FFX battle slots 20..27; zero means no OD row.
internal readonly record struct NativeEnemyOd(long battle, long draw_pass, double ms, UInt128 actors) {
    private const int FIRST = EnemyOd.SLOT_FIRST, LAST = EnemyOd.SLOT_LAST;

    private const float MIN_ALPHA = 0.9f;

    // Invalidate the old stamp even if a short hold ends before the next Present.
    internal NativeEnemyOd for_native_draw((bool holding, float alpha) osd) =>
        !osd.holding && osd.alpha >= MIN_ALPHA ? this : default;

    internal static NativeEnemyOd from_present(long battle, long draw_pass, double ms, UInt128 actors, float global_alpha) =>
        OsdAlphaDraw.drawn(global_alpha) ? new(battle, draw_pass, ms, actors) : default;

    internal static UInt128 mark(UInt128 actors, int slot, int id, bool inside_sin = false,
                                 float row_alpha = 1f, float global_alpha = 1f) {
        if (!(row_alpha * global_alpha >= MIN_ALPHA) || slot is < FIRST or > LAST
            || id is <= 0 or > ushort.MaxValue || !HpBarIds.listed(id, inside_sin)) { return actors; }
        int shift = (slot - FIRST) * 16;
        return (actors & ~((UInt128)ushort.MaxValue << shift)) | ((UInt128)id << shift);
    }

    internal bool skip(int slot, int id, long live_battle, long live_draw_pass, double now, bool enabled, bool hidden) {
        if (!enabled || hidden || slot is < FIRST or > LAST || id <= 0 || battle != live_battle
            || live_draw_pass - draw_pass is < 0 or > 2 || !(now - ms is >= 0 and <= 100)) { return false; }
        return (ushort)(actors >> ((slot - FIRST) * 16)) == id;
    }
}
