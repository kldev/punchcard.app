#!/usr/bin/env bash
# A new file in a module of the changelog, db/changelog/<nn>-<module>/ (db/changelog.yaml explains the layout).
# The same as db/powershell/New-Sql.ps1, byte for byte. Every argument left out is asked for.
#   ./db/scripts/new-sql.sh [module] [kind] [name] [comment] [--dev]
# module: an existing one (projects or 04-projects) or a new one, which gets the next number.
# kind:
#   table      <nn>-<schema>.<name>.table.sql, runs once (until production: edit it in place, then ./start.sh reset)
#   function   <schema>.<name>.function.sql   \
#   view       <schema>.<name>.view.sql        | runOnChange: edit the file later, it runs again
#   procedure  <schema>.<name>.procedure.sql  /
#   audit      <schema>.tr_<table>_audit.trigger.sql: the audit trigger of a table (name = the table)
#   data       <nn>-<name>.data.sql, runs once; --dev: local development only (context:dev)
# name: snake_case, with the schema or without it (app); for data, words.
set -euo pipefail
# sed y/ąć.../ below needs a UTF-8 locale; Git Bash on Windows starts without one.
export LC_ALL=C.UTF-8
. "$(dirname "$0")/lib-prompts.sh"

kinds=(table function view procedure audit data)

usage() {
  echo "usage: $0 [module] [table|function|view|procedure|audit|data] [name] [comment] [--dev]" >&2
  exit 2
}

dev=0
args=()
for arg in "$@"; do
  case "$arg" in
    --dev) dev=1 ;;
    -*) usage ;;
    *) args+=("$arg") ;;
  esac
done
module="${args[0]:-}"
kind="${args[1]:-}"
name="${args[2]:-}"
comment="${args[3]:-}"

is_module() { [[ "$1" =~ ^([0-9][0-9]-)?[a-z][a-z0-9-]*$ ]]; }
is_name() { [[ "$1" =~ ^([a-z][a-z0-9_]*\.)?[a-z][a-z0-9_]*$ ]]; }
# Slug: lowercase ASCII, words joined with "-" (Polish letters transliterated).
slug_of() {
  printf '%s' "$1" |
    sed 'y/ąćęłńóśźżĄĆĘŁŃÓŚŹŻ/acelnoszzACELNOSZZ/' |
    tr '[:upper:]' '[:lower:]' |
    sed -E 's/[^a-z0-9]+/-/g; s/^-+//; s/-+$//'
}
has_slug() { [[ -n "$(slug_of "$1")" ]]; }
any() { true; }

db_dir="$(cd "$(dirname "$0")/.." && pwd)"
changelog="$db_dir/changelog"

# The modules there are, in order: 00-core, 01-employees, ...
modules=()
shopt -s nullglob
for d in "$changelog"/[0-9][0-9]-*/; do
  d="${d%/}"
  modules+=("${d##*/}")
done
shopt -u nullglob

if [[ -n "$module" ]] && ! is_module "$module"; then
  echo "a module is lower-case letters, digits and -: $module" >&2
  exit 2
fi
if [[ -n "$kind" ]] && [[ ! " ${kinds[*]} " =~ " $kind " ]]; then
  usage
fi
if [[ $dev -eq 1 && -n "$kind" && "$kind" != "data" ]]; then
  echo "--dev applies only to data" >&2
  exit 2
fi

asked=0
[[ -n "$name" ]] || asked=1
if [[ -z "$module" ]]; then
  module="$(read_choice "Module" "${modules[@]}" "a new module")"
  [[ "$module" != "a new module" ]] || module="$(read_text "New module (lower-case words joined with -)" is_module \
    "lower-case letters, digits and -, starting with a letter")"
fi
[[ -n "$kind" ]] || kind="$(read_choice "Kind" "${kinds[@]}")"
if [[ $dev -eq 1 && "$kind" != "data" ]]; then
  echo "--dev applies only to data" >&2
  exit 2
fi

# The folder of the module: an existing one by its name with or without the number, or a new one numbered after the last.
folder=""
for m in "${modules[@]}"; do
  if [[ "$m" == "$module" || "${m:3}" == "$module" ]]; then
    folder="$m"
  fi
done
if [[ -z "$folder" ]]; then
  if [[ "$module" =~ ^[0-9][0-9]- ]]; then
    folder="$module"
  else
    last=-1
    for m in "${modules[@]}"; do
      ((10#${m:0:2} > last)) && last=$((10#${m:0:2}))
    done
    folder="$(printf '%02d' $((last + 1)))-$module"
  fi
fi
dir="$changelog/$folder"

if [[ "$kind" == "data" ]]; then
  [[ -n "$name" ]] || name="$(read_text "What the data is" has_slug "the name needs letters or digits")"
  has_slug "$name" || {
    echo "the name must contain letters or digits" >&2
    exit 2
  }
  # Asked for only when the name was: a call with a name and no --dev means no.
  if [[ $asked -eq 1 && $dev -eq 0 ]] && read_yes_no "Only for local development (context:dev)?"; then
    dev=1
  fi
  [[ -n "$comment" ]] || comment="$name"
else
  if [[ -n "$name" ]] && ! is_name "$name"; then
    echo "the name is snake_case, with the schema or without it: $name" >&2
    exit 2
  fi
  label="Name (snake_case; schema. when not app)"
  [[ "$kind" == "audit" ]] && label="Table (snake_case; schema. when not app)"
  [[ -n "$name" ]] || name="$(read_text "$label" is_name "lower-case letters, digits and _, starting with a letter")"
  if [[ "$name" == *.* ]]; then
    schema="${name%%.*}"
    name="${name#*.}"
  else
    schema="app"
  fi
  table="$name"
  [[ "$kind" == "audit" ]] && name="tr_${table}_audit"
  default="$name ($kind)"
  [[ "$kind" == "table" ]] && default="${name//_/ }"
  [[ "$kind" == "audit" ]] && default="the audit trigger of $schema.$table"
  if [[ -z "$comment" ]]; then
    if [[ $asked -eq 1 ]]; then
      comment="$(read_text "Comment" any "" "$default")"
    else
      comment="$default"
    fi
  fi
fi

# Next free number in the module for files of one kind: tables, data.
next_number() {
  local suffix="$1" last=0 f n
  shopt -s nullglob
  for f in "$dir"/[0-9][0-9]-*"$suffix"; do
    n="$(basename "$f")"
    ((10#${n:0:2} > last)) && last=$((10#${n:0:2}))
  done
  shopt -u nullglob
  printf '%02d' $((last + 1))
}

author="${CHANGESET_AUTHOR:-developer}"
case "$kind" in
  table)
    shopt -s nullglob
    existing=("$dir"/[0-9][0-9]-"$schema.$name".table.sql)
    shopt -u nullglob
    if ((${#existing[@]} > 0)); then
      echo "${existing[0]} exists already: edit it in place, then ./start.sh reset (no production yet)." >&2
      exit 1
    fi
    id="$(next_number .table.sql)-$schema.$name"
    file="$dir/$id.table.sql"
    header="--changeset $author:$id splitStatements:false"
    ;;
  data)
    id="$(next_number .data.sql)-$(slug_of "$name")"
    file="$dir/$id.data.sql"
    context=""
    [[ $dev -eq 1 ]] && context=" context:dev"
    header="--changeset $author:$id$context splitStatements:false"
    ;;
  *)
    suffix="$kind"
    [[ "$kind" == "audit" ]] && suffix="trigger"
    file="$dir/$schema.$name.$suffix.sql"
    if [[ -e "$file" ]]; then
      echo "$file exists already: edit it, it runs again (runOnChange)." >&2
      exit 1
    fi
    header="--changeset $author:$schema.$name runOnChange:true splitStatements:false"
    ;;
esac
mkdir -p "$dir"

{
  echo "--liquibase formatted sql"
  echo
  echo "$header"
  echo "--comment: $comment"
  echo
  case "$kind" in
    table)
      echo "CREATE TABLE $schema.$name"
      echo "("
      echo "    id         bigint IDENTITY NOT NULL CONSTRAINT pk_$name PRIMARY KEY,"
      echo "    changed_by bigint          NULL,"
      echo "    changed_at datetime2(3)    NOT NULL CONSTRAINT df_${name}_changed_at DEFAULT SYSUTCDATETIME()"
      echo ");"
      ;;
    function)
      echo "CREATE OR ALTER FUNCTION $schema.$name()"
      echo "RETURNS TABLE"
      echo "AS"
      echo "RETURN"
      echo "    SELECT"
      ;;
    view)
      echo "CREATE OR ALTER VIEW $schema.$name"
      echo "AS"
      echo "SELECT"
      ;;
    procedure)
      echo "CREATE OR ALTER PROCEDURE $schema.$name"
      echo "    @user_id bigint,"
      echo "    @problems nvarchar(max) = NULL OUTPUT"
      echo "AS"
      echo "BEGIN"
      echo "    SET NOCOUNT, XACT_ABORT ON;"
      echo
      echo "    IF @user_id IS NULL"
      echo "        THROW 50001, N'The user is not set.', 1;"
      echo
      echo "    SET @problems = NULL;"
      echo "END;"
      ;;
    audit)
      echo "-- The audit trigger of $schema.$table, made by audit.audit_trigger_create: whole rows to audit.change_log."
      echo "EXEC audit.audit_trigger_create @schema = N'$schema', @table = N'$table';"
      ;;
    data)
      echo "--rollback "
      ;;
  esac
} >"$file"

echo "db/${file#"$db_dir/"}"
