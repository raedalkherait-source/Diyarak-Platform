#!/usr/bin/env bash
# Runs these tests in Playwright's own image, which has its browsers and everything that they need (ADR-0268). The API,
# the portal and the database are those of this machine. Usage: in-container.sh [arguments of playwright test]
set -euo pipefail
cd "$(dirname "$0")"

root=$(cd ../.. && pwd)
dotnet=$(dirname "$(readlink -f "$(command -v dotnet)")")
# The image and the package have to be of one version.
version=$(node -p "require('./package.json').devDependencies.playwright")
command=(npm test)
[ $# = 0 ] || command=(npx playwright test "$@")

exec docker run --rm --init --ipc host --network host --user "$(id -u):$(id -g)" \
  --volume "$root:$root" --volume "$dotnet:$dotnet:ro" --workdir "$PWD" \
  --env HOME=/tmp --env DOTNET="$dotnet" --env CI --env BROWSER --env REVIEW --env ConnectionStrings__Postgres \
  "mcr.microsoft.com/playwright:v$version-noble" \
  bash -c 'export PATH="$PATH:$DOTNET"; exec "$@"' - "${command[@]}"
