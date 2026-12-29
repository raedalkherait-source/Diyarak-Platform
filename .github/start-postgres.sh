#!/usr/bin/env bash
# The database of a check. Not a service of the job: GitHub takes those from one registry only, and it may refuse (ADR-0282).
set -euo pipefail

bash "$(dirname "$0")/../deploy/get-images.sh" postgres:17-alpine
docker run --detach --name postgres --env POSTGRES_PASSWORD=ci-only --publish 5432:5432 public.ecr.aws/docker/library/postgres:17-alpine
# By TCP: while the image prepares its files, the server answers on its socket only.
timeout 60 sh -c 'until docker exec postgres pg_isready --quiet --host localhost --username postgres; do sleep 1; done' ||
  { docker logs postgres; exit 1; }
