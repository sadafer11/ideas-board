#!/usr/bin/env bash
# Builds the Windows app and its installer into out/release. Works on Linux.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/IdeasBoard.csproj)
rm -rf out; mkdir -p out/tools
# Not compressed: the app opens in less than half the time and needs about 100 MB less memory. The installer is compressed anyway.
dotnet publish src -c Release -r win-x64 --self-contained -o out/app \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -p:PublishReadyToRun=true
rm -f out/app/*.pdb
cp package/*.txt out/app/
# Keep this the same version as the Velopack package in src/IdeasBoard.csproj.
dotnet tool install vpk --version 1.2.161 --tool-path out/tools
# The id and channel must never change: installed copies find their updates by them.
out/tools/vpk "[win]" pack --packId IdeasBoard --packVersion "$version" --packDir out/app \
  --mainExe IdeasBoard.exe --packTitle "Ideas Board" --packAuthors "Ideas Board" \
  --icon src/Fonts/icon.ico --runtime win-x64 --channel win --delta None --noPortable --outputDir out/vpk
mkdir out/release
cp out/vpk/IdeasBoard-win-Setup.exe out/release/IdeasBoard-Setup.exe
cp "out/vpk/IdeasBoard-$version-full.nupkg" out/vpk/releases.win.json out/release/
ls -l out/release
