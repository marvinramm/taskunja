#!/usr/bin/env bash
# Starts an installed Taskunja (or an AppImage) with sample data on a virtual screen and ends it again.
# Usage: linux/packaging/smoke-test.sh <command> [expected version]
# Needs: xvfb, xwininfo, dbus-run-session
set -euo pipefail

app=$1
got=$("$app" --version)
echo "$got"
[ -z "${2:-}" ] || [ "$got" = "Taskunja $2" ] || { echo "Expected version $2" >&2; exit 1; }

export XDG_RUNTIME_DIR XDG_DATA_HOME
XDG_RUNTIME_DIR=$(mktemp -d) XDG_DATA_HOME=$(mktemp -d)
export DISPLAY=:97
Xvfb $DISPLAY -screen 0 1280x800x24 > /dev/null 2>&1 &
xvfb=$!
trap 'kill $xvfb' EXIT
sleep 2

dbus-run-session -- "$app" --demo &
pid=$!
for _ in $(seq 30); do
  sleep 1
  kill -0 $pid 2> /dev/null || { echo "Taskunja ended unexpectedly" >&2; exit 1; }
  if xwininfo -root -tree | grep -q '"Taskunja"'; then
    echo "Window is open"
    sleep 2
    "$app" --demo --quit
    wait $pid
    log=$XDG_DATA_HOME/taskunja/demo/error.log
    [ ! -s "$log" ] || { cat "$log"; exit 1; }
    echo "Ended cleanly"
    exit 0
  fi
done
echo "No window after 30 seconds" >&2
exit 1
