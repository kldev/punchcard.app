#!/usr/bin/env bash
# The stack of the end-to-end tests from the root of the repository: the same as web/e2e/stack.sh.
#   ./e2e.sh [up|stop|start|status|logs [svc]|down]   (the tests: cd web && yarn e2e)
exec "$(dirname "$0")/web/e2e/stack.sh" "$@"
