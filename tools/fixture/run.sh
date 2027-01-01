#!/bin/sh
# Headless checks: copies each test save to a fresh work folder and runs `meitou-tools mod-check` on it twice: with the mod
# alone (no town is flagged, so nothing may change between runs or thread counts), and with the scripted fixture mod.
# Reads the game folders only.
#
#   It then saves a world with ruins and loads it with and without the mod (tools/runner).
#
#   MEITOU_GAME_DIR=<version folder> tools/fixture/run.sh <work folder> <save folder>...
set -eu

H=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
command -v cygpath >/dev/null && H=$(cygpath -m "$H")
TOOLS=${MEITOU_GAME_DIR:?set MEITOU_GAME_DIR to the Meitou version folder (e.g. 0.50.0)}/meitou-tools.exe
WORK=${1:?usage: run.sh <work folder> <save folder>...}
shift

dotnet build "$H/MeitouRuins.csproj" -c Release --nologo -v q
dotnet build "$H/tools/fixture/RuinsFixture.csproj" -c Release --nologo -v q
# The property given here beats the one in Local.props, which may name another version.
dotnet build "$H/tools/runner/SaveCheck.csproj" -c Release --nologo -v q -p:MeitouGameDir="$MEITOU_GAME_DIR"

mkdir -p "$WORK"
status=0
for save in "$@"; do
    name=$(basename "$save")
    rm -rf "${WORK:?}/$name" "${WORK:?}/$name-resaved"
    cp -r "$save" "$WORK/$name"
    "$TOOLS" mod-check "$WORK/$name" --ticks 600 --mod "$H/out/MeitouRuins" >"$WORK/$name-base.log" 2>&1 || status=1
    "$TOOLS" mod-check "$WORK/$name" --ticks 2000 --mod "$H/out/MeitouRuins" --mod "$H/tools/fixture/out" \
        >"$WORK/$name-fixture.log" 2>&1 || status=1
    for run in base fixture; do
        echo "== $name ($run)"
        grep -E 'loaded from|meitou-ruins|ruins-fixture|^PASS|^FAIL|^ok|^DIFFERS|^world|^warning|rror|xception' "$WORK/$name-$run.log" \
            | sort | uniq -c | sed 's/^ *1 //'
    done
    # Save after some ruins, then load with the mod and without it.
    dotnet "$H/tools/runner/out/SaveCheck.dll" "$WORK/$name" "$WORK/$name-resaved" "$H/out/MeitouRuins" \
        >"$WORK/$name-save.log" 2>&1 || status=1
    echo "== $name (save)"
    grep -E '^game|meitou-ruins|^PASS|^FAIL|rror|xception' "$WORK/$name-save.log"
    # A check that failed, or a script that never reached its end, fails the run.
    if grep -q ' FAIL ' "$WORK/$name-fixture.log" || [ "$(grep -c 'ruins-fixture: done' "$WORK/$name-fixture.log")" != 3 ]; then
        status=1
    fi
done
exit $status
