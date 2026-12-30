#!/usr/bin/env bash
# omk — terminal control for the OMK Multiverse Unity editor.
#
#   ./omk.sh start [--headless]   open the editor, wait until ready, open Bootstrap scene
#   ./omk.sh play                 enter Play mode (Splash -> MainMenu)
#   ./omk.sh stop                 exit Play mode, then close the editor gracefully
#   ./omk.sh restart              stop, then start again
#   ./omk.sh status               editor + play mode + console summary
#   ./omk.sh capture <name>       720x1576 game-view PNG into Temp/UIReview/
#   ./omk.sh apk [name.apk]       Android build -> Builds/Android/ (first run ~20 min)
#
# Everything runs through the `unity` CLI + Pipeline server. Play mode is
# never interrupted by a recompile here — stop always unwinds it first.

set -u
PROJECT="$(cd "$(dirname "$0")" && pwd)"
cd "$PROJECT" || exit 1

say()  { printf '\033[0;33m[omk]\033[0m %s\n' "$*"; }
fail() { printf '\033[0;31m[omk]\033[0m %s\n' "$*" >&2; exit 1; }
have() { command -v "$1" >/dev/null 2>&1; }

have unity || fail "'unity' CLI not found — run the unity-cli installer first."

# A live editor = a `ready` row for this project in `unity status`
# (the Pipeline server's port table). `pipeline editors` also lists
# projects whose editor is closed, so it can't be used here.
editor_running() { unity status 2>/dev/null | grep -q "ready.*$PROJECT"; }

in_playmode() {
  unity command editor status 2>/dev/null | grep -qi "playing.*true\|isPlaying\":true"
}

cmd_start() {
  if editor_running; then
    say "editor already running — attaching"
  else
    local args=("$PROJECT" --until-ready)
    if [ "${1:-}" = "--headless" ]; then args+=(--batchmode); fi
    say "opening editor…"
    unity open "${args[@]}" || fail "editor failed to open"
    sleep 2
  fi
  unity status --until-ready >/dev/null 2>&1 || fail "editor never became ready"
  say "opening Bootstrap scene"
  unity command scene open --path Assets/OMK/Scenes/Bootstrap.unity >/dev/null 2>&1 \
    || say "scene open skipped (already open or missing)"
  say "ready — './omk.sh play' to run the game"
}

cmd_play() {
  editor_running || fail "no editor running — './omk.sh start' first"
  if in_playmode; then say "already playing"; return; fi
  say "entering Play mode…"
  unity command editor.playmode start >/dev/null 2>&1 || fail "playmode start failed"
  sleep 4
  unity command script eval "UnityEditor.PlayModeWindow.SetCustomRenderingResolution(720, 1576, \"720x1576\"); return \"ok\";" >/dev/null 2>&1
  local cur
  cur=$(unity command script eval "return OMK.App.OMKGameBootstrap.Navigator != null ? OMK.App.OMKGameBootstrap.Navigator.Current : \"NO NAV\";" 2>/dev/null | tail -1)
  say "game running — current screen: ${cur:-?}"
}

cmd_stop() {
  if editor_running; then
    if in_playmode; then
      say "exiting Play mode"
      unity command editor.playmode stop >/dev/null 2>&1
      sleep 1
    fi
    say "closing editor…"
    unity close "$PROJECT" >/dev/null 2>&1 || unity close omk-multiverse >/dev/null 2>&1
    sleep 2
    editor_running && say "editor still shutting down" || say "stopped"
  else
    say "no editor running"
  fi
}

cmd_restart() {
  cmd_stop
  cmd_start "$@"
}

cmd_status() {
  if ! editor_running; then say "editor: not running"; return; fi
  say "editor: running"
  unity command editor status 2>/dev/null | grep -E "isPlaying|status|compiling" | sed 's/^/  /'
  unity command console status 2>/dev/null | grep -E "counts|compilationFailed" | sed 's/^/  /'
}

cmd_capture() {
  editor_running || fail "no editor running"
  local name="${1:-shot}"
  mkdir -p Temp/UIReview
  unity command capture game_view -- --source screen --width 720 --height 1576 \
    --output-path "Temp/UIReview/$name.png" >/dev/null \
    && say "saved Temp/UIReview/$name.png" || fail "capture failed"
}

cmd_apk() {
  editor_running && fail "editor is running — './omk.sh stop' first (build spawns its own batch instance)"
  local profile="Assets/Settings/Build Profiles/Android.asset"
  local out="Builds/Android/${1:-OMKMultiverse.apk}"
  [ -f "$profile" ] || fail "no Android build profile — run: unity build --create-profile Android"
  mkdir -p "$(dirname "$out")"
  say "building $out (first build does a platform switch — expect ~20 min)…"
  unity build --profile "$profile" --output "$out" || fail "build failed — see Logs/"
  [ -f "$out" ] || fail "build reported done but $out is missing"
  say "done: $out ($(du -h "$out" | cut -f1))"
}

case "${1:-}" in
  start)   shift; cmd_start "$@" ;;
  play)    cmd_play ;;
  stop)    cmd_stop ;;
  restart) shift; cmd_restart "$@" ;;
  status)  cmd_status ;;
  capture) shift; cmd_capture "$@" ;;
  apk)     shift; cmd_apk "$@" ;;
  *)       grep '^#' "$0" | sed 's/^# \{0,1\}//; 1d' ;;
esac
