#!/usr/bin/env bash
# A new view or table function in db/changelog/routines/<views|functions>/<name>.sql with a runOnChange changeset:
# edit the file later and Liquibase runs it again. The same as db/powershell/New-Routine.ps1.
# Every argument left out is asked for.
#   ./db/scripts/new-routine.sh [view|function] [name] [comment]
set -euo pipefail
. "$(dirname "$0")/lib-prompts.sh"

usage() {
  echo "usage: $0 [view|function] [name (snake_case)] [comment]" >&2
  exit 2
}

kind="${1:-}"
name="${2:-}"
comment="${3:-}"
schema="${ROUTINE_SCHEMA:-app}"

is_name() { [[ "$1" =~ ^[a-z][a-z0-9_]*$ ]]; }
any() { true; }

case "$kind" in
  view | function | "") ;;
  *) usage ;;
esac
if [[ -n "$name" ]] && ! is_name "$name"; then
  echo "the name is lower-case letters, digits and _, starting with a letter: $name" >&2
  exit 2
fi

asked=0
[[ -n "$name" ]] || asked=1
[[ -n "$kind" ]] || kind="$(read_choice "Routine" view function)"
[[ -n "$name" ]] || name="$(read_text "Name (snake_case, without the schema)" is_name \
  "lower-case letters, digits and _, starting with a letter")"
if [[ -z "$comment" ]]; then
  if [[ $asked -eq 1 ]]; then
    comment="$(read_text "Comment" any "" "${name//_/ }")"
  else
    comment="${name//_/ }"
  fi
fi

db_dir="$(cd "$(dirname "$0")/.." && pwd)"
dir="$db_dir/changelog/routines/${kind}s"
file="$dir/$name.sql"
if [[ -e "$file" ]]; then
  echo "$file exists already: edit it, it runs again (runOnChange)." >&2
  exit 1
fi
mkdir -p "$dir"
author="${CHANGESET_AUTHOR:-developer}"

{
  echo "--liquibase formatted sql"
  echo
  echo "--changeset $author:$schema.$name runOnChange:true splitStatements:false"
  echo "--comment: $comment"
  echo
  if [[ "$kind" == "view" ]]; then
    echo "CREATE OR ALTER VIEW $schema.$name"
    echo "AS"
    echo "SELECT"
  else
    echo "CREATE OR ALTER FUNCTION $schema.$name()"
    echo "RETURNS TABLE"
    echo "AS"
    echo "RETURN"
    echo "    SELECT"
  fi
} >"$file"

echo "db/${file#"$db_dir/"}"
