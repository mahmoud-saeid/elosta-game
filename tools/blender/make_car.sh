#!/bin/bash
# build -> bake -> export one car. Usage: make_car.sh <build_script.py> <prefix> <lines.json> <workdir> <exportdir>
set -e
PY=/home/claude/blendenv/bin/python
D=/mnt/project-files/games/elosta/blender
$PY -I "$1" -- "$4" 2>&1 | grep -E "TRIS|Error|rror" || true
export PANEL_LINES="$(cat "$3")"
$PY -I $D/bake_body.py -- "$4/$2_raw.blend" "$4/$2_baked.blend" "$2" 2048 2>&1 | grep -E "BAKED|rror"
rm -rf "$5"; mkdir -p "$5"
$PY -I $D/export_sedan.py -- "$4/$2_baked.blend" "$5" 2>&1 | grep -E "EXPORTED|rror"
ls "$5"
