#!/usr/bin/env bash
set -euo pipefail

db_dir="$(cd "$(dirname "$0")/.." && pwd)"
modules_dir="$db_dir/changelog/routines"

choose() {
  local prompt="$1"
  shift
  local i option
  i=1
  for option in "$@"; do
    printf '  %d) %s\n' "$i" "$option" >&2
    i=$((i + 1))
  done
  local answer
  while true; do
    read -r -p "$prompt [1-$#]: " answer
    if [[ "$answer" =~ ^[0-9]+$ ]] && ((answer >= 1 && answer <= $#)); then
      printf '%s' "${!answer}"
      return
    fi
    echo "  pick a number from 1 to $#" >&2
  done
}

echo "Routine:" >&2
folder="$(choose "Routine" views procedures functions)"
case "$folder" in
  views) kind=view keyword=VIEW ;;
  procedures) kind=procedure keyword=PROCEDURE ;;
  functions) kind=function keyword=FUNCTION ;;
esac

echo $kind