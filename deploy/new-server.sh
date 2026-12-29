#!/usr/bin/env bash
# Turns an empty Ubuntu server into one that deploy/setup.sh accepts (ADR-0283): Docker, the fixes of Ubuntu by themselves,
# and memory on the disk for the build. Run it once as root. Safe to repeat: what is there already stays as it is.
set -euo pipefail

stop() { echo "✗ $1"; exit 1; }

[ "$(id -u)" = 0 ] || stop "يحتاج هذا الأمر صلاحية المدير: sudo bash deploy/new-server.sh"
. /etc/os-release
[ "${ID:-}" = ubuntu ] && [ "${VERSION_ID%%.*}" -ge 24 ] || stop "هذا الأمر لخادم Ubuntu 24.04 أو أحدث، وعلى هذا الخادم: ${PRETTY_NAME:-نظام آخر}."

export DEBIAN_FRONTEND=noninteractive
# A new server often installs its first fixes by itself, and only one program may do so at a time.
install() { apt-get -o DPkg::Lock::Timeout=600 install -y -qq "$@" > /dev/null; }

echo "1/4 البرامج الأساسية…"
{ apt-get -o DPkg::Lock::Timeout=600 update -qq && install git openssl curl ca-certificates dnsutils unattended-upgrades; } ||
  stop "لم تنزل البرامج. تأكد من اتصال الخادم بالإنترنت ثم أعد الأمر."

echo "2/4 Docker…"
if docker compose version > /dev/null 2>&1; then echo "  موجود من قبل."
else
  # Those of Ubuntu, so that its fixes arrive with all the others.
  install docker.io docker-compose-v2 docker-buildx || stop "لم يُثبَّت Docker. أعد الأمر، وإن تكرر فأرسل ما يظهر من: apt-get install docker.io"
fi
if [ -n "${SUDO_USER:-}" ] && [ "$SUDO_USER" != root ]; then usermod -aG docker "$SUDO_USER"; fi

echo "3/4 إصلاحات الأمان تلقائياً…"
# Some fixes work only after a restart: at 01:30 UTC, 4:30 in Damascus, and only when one waits. Docker then starts the platform.
cat > /etc/apt/apt.conf.d/52diyarak <<'CONF'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
Unattended-Upgrade::Automatic-Reboot "true";
Unattended-Upgrade::Automatic-Reboot-Time "01:30";
CONF

echo "4/4 ذاكرة احتياطية على القرص…"
if [ -n "$(swapon --show --noheadings)" ]; then echo "  موجودة من قبل."
elif [ -e /swapfile ]; then echo "! يوجد ملف /swapfile غير مستخدم، فلم يُغيَّر شيء."
# Written out where the disk cannot set space aside.
elif (umask 077; fallocate -l 2G /swapfile || dd if=/dev/zero of=/swapfile bs=1M count=2048 status=none) && mkswap /swapfile > /dev/null && swapon /swapfile; then
  echo "/swapfile none swap sw 0 0" >> /etc/fstab
else
  rm -f /swapfile
  echo "! لا يسمح هذا الخادم بها. قد يفشل البناء إن كانت ذاكرته أقل من 4 GB."
fi

echo
if command -v sshd > /dev/null && sshd -T 2> /dev/null | grep -qix "passwordauthentication yes"; then
  echo "! يمكن دخول الخادم بكلمة مرور، وهناك من يجرّب كلمات المرور على كل خادم. اختر كلمة طويلة جداً، أو ادخل بمفتاح SSH."
fi
echo "✓ الخادم جاهز. الخطوة التالية: bash deploy/setup.sh"
if [ -n "${SUDO_USER:-}" ] && [ "$SUDO_USER" != root ]; then echo "  قبلها اخرج من الخادم وادخل من جديد، ليستطيع $SUDO_USER استخدام Docker."; fi
