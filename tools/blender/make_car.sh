#!/bin/bash
# build -> bake -> export one car. Usage: bash make_car.sh <kind> - <workdir> <exportdir>  (panel lines come from cars.py)
set -e
PY=${BLENDER_PY:-/home/claude/blendenv/bin/python}
D=$(cd "$(dirname "$0")" && pwd)
P=modern-$1
mkdir -p "$3"
export CAR_TEXT_DIR="$3" CAR_FONT=${CAR_FONT:-$D/../../unity/Assets/Game/f/cairo.ttf}
python3 $D/cars.py texts $1
$PY -I $D/build_car.py -- "$3" "$1" 2>&1 | grep -E "TRIS|Error|rror" || true
export PANEL_LINES="$(python3 $D/cars.py $1)"
$PY -I $D/bake_body.py -- "$3/${P}_raw.blend" "$3/${P}_baked.blend" "$P" 2048 2>&1 | grep -E "BAKED|rror"
rm -rf "$4"; mkdir -p "$4"
$PY -I $D/export_sedan.py -- "$3/${P}_baked.blend" "$4" 2>&1 | grep -E "EXPORTED|rror"
ls "$4"
