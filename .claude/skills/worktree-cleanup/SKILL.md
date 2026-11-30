---
name: worktree-cleanup
description: Clean up a git worktree and its local branch after a feature has been merged. Use after a PR is merged or a feature branch is no longer needed.
user-invocable: true
argument-hint: Optional worktree name or branch name. If omitted, shows a list to choose from.
---

# Worktree Cleanup

You are cleaning up a git worktree and its associated local branch after the feature has been merged or is no longer needed.

## Steps

1. **Determine which worktree to clean up.**

   If the user provides an argument, use it as the worktree name or branch name.

   If no argument is provided, first check if the current working directory is inside a worktree:
   ```bash
   # Get the main repo root and current working directory
   MAIN_ROOT=$(git worktree list | head -1 | awk '{print $1}')
   CWD=$(pwd)
   # In a linked worktree, the git dir differs from the common git dir
   [ "$(git rev-parse --absolute-git-dir)" != "$(git rev-parse --path-format=absolute --git-common-dir)" ] && echo "in a worktree: $(git rev-parse --show-toplevel)"
   ```
   If we're in a linked worktree (wherever it lives and however it was made), take its name from the folder and ask the user: "You're currently in worktree `<name>` — clean up this one?" If they confirm, use it. If they decline, fall through to the list.

   If not in a worktree (or user declined), list all worktrees and ask the user which one to remove:
   ```bash
   git worktree list
   ```
   Exclude the main worktree (the first entry, which is the primary repo checkout).

   If there are no worktrees to clean up, tell the user and stop.

2. **Check if we're currently inside the worktree** being removed.

   **If inside it, and this session entered it** (made it the way the root `CLAUDE.md`'s "Worktrees" section says): remove it that way, discarding changes (the user already confirmed). That releases the directory lock, removes the worktree, and switches the session back to the main repo. Then skip to step 3 (branch deletion), since the worktree directory is already gone.

   **If inside it, but this session started there** (someone or something else made it, so this session can't exit it): don't delete the folder this session is running in. Delete the branch only if it's safe (step 3), then tell the user to remove the worktree with whatever made it, or to run `git worktree remove <path>` from the main checkout once this session is closed. Stop there.

   **If NOT inside the worktree** (cleaning up a worktree from a previous session or one created manually):
   
   a. Make sure `pwd` is not inside the worktree path. If it is, `cd` to the main repo root first.
   
   b. Remove the worktree using git's worktree command:
   ```bash
   git worktree remove <path> --force
   ```
   If that fails due to permissions (common on Windows), fall back to manual removal:
   ```bash
   rm -rf <path>
   git worktree prune
   ```

3. **Delete the local branch** if it exists. Determine the branch name from the worktree or the user's input:
   ```bash
   git branch -d <branch-name>
   ```
   If `-d` fails because the branch isn't merged to HEAD (but is merged to its remote tracking branch), use `-D` after confirming with the user.

4. **Prune stale worktree references:**
   ```bash
   git worktree prune
   ```

5. **Show a summary** of what was cleaned up:
   - Worktree path removed
   - Branch deleted (if applicable)
   - Confirmation that everything is clean

## Important

- Always check we're not inside the worktree before removing it.
- Worktrees made by the `WorktreeCreate` hook live under `.claude/worktrees/vN-<name>`. Others may live anywhere and have any folder name; `git worktree list` is the source of truth.
- The branch name is typically `vN/topic/<name>` (or the older `vN/feature/<name>`).
- If the worktree directory doesn't exist but the git worktree ref is stale, `git worktree prune` handles it.
- Never delete the `main`, `dev`, or `master` branches.
