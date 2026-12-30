#!/usr/bin/env python3
"""EN: Repository checks that need no game files (run by CI).

- the version is the same in manifest.json, P4CBuilder.cs and P4CBuilder.csproj;
- example plans: 5 columns, numbers where numbers belong;
- docs/prefab-pivots.tsv: 4 columns, numbers in dy and drot;
- example commands use only operations the plugin knows;
- source and scripts have no characters other than ASCII, Russian letters and the "·" of the comments.
RU: Проверки репозитория, которым не нужны файлы игры (запускает CI).

- версия одинаковая в manifest.json, P4CBuilder.cs и P4CBuilder.csproj;
- примеры планов: 5 столбцов, числа там, где должны быть числа;
- docs/prefab-pivots.tsv: 4 столбца, числа в dy и drot;
- в примерах команд только операции, которые знает плагин;
- в исходнике и скриптах нет других символов, кроме ASCII, русских букв и "·" из комментариев.
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
OPS = {"signs", "probe", "dump", "build", "undo"}
errors = []


def err(msg):
    errors.append(msg)


def num(s):
    try:
        float(s)
        return True
    except ValueError:
        return False


def rows(path):
    for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if line.strip() and not line.lstrip().startswith("#"):
            yield n, line


ver = json.loads((ROOT / "manifest.json").read_text(encoding="utf-8"))["version_number"]
cs = (ROOT / "P4CBuilder.cs").read_text(encoding="utf-8")
proj = (ROOT / "P4CBuilder.csproj").read_text(encoding="utf-8")
if f'Version = "{ver}"' not in cs:
    err(f"P4CBuilder.cs: Version is not {ver}")
if f"<Version>{ver}</Version>" not in proj:
    err(f"P4CBuilder.csproj: <Version> is not {ver}")

plans = sorted((ROOT / "examples").glob("*.tsv"))
if not plans:
    err("examples: no plan")
for plan in plans:
    count = 0
    for n, line in rows(plan):
        a = line.split()
        if len(a) != 5 or not all(num(x) for x in a[1:]):
            err(f"{plan.relative_to(ROOT)}:{n}: expected 'prefab x y z rot': {line[:80]}")
        count += 1
    if count == 0:
        err(f"{plan.relative_to(ROOT)}: empty")

for n, line in rows(ROOT / "docs" / "prefab-pivots.tsv"):
    a = line.split("\t")
    if len(a) != 4 or not num(a[1]) or not num(a[2]):
        err(f"docs/prefab-pivots.tsv:{n}: expected 'prefab<TAB>dy<TAB>drot<TAB>note'")

cmds = sorted((ROOT / "examples" / "commands").glob("*.cmd"))
if not cmds:
    err("examples/commands: no command")
for cmd in cmds:
    keys = dict(line.split("=", 1) for _, line in rows(cmd) if "=" in line)
    if keys.get("op", "").strip() not in OPS:
        err(f"{cmd.relative_to(ROOT)}: unknown op={keys.get('op')!r}")
    plan = keys.get("plan", "").strip()
    if plan and not (ROOT / "examples" / plan).is_file():
        err(f"{cmd.relative_to(ROOT)}: plan={plan} is not in examples/")

for path in [ROOT / "P4CBuilder.cs", ROOT / "P4CBuilder.csproj", ROOT / "build.sh", *ROOT.glob("tools/*")]:
    for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if re.search(r"[^\x00-\x7fА-Яа-яЁё·]", line):
            err(f"{path.relative_to(ROOT)}:{n}: unexpected non-ASCII character")

if errors:
    print("\n".join(errors))
    sys.exit(1)
print(f"check ok: version {ver}, {len(plans)} plan(s), {len(cmds)} command(s)")
