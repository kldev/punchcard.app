#!/usr/bin/env bash
# New data changeset for today: ./db/scripts/new-data.sh [feature name] [--dev]  (asks when omitted)
exec "$(dirname "$0")/new-changeset.sh" data "$@"
