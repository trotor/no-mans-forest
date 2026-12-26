#!/usr/bin/env bash
# Runs the tests that the changes can affect, side by side. CI runs them all.
#   tools/test.sh            what differs from the last commit
#   tools/test.sh main       what differs from another branch or commit
#   tools/test.sh --all      everything
#   tools/test.sh --list     only says what would be run (also: --list main)
set -euo pipefail
cd "$(dirname "$0")/.."
LIST="" ALL="" BASE=HEAD
for a in "$@"; do case $a in --list) LIST=1 ;; --all) ALL=1 ;; *) BASE=$a ;; esac; done
CHANGED=$({ git diff --name-only "$BASE" --; git ls-files --others --exclude-standard; } | sort -u)
touched() { [ -n "$ALL" ] || grep -qE "$1" <<<"$CHANGED"; }

NET=() PY=()
SHARED='^(NoMansForest\.slnx|Directory\.|global\.json)'
touched "$SHARED|^src/Nmf\.Sim(\.Tests)?/" && NET+=(Sim)
touched "$SHARED|^src/Nmf\.(Sim|Content|Content\.Tests)/|^content/" && NET+=(Content)
touched "$SHARED|^src/Nmf\.(Sim|Content|Client|Client\.Tests)/|^content/" && NET+=(Client)
for t in mapgen art audio; do touched "^tools/$t/" && PY+=("$t"); done
GAME=""; { [ ${#NET[@]} -gt 0 ] || touched '^src/Nmf\.(Game|Cli)/'; } && GAME=1
# Other work on the computer goes first (nice). When it is busy, a time limit says nothing about the game: those tests wait.
LOAD=$(LC_ALL=C uptime | sed 's/.*load average[s]*: *//' | tr ',' ' ' | awk '{ print int($1) }')
CALM=1; [ "$LOAD" -lt "$(getconf _NPROCESSORS_ONLN)" ] || CALM=""
ONLY=(); [ -n "$CALM" ] || ONLY=(--filter "Category!=Timing")
echo "build: ${GAME:+yes}  .NET: ${NET[*]:-none}  Python: ${PY[*]:-none}"
[ -n "$CALM" ] || echo "the computer is busy (load $LOAD): tests with time limits (Category=Timing) are left out"
[ -z "$LIST" ] || exit 0

OUT=$(mktemp -d); trap 'rm -rf "$OUT"' EXIT
[ -z "$GAME" ] || nice dotnet build NoMansForest.slnx -v q -nologo
PIDS=() NAMES=()
start() { NAMES+=("$1"); shift; nice "$@" >"$OUT/${#PIDS[@]}" 2>&1 & PIDS+=($!); }
for p in ${NET[@]+"${NET[@]}"}; do start "$p" dotnet test "src/Nmf.$p.Tests" --no-build -nologo -v q ${ONLY[@]+"${ONLY[@]}"}; done
for t in ${PY[@]+"${PY[@]}"}; do start "$t" python3 -m unittest discover -s "tools/$t/tests" -t .; done
BAD=0
for i in ${PIDS[@]+"${!PIDS[@]}"}; do
  if wait "${PIDS[$i]}"; then echo "ok    ${NAMES[$i]}"; else echo "FAIL  ${NAMES[$i]}"; cat "$OUT/$i"; BAD=1; fi
done
exit $BAD
