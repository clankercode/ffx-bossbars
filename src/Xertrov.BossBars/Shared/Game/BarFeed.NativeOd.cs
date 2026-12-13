// Hiding FFX's own enemy Overdrive gauge where the boss bar draws one (lane nativeodtrack; FFX 25501027,
// research/ffx/2026-12-02-native-enemy-od-track.md in ff33): TOBtlDrawEnemyLimit draws the gauges and asks
// MsGetChrLimitBarFlag per actor; inside that draw only, an actor whose gauge the bar shows (BarRenderer's last
// presented frame, NativeEnemyOd.Pure.cs) gets 0. Both hooks chain; the original always runs first. Exactly one mod
// installs them: ff33.control when it is loaded, else xertrov.bossbars (its stand-down check runs before any hook).

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fahrenheit.FFX;
using Fahrenheit.FFX.Battle;
using static Xertrov.BossBars.BarGame;

namespace Xertrov.BossBars;

public sealed unsafe partial class BarFeed {
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void DrawEnemyLimitFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int ChrLimitFlagFn(int actor);

    [ThreadStatic] private static bool t_drawing_enemy_od;
    private DrawEnemyLimitFn? _draw_enemy_limit_hook, _draw_enemy_limit_next;
    private ChrLimitFlagFn? _chr_limit_flag_hook, _chr_limit_flag_next;

    private long _native_od_draw_pass;
    private int _native_od_filter_fault;

    public long native_od_draw_pass => Interlocked.Read(ref _native_od_draw_pass);
    public bool native_od_inside_sin => _hpbars.inside_sin;

    private static FhCallHandle<T> at<T>(nint off) where T : Delegate => new(new FhCallLocation("FFX.exe", off));

    /// <summary>Installs the two native-OD hooks for <paramref name="owner"/> (in its init). Logs each hook's result.</summary>
    public void hook_native_od(FhModule owner) {
        _draw_enemy_limit_hook = h_draw_enemy_limit;
        _chr_limit_flag_hook = h_chr_limit_flag;
        bool scope = at<DrawEnemyLimitFn>(OFF_DRAW_ENEMY_LIMIT).hook(owner, _draw_enemy_limit_hook);
        _logger.Info($"hook TOBtlDrawEnemyLimit (enemy OD draw scope): {(scope ? "ok" : "FAILED")}");
        if (!scope) { return; }
        bool filter = at<ChrLimitFlagFn>(OFF_CHR_LIMIT_FLAG).hook(owner, _chr_limit_flag_hook);
        _logger.Info($"hook MsGetChrLimitBarFlag (enemy OD draw filter): {(filter ? "ok" : "FAILED")}");
    }

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private void h_draw_enemy_limit() {
        var next = _draw_enemy_limit_next ??= at<DrawEnemyLimitFn>(OFF_DRAW_ENEMY_LIMIT).chain_from(_draw_enemy_limit_hook!).fnptr!;
        bool previous = t_drawing_enemy_od;
        // Extra speed ticks skip the 2D window draw; they must not age the Present stamp.
        if (!previous) { Interlocked.Increment(ref _native_od_draw_pass); }
        t_drawing_enemy_od = true;
        try { next(); }
        finally { t_drawing_enemy_od = previous; }
    }

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private int h_chr_limit_flag(int actor) {
        var next = _chr_limit_flag_next ??= at<ChrLimitFlagFn>(OFF_CHR_LIMIT_FLAG).chain_from(_chr_limit_flag_hook!).fnptr!;
        int flag = next(actor); // Preserve the original's position writes, even when we suppress its draw.
        if (flag != 1 || !t_drawing_enemy_od || Volatile.Read(ref _native_od_filter_fault) != 0) { return flag; }
        try {
            if (actor is < EnemyOd.SLOT_FIRST or > EnemyOd.SLOT_LAST
                || battle_state() is not (1 or 2) || _host.renderer is not { } osd
                || osd_hp_bars() is not { fighting: true } bars || HpBarFade.ending(bars)) { return flag; }

            Chr* chrs = Globals.Battle.player_characters;
            if (chrs == null) { return flag; }
            Chr* c = chrs + actor;
            if (c->in_battle == 0 || !is_enemy(c, actor) || c->stat_death != 0) { return flag; }
            return osd.replaces_native_od(actor, c->chr_id, bars.battle, native_od_draw_pass, _host.save_menu_open) ? 0 : flag;
        }
        catch (Exception e) {
            if (Interlocked.Exchange(ref _native_od_filter_fault, 1) == 0) {
                try { _logger.Error($"Native enemy OD filter failed; keeping native gauges until restart: {e}"); }
                catch { /* Logging must not throw back into FFX either. */ }
            }
            return flag;
        }
    }
}
