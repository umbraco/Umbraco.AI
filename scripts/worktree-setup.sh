#!/bin/bash
# Worktree setup: copy local, gitignored files into a new git worktree.
#
# Copies every untracked, ignored file in the main checkout that matches a
# pattern in .worktreeinclude (gitignore syntax: globs, **, !, trailing /).
# Used by the Claude Code WorktreeCreate hook, and safe to run by hand or from
# any other tool that creates worktrees (for example Orca's "run on worktree
# create" setting).
#
# Usage:
#   scripts/worktree-setup.sh [<target-worktree> [<source-checkout>]]
#
#   <target-worktree>  Worktree to copy into. Default: the git worktree that
#                      contains the current directory.
#   <source-checkout>  Checkout to copy from. Default: the main checkout of
#                      this repository (the one that owns the shared .git dir).
#
# All messages go to stderr. The script never fails worktree creation: copy
# problems are reported as warnings and it exits 0.
#
# Cross-platform: handles Windows (Git Bash) and Unix path conversions.

set -e

to_unix_path() {
  if command -v cygpath &>/dev/null; then
    cygpath -u "$1"
  else
    echo "$1"
  fi
}

# --- Resolve target ---
if [[ -n "$1" ]]; then
  TARGET=$(to_unix_path "$1")
else
  TARGET=$(git rev-parse --show-toplevel 2>/dev/null) || {
    echo "worktree-setup: not inside a git worktree, pass the target path" >&2
    exit 1
  }
  TARGET=$(to_unix_path "$TARGET")
fi

if [[ ! -d "$TARGET" ]]; then
  echo "worktree-setup: target does not exist: $TARGET" >&2
  exit 1
fi
TARGET=$(cd "$TARGET" && pwd)

# --- Resolve source ---
if [[ -n "$2" ]]; then
  SOURCE=$(to_unix_path "$2")
else
  # The common git dir belongs to the main checkout: <main>/.git
  COMMON_DIR=$(git -C "$TARGET" rev-parse --path-format=absolute --git-common-dir 2>/dev/null) || {
    echo "worktree-setup: could not find the main checkout, pass the source path" >&2
    exit 1
  }
  SOURCE=$(dirname "$(to_unix_path "$COMMON_DIR")")
fi
SOURCE=$(cd "$SOURCE" && pwd)

if [[ "$SOURCE" == "$TARGET" ]]; then
  echo "worktree-setup: target is the main checkout, nothing to copy" >&2
  exit 0
fi

# --- Copy .worktreeinclude files ---
# git's own pattern engine applies the gitignore rules via --exclude-from.
INCLUDE_FILE="$SOURCE/.worktreeinclude"

if [[ ! -f "$INCLUDE_FILE" ]]; then
  echo "No .worktreeinclude file found - skipping file copy" >&2
  exit 0
fi

file_list=$(git -C "$SOURCE" ls-files --others --ignored --exclude-from="$INCLUDE_FILE" 2>/dev/null) || true

if [[ -z "$file_list" ]]; then
  echo "No files matched .worktreeinclude patterns" >&2
  exit 0
fi

count=$(echo "$file_list" | wc -l | tr -d ' ')
echo "Copying $count file(s) from .worktreeinclude..." >&2

# Bulk copy via tar (fast even for thousands of files, handles paths with spaces)
git -C "$SOURCE" ls-files -z --others --ignored --exclude-from="$INCLUDE_FILE" 2>/dev/null | \
  tar -C "$SOURCE" --null -T - -cf - 2>/dev/null | \
  tar -C "$TARGET" -xf - 2>/dev/null || \
  echo "Warning: some files could not be copied" >&2

# Summary: group by top-level directory, show root files individually
echo "$file_list" | awk -F/ '{print ($2 ? $1"/" : $0)}' | sort | uniq -c | \
  while read -r cnt path; do
    if [[ "$cnt" -eq 1 && "$path" != */ ]]; then
      echo "  + $path" >&2
    else
      echo "  + $path ($cnt files)" >&2
    fi
  done || true

exit 0
