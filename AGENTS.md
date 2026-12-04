# Agent instructions

## Branch hygiene

- **Use the configured default branch.** Check the repository setting; it may be `main`, `master`, or something else. Base ordinary work on it and merge approved changes back into it. Target release branches only when required. Respect reviews, checks, and branch protection.
- **Create only needed branches.** Check `git status` and worktrees first. Use one short-lived branch per change, reuse it for revisions, and preserve others' work. Avoid speculative or duplicate branches.
- **Clean up after a verified merge.** Confirm the changes landed, including after squash/rebase, and that no open PR or unmerged work needs the branch. Delete only your completed task's remote/local branch and worktree; prune stale refs. Never delete default, protected, shared, or unrelated branches.
- **Leave a clean environment.** Check for leftover branches, worktrees, and uncommitted changes. Clean up safely or explain what must remain; never merge or delete when authorization or safety is uncertain.

## chack-agent

- **Always use the latest chack-agent.** Reference it from `master` (`uses: carlospolop/chack-agent@master`, or `pip install "chack-agent @ git+https://github.com/carlospolop/chack-agent.git@master"`); never pin a commit or version.
- **Install opencode next to the CLI backends.** Any workflow that installs chack's CLI backends (codex, claude-code, copilot) also installs opencode with the version chack-agent's README names (currently `npm i -g opencode-ai@1.19.5`).

## PR and Orca worktree lifecycle

- Every requested repository change must result in a GitHub pull request against the configured default branch (a draft PR is fine while work continues). Do not treat a local commit, pushed task branch, or Orca worktree alone as completion; provide the PR URL. Do not push directly to the default branch unless explicitly authorized.
- If a task will not produce a PR, safely remove only its own task branch (local and remote) and Orca/git worktree after preserving valuable or uncommitted work. Do not leave abandoned branches or worktrees. If cleanup would risk data loss or affect someone else's work, report the blocker rather than deleting it or claiming completion.
- Keep the branch and worktree while its PR is open. After verifying the PR is merged, delete its task branch (remote and local) and Orca/git worktree and verify cleanup. Never delete default, protected, shared, unrelated, or dirty branches/worktrees; respect reviews, required checks, and branch protection.
