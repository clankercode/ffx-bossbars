// The bars' settings (F7), one set of ids for both hosts: xertrov.bossbars lists them on its own page
// (BossBarsModule.Settings), ff33.control lists the same objects among its OSD settings (McpOsd.cs OsdSettings), so a
// player's saved values mean the same in either. Names and descriptions: lang/<module>/en-US.json, keys {id}.name and
// {id}.desc.

namespace Xertrov.BossBars;

public sealed class BarSettings {
    // the boss HP bar
    public readonly FhSettingToggle hp_bars = new("hpbars.enabled", true);
    public readonly FhSettingToggle hp_numbers = new("hpbars.hp_numbers", true);
    public readonly FhSettingNumber<int> helper_gap = new("hpbars.helper_gap", HpBarLayout.HELPER_GAP_DEFAULT,
        HpBarLayout.HELPER_GAP_MIN, HpBarLayout.HELPER_GAP_MAX, 1);
    // the empty track as frosted glass (off: polished black), optionally tinted with the form's colour; env
    // FF33_HPBAR_TRACK=glass|black and FF33_HPBAR_TRACK_TINT=1|0 win when set
    public readonly FhSettingToggle track_glass = new("hpbars.track_glass", true);
    public readonly FhSettingToggle track_tint = new("hpbars.track_tint", false);
    // the overkill float's look (0 D Crimson Radiance, the default; 1 A Gilded Break, 2 B Crimson Shatter, 3 C Radiant);
    // env FF33_HPBAR_OVERKILL=A|B|C|D wins when set
    public readonly FhSettingNumber<int> overkill_style = new("hpbars.overkill_style", 0, 0, 3, 1);
    // a co-boss fight's bar (0 "Lead + row", the default; 1 "Peers")
    public readonly FhSettingNumber<int> multiboss_layout = new("hpbars.multiboss_layout", 0, 0, 1, 1);

    // the health plates over ordinary fiends
    public readonly FhSettingToggle fiends = new("hpbars.fiends", true);
    public readonly FhSettingNumber<int> fiend_gap = new("hpbars.fiends.gap", FiendBars.GAP_DEFAULT, 0, FiendBars.GAP_MAX, 1);
    public readonly FhSettingNumber<int> fiend_compact = new("hpbars.fiends.compact_above", FiendBars.COMPACT_DEFAULT, 0, FiendBars.SLOT_COUNT, 1);
    public readonly FhSettingText fiend_visibility = new("hpbars.fiends.visibility", "always");
    public readonly FhSettingText fiend_theme = new("hpbars.fiends.theme", "ink");
    public readonly FhSettingToggle fiend_name = new("hpbars.fiends.show_name", true);
    public readonly FhSettingToggle fiend_hp = new("hpbars.fiends.show_hp", true);
    public readonly FhSettingNumber<int> fiend_width = new("hpbars.fiends.width", 200, 96, 320, 1);
    public readonly FhSettingToggle fiend_unfocused = new("hpbars.fiends.compact_unfocused", false);
    public readonly FhSettingText fiend_overlap = new("hpbars.fiends.overlap", "stack");
    public readonly FhSettingText fiend_hud = new("hpbars.fiends.hud", "move_up");
    public readonly FhSettingNumber<int> fiend_hud_fade = new("hpbars.fiends.hud_fade", 40, 0, 100, 1);

    /// <summary>The boss bar's settings in display order.</summary>
    public FhSetting[] boss() => [hp_bars, hp_numbers, helper_gap, track_glass, track_tint, overkill_style, multiboss_layout];

    /// <summary>The fiend plates' settings in display order.</summary>
    public FhSetting[] fiend() => [fiends, fiend_gap, fiend_compact, fiend_visibility, fiend_theme, fiend_name, fiend_hp,
                                   fiend_width, fiend_unfocused, fiend_overlap, fiend_hud, fiend_hud_fade];
}
