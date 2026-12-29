#!/usr/bin/env bash
# Runs every Scrcpy Studio check:
#   1. builds the test harness and runs unit + UI-render checks (writes screenshots to ./shots)
#   2. feeds the generated command lines to the real scrcpy.exe to confirm its parser accepts them
# Usage:  ./run-tests.sh            (from the ScrcpyStudio.Tests folder, in Git Bash)
set -u
cd "$(dirname "$0")"

SCRCPY_DIR="$(cd .. && pwd)"
EXE="$SCRCPY_DIR/ScrcpyStudio.Tests/bin/Debug/net8.0-windows/ScrcpyStudio.Tests.exe"

echo "== 1/3 Build test harness =="
dotnet build -c Debug -v q || exit 1

echo
echo "== 2/3 Unit tests + UI render harness =="
rm -rf shots
"$EXE" "--shots=$(pwd -W 2>/dev/null || pwd)/shots" || { echo "Harness failed"; exit 1; }

echo
echo "== 3/3 Validate generated commands with real scrcpy.exe =="
CMD_FILE="bin/Debug/net8.0-windows/commands.tsv"
fail=0
total=0
while IFS=$'\t' read -r name rest; do
  name="${name%$'\r'}"; rest="${rest%$'\r'}"
  total=$((total + 1))
  eval "set -- $rest"
  out=$(PATH="$SCRCPY_DIR:$PATH" "$SCRCPY_DIR/scrcpy.exe" "$@" 2>&1)
  bad=$(printf '%s\n' "$out" | grep -iE "Could not parse|unknown option|Invalid |requires an argument|Unrecognized|Unknown option|ERROR:" | head -3)
  if [ -n "$bad" ]; then
    echo "FAIL [$name]"
    printf '%s\n' "$bad" | sed 's/^/     /'
    fail=$((fail + 1))
  else
    echo "ok   [$name]"
  fi
done < "$CMD_FILE"
echo "scrcpy parser check: $total command(s), $fail rejected"
[ "$fail" -eq 0 ] || exit 1

echo
echo "All checks passed. Screenshots are in $(pwd)/shots"
