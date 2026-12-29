#!/usr/bin/env bash
# Fetches the official images from the first place that gives them, and keeps them under the names that the files here use
# (ADR-0282). A registry may refuse for a while: Docker Hub and Amazon both did. Without arguments it fetches all of them.
set -euo pipefail

name=public.ecr.aws/docker/library
[ $# -gt 0 ] || set -- postgres:17-alpine caddy:2-alpine node:24-alpine

for image in "$@"; do
  found=
  # Amazon, Google's copy of Docker Hub, and Docker Hub itself: all three hold what Docker publishes.
  for place in ${IMAGE_PLACES:-$name mirror.gcr.io/library docker.io/library}; do
    if timeout 180 docker pull --quiet "$place/$image"; then found=$place; break; fi
    echo "$place does not give $image" >&2
  done
  [ -n "$found" ] || { echo "✗ $image: no registry gives it now" >&2; exit 1; }
  [ "$found" = "$name" ] || docker tag "$found/$image" "$name/$image"
done
