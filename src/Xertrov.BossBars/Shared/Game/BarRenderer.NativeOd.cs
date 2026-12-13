namespace Xertrov.BossBars;

public sealed unsafe partial class BarRenderer {
    // Present is later than the native draw. Publish a complete snapshot, never a half-drawn overlay.
    private readonly Lock _native_od_lock = new();
    private NativeEnemyOd _native_od_present;
    private UInt128 _native_od_drawn;
    private long _native_od_battle;
    private bool _native_od_inside_sin;

    public void clear_native_od_present() {
        lock (_native_od_lock) { _native_od_present = default; }
    }

    public bool replaces_native_od(int slot, int monster, long battle, long draw_pass, bool save_ui) {
        double now = _host.now_ms;
        bool enabled = hp_bars_on();
        lock (_native_od_lock) {
            _native_od_present = _native_od_present.for_native_draw(_host.alpha_snapshot());
            return _native_od_present.skip(slot, monster, battle, draw_pass, now, enabled, save_ui);
        }
    }

    public void publish_native_od_present(long draw_pass, double now, float global_alpha) {
        lock (_native_od_lock) {
            _native_od_present = NativeEnemyOd.from_present(_native_od_battle, draw_pass, now, _native_od_drawn, global_alpha)
                .for_native_draw(_host.alpha_snapshot());
        }
    }
}
