<p align="center"><img src="docs/banner.png" alt="valheim-server-builder" width="100%"></p>

<p align="center"><a href="#english">🇬🇧 English</a> · <a href="#russian">🇷🇺 Русский</a></p>

<p align="center">
  <a href="https://github.com/play4cake/valheim-server-builder/releases"><img src="https://img.shields.io/github/v/release/play4cake/valheim-server-builder?style=flat-square&amp;color=7cc4ff&amp;labelColor=231b4a" alt="Release"></a>
  <a href="https://github.com/play4cake/valheim-server-builder/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/play4cake/valheim-server-builder/ci.yml?branch=main&amp;label=CI&amp;style=flat-square&amp;labelColor=231b4a" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/play4cake/valheim-server-builder?style=flat-square&amp;color=a99be0&amp;labelColor=231b4a" alt="License: MIT"></a>
  <img src="docs/badges/valheim-server.svg" alt="Valheim server plugin">
  <img src="docs/badges/bepinex.svg" alt="BepInEx 5">
  <img src="docs/badges/dotnet.svg" alt="C#, .NET Framework 4.7.2">
  <img src="docs/badges/undo.svg" alt="Every build can be undone from its journal">
  <img src="docs/badges/languages.svg" alt="English and Russian">
</p>

<a id="contents"></a>

## 📖 Contents · Содержание

| 🇬🇧 English | 🇷🇺 Русский |
| --- | --- |
| [🏰 valheim-server-builder](#english) | [🏰 valheim-server-builder](#russian) |
| [✨ What it does](#en-what) | [✨ Что умеет](#ru-what) |
| [📦 What you need](#en-need) | [📦 Что нужно](#ru-need) |
| [🔨 Build and install](#en-build) | [🔨 Сборка и установка](#ru-build) |
| [🚀 Your first build](#en-first) | [🚀 Первая постройка](#ru-first) |
| [📋 Commands](#en-commands) | [📋 Команды](#ru-commands) |
| [📐 Plan format](#en-plan) | [📐 Формат плана](#ru-plan) |
| [⚠️ Limits](#en-limits) | [⚠️ Ограничения](#ru-limits) |
| [🔒 Safety](#en-safety) | [🔒 Безопасность](#ru-safety) |
| [📄 License](#en-license) | [📄 Лицензия](#ru-license) |

<a id="english"></a>

# 🏰 valheim-server-builder

**P4C Builder** is a server-side [BepInEx](https://github.com/BepInEx/BepInEx) plugin for a Valheim dedicated server.
It places a prepared building, which can have thousands of pieces, into the **running** world. It clears the site,
levels and paints the ground, and keeps a journal, so the whole build can be undone. Players don't need the plugin.

It was written for one fortress on our own server. It works, but it is a small tool for server admins, not a
polished mod. Read [Limits](#en-limits) before you use it.

<p align="center"><img src="docs/fortress-iso.png" alt="Isometric drawing of the example fortress: walls with six towers, a hall, a forge, a kitchen, a windmill and a barn" width="100%"><br><sub>The example fortress, drawn from <a href="examples/fortress.tsv">examples/fortress.tsv</a> with simplified blocks. This is not a game screenshot: in the game about 116 stone pieces at the top fell down, see <a href="#en-limits">Limits</a>.</sub></p>

<a id="en-what"></a>

## ✨ What it does

- **Builds with nobody near the site.** It writes world records (ZDO) directly instead of loading zones, so it also
  works with mods like Dedicated Simulation, which keep zones loaded only around players.
- **Levels the ground** of the site to the height of a sign, with a smooth slope around it. It stays within the
  game's own ±8 m limit and paints the yard with dirt, paving or cultivated soil.
- **Clears trees, rocks and pickables** on the site and writes each one into the journal.
- **Places pieces from the bottom up**, a few per second (`rate`). Each piece gets the tag `p4c_build=<id>`. The player
  who placed the sign becomes the owner of the pieces, as if they had built them with a hammer.
- **Undo**: removes every tagged piece and puts back the terrain data the build changed (see [Limits](#en-limits)).
- **Survey and dump**: `probe` shows the ground height, water and existing pieces on a site without changing it.
  `dump` writes the colliders and snap points of any prefab, taken from the game itself.
- **Safety checks before any change**: it refuses areas where building is forbidden, player buildings (unless you
  give `force=1`), earlier builds that weren't undone, and terrain in an old format.
- Does nothing until a command file appears. It doesn't patch the game, opens no ports and adds no chat commands.

<p align="center"><img src="docs/site-levelling.png" alt="Cut through a site: the yard is levelled to the height of the sign, a smooth slope around it, a hill higher than 8 m leaves a bump" width="100%"><br><sub>How the ground is levelled. The hills are made up, the curves follow the formula in the code.</sub></p>

<a id="en-need"></a>

## 📦 What you need

- A Valheim dedicated server with **BepInEx 5** (BepInExPack_Valheim). It has been tested on Valheim 1.0.32 with
  BepInEx 5.4.2360, on Linux (LinuxGSM).
- To build: podman or docker, and Python 3. The build runs in the `mcr.microsoft.com/dotnet/sdk:8.0` container.
- The DLLs of **your own** server to build against. They belong to the game and to BepInEx, so they are not in
  this repository.

<a id="en-build"></a>

## 🔨 Build and install

**Ready zip.** Every [release](https://github.com/play4cake/valheim-server-builder/releases/latest) has
`play4cake-P4CBuilder-<version>.zip` and its `.sha256`. Check it with `sha256sum -c play4cake-P4CBuilder-*.zip.sha256`
and go to the install step below. The build is reproducible, so building it yourself gives the same zip.

**Build it yourself.** Run this in your server folder, it copies the DLLs:

```bash
mkdir -p ~/vsb-build/ref
cp valheim_server_Data/Managed/{assembly_valheim,assembly_utils,UnityEngine,UnityEngine.CoreModule,UnityEngine.PhysicsModule}.dll ~/vsb-build/ref/
cp BepInEx/core/{BepInEx,0Harmony}.dll ~/vsb-build/ref/
```

Then build with podman, in the folder of this repository:

```bash
bash build.sh ~/vsb-build
```

Or with docker:

```bash
CONTAINER_ENGINE=docker bash build.sh ~/vsb-build
```

Use a separate folder: `build.sh` refuses a folder with other files in it. The result is
`~/vsb-build/dist/play4cake-P4CBuilder-0.1.1.zip`, laid out like a Thunderstore package
(`manifest.json` + `plugins/P4CBuilder.dll`).

**Install.** Stop the server, unpack the zip into
`BepInEx/plugins/play4cake-P4CBuilder/` (`unzip play4cake-P4CBuilder-*.zip -d BepInEx/plugins/play4cake-P4CBuilder`;
the DLL ends up in its `plugins/` subfolder, BepInEx finds it there) and start it again. You should see this line in `BepInEx/LogOutput.log`:

```
P4C-BUILD start version=0.1.1 dir=.../BepInEx/config/p4c-builder
```

The plugin creates `inbox/`, `done/`, `journal/`, `plans/` and `out/` inside that folder.

<a id="en-first"></a>

## 🚀 Your first build

1. **Back up the world.** Do it every time before a build.
2. In the game, place a **sign** where the centre of the yard should be, and write a unique text on it, for
   example `fort here`. The height of the sign is the height of the yard. The plan is turned by the sign's rotation
   plus `turn` (180 by default).
3. Copy a plan into `plans/`, for example [`examples/fortress.tsv`](examples/fortress.tsv).
4. Survey the site: copy [`examples/commands/02-probe.cmd`](examples/commands/02-probe.cmd) into `inbox/`. Within two
   seconds the plugin moves it to `done/` and writes `done/02-probe.result.txt`:
   ```
   origin=173,37,553 yaw=270 sign_yaw=90 sign_creator_set=1 from=sign
   ground_vs_level min=-5.871 max=7.292 mean=-0.109 (minus = pit/water, plus = hump)
   under_water vertices=0 max_depth=0
   beyond_8m inside=0 ramp=0 (...)
   player_pieces=0
   to_clear=414 Beech_small2=106 Beech_small1=96 Beech1=57 Rock_4=38 ...
   ```
   `beyond_8m` should be 0, there should be no water, and `player_pieces` should be 0.
5. Build: copy [`examples/commands/04-build.cmd`](examples/commands/04-build.cmd) into `inbox/`. The fortress, 1941
   pieces at `rate=40` as in the example, took about a minute:
   ```
   cleared=435 Beech_small2=111 ...
   terrain zones=6 leveled=9312 clamped_8m=0 painted=6624(dirt)
   progress placed=200 of 1941
   ...
   placed=1941 creator=sign
   done id=fort1 journal=journal/fort1.txt
   ```
6. Walk around the building in the game. Support is computed by the game of the player who comes near, so pieces
   that have nothing to stand on fall down at that moment (see [Limits](#en-limits)).
7. If you don't like it, copy [`examples/commands/05-undo.cmd`](examples/commands/05-undo.cmd) into `inbox/`.

To stop a running job, create an empty file `inbox/cancel`.

<p align="center"><img src="docs/terminal-build.svg" alt="Animated terminal: a survey of the site, the build of 1941 pieces and the undo, each started by copying a command file" width="90%"><br><sub>Survey, build and undo through command files. Example data. A still frame: <a href="docs/terminal-build.png">terminal-build.png</a>.</sub></p>

<a id="en-commands"></a>

## 📋 Commands

<p align="center"><img src="docs/how-it-works.png" alt="Diagram: a command file goes through inbox and done, op=build checks the site, writes the journal and changes the world records, players get them from the server; below are signs, probe, dump and undo" width="100%"></p>

A command is a text file `inbox/<name>.cmd` with `key=value` lines. A line starting with `#` is a comment. Files are
taken one at a time, in name order. The result goes to `done/<name>.result.txt` and to the BepInEx log, in lines
starting with `P4C-BUILD`.

- Write a command under another name first and then rename it to `.cmd`, so the plugin never reads a half-written file.
- Switches take `1` or `0`.
- Numbers out of range stop the job before it changes anything: `halfx`/`halfz` 1–200, `margin` 1–32, `yoffset` ±100,
  `rate` 1–500, plan coordinates within ±500 m.

| `op=` | Keys | What it does |
| --- | --- | --- |
| `signs` | — | Lists every sign: position, rotation, text. |
| `probe` | `sign=` or `at=`, `halfx=45 halfz=35 margin=8` | Surveys the site: ground against the yard level, water, the 8 m limit, what stands there. Heights per vertex go to `out/<name>.heights.tsv`. Changes nothing. |
| `dump` | `plan=` and/or `prefabs=a,b` | Writes the colliders and snap points of the prefabs to `out/<name>.dump.tsv`. |
| `build` | `id= plan=`, `sign=` or `at=` | Runs the checks, writes the journal, clears the site, levels and paints the ground, then places the pieces. |
| `undo` | `id=` | Removes the pieces tagged with `id`, restores the terrain from the journal and renames the journal to `<id>.undone-<time>.txt`. |

Keys of `build`:

| Key | Default | Meaning |
| --- | --- | --- |
| `id` | — | Name of the build: the tag on the pieces and the name of the journal. |
| `plan` | — | File name in `plans/` (no folders). |
| `sign` | — | Part of the text of the sign that marks the yard centre. Exactly one sign must match. |
| `at` | — | Instead of a sign: `x,y,z,yaw` in world coordinates. |
| `turn` | `180` | Added to the sign's rotation. |
| `yoffset` | `0` | Added to the yard height. |
| `halfx`, `halfz` | `45`, `35` | Half-size of the yard in metres, along the plan's x and z. |
| `margin` | `8` | Width of the smooth slope around the yard. |
| `level` | `1` | `0` leaves the ground as it is. |
| `paint` | `dirt` | `dirt`, `paved`, `cultivate` or `none`. |
| `clear` | `1` | `0` keeps trees and rocks. |
| `rate` | `20` | Pieces per second, from 1 to 500. |
| `creator` | `sign` | Owner of the pieces: the owner of the sign, `none`, or a player ID. |
| `removesign` | `1` | Removes the sign after the build. |
| `force` | `0` | `1` builds even if player pieces stand on the site. |

<a id="en-plan"></a>

## 📐 Plan format

One piece per line, separated by tabs or spaces. A line starting with `#` is a comment. The columns are the prefab name, `x`,
`y`, `z` and `rot`:

```
stone_wall_4x2   -32   1   26    0
wood_floor        -6   4.25 -2   90
```

- `x` points east, `z` north and `y` up, in metres from the yard centre. This is before the plan is turned by the
  sign.
- `rot` is the rotation around the vertical axis, in degrees.
- `x y z` is the game's **pivot** of the piece. It isn't always the bottom: walls have it in the centre, floors on the
  walking surface. [`docs/prefab-pivots.tsv`](docs/prefab-pivots.tsv) lists the offsets for common pieces, measured
  with `op=dump`.
- Every prefab name must exist in the game. Otherwise the build stops before it changes anything.

<p align="center"><img src="docs/fortress-plan.png" alt="Top view of the example fortress in plan coordinates with the sign in the centre, the yard, the slope and twelve numbered places" width="100%"><br><sub>The example plan from above, with the yard and the slope of <a href="examples/commands/04-build.cmd">04-build.cmd</a>.</sub></p>

<a id="en-limits"></a>

## ⚠️ Limits

- **Structural support is not checked on the server.** The game computes it on the client of the player who comes
  near. A piece with nothing under it falls down then. In the example fortress about 116 stone pieces at the top fell
  down. Test a new plan on a copy of the world first.
- **Stone and roofs need the right support.** Stone stands only on what is under it, or between two supports on both
  sides, and never on wood. A wooden roof must touch its beams (tolerance about 0.15 m).
- Cleared trees and rocks don't come back on `undo`.
- `undo` writes back the whole terrain record of each 64×64 m zone the build touched. Ground changes players made
  in those zones after the build, even outside the yard, are lost. If two builds touched the same zone, undo them in
  reverse order.
- The ground can't be moved more than 8 m from its original height. This is the game's own limit.
  `probe` shows how much of the site is beyond it.
- In our tests, mods that put signs on containers (ServersideQoL) also signed the chests of a build. Those signs have no
  build tag, but they disappear together with their chests on `undo`.
- The plugin relies on Valheim internals (`ZDOMan.m_objectsByID`, the TerrainComp v2 format). A game update can break
  it. The start line in the log says `MISSING` if the field is gone.

<a id="en-safety"></a>

## 🔒 Safety

The plugin takes no commands from players or from the network (it only reads sign texts). Whoever can write files into
`BepInEx/config/p4c-builder/inbox/` can change the world, so keep that folder writable only by the server user.
[SECURITY.md](SECURITY.md) has the details.

<a id="en-license"></a>

## 📄 License

[MIT](LICENSE). Valheim belongs to Iron Gate AB; this project is not affiliated with it.

<p align="right"><a href="#contents">⬆ Contents</a></p>

---

<a id="russian"></a>

# 🏰 valheim-server-builder

**P4C Builder** — серверный плагин [BepInEx](https://github.com/BepInEx/BepInEx) для выделенного сервера Valheim.
Он ставит готовую постройку прямо в **работающий** мир, хоть на тысячи деталей. Плагин расчищает площадку,
выравнивает и красит землю и ведёт журнал, так что любую постройку можно убрать целиком. Игрокам плагин не нужен.

Плагин написан ради одной крепости на нашем сервере. Он работает, но это небольшой инструмент для админа сервера,
а не готовый мод. Перед использованием прочитайте [ограничения](#ru-limits).

<p align="center"><img src="docs/fortress-iso.png" alt="Изометрический рисунок крепости из примера: стены с шестью башнями, зал, кузница, кухня, мельница и сарай" width="100%"><br><sub>Крепость из примера, нарисована по <a href="examples/fortress.tsv">examples/fortress.tsv</a> упрощёнными блоками. Это не скриншот игры: в игре около 116 каменных деталей наверху обвалилось, см. <a href="#ru-limits">ограничения</a>.</sub></p>

<a id="ru-what"></a>

## ✨ Что умеет

- **Строит, даже когда рядом никого нет.** Плагин пишет записи мира (ZDO) напрямую и не загружает зоны. Поэтому он
  работает и с модами вроде Dedicated Simulation, которые держат зоны только вокруг игроков.
- **Выравнивает землю** площадки по высоте таблички и делает вокруг плавный скат. Он не выходит за игровой предел
  ±8 м и красит двор: земля, мостовая или пашня.
- **Убирает деревья, камни и подбираемые предметы** с площадки и записывает каждый в журнал.
- **Ставит детали снизу вверх**, по нескольку в секунду (`rate`). На каждой детали стоит метка `p4c_build=<id>`.
  Владельцем деталей становится тот, кто поставил табличку, как будто он строил молотом.
- **Откат**: убирает все детали с меткой и возвращает данные рельефа, которые изменила стройка (см. [ограничения](#ru-limits)).
- **Разведка и замеры**: `probe` показывает высоту земли, воду и постройки на площадке и ничего не меняет. `dump`
  выписывает коллайдеры и точки привязки любого префаба прямо из игры.
- **Проверки до любых изменений**: плагин откажется строить там, где игра запрещает строить, поверх построек
  игроков (если не указать `force=1`), поверх прошлой стройки без отката и на земле старого формата.
- Пока нет файла-команды, плагин ничего не делает. Он не патчит игру, не открывает порты и не добавляет команд в чат.

<p align="center"><img src="docs/site-levelling.png" alt="Разрез площадки: двор выровнен по высоте таблички, вокруг плавный скат, от холма выше 8 м остаётся бугор" width="100%"><br><sub>Как выравнивается земля. Холмы вымышленные, кривые посчитаны по формуле из кода.</sub></p>

<a id="ru-need"></a>

## 📦 Что нужно

- Выделенный сервер Valheim с **BepInEx 5** (BepInExPack_Valheim). Проверено на Valheim 1.0.32 и BepInEx 5.4.2360,
  Linux (LinuxGSM).
- Для сборки: podman или docker и Python 3. Сборка идёт в контейнере `mcr.microsoft.com/dotnet/sdk:8.0`.
- DLL **вашего** сервера, чтобы было с чем собирать. Это файлы игры и BepInEx, в репозитории их нет.

<a id="ru-build"></a>

## 🔨 Сборка и установка

**Готовый zip.** В каждом [релизе](https://github.com/play4cake/valheim-server-builder/releases/latest) лежат
`play4cake-P4CBuilder-<версия>.zip` и его `.sha256`. Проверьте его командой
`sha256sum -c play4cake-P4CBuilder-*.zip.sha256` и переходите к установке ниже. Сборка воспроизводимая: собрав сами,
вы получите тот же zip.

**Собрать самому.** Выполните в папке сервера, так скопируются DLL:

```bash
mkdir -p ~/vsb-build/ref
cp valheim_server_Data/Managed/{assembly_valheim,assembly_utils,UnityEngine,UnityEngine.CoreModule,UnityEngine.PhysicsModule}.dll ~/vsb-build/ref/
cp BepInEx/core/{BepInEx,0Harmony}.dll ~/vsb-build/ref/
```

Потом соберите через podman, в папке этого репозитория:

```bash
bash build.sh ~/vsb-build
```

Или через docker:

```bash
CONTAINER_ENGINE=docker bash build.sh ~/vsb-build
```

Папка должна быть отдельной: в папку с другими файлами `build.sh` собирать откажется. Получится
`~/vsb-build/dist/play4cake-P4CBuilder-0.1.1.zip` с раскладкой как у пакета Thunderstore
(`manifest.json` + `plugins/P4CBuilder.dll`).

**Установка.** Остановите сервер, распакуйте архив в
`BepInEx/plugins/play4cake-P4CBuilder/` (`unzip play4cake-P4CBuilder-*.zip -d BepInEx/plugins/play4cake-P4CBuilder`;
DLL окажется в подпапке `plugins/`, BepInEx найдёт её и там) и запустите снова. В `BepInEx/LogOutput.log` появится строка:

```
P4C-BUILD start version=0.1.1 dir=.../BepInEx/config/p4c-builder
```

Внутри этой папки плагин создаст `inbox/`, `done/`, `journal/`, `plans/` и `out/`.

<a id="ru-first"></a>

## 🚀 Первая постройка

1. **Сделайте бэкап мира.** Перед каждой стройкой.
2. В игре поставьте **табличку** туда, где будет центр двора, и напишите на ней уникальный текст, например
   `fort here`. Высота таблички станет высотой двора. План поворачивается на угол таблички плюс `turn`
   (по умолчанию 180).
3. Положите план в `plans/`, например [`examples/fortress.tsv`](examples/fortress.tsv).
4. Разведка: скопируйте [`examples/commands/02-probe.cmd`](examples/commands/02-probe.cmd) в `inbox/`. Не позже чем
   через две секунды плагин перенесёт файл в `done/` и запишет `done/02-probe.result.txt`:
   ```
   origin=173,37,553 yaw=270 sign_yaw=90 sign_creator_set=1 from=sign
   ground_vs_level min=-5.871 max=7.292 mean=-0.109 (minus = pit/water, plus = hump)
   under_water vertices=0 max_depth=0
   beyond_8m inside=0 ramp=0 (...)
   player_pieces=0
   to_clear=414 Beech_small2=106 Beech_small1=96 Beech1=57 Rock_4=38 ...
   ```
   `beyond_8m` должно быть 0, воды быть не должно, `player_pieces` должно быть 0.
5. Стройка: скопируйте [`examples/commands/04-build.cmd`](examples/commands/04-build.cmd) в `inbox/`. Крепость на
   1941 деталь при `rate=40`, как в примере, встала примерно за минуту:
   ```
   cleared=435 Beech_small2=111 ...
   terrain zones=6 leveled=9312 clamped_8m=0 painted=6624(dirt)
   progress placed=200 of 1941
   ...
   placed=1941 creator=sign
   done id=fort1 journal=journal/fort1.txt
   ```
6. Обойдите постройку в игре. Опору считает игра подошедшего игрока, поэтому детали, которым не на чем стоять,
   упадут в этот момент (см. [ограничения](#ru-limits)).
7. Если не понравилось, скопируйте [`examples/commands/05-undo.cmd`](examples/commands/05-undo.cmd) в `inbox/`.

Остановить текущую работу: создайте пустой файл `inbox/cancel`.

<p align="center"><img src="docs/terminal-build.svg" alt="Анимированный терминал: разведка площадки, стройка на 1941 деталь и откат, каждая команда запускается копированием файла" width="90%"><br><sub>Разведка, стройка и откат через файлы-команды. Данные для примера. Статичный кадр: <a href="docs/terminal-build.png">terminal-build.png</a>.</sub></p>

<a id="ru-commands"></a>

## 📋 Команды

<p align="center"><img src="docs/how-it-works.png" alt="Схема: файл-команда проходит inbox и done, op=build проверяет площадку, ведёт журнал и меняет записи мира, игроки получают их от сервера; ниже signs, probe, dump и undo" width="100%"></p>

Команда — это текстовый файл `inbox/<имя>.cmd` со строками `ключ=значение`. Строка с `#` в начале считается
комментарием. Файлы берутся по одному, по порядку имён. Ответ пишется в `done/<имя>.result.txt` и в лог BepInEx,
в строки с `P4C-BUILD`.

- Команду сначала запишите под другим именем, а потом переименуйте в `.cmd`, чтобы плагин не прочитал недописанный файл.
- Переключатели принимают `1` или `0`.
- Числа вне пределов останавливают работу до любых изменений: `halfx`/`halfz` 1–200, `margin` 1–32, `yoffset` ±100,
  `rate` 1–500, координаты плана в пределах ±500 м.

| `op=` | Ключи | Что делает |
| --- | --- | --- |
| `signs` | — | Список всех табличек: место, поворот, текст. |
| `probe` | `sign=` или `at=`, `halfx=45 halfz=35 margin=8` | Разведка площадки: земля относительно уровня двора, вода, предел 8 м, что стоит на месте. Высоты по вершинам пишутся в `out/<имя>.heights.tsv`. Ничего не меняет. |
| `dump` | `plan=` и/или `prefabs=a,b` | Пишет коллайдеры и точки привязки префабов в `out/<имя>.dump.tsv`. |
| `build` | `id= plan=`, `sign=` или `at=` | Делает проверки, пишет журнал, расчищает площадку, выравнивает и красит землю, потом ставит детали. |
| `undo` | `id=` | Убирает детали с меткой `id`, возвращает землю по журналу и переименовывает журнал в `<id>.undone-<время>.txt`. |

Ключи `build`:

| Ключ | По умолчанию | Смысл |
| --- | --- | --- |
| `id` | — | Имя стройки: метка на деталях и имя журнала. |
| `plan` | — | Имя файла в `plans/` (без папок). |
| `sign` | — | Часть текста таблички в центре двора. Подойти должна ровно одна табличка. |
| `at` | — | Вместо таблички: `x,y,z,yaw` в координатах мира. |
| `turn` | `180` | Добавка к повороту таблички. |
| `yoffset` | `0` | Добавка к высоте двора. |
| `halfx`, `halfz` | `45`, `35` | Половина размера двора в метрах по осям плана x и z. |
| `margin` | `8` | Ширина плавного ската вокруг двора. |
| `level` | `1` | `0` не трогает землю. |
| `paint` | `dirt` | `dirt`, `paved`, `cultivate` или `none`. |
| `clear` | `1` | `0` оставляет деревья и камни. |
| `rate` | `20` | Деталей в секунду, от 1 до 500. |
| `creator` | `sign` | Владелец деталей: владелец таблички, `none` или ID игрока. |
| `removesign` | `1` | Убрать табличку после стройки. |
| `force` | `0` | `1` строит, даже если на площадке постройки игроков. |

<a id="ru-plan"></a>

## 📐 Формат плана

Одна деталь на строку, через табуляцию или пробелы. Строка с `#` в начале считается комментарием. Столбцы:
имя префаба, `x`, `y`, `z` и `rot`:

```
stone_wall_4x2   -32   1   26    0
wood_floor        -6   4.25 -2   90
```

- `x` направлен на восток, `z` на север, `y` вверх, в метрах от центра двора. Это координаты до поворота плана по
  табличке.
- `rot` задаёт поворот вокруг вертикальной оси, в градусах.
- `x y z` — это **точка детали** в игре, и она не всегда внизу: у стен она в центре, у пола на поверхности.
  Поправки для частых деталей, снятые через `op=dump`, лежат в [`docs/prefab-pivots.tsv`](docs/prefab-pivots.tsv).
- Каждый префаб должен быть в игре. Иначе стройка остановится, ничего не изменив.

<p align="center"><img src="docs/fortress-plan.png" alt="Вид сверху на крепость из примера в координатах плана: табличка в центре, двор, скат и двенадцать пронумерованных мест" width="100%"><br><sub>План из примера сверху: двор и скат как в <a href="examples/commands/04-build.cmd">04-build.cmd</a>.</sub></p>

<a id="ru-limits"></a>

## ⚠️ Ограничения

- **Опору сервер не проверяет.** Её считает клиент игрока, который подошёл к постройке, и деталь без опоры в этот
  момент падает. В примере крепости обвалилось около 116 каменных деталей наверху. Новый план сначала проверьте на
  копии мира.
- **Камню и крышам нужна правильная опора.** Камень держится только на том, что под ним, или между двумя опорами с
  двух сторон, и на дереве не стоит. Деревянная крыша должна касаться балок (допуск около 0,15 м).
- Убранные деревья и камни при `undo` не возвращаются.
- `undo` возвращает запись рельефа каждой задетой зоны 64×64 м целиком. Изменения земли, которые игроки сделали в
  этих зонах после стройки, даже за пределами двора, пропадут. Если две стройки задели одну зону, откатывайте их
  в обратном порядке.
- Землю нельзя сдвинуть больше чем на 8 м от исходной высоты. Это предел самой игры. `probe` показывает, какая часть
  площадки за него выходит.
- В наших пробах мод, который вешает таблички на сундуки (ServersideQoL), подписал и сундуки постройки. У таких табличек
  нет метки стройки, но при `undo` они пропадают вместе со своими сундуками.
- Плагин опирается на внутренности Valheim (`ZDOMan.m_objectsByID`, формат TerrainComp v2), и обновление игры может
  его сломать. Если поле пропадёт, в стартовой строке лога будет `MISSING`.

<a id="ru-safety"></a>

## 🔒 Безопасность

Плагин не принимает команд от игроков и из сети (он только читает тексты табличек). Кто может писать файлы в
`BepInEx/config/p4c-builder/inbox/`, тот может менять мир, поэтому право записи в эту папку должно быть только у
пользователя сервера. Подробности в [SECURITY.md](SECURITY.md).

<a id="ru-license"></a>

## 📄 Лицензия

[MIT](LICENSE). Valheim принадлежит Iron Gate AB, проект с ней не связан.

<p align="right"><a href="#contents">⬆ Содержание</a></p>
