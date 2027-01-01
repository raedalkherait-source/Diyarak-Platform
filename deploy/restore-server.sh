#!/usr/bin/env bash
# Brings the accounts, listings and photos of a lost server to a new one, from the file that the guide lets the owner keep
# elsewhere (ADR-0262). Usage: restore-server.sh diyarak-backup.tar, on a server where the platform runs and nobody has
# signed in yet. Where somebody has, it changes nothing without the word "replace" after the file.
set -euo pipefail
cd "$(dirname "$0")/.."

file=${1:?اكتب اسم ملف النسخة: bash deploy/restore-server.sh diyarak-backup.tar}
image=public.ecr.aws/docker/library/postgres:17-alpine
compose() { docker compose -f deploy/compose.production.yaml --env-file deploy/.env "$@"; }
stop() { echo "✗ $1"; exit 1; }

[ -f "$file" ] || stop "لا يوجد ملف باسم $file في هذا المجلد: $PWD"
# All of it is read, so a file that was cut off on its way is noticed before anything changes.
names=$(tar -tf "$file" 2> /dev/null) || stop "الملف $file غير مكتمل أو ليس ملف نسخة. انقله إلى الخادم من جديد."
dump=$(grep -E '^db/[^/]+\.dump$' <<< "$names" | tail -n 1) || stop "لا توجد قاعدة بيانات في $file."
photos=$(grep -oE '^media/media-[^/]+' <<< "$names" | tail -n 1) || stop "لا توجد صور في $file."

people=$(compose exec -T backup psql -qtAc "SELECT count(*) FROM identity.email_accounts" 2> /dev/null) ||
  stop "المنصة لا تعمل على هذا الخادم بعد. شغّلها أولاً كما في القسم 3 من الدليل، ثم أعد هذا الأمر."
[ "$people" = 0 ] || [ "${2:-}" = replace ] ||
  stop "في هذا الخادم حسابات: $people، ولم أغيّر شيئاً. إن كان خادماً جديداً ولم يدخله غيرك فأعد الأمر مع كلمة replace في آخره:
bash deploy/restore-server.sh $file replace"

echo "أنقل النسخة ${dump#db/} إلى الخادم…"
docker run --rm -i -v diyarak_backups:/backups "$image" tar -xf - -C /backups < "$file"

compose stop api portal
# Whatever happens, the site does not stay off.
trap 'compose up -d portal' EXIT
compose exec -T backup sh /scripts/backup.sh restore "/backups/$dump"
docker run --rm -v diyarak_media:/media -v diyarak_backups:/backups:ro "$image" cp -a "/backups/$photos/." /media/
trap - EXIT
# The migrations run first, for a backup of an earlier release.
compose up -d portal
# The newest backup is still the one of the empty server. Copies outside the server go on from here (ADR-0271).
compose exec -T backup sh /scripts/backup.sh once || echo "! لم تنجح النسخة الاحتياطية الجديدة. يعيدها الخادم بنفسه خلال يوم."
compose exec -T backup touch /backups/.offsite-ours
# The database came with the time of the old server's last update. This one was built new (ADR-0304).
compose exec -T backup sh /scripts/record-update.sh > /dev/null || true

people=$(compose exec -T backup psql -qtAc "SELECT count(*) FROM identity.email_accounts")
listings=$(compose exec -T backup psql -qtAc "SELECT count(*) FROM market.listings")
cat <<TEXT

✓ عادت المنصة من النسخة ${dump#db/}: الحسابات $people، والإعلانات $listings، ومعها الصور.
بقي عليك:
1. افحص الموقع: bash deploy/check-live.sh
2. ادخل ببريد مشرف وافتح /admin. ما قررته الإدارة بعد وقت النسخة يجب أن يُعاد.
3. احذف ملف النسخة من هذا المجلد بعد التأكد، ففيه بيانات المستخدمين: rm $file
TEXT
