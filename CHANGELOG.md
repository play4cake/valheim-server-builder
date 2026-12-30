# Changelog

## Unreleased

- README: banner, local badges, a diagram of the command flow, a terminal example and drawings of the example fortress
  (`docs/`, rendered by `tools/render-images.sh`).
- README: the English and Russian parts have the same content, no comments inside code blocks.

## 0.1.1 — 2026-12-24

First public version. It is the plugin that has been running as 0.1.0 on a live LinuxGSM dedicated server
(Valheim 1.0.32, BepInEx 5.4.2360) since 2026-12-21, with English comments and messages and these checks added:

- Numbers in commands and plans must be finite and within limits (`halfx`/`halfz` 1–200, `margin` 1–32,
  `yoffset` ±100, `rate` 1–500, plan coordinates ±500 m); before, `rate` above 500 was clamped and NaN or huge values
  could hang the server or place pieces at NaN.
- `plan=` and `id=` accept only letters, digits, `.`, `-`, `_` (no drive names or streams on Windows).
- Sign texts in results and logs: control characters replaced, cut to 100 characters.
- `undo` rewrites only terrain records named in the journal (`skipped_not_terrain=` for anything else).
- An unknown `paint=` is an error instead of silently meaning `dirt`; `creator=id` is reported as `id`.

What it does:

- Command files in `BepInEx/config/p4c-builder/inbox/`: `signs`, `probe`, `dump`, `build`, `undo`; stop with `inbox/cancel`.
- `build` works on world records (ZDO) directly, so it needs no player near the site: clears trees and rocks,
  levels the ground with a smooth slope (within the game's ±8 m), paints it, places pieces bottom to top at `rate`
  per second, tags them `p4c_build=<id>` and keeps a journal.
- `undo` removes the tagged pieces and restores the terrain records of the touched zones from the journal.
- `examples/fortress.tsv` — a 1941-piece fortress plan; `examples/commands/` — one file per operation;
  `docs/prefab-pivots.tsv` — where the game puts the pivot of common pieces.
- `build.sh` — build in a .NET SDK container against the DLLs of your own server; fixed dates in the zip.
