// The bars' settings (F7), one set of ids for both hosts: xertrov.bossbars lists them on its own page
// (BossBarsModule.Settings), ff33.control lists the same objects among its OSD settings (McpOsd.cs OsdSettings), so a
// player's saved values mean the same in either. Names and descriptions: lang/<module>/en-US.json, keys
// settings.{id}.name and .desc, and settings.{id}.values.{member}.name for a choice (Fahrenheit 1.1.0).

namespace Xertrov.BossBars;

public sealed class BarSettings {
    // the boss HP bar
    public readonly FhSettingToggle hp_bars = new("hpbars.enabled", true);
    public readonly FhSettingToggle hp_numbers = new("hpbars.hp_numbers", true);
    public readonly FhSettingNumber helper_gap = new("hpbars.helper_gap", HpBarLayout.HELPER_GAP_DEFAULT,
        HpBarLayout.HELPER_GAP_MIN, HpBarLayout.HELPER_GAP_MAX, 1, integers_only: true);
    // the empty track as frosted glass (off: polished black), optionally tinted with the form's colour; env
    // FF33_HPBAR_TRACK=glass|black and FF33_HPBAR_TRACK_TINT=1|0 win when set
    public readonly FhSettingToggle track_glass = new("hpbars.track_glass", true);
    public readonly FhSettingToggle track_tint = new("hpbars.track_tint", false);
    // the overkill float's look (OverkillLook; Crimson Radiance is the default);
    // env FF33_HPBAR_OVERKILL=A|B|C|D wins when set
    public readonly FhSettingEnumChoice<OverkillLook> overkill_style = new("hpbars.overkill_style", OverkillLook.CrimsonRadiance);
    // a co-boss fight's bar ("Lead + row" is the default)
    public readonly FhSettingEnumChoice<HpMultiStyle> multiboss_layout = new("hpbars.multiboss_layout", HpMultiStyle.LeadRow);

    // the health plates over ordinary fiends
    public readonly FhSettingToggle fiends = new("hpbars.fiends", true);
    public readonly FhSettingNumber fiend_gap = new("hpbars.fiends.gap", FiendBars.GAP_DEFAULT, 0, FiendBars.GAP_MAX, 1, integers_only: true);
    public readonly FhSettingNumber fiend_compact = new("hpbars.fiends.compact_above", FiendBars.COMPACT_DEFAULT, 0, FiendBars.SLOT_COUNT, 1, integers_only: true);
    public readonly FhSettingEnumChoice<FiendVisibility> fiend_visibility = new("hpbars.fiends.visibility", FiendVisibility.Always);
    public readonly FhSettingEnumChoice<FiendTheme> fiend_theme = new("hpbars.fiends.theme", FiendTheme.Ink);
    public readonly FhSettingToggle fiend_name = new("hpbars.fiends.show_name", true);
    public readonly FhSettingToggle fiend_hp = new("hpbars.fiends.show_hp", true);
    public readonly FhSettingNumber fiend_width = new("hpbars.fiends.width", 200, 96, 320, 1, integers_only: true);
    public readonly FhSettingToggle fiend_unfocused = new("hpbars.fiends.compact_unfocused", false);
    public readonly FhSettingEnumChoice<FiendOverlap> fiend_overlap = new("hpbars.fiends.overlap", FiendOverlap.Stack);
    public readonly FhSettingEnumChoice<FiendHud> fiend_hud = new("hpbars.fiends.hud", FiendHud.MoveUp);
    public readonly FhSettingNumber fiend_hud_fade = new("hpbars.fiends.hud_fade", 40, 0, 100, 1, integers_only: true);

    /// <summary>The boss bar's settings in display order.</summary>
    public FhSetting[] boss() => [hp_bars, hp_numbers, helper_gap, track_glass, track_tint, overkill_style, multiboss_layout];

    /// <summary>The fiend plates' settings in display order.</summary>
    public FhSetting[] fiend() => [fiends, fiend_gap, fiend_compact, fiend_visibility, fiend_theme, fiend_name, fiend_hp,
                                   fiend_width, fiend_unfocused, fiend_overlap, fiend_hud, fiend_hud_fade];
}
