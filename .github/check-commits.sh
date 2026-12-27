#!/usr/bin/env bash
# Checks that every commit of a range follows CONTRIBUTING.md: .github/check-commits.sh origin/main..HEAD
set -euo pipefail

types='feat|fix|docs|test|refactor|perf|build|ci|chore|revert'
scopes='core|cli|server|web|client|contract|data|deploy|deps|deps-dev'
pattern="^($types)(\(($scopes)\))?!?: [^ ].*[^.]$"

range="${1:?usage: check-commits.sh <from>..<to>}"
subjects=$(git log --format='%h %s' "$range")
failed=0
while read -r hash subject; do
  [ -z "$hash" ] && continue
  if ! [[ "$subject" =~ $pattern ]]; then
    echo "$hash does not follow the convention: $subject"
    failed=1
  fi
done <<< "$subjects"

[ "$failed" -eq 0 ] && echo "Every commit follows the convention."
exit "$failed"
