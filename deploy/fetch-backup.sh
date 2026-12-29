#!/usr/bin/env bash
# Gets a backup from the place outside the server (ADR-0271), as the file that restore-server.sh reads. It needs the values of
# OFFSITE_* in deploy/.env. Usage: fetch-backup.sh [id], the newest copy unless named; "list" shows them.
set -euo pipefail
cd "$(dirname "$0")/.."

file=diyarak-backup.tar
offsite() { docker compose -f deploy/compose.production.yaml --env-file deploy/.env --profile offsite run --rm --no-deps -T offsite /scripts/offsite.sh "$@"; }
stop() { echo "✗ $1" >&2; exit 1; }

if [ "${1:-}" = list ]; then
  offsite list
  exit
fi

umask 077
trap 'rm -f "$file.part"' EXIT
offsite fetch "${1:-latest}" > "$file.part" && tar -tf "$file.part" > /dev/null ||
  stop "لم تصل النسخة. السبب في الأسطر السابقة: كلمة تشفير أخرى، أو مفتاح غير صالح، أو قرص ممتلئ."
mv "$file.part" "$file"

cat <<TEXT
✓ النسخة ${1:-الأحدث} في الملف $PWD/$file، وحجمها $(du -h "$file" | cut -f 1).
لاستعادة المنصة منها على خادم جديد:

bash deploy/restore-server.sh $file

ثم احذف الملف، ففيه بيانات المستخدمين: rm $file
TEXT
