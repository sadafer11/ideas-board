#!/usr/bin/env bash
# Runs all tests. Needs Linux, the .NET 10 SDK and xvfb (the tests open windows on a screen that isn't there).
set -euo pipefail
cd "$(dirname "$0")/.."
# The tests read made-up sample files from these fixed places.
mkdir -p /tmp/fake /tmp/songs
[ -d tests/data/fake ] && cp -r tests/data/fake/. /tmp/fake/
[ -d tests/data/songs ] && cp -r tests/data/songs/. /tmp/songs/
dotnet build tests -c Release -v q
# A new, empty folder, so the tests never see or change real boards.
IDEASBOARD_DATA=$(mktemp -d) xvfb-run -a -s "-screen 0 1600x1000x24" \
  dotnet tests/bin/Release/net10.0/Tests.dll
