#!/bin/bash
# Runs the game's tests in batchmode and prints what failed and which tests took longest.
#
#   Tools/run-tests.sh                 rules (EditMode), then every PlayMode test
#   Tools/run-tests.sh rules           only the rules: no scene, a few seconds
#   Tools/run-tests.sh smoke           the rules, then one quick PlayMode check of each part of the game
#   Tools/run-tests.sh Combat          one area: Combat, Menus, Maps or Online
#   Tools/run-tests.sh -f Stagger      PlayMode tests whose name matches (a regular expression)
#
# PlayMode runs in two goes: first everything that needs no screen, without graphics, which is several
# times faster; then the fixtures marked [Category("Graphics")] (menus, lobby, online: they draw into
# render textures), with them. When the editor has the project open, batchmode cannot use it, so the
# project is copied to a folder of its own first (only what changed since the last copy) and run there.
set -euo pipefail

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY_VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity}"
COPY="${GUNDAM_TEST_COPY:-$HOME/Library/Caches/gundam-test-copy/$(basename "$PROJECT")}"
OUT="${GUNDAM_TEST_OUT:-$PROJECT/Logs/tests}"
# A pass that takes longer than this has hung: Unity is stopped and the pass fails.
LIMIT="${GUNDAM_TEST_LIMIT:-900}"

tier="all"
filter=""
case "${1:-}" in
  "" ) ;;
  rules|smoke|all ) tier="$1" ;;
  Combat|Menus|Maps|Online ) tier="area"; filter="$1" ;;
  -f ) tier="filter"; filter="${2:?-f needs a test name}" ;;
  -h|--help ) sed -n '2,11p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
  * ) echo "Unknown tier: $1 (try --help)" >&2; exit 2 ;;
esac

[ -x "$UNITY" ] || { echo "No Unity $UNITY_VERSION at $UNITY (set UNITY=...)" >&2; exit 2; }

where="$PROJECT"
if lsof "$PROJECT/Temp/UnityLockfile" >/dev/null 2>&1; then
  echo "The editor has the project open: copying it to $COPY"
  mkdir -p "$COPY"
  rsync -a --delete \
    --exclude '/Temp/' --exclude '/Logs/' --exclude '/.git/' --exclude '/Builds/' --exclude '/UserSettings/' \
    --exclude '/vendor/' --exclude '*.zip' \
    "$PROJECT/" "$COPY/"
  where="$COPY"
fi
mkdir -p "$OUT"

# run <platform> <name> [extra Unity arguments...]
run() {
  local platform="$1" name="$2"; shift 2
  local results="$OUT/$name.xml" log="$OUT/$name.log" started=$SECONDS
  rm -f "$results"
  echo "== $name ($platform)"
  "$UNITY" -batchmode -projectPath "$where" -runTests -testPlatform "$platform" \
    -testResults "$results" -logFile "$log" "$@" &
  local unity=$!
  while kill -0 "$unity" 2>/dev/null; do
    if [ $((SECONDS - started)) -ge "$LIMIT" ]; then
      echo "Stopped after $LIMIT s: the run hung. The end of $log says where." >&2
      kill "$unity" 2>/dev/null; sleep 5; kill -9 "$unity" 2>/dev/null || true
      wait "$unity" 2>/dev/null || true
      return 1
    fi
    sleep 1
  done
  set +e
  wait "$unity"
  local code=$?
  set -e
  if [ ! -f "$results" ]; then
    echo "No results: Unity stopped before the tests ran (exit $code). See $log" >&2
    grep -E "error CS[0-9]+" "$log" | sort -u | head -20 >&2 || true
    return 1
  fi
  python3 -I - "$results" "$((SECONDS - started))" <<'PY'
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
cases = root.iter('test-case')
rows = [(float(c.get('duration', 0)), c.get('fullname'), c.get('result'), c) for c in cases]
if not rows:
    print("   No test matched")
    sys.exit(1)
failed = [r for r in rows if r[2] == 'Failed']
print(f"   {root.get('passed')} passed, {root.get('failed')} failed, {root.get('skipped')} skipped"
      f" in {int(sys.argv[2])} s ({sum(r[0] for r in rows):.0f} s in the tests)")
for _, name, _, case in failed:
    message = case.findtext('failure/message', '').strip().splitlines()
    print(f"   FAILED {name}\n          {message[0] if message else ''}")
if len(rows) > 10:
    print("   Slowest:")
    for duration, name, _, _ in sorted(rows, key=lambda r: r[0], reverse=True)[:10]:
        print(f"   {duration:6.1f} s  {name.replace('Mech.Tests.', '')}")
sys.exit(1 if failed else 0)
PY
}

status=0
run EditMode rules || status=1
case "$tier" in
  rules ) ;;
  smoke ) run PlayMode smoke -testCategory Smoke || status=1 ;;
  area )
    case "$filter" in
      Menus|Online ) run PlayMode "$filter" -testCategory "$filter" || status=1 ;;
      * ) run PlayMode "$filter" -nographics -testCategory "$filter" || status=1 ;;
    esac ;;
  filter ) run PlayMode filtered -testFilter "$filter" || status=1 ;;
  all )
    run PlayMode headless -nographics -testCategory '!Graphics' || status=1
    run PlayMode graphics -testCategory Graphics || status=1 ;;
esac
echo "Results and logs: $OUT"
exit $status
