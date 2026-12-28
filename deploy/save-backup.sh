#!/usr/bin/env bash
# Backs up now, and puts the backup into one file for a place outside the server (ADR-0263), which restore-server.sh reads.
# Usage: save-backup.sh [file], diyarak-backup.tar unless named; "-" writes it to the output, for ssh.
set -euo pipefail
cd "$(dirname "$0")/.."

file=${1:-diyarak-backup.tar}
compose() { docker compose -f deploy/compose.production.yaml --env-file deploy/.env "$@"; }
stop() { echo "✗ $1" >&2; exit 1; }
pack() {
  compose exec -T backup sh -c 'cd /backups && tar -cf - "$(ls -d db/*.dump | tail -n 1)" "$(ls -d media/media-* | tail -n 1)" $(ls erased-accounts 2> /dev/null)'
}

compose exec -T backup sh /scripts/backup.sh once >&2 || stop "لم ينجح أخذ النسخة، فلم يُكتب ملف. السبب في الأسطر السابقة، وغالباً امتلأ القرص أو توقفت المنصة."
if [ "$file" = - ]; then
  pack
  exit
fi

# Everybody's data: for this user only. The earlier file stays until the new one is whole.
umask 077
trap 'rm -f "$file.part"' EXIT
pack > "$file.part" && tar -tf "$file.part" > /dev/null || stop "لم يكتمل ملف النسخة. تأكد من المساحة الحرة: df -h ."
mv "$file.part" "$file"

path=$(realpath "$file")
cat <<TEXT
✓ النسخة في الملف $path، وحجمها $(du -h "$file" | cut -f 1).
انقلها الآن إلى جهازك. نفّذ هذا على جهازك، لا على الخادم:

scp $(id -un)@$(sed -n 's/^PORTAL_DOMAIN=//p' deploy/.env):$path .

ثم احذفها من الخادم: rm $path
TEXT
