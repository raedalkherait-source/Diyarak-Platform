#!/usr/bin/env bash
# Updates the platform on its server, and what it stands on (ADR-0263): backs up, takes the newest release and the newest
# fixes of PostgreSQL, Caddy, .NET and Node.js, and starts them. Any step that fails stops it, and before the last one the
# site goes on as it was. Run it once a month, also when there is no new release (ADR-0171).
set -euo pipefail
cd "$(dirname "$0")/.."

compose() { docker compose -f deploy/compose.production.yaml --env-file deploy/.env "$@"; }
stop() { echo "✗ $1"; exit 1; }
health() { docker inspect --format '{{.State.Health.Status}}' "$(compose ps --quiet portal)" 2> /dev/null || true; }

# A function, because the pull replaces this file while bash still reads it.
update() {
  local before i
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
  echo "4/5 بناء المنصة، وقد يستغرق دقائق…"
  compose build --quiet --pull || stop "لم ينجح البناء. الموقع يعمل كما كان. تأكد من المساحة الحرة: df -h . ثم أعد الأمر."
  echo "5/5 تشغيل الجديد…"
  compose up -d || stop "لم يكتمل التشغيل. انظر: docker compose -f deploy/compose.production.yaml --env-file deploy/.env ps
للرجوع إلى الإصدار السابق اتبع القسم 5 من الدليل، ورقمه: $before"
  for i in $(seq 60); do
    [ "$(health)" != healthy ] || break
    [ "$i" != 60 ] || stop "شُغّل الجديد، لكن الموقع لا يجيب. للرجوع إلى الإصدار السابق اتبع القسم 5 من الدليل، ورقمه: $before"
    sleep "${UPDATE_PAUSE_SECONDS:-2}"
  done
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
