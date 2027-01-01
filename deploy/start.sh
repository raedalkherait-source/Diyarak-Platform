#!/usr/bin/env bash
# Starts the platform for the first time, or again with changed settings (ADR-0285): checks the settings, builds, waits until
# the site answers, and visits it from outside. Safe to repeat. A new release is for deploy/update.sh, which backs up first.
set -euo pipefail
cd "$(dirname "$0")/.."

compose() { docker compose -f deploy/compose.production.yaml --env-file deploy/.env "$@"; }
stop() { echo "✗ $1"; exit 1; }
health() { docker inspect --format '{{.State.Health.Status}}' "$(compose ps --quiet portal)" 2> /dev/null || true; }
pause=${START_PAUSE_SECONDS:-10}

echo "1/4 فحص الإعدادات…"
checked=$(bash deploy/setup.sh 2>&1) || { echo "$checked"; exit 1; }
grep '^!' <<< "$checked" || true

echo "2/4 بناء المنصة وتشغيلها. أول مرة هي الأطول، وقد تحتاج دقائق كثيرة…"
if ! compose up -d --build --quiet-pull; then
  # A registry may refuse for a while; two others hold the same images (ADR-0282).
  echo "  لم يكتمل. محاولة ثانية بعد طلب الصور من مصادر أخرى…"
  bash deploy/get-images.sh > /dev/null || stop "لم تنزل الصور من أي مصدر. تأكد من اتصال الخادم بالإنترنت ثم أعد: bash deploy/start.sh"
  compose up -d --build --quiet-pull ||
    stop "لم يكتمل التشغيل، والسبب في السطور السابقة. تأكد أيضاً من المساحة الحرة: df -h . ثم أعد: bash deploy/start.sh"
fi

echo "3/4 انتظار الموقع…"
for i in $(seq 30); do
  [ "$(health)" != healthy ] || break
  [ "$i" != 30 ] || { compose ps --all; stop "لا يجيب الموقع بعد. انظر أي جزء ليس healthy، ثم سجله: docker compose -f deploy/compose.production.yaml --env-file deploy/.env logs --tail 50 api"; }
  sleep "$pause"
done
# A first start has the newest of everything, so it counts as an update, and the review panel reminds of the next one (ADR-0304).
for i in 1 2 3; do
  compose exec -T backup sh /scripts/record-update.sh first > /dev/null 2>&1 && break
  [ "$i" != 3 ] || echo "! لم يُسجَّل وقت التشغيل، فلن تذكّرك صفحة المراجعة بالتحديث قبل أول bash deploy/update.sh."
  sleep "$pause"
done

echo "4/4 زيارة الموقع كما يصل إليه الزوار. قد تحتاج شهادة الأمان دقائق…"
for i in $(seq 12); do
  if seen=$(bash deploy/check-live.sh); then
    echo "$seen"
    echo
    echo "الخطوة التالية رسالة تجربة إلى بريدك: bash deploy/test-email.sh"
    exit 0
  fi
  [ "$i" = 12 ] || sleep "$pause"
done
echo "$seen"
exit 1
