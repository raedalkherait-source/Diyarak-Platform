#!/usr/bin/env bash
# Tells the repository's owner about problems through one GitHub issue: opened with the first problem,
# commented on when the problems change, and closed when they end. GitHub sends an email for each.
# Usage: report.sh OWNER < problems
set -euo pipefail

owner=$1
label=site-down
problems=$(cat)
issue=$(gh issue list --state open --label "$label" --limit 1 --json number --jq '.[0].number // empty')

if [ -z "$problems" ]; then
  [ -z "$issue" ] || gh issue close "$issue" --comment "عاد كل شيء إلى العمل."
  exit 0
fi

if [ -z "$issue" ]; then
  gh label create "$label" --color B60205 --description "Opened by the site monitor" --force
  gh issue create --title "الموقع يحتاج إلى انتباهك" --label "$label" --assignee "$owner" --body "$problems

ماذا تفعل: القسم 7 في \`docs/runbooks/production-deployment.md\`. تُغلق هذه المشكلة وحدها حين يعود كل شيء إلى العمل."
  exit 0
fi

# The latest list of problems is the newest comment, or the issue itself.
known=$(gh issue view "$issue" --json body,comments --jq '(.comments[-1].body // .body)')
[ "$(grep '^- ' <<< "$known")" = "$problems" ] || gh issue comment "$issue" --body "$problems"
