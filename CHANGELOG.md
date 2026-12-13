# Changelog

## [0.1.0] - unreleased

First release. Needs Fahrenheit 1.0.0-alpha12 and FINAL FANTASY X HD Remaster (Steam build 25501027).

- The boss HP bar from ff33: a title plate with the boss's name and epithet, phases and form changes, the boss's
  Overdrive gauge, damage and kill floats (the game's own numbers, overkill styled), helper plates and co-boss
  layouts (lead + row, or peers), a frosted-glass track.
- Health plates over ordinary enemies: four themes (ink, tile, numbers, bare), compact mode for crowds, visibility
  (always, after a hit or target, targeted only), plates that move or fade out of the way of the battle HUD.
- The game's own enemy Overdrive gauge is hidden where the boss bar draws one.
- Settings on Fahrenheit's F7 page (ids `hpbars.*`, the same ids ff33 uses).
- Stands down when `ff33.control` is loaded (that mod draws the same bars itself): no second bar, no second hook.
- Licence: `Unlicense OR CC0-1.0` (dual, your choice); bundled fonts under SIL OFL 1.1.
