#!/usr/bin/env bash
# Verifies the cross-platform shadow projects against the current upstream/master, without touching the working tree.
#
# 1. Fetches upstream/master.
# 2. Checks it out into a throwaway worktree (local branches, including master, are not touched).
# 3. Copies src/xk and tests/xk into it, then builds and tests the shadow projects there.
#
# Failing here means an upstream change broke a seam or a stand-in: fix the seam before merging upstream.
# Usage: tests/xk/verify-upstream.sh
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
# The real path: on macOS mktemp answers below /var, a link to /private/var. MSBuild resolves references to the real path but
# not the project given to it, so a build started from the link does not find its references.
WORKTREE="$(cd "$(mktemp -d)" && pwd -P)/upstream-verify"

export XK_ARTIFACTS="${XK_ARTIFACTS:-$HOME/xk-artifacts}-upstream"

cd "$REPO"
git fetch upstream master

git worktree add --detach "$WORKTREE" upstream/master
trap 'git -C "$REPO" worktree remove --force "$WORKTREE"' EXIT

mkdir -p "$WORKTREE/src" "$WORKTREE/tests"
cp -r src/xk "$WORKTREE/src/"
cp -r tests/xk "$WORKTREE/tests/"

cd "$WORKTREE"
echo "Verifying shadow projects against upstream $(git rev-parse --short HEAD)"
bash tests/xk/run-tests.sh
