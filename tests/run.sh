#!/usr/bin/env bash
# Builds the mod and runs the offline tests (needs mcs and mono).
# Usage: tests/run.sh MANAGED_DIR MELONLOADER_DIR ORIGINAL_GLOBALGAMEMANAGERS [TIMS_GLOBALGAMEMANAGERS]
#   ORIGINAL_GLOBALGAMEMANAGERS  an untouched DQ8MR_Data/globalgamemanagers from the game
#   TIMS_GLOBALGAMEMANAGERS      optional: the one from TimsRetroSessions' Disable Unity Launcher, to compare values
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
out=${OUT:-/tmp/displayhaacks-tests}
mkdir -p "$out"
"$here/build.sh" "$1" "$2" "$out"
dll=$(ls "$out"/DisplayHaacks-ver*.dll | tail -1)
mcs -nowarn:1701 -out:"$out/LauncherTests.exe" "$here"/src/Engine/*.cs "$here/tests/LauncherTests.cs"
mono "$out/LauncherTests.exe" "$3" ${4:+"$4"}
mcs -nowarn:1701 -out:"$out/VideoRowsTest.exe" "$here/tests/VideoRowsTest.cs"
(cd "$out" && mono VideoRowsTest.exe "$1" "$2" "$dll" "$3")
