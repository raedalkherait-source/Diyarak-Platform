#!/usr/bin/env bash
# Sends one message with a made-up code through the provider in deploy/api.env, and says what the provider answered
# (ADR-0266). Each run is a paid message. Usage: test-sms.sh [+9639XXXXXXXX]; without a number the first moderator's.
# Uses the settings as they are in the file now, also when the platform still runs with earlier ones.
set -euo pipefail
cd "$(dirname "$0")/.."

[ -f deploy/api.env ] || { echo "✗ لا يوجد ملف deploy/api.env. ابدأ بالأمر: bash deploy/setup.sh"; exit 1; }
docker compose -f deploy/compose.production.yaml --env-file deploy/.env run --rm --no-deps -T api test-sms "$@"
