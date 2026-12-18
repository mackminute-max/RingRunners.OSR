#!/bin/bash
# Usage: ./run_blender.sh <script.py> <out_dir> [--render] [--fbx <path>]
set -eu
SCRIPT="$1"; OUT="$2"; shift 2
mkdir -p "$OUT"
rm -f "$OUT/done.txt" "$OUT/error.txt"
BLENDER="${V720R_BLENDER:-/c/Users/mackm/AppData/Local/Microsoft/WindowsApps/BlenderFoundation.Blender_ppwjx1n5r4v9t/blender-launcher.exe}"
"$BLENDER" -b --factory-startup --python-exit-code 1 --python "$SCRIPT" -- --out "$OUT" "$@"
# The Store launcher can return before Blender has finished.
for ((i=0; i<300; i++)); do
    if [ -f "$OUT/error.txt" ]; then
        cat "$OUT/error.txt" >&2
        exit 1
    fi
    if [ -f "$OUT/done.txt" ]; then
        ls "$OUT"
        exit 0
    fi
    sleep 2
done
echo "Blender did not write a completion marker in $OUT" >&2
exit 1