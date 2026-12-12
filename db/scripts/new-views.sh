#!/usr/bin/env bash
# New DDL changeset for today: ./db/scripts/new-ddl.sh [feature name]  (asks when omitted)
exec "$(dirname "$0")/new-changeset.sh" views "$@"
