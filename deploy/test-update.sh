#!/usr/bin/env bash
# Tests deploy/update.sh and deploy/save-backup.sh with real git repositories and a stand-in for docker.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -r "$work"' EXIT
mkdir -p "$work/bin" "$work/backups/db" "$work/backups/media/media-1"
echo dump > "$work/backups/db/diyarak-1.dump"
echo photo > "$work/backups/media/media-1/a.jpg"
echo id > "$work/backups/erased-accounts"
export WORK=$work PATH="$work/bin:$PATH" UPDATE_PAUSE_SECONDS=0 GIT_CONFIG_GLOBAL=/dev/null
export GIT_AUTHOR_NAME=test GIT_AUTHOR_EMAIL=test@test.test GIT_COMMITTER_NAME=test GIT_COMMITTER_EMAIL=test@test.test
failed=0

# Notes what it is asked, and fails at the step that is named in the file "broken". With "new-" before it, only until the earlier
# images are back in their place.
cat > "$work/bin/docker" <<'SH'
#!/bin/sh
case "$*" in
  *"backup.sh once"*) step=backup ;;
  *"exec -T backup sh -c"*) step=pack ;;
  *" pull "*) step=pull ;;
  *" build "*) step=build ;;
  *" up -d"*) step=up ;;
  *MigrationsHistory*) [ "$(cat "$WORK/broken")" != schema ] || exit 1; cat "$WORK/schema"; exit ;;
  *" logs "*) echo "the reason"; exit ;;
  *"{{.Image}}"*) [ "$(cat "$WORK/broken")" != new-kept ] || exit 1; echo sha256:running; exit ;;
  *":previous diyarak-"*) echo none > "$WORK/broken"; step=back ;;
  "tag sha256:running diyarak-"*":previous" | "rmi diyarak-"*) exit 0 ;;
  *record-update*) step=record ;;
  "inspect "*) step=health ;;
  *prune*) step=prune ;;
  *) exit 0 ;;
esac
[ "$step" = health ] || echo "$step" >> "$WORK/steps"
[ "$step" != up ] || [ "$(cat "$WORK/broken")" != new-changes ] || { echo "2|later" > "$WORK/schema"; exit 1; }
case "$(cat "$WORK/broken")" in "new-$step") [ "$step" != up ] || echo "Docker refuses" >&2; exit 1 ;; new-kept) [ "$step" != up ] || exit 1 ;; schema) [ "$step" != up ] || exit 1 ;; esac
[ "$(cat "$WORK/broken")" != "$step" ] || { [ "$step" != pack ] || echo cut; exit 1; }
[ "$step" != health ] || echo healthy
[ "$step" != pack ] || tar -cf - -C "$WORK/backups" db/diyarak-1.dump media/media-1 erased-accounts
SH
chmod +x "$work/bin/docker"

git init -q -b main "$work/github"
mkdir "$work/github/deploy"
cp "$here"/{update.sh,save-backup.sh,compose.production.yaml} "$work/github/deploy/"
cp "$here/../.gitignore" "$work/github/"
git -C "$work/github" add -A
git -C "$work/github" commit -qm first
git clone -q "$work/github" "$work/server"
cd "$work/server"
echo "PORTAL_DOMAIN=diyarak.example" > deploy/.env
echo deploy/.env >> .git/info/exclude
first=$(git rev-parse HEAD)
# The next release has another update.sh, which arrives while this one runs.
release() { { echo "echo WRONG FILE"; echo "exit 9"; } > "$work/github/deploy/update.sh"; git -C "$work/github" commit -qam next; }

run() { : > "$work/steps"; echo "1|first" > "$work/schema"; echo "$1" > "$work/broken"; shift; status=0; output=$(bash "$@" 2>&1) || status=$?; steps=$(xargs < "$work/steps"); }
# expect <what> <status> <steps> <text that is there>
expect() {
  if [ "$status" = "$2" ] && [ "$steps" = "$3" ] && [[ "$output" == *"$4"* ]]; then echo "ok      $1"; return; fi
  echo "FAILED  $1: ended with $status after '$steps', and said:"
  echo "$output"
  failed=1
}
at() { [ "$(git rev-parse HEAD)" = "$1" ] || { echo "FAILED  the release is not $1"; failed=1; }; }

run none deploy/update.sh
expect "an update without a new release" 0 "backup pull build up record prune prune" "لا إصدار جديد"
run record deploy/update.sh
expect "an update that cannot be recorded still ends well" 0 "backup pull build up record record record record record prune prune" "لم يُسجَّل"
release
run backup deploy/update.sh
expect "nothing changes when the backup fails" 1 "backup" "لم يبدأ التحديث"; at "$first"
echo "# mine" >> deploy/compose.production.yaml
run none deploy/update.sh
expect "files changed on the server are not overwritten" 1 "" "git status"; at "$first"
git checkout -q deploy/compose.production.yaml
git checkout -q --detach
run none deploy/update.sh
expect "an earlier release is not updated unasked" 1 "" "git checkout main"
git checkout -q main
mv "$work/github" "$work/away"
run none deploy/update.sh
expect "GitHub cannot be reached" 1 "backup" "أعد الأمر"; at "$first"
mv "$work/away" "$work/github"
run none deploy/update.sh
expect "a new release, although it replaces the running file" 0 "backup pull build up record prune prune" "الإصدار السابق: $first"
at "$(git -C "$work/github" rev-parse HEAD)"

# The new version does not work, and the site goes back by itself (ADR-0309).
back="ورجع الموقع كما كان ويعمل الآن"
for step in new-up new-health; do
  git reset -q --hard "$first"
  run "$step" deploy/update.sh
  expect "the site goes back after $step" 1 "backup pull build up back back back up" "$back"; at "$first"
  [ "$(git branch --show-current)" = main ] || { echo "FAILED  the next update would be refused"; failed=1; }
  reason="the reason"; [ "$step" != new-up ] || reason="Docker refuses the reason"
  [ "$(xargs < deploy/failed-update.log)" = "$reason" ] && [ "$(stat -c %a deploy/failed-update.log)" = 600 ] && [ -z "$(git status --porcelain)" ] ||
    { echo "FAILED  the reason is not kept"; git status --short; failed=1; }
done
run none deploy/update.sh
expect "and the next update is taken" 0 "backup pull build up record prune prune" "الإصدار السابق: $first"
[ ! -e deploy/failed-update.log ] || { echo "FAILED  the reason stays after an update that works"; failed=1; }
for step in new-changes new-kept schema; do
  git reset -q --hard "$first"
  run "$step" deploy/update.sh
  case $step in
    new-changes) expect "not when the new release changed the database" 1 "backup pull build up" "غيّر الإصدار الجديد شكل قاعدة البيانات" ;;
    new-kept) expect "not without the earlier images" 1 "backup pull build up" "لم يُحفظ الإصدار السابق" ;;
    schema) expect "not when the database does not answer" 1 "backup pull build up" "لا تجيب قاعدة البيانات" ;;
  esac
  [[ "$output" == *"ورقمه: $first"* ]] || { echo "FAILED  the release to go back to is not named"; failed=1; }
done

for step in pull build; do
  git reset -q --hard "$first"
  run "$step" deploy/update.sh
  case $step in
    pull) expect "the fixes do not arrive" 1 "backup pull" "يعمل كما كان" ;;
    build) expect "a failed build starts nothing" 1 "backup pull build" "يعمل كما كان" ;;
  esac
done

run none deploy/save-backup.sh
expect "a backup becomes one file" 0 "backup pack" "@diyarak.example:$PWD/diyarak-backup.tar ."
[ "$(stat -c %a diyarak-backup.tar)" = 600 ] || { echo "FAILED  others can read the file"; failed=1; }
[ "$(tar -tf diyarak-backup.tar | xargs)" = "db/diyarak-1.dump media/media-1/ media/media-1/a.jpg erased-accounts" ] || { echo "FAILED  the file does not hold everything"; failed=1; }
for step in backup pack; do
  echo earlier > diyarak-backup.tar
  run "$step" deploy/save-backup.sh
  [ "$status" = 1 ] && [ "$(cat diyarak-backup.tar)" = earlier ] && [ ! -e diyarak-backup.tar.part ] && echo "ok      the earlier file stays when this fails: $step" ||
    { echo "FAILED  $step: $output"; failed=1; }
done
echo none > "$work/broken"
bash deploy/save-backup.sh - 2> /dev/null | tar -t > /dev/null && echo "ok      the same through ssh" || { echo "FAILED  through ssh"; failed=1; }

exit "$failed"
