#!/usr/bin/env bash
# A new Liquibase changeset file for today, numbered after the last one of today in its folder:
# db/changelog/<yyyy>/<1-ddl|2-data>/<yyyymmdd>-<nn>-<name>.sql. The same as db/powershell/New-Changeset.ps1.
# Every argument left out is asked for: the kind, the name, and for data asked for that way, whether it is dev only.
#   ./db/scripts/new-changeset.sh [ddl|data] [feature name] [--dev]
set -euo pipefail
# sed y/ąć.../ below needs a UTF-8 locale; Git Bash on Windows starts without one.
export LC_ALL=C.UTF-8
. "$(dirname "$0")/lib-prompts.sh"

usage() {
  echo "usage: $0 [ddl|data] [feature name] [--dev]" >&2
  exit 2
}

kind=""
case "${1:-}" in
  ddl | data)
    kind="$1"
    shift
    ;;
  "" | --dev) ;;
  -*) usage ;;
esac

dev=0
words=()
for arg in "$@"; do
  case "$arg" in
    --dev) dev=1 ;;
    -*)
      echo "unknown option: $arg" >&2
      usage
      ;;
    *) words+=("$arg") ;;
  esac
done

[[ -n "$kind" ]] || kind="$(read_choice "Changeset" ddl data)"
case "$kind" in
  ddl) folder="1-ddl" ;;
  data) folder="2-data" ;;
esac
if [[ $dev -eq 1 && "$kind" != "data" ]]; then
  echo "--dev applies only to data changesets" >&2
  exit 2
fi

# Slug: lowercase ASCII, words joined with "-" (Polish letters transliterated).
slug_of() {
  printf '%s' "$1" |
    sed 'y/ąćęłńóśźżĄĆĘŁŃÓŚŹŻ/acelnoszzACELNOSZZ/' |
    tr '[:upper:]' '[:lower:]' |
    sed -E 's/[^a-z0-9]+/-/g; s/^-+//; s/-+$//'
}
has_slug() { [[ -n "$(slug_of "$1")" ]]; }

feature="${words[*]:-}"
asked=0
if [[ -z "$feature" ]]; then
  asked=1
  feature="$(read_text "Feature name" has_slug "the name needs letters or digits")"
fi
slug="$(slug_of "$feature")"
if [[ -z "$slug" ]]; then
  echo "feature name must contain letters or digits" >&2
  exit 2
fi

# Asked for only when the name was: a call with a name and no --dev means no.
if [[ $asked -eq 1 && "$kind" == "data" && $dev -eq 0 ]] && read_yes_no "Only for local development (context:dev)?"; then
  dev=1
fi

db_dir="$(cd "$(dirname "$0")/.." && pwd)"
day="$(date +%Y%m%d)"
year="${day:0:4}"
dir="$db_dir/changelog/$year/$folder"
mkdir -p "$dir"

# Next free number for today in this folder.
last=0
shopt -s nullglob
for f in "$dir/$day"-[0-9][0-9]-*.sql; do
  n="$(basename "$f")"
  n="${n:9:2}"
  ((10#$n > last)) && last=$((10#$n))
done
shopt -u nullglob
nn="$(printf '%02d' $((last + 1)))"

id="$day-$nn-$slug"
file="$dir/$id.sql"
author="${CHANGESET_AUTHOR:-developer}"
context=""
[[ $dev -eq 1 ]] && context=" context:dev"

{
  echo "--liquibase formatted sql"
  echo
  echo "--changeset $author:$id$context splitStatements:false"
  echo "--comment: $feature"
  echo
  if [[ "$kind" == "data" ]]; then
    echo "--rollback "
  fi
} >"$file"

echo "db/${file#"$db_dir/"}"
