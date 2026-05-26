#!/usr/bin/env bash
# Delete GitHub Actions workflow runs, keeping only the N most recent.
#
# Requires: gh CLI authenticated (`brew install gh && gh auth login`).
#
# Usage:
#   ./cleanup-actions.sh                  # keeps the 2 newest runs on this repo
#   ./cleanup-actions.sh --keep 5         # keeps the 5 newest runs
#   ./cleanup-actions.sh --repo owner/name --keep 10
#   ./cleanup-actions.sh --yes            # skip confirmation prompt
#   ./cleanup-actions.sh --status all     # default: every status; "failure" / "cancelled" to narrow

set -euo pipefail

KEEP=2
REPO=""
STATUS=""
ASSUME_YES=0

while [[ $# -gt 0 ]]; do
    case "$1" in
        --keep)    KEEP="$2"; shift 2 ;;
        --repo)    REPO="$2"; shift 2 ;;
        --status)  STATUS="$2"; shift 2 ;;
        --yes|-y)  ASSUME_YES=1; shift ;;
        -h|--help)
            sed -n '2,/^$/p' "$0" | sed 's/^# \{0,1\}//'
            exit 0 ;;
        *)
            echo "Unknown argument: $1" >&2
            exit 1 ;;
    esac
done

# Default repo from the current git remote when --repo not provided.
if [[ -z "$REPO" ]]; then
    REMOTE_URL="$(git config --get remote.origin.url 2>/dev/null || true)"
    if [[ -z "$REMOTE_URL" ]]; then
        echo "No --repo given and no git remote.origin.url found. Pass --repo owner/name." >&2
        exit 1
    fi
    # Strip git@github.com: / https://github.com/ and trailing .git
    REPO="$(echo "$REMOTE_URL" | sed -E 's#^(git@github.com:|https://github.com/)##; s#\.git$##')"
fi

if ! command -v gh >/dev/null 2>&1; then
    echo "gh CLI not found. Install with: brew install gh" >&2
    exit 1
fi

if ! gh auth status >/dev/null 2>&1; then
    echo "gh not authenticated. Run: gh auth login" >&2
    exit 1
fi

echo "Repo:   $REPO"
echo "Keep:   $KEEP most recent run(s)"
[[ -n "$STATUS" ]] && echo "Status: $STATUS"

# Build the jq filter: sort newest first, drop the first $KEEP, return ids.
JQ_FILTER="sort_by(.createdAt) | reverse | .[${KEEP}:] | .[].databaseId"

# Optional status filter for the listing step.
LIST_ARGS=(--repo "$REPO" --limit 1000 --json databaseId,createdAt,status,conclusion,displayTitle)
[[ -n "$STATUS" ]] && LIST_ARGS+=(--status "$STATUS")

# Capture target ids first so we can show a preview and confirm.
# mapfile is bash 4+ only; macOS ships 3.2, so use a portable read loop.
TARGET_IDS=()
while IFS= read -r LINE; do
    [[ -n "$LINE" ]] && TARGET_IDS+=("$LINE")
done < <(gh run list "${LIST_ARGS[@]}" --jq "$JQ_FILTER")

if [[ "${#TARGET_IDS[@]}" -eq 0 ]]; then
    echo "Nothing to delete."
    exit 0
fi

echo
echo "About to delete ${#TARGET_IDS[@]} run(s)."
if [[ "$ASSUME_YES" -ne 1 ]]; then
    read -rp "Proceed? [y/N] " ANSWER
    [[ "$ANSWER" =~ ^[Yy]$ ]] || { echo "Aborted."; exit 0; }
fi

# Delete in parallel. xargs -P 8 keeps things quick without hammering the API.
printf '%s\n' "${TARGET_IDS[@]}" \
    | xargs -P 8 -I {} gh run delete --repo "$REPO" {} \
    && echo "Done."
