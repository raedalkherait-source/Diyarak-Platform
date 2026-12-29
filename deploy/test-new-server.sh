#!/usr/bin/env bash
# Tests deploy/new-server.sh in an empty Ubuntu, with the real packages. A container sees the
# memory on the disk of its host, which on GitHub is /swapfile too, so swapon and mkswap are stand-ins.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
server=diyarak-new-server-$$
trap 'docker rm --force "$server" > /dev/null 2>&1 || true' EXIT
bash "$here/get-images.sh" ubuntu:24.04 > /dev/null
docker run --detach --name "$server" --volume "$here:/site/deploy:ro" public.ecr.aws/docker/library/ubuntu:24.04 sleep 900 > /dev/null
failed=0
on() { docker exec "$@"; }
ok() { if [ "$2" = 0 ]; then echo "ok      $1"; else echo "FAILED  $1"; failed=1; fi; }
run() { status=0; output=$(on "$@" bash /site/deploy/new-server.sh 2>&1) || status=$?; }
check() { local what=$1 result=0; shift; on "$server" sh -c "$*" > /dev/null 2>&1 || result=1; ok "$what" "$result"; }
said() { [[ "$output" == *"$2"* ]] && ok "$1" 0 || { ok "$1" 1; echo "$output"; }; }

run --user nobody "$server"
[ "$status" = 1 ] && said "somebody without the rights is told so" "sudo bash"
on "$server" sh -c 'cp /etc/os-release /tmp/kept && rm /etc/os-release && printf "ID=debian\nVERSION_ID=\"13\"\nPRETTY_NAME=Debian\n" > /etc/os-release'
run "$server"
[ "$status" = 1 ] && said "another system is refused" "Debian"
on "$server" sh -c 'cp /tmp/kept /etc/os-release; printf "%s\n" "#!/bin/sh" "case \$1 in --show) cat /tmp/swap 2> /dev/null || true ;; *) echo \$1 > /tmp/swap ;; esac" > /usr/local/bin/swapon; chmod +x /usr/local/bin/swapon; ln -s /bin/true /usr/local/bin/mkswap; useradd admin'

run --env SUDO_USER=admin "$server"
ok "an empty server is prepared" "$status"
[ "$status" = 0 ] || echo "$output"
said "the next step is named" "bash deploy/setup.sh"
check "Docker with Compose and its builder is there" "command -v dockerd && docker compose version && docker buildx version"
check "the user may use Docker" "id -nG admin | grep -qw docker"
check "what setup.sh needs is there" "command -v git && command -v openssl && command -v getent && command -v dig"
check "fixes are installed by themselves" 'apt-config dump | grep -q "APT::Periodic::Unattended-Upgrade \"1\"" && apt-config dump | grep -q "Automatic-Reboot \"true\"" && command -v unattended-upgrade'
check "the memory on the disk comes back after a restart, and nobody else reads it" 'grep -c "^/swapfile " /etc/fstab | grep -qx 1 && [ "$(stat -c %a /swapfile)" = 600 ]'

[ "$failed" = 0 ] || { echo "$output"; on "$server" sh -c "ls -l /swapfile; cat /etc/fstab; df -h /"; }
run "$server"
ok "a second time it succeeds" "$status"
check "and changes nothing" 'grep -c "^/swapfile " /etc/fstab | grep -qx 1'
exit "$failed"
