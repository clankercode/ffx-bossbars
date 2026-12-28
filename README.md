# Boss Bars (`xertrov.bossbars`)

**[Project page & screenshots](https://bossbars.ffx.xk.io/)** · **[Latest release](https://github.com/clankercode/ffx-bossbars/releases/latest)**

Boss Bars is a mod for **FINAL FANTASY X HD Remaster** (Steam) that gives every boss fight a proper boss HP bar and
puts small health plates over ordinary enemies. It runs on the [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit)
mod framework and only draws: it never changes the game, your saves or the game's files.

![Yojimbo boss HP bar live in-game: THE BLADE FOR HIRE — YOJIMBO with 32,899 / 33,000 HP and the Overdrive blade beneath](site/img/hero.webp)

*The standalone mod in-game on Yojimbo: title plate, tapered HP bar with numbers, and the Overdrive gauge underneath.*

![Fiend HP plates above ordinary enemies on the Mi'ihen Highroad: Raldo, White Element and Floating Eye](site/img/fiends-mihen.webp)

*Default Ink-blade health plates over ordinary enemies on the Mi'ihen Highroad.*

## What it shows

- **A boss bar** across the top of the screen: the boss's name and title, its HP (with numbers, if you like), a
  smooth drain with a lagging chip, and a frosted-glass track.
- **Phases and forms.** When a boss changes form the bar marks it, and the last form gets its own look.
- **The boss's Overdrive gauge** under the bar, where the boss has one. The game's own small gauge is hidden while
  the bar shows it, so it is not drawn twice.
- **Damage and kill floats.** The numbers are the game's own; an overkill finishes in its own style.
- **Helpers and co-bosses.** Small plates for a boss's helpers; fights with several bosses get a lead bar with a
  row under it, or equal bars side by side.
- **Health plates over ordinary enemies**, sized for crowds, out of the way of the battle menus.

## Install

1. Install Fahrenheit 1.1.0 for FFX ([download](https://github.com/fahrenheit-crew/fahrenheit/releases/tag/v1.1.0), [installation guide](https://github.com/fahrenheit-crew/fahrenheit/blob/main/docs/guides/guide-install.md)). It supports FINAL FANTASY X/X-2 HD Remaster on Steam, build 25501027; other builds are not supported. FFX only (not X-2).
2. Download `xertrov.bossbars.zip` from the [latest release](https://github.com/clankercode/ffx-bossbars/releases/latest).
   Start Fahrenheit's launcher (`fhstart`), choose **Mods > Install Mod** and pick the zip, then enable the mod in the list.
3. By hand instead: copy the zip's `xertrov.bossbars` folder into Fahrenheit's `mods/` folder and enable it in
   the launcher's list. If you start `fhstage0.exe` without the launcher, add `xertrov.bossbars` on its own line in
   `mods/loadorder` instead.
4. Start the game through Fahrenheit. Settings are on the F7 page under **Boss Bars**.

If you also run `ff33.control` (the ff33 project's control mod), it already draws these bars; Boss Bars notices and
stays off, so you never see two. While `ff33.control` is loaded, the settings on the **Boss Bars** page do nothing: change the bars on ff33.control's own OSD settings page instead.

## Settings

| Setting | What it does |
|---|---|
| Boss HP bar | The boss bar on or off. |
| Boss HP numbers | Current and maximum HP on the bar. |
| Boss helper gap | Space between the bar and a helper's plate. |
| Glass track / Tinted glass track | The empty part of the bar as frosted glass (or polished black), tinted or not. |
| Overkill float look | Four styles for an overkill's number. |
| Multi-boss bar | Lead + row, or peers. |
| Fiend HP bars | Plates over ordinary enemies on or off, and their gap, theme, width, names, HP, crowd threshold, visibility and how they avoid the HUD. |

## Fair play

The bars are for watching a fight. They show HP that the game does not show the player without Scan or Sensor, so
think of them as a viewer overlay. The mod gives nothing to any other program.

## For other mods

Other Fahrenheit mods (for example, a screenshot or photo-mode mod) can temporarily hide the boss bar, fiend plates
and native Overdrive suppression through `FhModuleHandle<BossBarsModule>`. Reference `xertrov.bossbars.dll`
compile-only (`<Private>false</Private>` and `<ExcludeAssets>runtime;native</ExcludeAssets>`) and list
`xertrov.bossbars` above your mod in `mods/loadorder` (below it in the launcher's list, which is written to that file
from the bottom up).

Keep every reference to `BossBarsModule` inside a `[MethodImpl(MethodImplOptions.NoInlining)]` helper called only
after checking by mod ID; otherwise the CLR throws `FileNotFoundException` at JIT time when `xertrov.bossbars.dll` is
not installed:

```csharp
using System.Linq;
using System.Runtime.CompilerServices;

// Outer method names no bossbars type, so your mod still runs when xertrov.bossbars is absent.
private long try_hide_boss_bars(double ms) {
    if (!FhApi.Mods.get_mods().Any(m => m.Manifest.Id == "xertrov.bossbars")) { return 0; }
    return hide_boss_bars(ms);
}

private void try_release_boss_bars(long token) {
    if (token == 0 || !FhApi.Mods.get_mods().Any(m => m.Manifest.Id == "xertrov.bossbars")) { return; }
    release_boss_bars(token);
}

[MethodImpl(MethodImplOptions.NoInlining)]
private long hide_boss_bars(double ms) =>
    new FhModuleHandle<Xertrov.BossBars.BossBarsModule>(this).try_get_module(out var bars)
        ? bars.hide(ms) : 0;   // fades out over 250 ms; auto-expires after ms (max 15 000 ms)

[MethodImpl(MethodImplOptions.NoInlining)]
private void release_boss_bars(long token) {
    if (new FhModuleHandle<Xertrov.BossBars.BossBarsModule>(this).try_get_module(out var bars)) {
        bars.release(token);   // fades back in over 250 ms
    }
}
```

- `hide(double ms)` returns a hold token and fades the bars out over 250 ms (`OsdAlpha.FADE_MS`). Wait the 250 ms fade
  plus 2 presented frames before capturing so the frame on screen is completely clear.
- Holds are clamped to `0..15 000` ms (`OsdAlpha.MAX_HOLD_MS`) and expire on their own, so no call can hide the bars
  permanently (indefinite hiding stays the `hpbars.enabled` setting). Overlapping holds stay hidden until every hold is
  released or expires.
- `release(long token)` ends that hold early and starts the 250 ms fade back in once no other hold is active. Both
  methods are thread-safe.
- While `ff33.control` is loaded, `xertrov.bossbars` stands down and this export does nothing (`ff33.control` draws the
  bars itself and has its own screenshot fade).

## Reporting a bug

Please open an issue: [clankercode/ffx-bossbars/issues](https://github.com/clankercode/ffx-bossbars/issues). Include your
Fahrenheit version, this mod's version, the other mods you have enabled, your system (Windows, or Linux with your Proton
version), what happened, and the log: Fahrenheit writes a new folder into its `logs` folder each time the game starts;
attach `Xertrov.BossBars.BossBarsModule.log` from the newest one.

After a crash, attach `core.log` from that folder too. Fahrenheit also saves a crash log and a crash dump in its `crash`
folder. Say that you have them, but do not attach them to a public issue: they may contain personal information.

## Build

```sh
dotnet build Xertrov.BossBars.slnx -c Release -warnaserror   # -> artifacts/deploy/rel/mods/xertrov.bossbars/
dotnet test tests/Xertrov.BossBars.Tests -c Release
scripts/package.sh 0.3.0                                      # -> artifacts/package/xertrov.bossbars.zip
```

## License

xertrov.bossbars is dual-licensed under the Unlicense or CC0-1.0, at your option (SPDX: `Unlicense OR CC0-1.0`). The full text of both is in `LICENSE`.

The bundled fonts are not covered by that: they are under the SIL Open Font License 1.1 (see `THIRD-PARTY-NOTICES.md`).
