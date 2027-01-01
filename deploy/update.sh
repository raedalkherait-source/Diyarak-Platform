#!/usr/bin/env bash
# Updates the platform on its server, and what it stands on (ADR-0263): backs up, takes the newest release and the newest
# fixes of PostgreSQL, Caddy, .NET and Node.js, and starts them. Any step that fails stops it, and before the last one the
# site goes on as it was. When the new one does not work, it goes back by itself (ADR-0309). Run it once a month, also when there is no new release (ADR-0171).
set -euo pipefail
cd "$(dirname "$0")/.."

compose() { docker compose -f deploy/compose.production.yaml --env-file deploy/.env "$@"; }
stop() { echo "✗ $1"; exit 1; }
health() { docker inspect --format '{{.State.Health.Status}}' "$(compose ps --quiet portal)" 2> /dev/null || true; }

wait_for_site() {
  local i
  for i in $(seq 60); do
    [ "$(health)" != healthy ] || return 0
    sleep "${UPDATE_PAUSE_SECONDS:-2}"
  done
  return 1
}

# What is running now is kept under another name, so that going back needs no build and no download.
built="api migrations portal"
keep_running() {
  local part image
  for part in $built; do
    image=$(docker inspect --format '{{.Image}}' "$(compose ps --all --quiet "$part")" 2> /dev/null) && [ -n "$image" ] &&
      docker tag "$image" "diyarak-$part:previous" || return 1
  done
}
forget_kept() { local part; for part in $built; do docker rmi "diyarak-$part:previous" > /dev/null 2>&1 || true; done; }

# The changes of the database that are in. Nothing when it does not answer.
schema() {
  compose exec -T backup psql -qtA -c 'SELECT count(*), max("MigrationId") FROM "__EFMigrationsHistory"' 2> /dev/null || true
}

go_back() { # <release>
  local part
  git reset --quiet --keep "$1" || return 1
  for part in $built; do docker tag "diyarak-$part:previous" "diyarak-$part:latest" || return 1; done
  compose up -d && wait_for_site
}

# What the new version said when it did not work, readable by its owner only.
reasons=deploy/failed-update.log

# The new version does not work. An earlier one may not understand a database that the new one has changed, and only a backup
# has the old one, without what people did since. That is for the owner to decide.
failed() { # <what> <release> <kept> <schema before>
  local by_hand="للرجوع إلى الإصدار السابق اتبع القسم 5 من الدليل، ورقمه: $2" now
  echo "✗ $1"
  # Going back replaces the containers, and their logs go with them.
  compose logs --no-color --tail 200 migrations api portal >> "$reasons" 2>&1 || true
  echo "  السبب محفوظ في $reasons"
  [ -n "$3" ] || stop "لم يُحفظ الإصدار السابق، فلا أستطيع الرجوع إليه وحدي. $by_hand"
  now=$(schema)
  [ -n "$4" ] && [ -n "$now" ] || stop "لا تجيب قاعدة البيانات، فلا أعرف هل غيّرها الإصدار الجديد، ولم أرجع وحدي. $by_hand"
  [ "$now" = "$4" ] || stop "غيّر الإصدار الجديد شكل قاعدة البيانات، فلم أرجع وحدي. $by_hand"
  echo "  الرجوع إلى ما كان يعمل…"
  go_back "$2" || stop "لم ينجح الرجوع وحده. $by_hand"
  forget_kept
  stop "لم ينجح التحديث، ورجع الموقع كما كان ويعمل الآن. لم يُحذف شيء من البيانات. أعد الأمر حين يصدر إصلاح."
}

# A function, because the pull replaces this file while bash still reads it.
update() {
  local before kept="" tables i
  [ "$(git branch --show-current)" = main ] ||
    stop "المجلد ليس على الإصدار الأخير، ربما بعد الرجوع إلى إصدار سابق (القسم 5 من الدليل). للعودة إليه: git checkout main"
  [ -z "$(git status --porcelain --untracked-files=no)" ] ||
    stop "في المجلد ملفات عُدّلت على الخادم، وقد يمحوها التحديث. لتراها: git status"

  echo "1/5 نسخة احتياطية…"
  compose exec -T backup sh /scripts/backup.sh once || stop "لم تنجح النسخة الاحتياطية، فلم يبدأ التحديث. راجع القسم 6 من الدليل."
  echo "2/5 الإصدار الجديد…"
  before=$(git rev-parse HEAD)
  git pull --quiet --ff-only || stop "لم ينزل الإصدار الجديد من GitHub. الموقع يعمل كما كان. أعد الأمر بعد قليل."
  echo "3/5 أحدث إصلاحات PostgreSQL وCaddy…"
  compose pull --quiet --ignore-buildable || stop "لم تنزل الإصلاحات. الموقع يعمل كما كان. أعد الأمر بعد قليل."
  # Before the build, which takes their names away.
  ! keep_running || kept=yes
  echo "4/5 بناء المنصة، وقد يستغرق دقائق…"
  compose build --quiet --pull || stop "لم ينجح البناء. الموقع يعمل كما كان. تأكد من المساحة الحرة: df -h . ثم أعد الأمر."
  echo "5/5 تشغيل الجديد…"
  tables=$(schema)
  # A container that Docker cannot start at all has no log, so what the start says is kept too.
  (umask 077; rm -f "$reasons"; : > "$reasons")
  compose up -d 2>&1 | tee "$reasons" || failed "لم يكتمل تشغيل الجديد." "$before" "$kept" "$tables"
  wait_for_site || failed "شُغّل الجديد، لكن الموقع لا يجيب." "$before" "$kept" "$tables"
  rm -f "$reasons"
  forget_kept
  # So that the review panel reminds the owner when the next one is late (ADR-0304). The backup container may just have been replaced.
  for i in $(seq 5); do
    compose exec -T backup sh /scripts/record-update.sh > /dev/null 2>&1 && break
    [ "$i" != 5 ] || echo "! لم يُسجَّل وقت هذا التحديث، فقد تذكّرك صفحة المراجعة به قبل موعده. الموقع يعمل."
    sleep "${UPDATE_PAUSE_SECONDS:-2}"
  done

  # What earlier releases left on the disk. Data, photos and backups are not touched.
  docker image prune -f > /dev/null && docker builder prune -f --filter until=168h > /dev/null || true
  echo
  if [ "$before" = "$(git rev-parse HEAD)" ]; then echo "✓ لا إصدار جديد للمنصة. نزلت أحدث الإصلاحات التي تقوم عليها."
  else echo "✓ حُدّثت المنصة. الإصدار السابق: $before"; fi
  echo "افحص الموقع الآن: bash deploy/check-live.sh"
}

update
exit
