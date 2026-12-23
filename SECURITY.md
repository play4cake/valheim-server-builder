# Security policy

## What this plugin touches

- It runs only on the server and only when a command file appears in `BepInEx/config/p4c-builder/inbox/`.
  Whoever can write to that folder can change the world, so keep it writable only by the server's user.
  The plugin opens no ports, does not use the network and adds no chat or console commands.
- `plan=` and `id=` accept only plain file names: letters, digits, `.`, `-` and `_`, no `..`.
  Numbers in commands and plans must be finite and within limits, otherwise the job stops before any change. Plans are read from `plans/`,
  journals go to `journal/`, results to `done/` and `out/`.
- `build` changes the live world: it deletes trees and rocks on the site, rewrites the terrain of the zones
  it touches and adds pieces. Make a backup of the world before every build. `undo` removes the pieces and
  restores the terrain records of the touched zones from the journal: cleared trees and rocks do not come back, and
  ground changes players made in those zones after the build are lost. `undo` only rewrites terrain records.
- `build` refuses to build over player pieces unless you give `force=1`, and refuses areas where the game
  forbids building.
- `signs` (and `probe`/`build` when several signs match) write sign texts into `done/*.result.txt` and the BepInEx log,
  cut to 100 characters, with control characters replaced, so a sign can't add fake lines. `probe` also lists piece names.

## Reporting a vulnerability

Please use GitHub's private reporting: **Security → Report a vulnerability** on this repository.
Do not open a public issue for security problems. You can expect a first answer within a week.

## Supported versions

Only the latest release.
