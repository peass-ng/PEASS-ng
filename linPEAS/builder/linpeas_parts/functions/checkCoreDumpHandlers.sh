# Title: Function - checkCoreDumpHandlers
# ID: checkCoreDumpHandlers
# Author: HT Bot
# Last Update: 31-12-2026
# Description: Read-only core_pattern/core_pipe_limit inventory and pipe-handler permission review.
# License: GNU GPL
# Version: 1.0
# Mitre: T1068
# Functions Used: print_3title, print_info
# Global Variables: $IAMROOT, $ROOT_FOLDER, $SEARCH_IN_FOLDER
# Initial Functions:
# Generated Global Variables: $cdh_pattern, $cdh_handler, $cdh_resolved, $cdh_path, $cdh_parent
# Fat linpeas: 0
# Small linpeas: 1

checkCoreDumpHandlers() {
  [ "$(uname -s 2>/dev/null)" = Linux ] || return 0
  [ "${ROOT_FOLDER:-/}" = / ] && [ -z "$SEARCH_IN_FOLDER" ] || return 0
  [ -r /proc/sys/kernel/core_pattern ] || return 0

  print_3title "Core dump configuration and pipe-handler review" "T1068"
  print_info "https://man7.org/linux/man-pages/man5/core.5.html"
  cdh_pattern="$(cat /proc/sys/kernel/core_pattern 2>/dev/null)"
  printf 'kernel.core_pattern: %s\n' "$cdh_pattern"
  printf 'kernel.core_pipe_limit: %s (0 means unlimited, not disabled)\n' "$(cat /proc/sys/kernel/core_pipe_limit 2>/dev/null || printf unknown)"
  if [ -z "$IAMROOT" ] && [ -w /proc/sys/kernel/core_pattern ]; then
    echo "Review: core_pattern appears writable by the current user (metadata only; no write attempted)."
  fi
  case "$cdh_pattern" in
    '|'*) ;;
    *) return 0 ;;
  esac
  echo "Pipe handlers normally run as root; a pipe alone is not a vulnerability and is not implicitly interpreted by a shell."
  echo "Paths below use the scanner's mount namespace; in containers they may not describe the host handler. Interpreter arguments/scripts require manual review."
  # Kernel command lines are whitespace-delimited. Never eval or run the handler.
  cdh_handler="$(printf '%s\n' "${cdh_pattern#|}" | awk '{print $1; exit}')"
  case "$cdh_handler" in
    ''|*%*) echo "Handler path requires manual review (empty or contains template expansions)."; return 0 ;;
    /*) ;;
    *) cdh_handler="/$cdh_handler" ;; # Relative handler paths are rooted at /.
  esac
  printf 'Pipe handler: %s\n' "$cdh_handler"
  cdh_resolved=""
  if command -v readlink >/dev/null 2>&1; then
    cdh_resolved="$(readlink -f "$cdh_handler" 2>/dev/null)"
  fi
  # Review both the configured entry and its target: a protected target does
  # not make a symlink in a writable directory safe.
  for cdh_path in "$cdh_handler" "$cdh_resolved"; do
    [ -n "$cdh_path" ] || continue
    case "$cdh_path" in
      /tmp/*|/var/tmp/*|/dev/shm/*|/run/user/*|/home/*)
        echo "Review: pipe handler is in a potentially unsafe location: $cdh_path" ;;
    esac
    [ -e "$cdh_path" ] || echo "Handler not visible here; verify the path in the initial mount namespace."
    # Root can normally write these paths; do not label that a privilege boundary.
    if [ -z "$IAMROOT" ]; then
      if [ -f "$cdh_path" ] && [ -w "$cdh_path" ]; then
        printf 'Review: pipe-handler file is writable by the current user: %s\n' "$cdh_path"
      fi
      # Only walk path components, never directory contents. Sticky directories
      # do not generally allow replacing another user's existing entry.
      while [ "$cdh_path" != / ]; do
        cdh_parent="${cdh_path%/*}"
        [ -n "$cdh_parent" ] || cdh_parent=/
        if [ -d "$cdh_parent" ] && [ -w "$cdh_parent" ] && [ -x "$cdh_parent" ]; then
          if [ ! -k "$cdh_parent" ] || { [ ! -L "$cdh_path" ] && [ -O "$cdh_path" ]; } \
            || { [ ! -e "$cdh_path" ] && [ ! -L "$cdh_path" ]; }; then
            printf 'Review: pipe-handler path component may be replaceable through writable directory: %s (entry: %s)\n' "$cdh_parent" "$cdh_path"
          fi
        fi
        cdh_path="$cdh_parent"
      done
    fi
    [ "$cdh_handler" != "$cdh_resolved" ] || break
  done
}
