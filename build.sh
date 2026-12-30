#!/usr/bin/env bash
# EN: Builds the plugin in a .NET SDK container and packs it like a Thunderstore package.
#
#     bash build.sh <work-dir>
#
#   <work-dir> must be a folder of its own: the script refuses a folder with anything but ref/, src/, out/, dist/, nuget/,
#   because it deletes src/ and out/ and the container mount relabels the folder for SELinux (:Z).
#
#   Before the first build put the DLLs of your own Valheim dedicated server into <work-dir>/ref:
#     valheim_server_Data/Managed/{assembly_valheim,assembly_utils,UnityEngine,UnityEngine.CoreModule,UnityEngine.PhysicsModule}.dll
#     BepInEx/core/{BepInEx,0Harmony}.dll
#   They belong to the game and to BepInEx, so they are not in this repository.
#
#   Result: <work-dir>/dist/play4cake-P4CBuilder-<version>.zip (manifest.json + plugins/P4CBuilder.dll, fixed dates in the
#   archive, so the same sources, DLLs and SDK image give the same zip) and its .sha256. NuGet cache: <work-dir>/nuget.
#   Container engine: podman, or docker with CONTAINER_ENGINE=docker.
# RU: Собирает плагин в контейнере .NET SDK и упаковывает его как пакет Thunderstore.
#
#     bash build.sh <рабочая-папка>
#
#   <рабочая-папка> должна быть отдельной: скрипт откажется от папки, где есть что-то кроме ref/, src/, out/, dist/, nuget/,
#   потому что он удаляет src/ и out/, а подключение к контейнеру меняет метки SELinux у папки (:Z).
#
#   Перед первой сборкой положите DLL вашего выделенного сервера Valheim в <рабочая-папка>/ref:
#     valheim_server_Data/Managed/{assembly_valheim,assembly_utils,UnityEngine,UnityEngine.CoreModule,UnityEngine.PhysicsModule}.dll
#     BepInEx/core/{BepInEx,0Harmony}.dll
#   Они принадлежат игре и BepInEx, поэтому в этом репозитории их нет.
#
#   Результат: <рабочая-папка>/dist/play4cake-P4CBuilder-<версия>.zip (manifest.json + plugins/P4CBuilder.dll, даты в архиве
#   постоянные, поэтому одинаковые исходники, DLL и образ SDK дают одинаковый zip) и его .sha256. Кэш NuGet: <рабочая-папка>/nuget.
#   Движок контейнеров: podman или docker с CONTAINER_ENGINE=docker.
set -euo pipefail
W="${1:?usage: build.sh <work-dir>}"
W="$(cd "${W}" && pwd)"
for e in "${W}"/* "${W}"/.[!.]*; do
  [[ -e "${e}" ]] || continue
  case "${e##*/}" in ref|src|out|dist|nuget) ;; *) echo "${W} is not a build folder (found ${e##*/}); use a separate folder" >&2; exit 1 ;; esac
done
ENGINE="${CONTAINER_ENGINE:-podman}"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
VER=$(python3 -I -c 'import json,sys; print(json.load(open(sys.argv[1]))["version_number"])' "${HERE}/manifest.json")
grep -q "Version = \"${VER}\"" "${HERE}/P4CBuilder.cs" || { echo "version in P4CBuilder.cs != manifest.json (${VER})" >&2; exit 1; }
for f in assembly_valheim assembly_utils UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule BepInEx 0Harmony; do
  [[ -f "${W}/ref/${f}.dll" ]] || { echo "missing ${W}/ref/${f}.dll" >&2; exit 1; }
done
rm -rf "${W}/src" "${W}/out"; mkdir -p "${W}/src" "${W}/out" "${W}/dist" "${W}/nuget"
cp "${HERE}/P4CBuilder.cs" "${HERE}/P4CBuilder.csproj" "${W}/src/"
"${ENGINE}" run --rm -v "${W}:/w:Z" -w /w/src -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 -e NUGET_PACKAGES=/w/nuget \
  mcr.microsoft.com/dotnet/sdk:8.0 dotnet build -c Release -p:RefDir=/w/ref -o /w/out --nologo -v:minimal </dev/null
Z="${W}/dist/play4cake-P4CBuilder-${VER}.zip"
python3 -I - "${W}/out/P4CBuilder.dll" "${HERE}/manifest.json" "${Z}" <<'PY'
import sys, zipfile
dll, manifest, out = sys.argv[1:4]
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for src, name in ((manifest, "manifest.json"), (dll, "plugins/P4CBuilder.dll")):
        zi = zipfile.ZipInfo(name, date_time=(2026, 12, 21, 0, 0, 0))
        zi.external_attr = 0o644 << 16
        zi.compress_type = zipfile.ZIP_DEFLATED
        with open(src, "rb") as f:
            z.writestr(zi, f.read())
PY
(cd "${W}/dist" && sha256sum "${Z##*/}" | tee "${Z##*/}.sha256")
