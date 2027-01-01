#!/bin/sh
# Records that the platform was updated, so that the review panel reminds the owner when the next update is late (ADR-0304).
# Runs in the backup container. With "first" only when no update is known yet: a first start has the newest of everything, a start
# again with other settings has not.
set -eu

conflict="DO UPDATE SET succeeded_at = excluded.succeeded_at, due_at = excluded.due_at"
[ "${1:-}" != first ] || conflict="DO NOTHING"
psql --quiet --set=ON_ERROR_STOP=1 --command="
  INSERT INTO market.backup_states (kind, succeeded_at, due_at) VALUES ('update', now(), now() + interval '40 days')
  ON CONFLICT (kind) $conflict"
