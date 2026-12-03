#!/usr/bin/env bash
# Reads the table of stored credentials in a Markdown file, such as docs/credentials.md, and fails,
# naming each one, when a credential has expired or expires within the given number of days, or
# when its expiry is neither a date nor Doesn't expire. pipelines/check-credential-expiry.yml runs
# it every Monday, so its failure emails the developer.
#
# Usage: check-credential-expiry.sh FILE DAYS

set -euo pipefail

if [[ "$#" -ne 2 ]]; then
  echo "##vso[task.logissue type=error]Usage: check-credential-expiry.sh FILE DAYS"
  exit 1
fi

file="$1"
days="$2"

if ! [[ "$days" =~ ^(0|[1-9][0-9]*)$ ]] || [[ "${#days}" -gt 4 ]] || [[ "$days" -gt 3650 ]]; then
  echo "##vso[task.logissue type=error]The days must be a whole number from 0 to 3650, and are $days"
  exit 1
fi

if [[ ! -f "$file" ]]; then
  echo "##vso[task.logissue type=error]$file doesn't exist"
  exit 1
fi

# The first table whose header's first cell is Credential and last cell is Expires: one line per
# row after the separator, up to the first line that isn't a table row, as name, a tab, and expiry
rows="$(awk '
  function trim(s) { sub(/^[ \t]+/, "", s); sub(/[ \t]+$/, "", s); return s }
  state == 2 {
    if ($0 !~ /^[ \t]*\|/) exit
    line = $0
    sub(/[ \t]+$/, "", line)
    sub(/^[ \t]*\|/, "", line)
    sub(/\|$/, "", line)
    n = split(line, cells, "|")
    name = cells[1]
    gsub(/\*\*/, "", name)
    gsub(/`/, "", name)
    print trim(name) "\t" trim(cells[n])
    next
  }
  state == 1 { state = 2; next }
  /^[ \t]*\|/ {
    line = $0
    sub(/[ \t]+$/, "", line)
    sub(/^[ \t]*\|/, "", line)
    sub(/\|$/, "", line)
    n = split(line, cells, "|")
    if (trim(cells[1]) == "Credential" && trim(cells[n]) == "Expires") state = 1
  }
' "$file")"

if [[ -z "$rows" ]]; then
  echo "##vso[task.logissue type=error]$file lists no credentials: it needs a table whose header starts with Credential and ends with Expires, with a row for each credential"
  exit 1
fi

today="$(date -u +%F)"
today_seconds="$(date -u -d "$today" +%s)"
total=0
failed=0

while IFS=$'\t' read -r name expiry; do
  total=$((total + 1))

  if [[ "$expiry" = "Doesn't expire" ]]; then
    continue
  fi

  if ! [[ "$expiry" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}$ ]] \
    || [[ "$(date -u -d "$expiry" +%F 2>/dev/null || true)" != "$expiry" ]]; then
    echo "##vso[task.logissue type=error]$name has the expiry $expiry, which is neither a date such as 2027-01-04 nor Doesn't expire. Fix its row in $file."
    failed=$((failed + 1))
    continue
  fi

  expiry_seconds="$(date -u -d "$expiry" +%s)"
  left=$(((expiry_seconds - today_seconds) / 86400))

  if [[ "$left" -lt 0 ]]; then
    echo "##vso[task.logissue type=error]$name expired on $expiry. Renew it, then update its date in $file."
    failed=$((failed + 1))
  elif [[ "$left" -le "$days" ]]; then
    echo "##vso[task.logissue type=error]$name expires on $expiry, in $left days. Renew it, then update its date in $file."
    failed=$((failed + 1))
  fi
done <<< "$rows"

if [[ "$failed" -gt 0 ]]; then
  echo "Checked $total credentials, and $failed need attention."
  exit 1
fi

echo "Checked $total credentials, and none expires within $days days."
