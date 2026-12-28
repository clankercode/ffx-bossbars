# xertrov.bossbars

A standalone Fahrenheit mod for FINAL FANTASY X HD Remaster (Steam build 25501027, Fahrenheit 1.1.0): the boss HP
bar and the health plates over ordinary enemies, split out of ff33 (`/data/projects/ff33`, which links this repo as
`mod/bossbars`). Display only.

`README.md` is for players. The split's design is ff33's `notes/bossbars/design.md` (lane worktree
`/data/ff33-wt/bossbars`).

## One source, two hosts

- `src/Xertrov.BossBars/Shared/` is the bars' code. It is compiled into this mod AND into ff33.control
  (`mod/control/ff33.control.csproj` includes `../bossbars/src/Xertrov.BossBars/Shared/**/*.cs`). Change it here;
  ff33 picks it up on its next build. Both test projects compile only `Shared/**/*.Pure.cs`.
- `Shared/*.Pure.cs`: pure rules (no Fahrenheit, game or Win32 type), tested on Linux.
- `Shared/Game/`: the game-side half. `BarFeed*` (game thread: the actor reads, battle edges, damage, native-OD
  hooks), `BarRenderer*` (render thread: drawing), `BarGame` (addresses and reads), `BarHost.cs` (the seam).
- The seam is `IBarRenderHost`, `IBarFeedHost` and `IBarSfx` in `Shared/Game/BarHost.cs`. Shared code never names an
  ff33 type; ff33's extras (boss music cues, screenshot alpha, measured viewport, event-ring drains) come in through
  those interfaces. A source-scan test enforces it.
- `BossBarsModule.cs` is this mod's own host. It stands down in `init`, before any hook or subscription, when
  `ff33.control` is loaded, so two bars never draw. A source-scan test pins the order.

## Rules

- The mod ID `xertrov.bossbars`, the module type `Xertrov.BossBars.BossBarsModule` and the `hpbars.*` setting ids
  are permanent (saved settings, the lang folder and ff33's F7 page depend on them).
- Display only: no game memory writes, no game function calls, no readout or output to other programs. Hooks chain
  and run the original first.
- No reflection into Fahrenheit's internals in this mod (the ffx-mod skill's rule). ff33's host may keep its own.
- No achievement block is needed (the mod plays nothing), and none is added.
- Ship code only: no game files, extracted data or game text. Fonts are OFL (see `THIRD-PARTY-NOTICES.md`).
- `LICENSE` is `Unlicense OR CC0-1.0` (Max's choice, 2026-12-13), with both full texts. Anything shipped under another licence goes in `THIRD-PARTY-NOTICES.md`.
- Published at github.com/clankercode/ffx-bossbars: push `main` after each merge; tag a release only when Max asks. Commits by Max Kaye <m@xk.io>, no AI attribution.
- Live tests run on scratch `tmc` instances only (never instance 21); see ff33's `AGENTS.md`.

## Build and test

```sh
dotnet build Xertrov.BossBars.slnx -c Release -warnaserror   # mod -> artifacts/deploy/rel/mods/xertrov.bossbars/
dotnet test tests/Xertrov.BossBars.Tests -c Release
```

On this machine run both through `/data/ff33-wt/scripts/dotnet4` (4 cores, nice). After a change to `Shared/`, also
build ff33.control (`mod/control` in ff33) and run its tests: it compiles the same files.
