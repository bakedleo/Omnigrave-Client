#!/bin/bash
# tools/looks.sh GODOT: before an export, writes every shader the arenas put together while they run to looks/, where the export makes them ready for the device
set -euo pipefail
cd "$(dirname "$0")/.."
echo -e "looks res://looks\nquit" > looks.txt
"$1" --headless --path . -- --script="$PWD/looks.txt" 2>&1 | grep -E "looks|not saved|ERROR" || true
rm looks.txt
ls looks | wc -l
