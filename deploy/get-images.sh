#!/usr/bin/env bash
# Fetches images before they are used, and tries again when a registry refuses or a connection breaks (ADR-0282, ADR-0298).
# An official image, such as postgres:17-alpine, comes from the first place that gives it, and is kept under the name that the files
# here use. One with the name of its registry, such as mcr.microsoft.com/dotnet/sdk:10.0, has only that one place.
# Without arguments it fetches all that the platform is built from.
set -euo pipefail

name=public.ecr.aws/docker/library
if [ $# = 0 ]; then
  mapfile -t dotnet < <(sed -n 's/^FROM \(mcr\.microsoft\.com[^ ]*\).*/\1/p' "$(dirname "$0")/Dockerfile.api")
  set -- postgres:17-alpine caddy:2-alpine node:24-alpine "${dotnet[@]}"
fi

for image in "$@"; do
  case "$image" in
    */*) places=${image%/*} kept=$image ;;
    # Amazon, Google's copy of Docker Hub, and Docker Hub itself: all three hold what Docker publishes.
    *) places=${IMAGE_PLACES:-$name mirror.gcr.io/library docker.io/library} kept=$name/$image ;;
  esac
  found=
  for round in 1 2 3; do
    [ "$round" = 1 ] || sleep "${IMAGE_PAUSE_SECONDS:-10}"
    for place in $places; do
      # What has arrived of an image stays, so the next try goes on from there.
      if timeout 240 docker pull --quiet "$place/${image##*/}"; then found=$place/${image##*/}; break 2; fi
      echo "$place does not give ${image##*/}" >&2
    done
  done
  [ -n "$found" ] || { echo "✗ $image: no registry gives it now" >&2; exit 1; }
  [ "$found" = "$kept" ] || docker tag "$found" "$kept"
done
