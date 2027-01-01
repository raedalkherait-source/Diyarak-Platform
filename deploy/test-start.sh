#!/usr/bin/env bash
# Tests deploy/start.sh with stand-ins for docker and for the scripts that it calls.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -r "$work"' EXIT
mkdir -p "$work/bin" "$work/site/deploy"
cp "$here/start.sh" "$work/site/deploy/"
cd "$work/site"
failed=0

# fails <step>: whether it is broken; "up-once" is broken the first time only.
cat > "$work/bin/docker" <<'D'
#!/usr/bin/env bash
case "$*" in
  *" up "*) echo up >> "$WORK/steps"; [ "$BROKEN" != up ] && { [ "$BROKEN" != up-once ] || [ "$(grep -cx up "$WORK/steps")" -gt 1 ]; } ;;
  inspect*) [ "$BROKEN" = health ] && echo starting || echo healthy ;;
  *record-update*) echo record >> "$WORK/steps"; [ "$BROKEN" != record ] ;;
esac
D
chmod +x "$work/bin/docker"
script() { printf '#!/bin/sh\necho %s >> "$WORK/steps"\n%s\n' "$1" "$2" > "deploy/$1.sh"; }
script setup 'echo "! a warning"; [ "$BROKEN" != setup ] || { echo "✗ a setting"; exit 1; }; echo "started by hand"'
script get-images '[ "$BROKEN" != images ]'
script check-live 'echo visited; [ "$BROKEN" != live ] && { [ "$BROKEN" != live-late ] || [ "$(grep -c check-live "$WORK/steps")" -gt 2 ]; }'
export WORK="$work" PATH="$work/bin:$PATH" START_PAUSE_SECONDS=0

# try <broken> <what> <status> <steps> <text that is there>
try() {
  local status=0 output steps
  : > "$work/steps"
  output=$(BROKEN=$1 bash deploy/start.sh 2>&1) || status=$?
  steps=$(uniq -c "$work/steps" | awk '{ print $2 ($1 > 1 ? "*" $1 : "") }' | xargs)
  if [ "$status" = "$3" ] && [ "$steps" = "$4" ] && [[ "$output" == *"$5"* ]] && [[ "$output" != *"by hand"* ]]; then echo "ok      $2"; return; fi
  echo "FAILED  $2: ended with $status after $steps, and said:"
  echo "$output"
  failed=1
}

try none "the platform starts, and the message is the next step" 0 "setup up record check-live" "test-email.sh"
try none "warnings about the settings are shown" 0 "setup up record check-live" "! a warning"
try setup "nothing starts with a wrong setting" 1 "setup" "✗ a setting"
try up-once "a registry that refuses is gone round" 0 "setup up get-images up record check-live" "visited"
try up "what cannot be built is said" 1 "setup up get-images up" "df -h"
try health "a site that does not answer is not visited" 1 "setup up" "logs --tail 50 api"
try live-late "the certificate may take a while" 0 "setup up record check-live*3" "test-email.sh"
try record "a start that cannot be recorded goes on, and says what that means" 0 "setup up record*3 check-live" "update.sh"
try live "what is wrong from outside is shown" 1 "setup up record check-live*12" "visited"
exit "$failed"
