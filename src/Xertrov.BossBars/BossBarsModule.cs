// xertrov.bossbars' own module: hosts the shared bars (Shared/Game) when ff33.control is not loaded.
//
// Stand-down: ff33.control compiles the same Shared/ code into its own DLL and draws the bars itself. When it is in
// the load order, this module logs that and returns from init before it hooks or subscribes anything, so there is
// one bar and one pair of native-OD hooks. Fahrenheit builds every mod's context before any module's init, so the
// check sees ff33.control wherever it sits in the load order.
//
// Alone it needs only game memory and Fahrenheit:
//   game thread    PreUpdate: od_tick (the boss OD gauges) then tick_pre (battle edges from g_BtlStatus, the actor
//                  read); PostUpdate: tick_post (the fiend plates' snapshot). MsSubHP is hooked (chained, the original
//                  first) for the shown damage numbers: an enemy's feeds the kill float, a party member's scores the
//                  co-boss that dealt it. PostLoadGame / PostReturnToTitle drop the bar; the save menu hides it.
//   render thread  render_imgui: the boss bar, then the fiend plates, on ImGui's background list.
// Display only: it never writes game memory, never calls a game function, and hands no game data or readout to any
// other mod. Other mods may call hide(ms) / release(token) through FhModuleHandle<BossBarsModule> to temporarily fade
// the bars out for clean screenshots (250 ms fade, capped at 15 s; indefinite hiding stays the hpbars.enabled setting).
//
// Not in the standalone (ff33.control has them): the boss music cues and ff33's MCP screenshot command. Delta Attack's
// joint attribution reads the attacker's parsed command id (Chr+0xF5C) at MsSubHP time. The game-over edge is read
// from game memory (g_BtlEndForced, g_AtelBattleEndStatus bit 9, g_BtlEndGameOver) so a wipe ends the bar
// immediately without ending early on a scripted loss.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fahrenheit.FFX;
using Fahrenheit.FFX.Battle;
using Hexa.NET.ImGui;
using static Xertrov.BossBars.BarGame;

namespace Xertrov.BossBars;

[FhLoad(FhGameId.FFX)]
public sealed unsafe class BossBarsModule : FhModule, IBarRenderHost, IBarFeedHost {
    private sealed class Settings(BarSettings bars) : FhSettingProvider<BossBarsModule> {
        protected override IEnumerable<FhSetting> get() => [.. bars.boss(), .. bars.fiend()];
    }

    private readonly BarSettings? _bars;
    private readonly string? _settings_error;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly BarHide _hide;

    private BarRenderer? _renderer;
    private BarFeed? _feed;
    private bool _standing_down, _draw_failed, _hook_failed_logged;
    private volatile bool _save_menu;
    private int _drop_pending;           // 0/1: a load or the title since the last edge pass (game thread)
    private int _last_state = -1;        // g_BtlStatus at the last edge pass
    private bool _last_game_over;        // GameOverRule.decided at the last edge pass
    private readonly HashSet<string> _decode_failures_logged = [];

    // MsSubHP 0x38E230: Fahrenheit's own declaration (FhCall.MsSubHP, cdecl; args 3/6/7 = amount, flags, style)
    private Fahrenheit.FFX.FhCall.d_MsSubHP? _sub_hp_hook, _sub_hp_next;

    public BossBarsModule() {
        _hide = new BarHide(() => now_ms);
        // alpha12: the provider must be made in the constructor (one per module)
        try {
            _bars = new BarSettings();
            _ = new Settings(_bars);
        }
        catch (Exception e) { _settings_error = e.Message; }
    }

    public override bool init(FhModContext mod_context, FileStream global_state_file) {
        // the stand-down check runs before any hook or subscription
        if (StandDown.ff33_loaded(FhApi.Mods.get_mods().Select(m => m.Manifest.Id))) {
            _standing_down = true;
            _logger.Info($"{StandDown.FF33_CONTROL_ID} is loaded and draws the boss bar and enemy plates itself; xertrov.bossbars stands down (nothing hooked)");
            return true;
        }
        _renderer = new BarRenderer(this, _bars, _logger, Path.Join(mod_context.Paths.ResourcesDir.FullName, "fonts"));
        _feed = new BarFeed(this, _logger);

        BarGame.on_decode_failure = (where, e, _) => {
            if (_decode_failures_logged.Add(e.GetType().FullName ?? "?")) { _logger.Error($"{where}: name decode failed, partial name kept: {e.Message}"); }
        };

        _sub_hp_hook = h_sub_hp;
        bool sub_hp = Fahrenheit.FFX.FhCall.MsSubHP.hook(this, _sub_hp_hook);
        _logger.Info($"hook MsSubHP (shown damage numbers): {(sub_hp ? "ok" : "FAILED (no kill floats, no co-boss threat)")}");
        _feed.hook_native_od(this);

        FhApi.Events.Common.GameLoop.PreUpdate.subscribe(_ => pre_update());
        FhApi.Events.Common.GameLoop.PostUpdate.subscribe(_ => _feed.tick_post());
        FhApi.Events.Common.GameLoop.PostLoadGame.subscribe(_ => on_drop());
        FhApi.Events.Common.GameLoop.PostReturnToTitle.subscribe(_ => on_drop());
        FhApi.Events.Common.GameLoop.PostOpenSaveMenu.subscribe(_ => _save_menu = true);
        FhApi.Events.Common.GameLoop.PostCloseSaveMenu.subscribe(_ => _save_menu = false);
        _logger.Info("xertrov.bossbars up" + (_settings_error != null ? $"; no settings page: {_settings_error}" : ""));
        return true;
    }

    // ---- game thread ----
    private void on_drop() {
        Volatile.Write(ref _drop_pending, 1);
        _feed?.od_bar.arm();
    }

    private void pre_update() {
        if (_feed == null) { return; }
        try { _feed.od_tick(); }
        catch (Exception e) {
            if (!_hook_failed_logged) { _hook_failed_logged = true; _logger.Error($"boss OD gauges: {e.Message}"); }
        }
        _feed.tick_pre();   // catches and logs its own errors
    }

    /// <summary>The battle edges from g_BtlStatus (0 -> running: a start with the battle's id; running -> 0 or game
    ///     over decided: the end) and a load or the title since the last pass (a drop, first).</summary>
    void IBarFeedHost.drain_edges(BarFeed feed) {
        bool drop = Interlocked.Exchange(ref _drop_pending, 0) != 0;
        int bs = battle_state();
        bool go = GameOverRule.decided(game_over_facts(bs));
        BattleEdge e = BattleEdges.step(_last_state, bs, drop, _last_game_over, go);
        _last_state = bs;
        _last_game_over = go;
        // order matters: a drop clears the old battle before a new one can start on the same pass
        if (e.drop) { feed.drop(); }
        if (e.start) { feed.battle_start(battle_scene_now() ?? 0); }
        if (e.end) { feed.battle_end(); }
    }

    /// <summary>Nothing queued: h_sub_hp hands each party hit over as it happens (same thread).</summary>
    void IBarFeedHost.drain_threat(BarFeed feed) { }

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private void h_sub_hp(int chr_id, Chr* chr, int amount, int other, int x, uint flags, uint style) {
        var next = _sub_hp_next ??= Fahrenheit.FFX.FhCall.MsSubHP.chain_from(_sub_hp_hook!).fnptr!;
        next(chr_id, chr, amount, other, x, flags, style);
        if ((flags & 1) == 0 || _feed is not { } feed) { return; }   // bit 0: the game shows a number
        try {
            feed.on_damage(chr_id, amount);
            Chr* chrs = Globals.Battle.player_characters;
            if (chr == null || chrs == null || chr_id is < 0 or >= BTL_ACTOR_COUNT || chr->in_battle == 0
                || is_enemy(chr, chr_id) || style == SUB_HP_STYLE_POISON) { return; }
            // AfterDamageProcess's attacker, still this hit's while MsSubHP runs (the target's own slot after poison)
            int who = ((byte*)chr)[CHR_LAST_ATTACKER];
            if (who != chr_id && who < BTL_ACTOR_COUNT && chrs[who].in_battle != 0) {
                feed.on_party_damage(now_ms, amount, who, parsed_command(chrs + who));
            }
        }
        catch (Exception e) {
            if (!_hook_failed_logged) { _hook_failed_logged = true; _logger.Error($"damage numbers: {e.Message}"); }
        }
    }

    // ---- public export for other mods ----

    /// <summary>Temporarily hides the boss bar, fiend plates and native Overdrive suppression for
    ///     <paramref name="ms"/> milliseconds (clamped to 0..15 000 ms; fades out and back in over 250 ms). Returns a
    ///     token to pass to <see cref="release"/> to end the hold early. Thread-safe. No call hides indefinitely;
    ///     indefinite hiding is the <c>hpbars.enabled</c> setting.</summary>
    public long hide(double ms) => _hide.hide(ms);

    /// <summary>Ends a hold started by <see cref="hide"/> early (starts fading back in once no other hold is active).
    ///     Returns true if <paramref name="token"/> matched a live hold. Thread-safe.</summary>
    public bool release(long token) => _hide.release(token);

    // ---- render thread ----
    public override void render_imgui() {
        if (_standing_down || _draw_failed || _renderer is not { } r) { return; }
        r.begin_frame();
        try {
            double now = now_ms;
            float ga = _hide.begin_frame(now);
            long draw_pass = _feed?.native_od_draw_pass ?? 0;
            if (_save_menu) { r.clear_native_od_present(); return; }
            if (!OsdAlphaDraw.drawn(ga)) {
                r.publish_native_od_present(draw_pass, now, ga);
                return;
            }
            Vector2 disp = BarViewport.size();
            if (disp.X <= 0 || disp.Y <= 0) { r.clear_native_od_present(); return; }
            ImDrawListPtr dl = ImGui.GetBackgroundDrawList();
            int first = dl.VtxBuffer.Size;
            ImFontPtr font = ImGui.GetFont();
            r.draw_hp_bars(dl, font, _feed, [], disp, now);
            r.draw_fiend_bars(dl, font, _feed, [], disp, now);
            BarDraw.fade(dl, first, ga);
            r.publish_native_od_present(draw_pass, now, ga);
        }
        catch (Exception e) {
            _draw_failed = true;
            r.clear_native_od_present();
            _logger.Error($"boss bars: drawing failed, now off until restart: {e}");
        }
    }

    // ---- IBarRenderHost / IBarFeedHost ----
    public double now_ms => _clock.Elapsed.TotalMilliseconds;
    public float alpha => _hide.alpha;
    public (bool holding, float alpha) alpha_snapshot() => _hide.snapshot();
    public IBarSfx? sfx => null;
    public (nint device, nint context, nint swapchain) d3d() => BarGame.d3d();
    public BarRenderer? renderer => _renderer;
    public bool save_menu_open => _save_menu;
    public OsdViewportInput viewport => BarViewport.measured;
}
