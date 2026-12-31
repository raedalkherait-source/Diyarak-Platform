#!/usr/bin/env bash
# Tests deploy/get-images.sh with a stand-in for docker that refuses as often as it is told to.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -r "$work"' EXIT
mkdir "$work/bin"
cat > "$work/bin/docker" <<'DOCKER'
#!/usr/bin/env bash
echo "$1 ${*:2}" | sed 's/ --quiet//' >> "$WORK/calls"
[ "$1" = pull ] || exit 0
# refusals holds a pattern and how many pulls that match it fail.
while read -r pattern times; do
  [[ "$3" == $pattern ]] || continue
  seen=$(grep -c "^pull $3\$" "$WORK/calls")
  [ "$seen" -gt "$times" ] || exit 1
done < "$WORK/refusals"
DOCKER
chmod +x "$work/bin/docker"
export WORK=$work PATH="$work/bin:$PATH" IMAGE_PAUSE_SECONDS=0
failed=0

# try <what> <refusals> <status> <calls> <image>...
try() {
  local what=$1 refusals=$2 expected=$3 calls=$4 status=0
  shift 4
  printf '%s' "$refusals" > "$work/refusals"
  : > "$work/calls"
  bash "$here/get-images.sh" "$@" > "$work/output" 2>&1 || status=$?
  if [ "$status" = "$expected" ] && [ "$(cat "$work/calls")" = "$calls" ]; then echo "ok      $what"; return; fi
  echo "FAILED  $what: ended with $status, and called:"
  cat "$work/calls" "$work/output"
  failed=1
}

aws=public.ecr.aws/docker/library google=mirror.gcr.io/library hub=docker.io/library browser=mcr.microsoft.com/playwright:v1-noble
try "the first place gives it" "" 0 "pull $aws/a:1" a:1
try "the next place gives it, under the same name" "$aws/* 9"$'\n' 0 "pull $aws/a:1
pull $google/a:1
tag $google/a:1 $aws/a:1" a:1
try "all places refuse once" "* 1"$'\n' 0 "pull $aws/a:1
pull $google/a:1
pull $hub/a:1
pull $aws/a:1" a:1
try "an image with one place is asked for again there" "* 2"$'\n' 0 "pull $browser
pull $browser
pull $browser" "$browser"
try "a place that keeps refusing ends it" "* 9"$'\n' 1 "pull $browser
pull $browser
pull $browser" "$browser" a:1
try "without arguments all that the platform is built from" "" 0 "$(
  printf 'pull %s\n' "$aws"/{postgres:17,caddy:2,node:24}-alpine
  grep -o '^FROM mcr[^ ]*' "$here/Dockerfile.api" | sed 's/^FROM/pull/')"
exit "$failed"
