# Questions the changeset scripts ask when an argument is left out. Sourced: . "$(dirname "$0")/lib-prompts.sh"
# The questions go to stderr, so a script's stdout stays only the path of the file it wrote.

# One of the options, by number; asks again until the answer is one of them.
read_choice() {
  local prompt="$1"
  shift
  local i=1 option answer
  for option in "$@"; do
    printf '  %d) %s\n' "$i" "$option" >&2
    i=$((i + 1))
  done
  while true; do
    read -r -p "$prompt [1-$#]: " answer || exit 2
    if [[ "$answer" =~ ^[0-9]+$ ]] && ((answer >= 1 && answer <= $#)); then
      printf '%s' "${!answer}"
      return
    fi
    echo "  pick a number from 1 to $#" >&2
  done
}

# A text accepted by the function named in $2; asks again with the hint $3 otherwise. An empty answer gives $4 when set.
read_text() {
  local prompt="$1" valid="$2" hint="$3" default="${4:-}" label answer
  label="$prompt"
  [[ -n "$default" ]] && label="$prompt [$default]"
  while true; do
    read -r -p "$label: " answer || exit 2
    answer="$(printf '%s' "$answer" | sed -E 's/^[[:space:]]+//; s/[[:space:]]+$//')"
    [[ -z "$answer" && -n "$default" ]] && answer="$default"
    if [[ -n "$answer" ]] && "$valid" "$answer"; then
      printf '%s' "$answer"
      return
    fi
    echo "  $hint" >&2
  done
}

# Yes or no; an empty answer is no.
read_yes_no() {
  local answer
  read -r -p "$1 [y/N]: " answer || exit 2
  [[ "$answer" =~ ^(y|yes|t|tak)$ ]]
}
