#!/usr/bin/env bash
set -euo pipefail

usage() {
  echo "usage: $0 <ddl|data> [feature name] [--dev]" >&2
  exit 2
}

[[ $# -ge 1 ]] || usage
kind="$1"
shift
case "$kind" in
  ddl) folder="1-ddl" ;;
  data) folder="2-data" ;;
  views) folder="3-views" ;;  
  *) usage ;;
esac

dev=0
words=()
for arg in "$@"; do
  case "$arg" in
    --dev) dev=1 ;;
    *) words+=("$arg") ;;
  esac
done
if [[ $dev -eq 1 && "$kind" != "data" ]]; then
  echo "--dev applies only to data changesets" >&2
  exit 2
fi

feature="${words[*]:-}"
if [[ -z "$feature" ]]; then
  read -r -p "Feature name: " feature
fi

# Slug: lowercase ASCII, words joined with "-" (Polish letters transliterated).
slug="$(printf '%s' "$feature" |
  sed 'y/ąćęłńóśźżĄĆĘŁŃÓŚŹŻ/acelnoszzACELNOSZZ/' |
  tr '[:upper:]' '[:lower:]' |
  sed -E 's/[^a-z0-9]+/-/g; s/^-+//; s/-+$//')"
if [[ -z "$slug" ]]; then
  echo "feature name must contain letters or digits" >&2
  exit 2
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

# shellcheck source=db/scripts/lib-changelog.sh

echo "db/${file#"$db_dir/"}"
