# Changelog

## [Unreleased]

- Text with a malformed variable marker is cut before it, as with the other markers, instead of being caught as an error.

## [0.3.0] - 2026-12-28

Needs Fahrenheit 1.1.0 and FINAL FANTASY X HD Remaster (Steam build 25501027). It does not run on Fahrenheit alpha12:
keep version 0.2.0 there.

- Built for Fahrenheit 1.1.0 (.NET 11).
- The overkill look, the multi-boss layout and the enemy plates' visibility, theme, overlap and HUD settings are lists to
  pick from now, instead of numbers and typed words.
- Shorter setting names and help texts that fit the new F7 menu.
- The download is now `xertrov.bossbars.zip`, laid out as Fahrenheit's distribution guide asks, so the mod manager's **Install Mod**
  takes it as it is.
- Fahrenheit 1.1.0 stores settings under new names, so values you changed under alpha12 are not
  read: set them again once.

## [0.2.0] - 2026-12-14

Needs Fahrenheit 1.0.0-alpha12 and FINAL FANTASY X HD Remaster (Steam build 25501027).

- Game-over edge by memory read (`g_BtlEndForced`, `g_AtelBattleEndStatus` bit 9, `g_BtlEndGameOver`): after a party
  wipe the boss bar fades out right at the game-over decision instead of waiting for the battle to close, while
  scripted losses (bit 9 set) do not count as a game over.
- Delta Attack joint threat attribution in standalone mode: reads the acting enemy's parsed command ID (`Chr+0xF5C`)
  when a hit lands in `MsSubHP` so Delta Attack damage splits across all living co-bosses (as ff33.control does).
  Not yet seen live in a Magus Sisters fight.
- Visible-area screen-edge measurement (`BarViewport`, shared with `ff33.control`): measures the backbuffer, the
  client rect and the on-screen part of the window, so bars and fiend plates stay inside the visible area when a
  window is partly off screen or the backbuffer differs from the window. Checked live at 1080p borderless; the
  off-screen case is covered by unit tests only.
- Public timed-hide export on `BossBarsModule` (`hide(ms)` returning a token, `release(token)`), reachable via
  `FhModuleHandle<BossBarsModule>`: fades out/in over 250 ms, clamped to 15 s (no indefinite hide), honoured by the
  boss bar, fiend plates and native Overdrive suppression.

## [0.1.0] - 2026-12-14

First release. Needs Fahrenheit 1.0.0-alpha12 and FINAL FANTASY X HD Remaster (Steam build 25501027).

- The boss HP bar from ff33: a title plate with the boss's name and epithet, phases and form changes, the boss's
  Overdrive gauge, damage and kill floats (the game's own numbers, overkill styled), helper plates and co-boss
  layouts (lead + row, or peers), a frosted-glass track.
- Health plates over ordinary enemies: four themes (ink, tile, numbers, bare), compact mode for crowds, visibility
  (always, after a hit or target, targeted only), plates that move or fade out of the way of the battle HUD.
- The game's own enemy Overdrive gauge is hidden where the boss bar draws one.
- Settings on Fahrenheit's F7 page (ids `hpbars.*`, the same ids ff33 uses).
- Stands down when `ff33.control` is loaded (that mod draws the same bars itself): no second bar, no second hook.
- No game-over edge (Fahrenheit alpha12 has none): after a wipe the bar ends when the battle closes, or at the load or
  title that follows.
- With ff33.control loaded, the Boss bars settings page says in its title that it does nothing there.
- Promo website published under `site/` via GitHub Pages.
- Licence: `Unlicense OR CC0-1.0` (dual, your choice); bundled fonts under SIL OFL 1.1.
