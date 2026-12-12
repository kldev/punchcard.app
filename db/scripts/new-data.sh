#!/usr/bin/env bash
# New data changeset for today: ./db/scripts/new-data.sh [feature name] [--dev]
# (asks for the name when omitted, and then whether it is dev only)
exec "$(dirname "$0")/new-changeset.sh" data "$@"
