# Title: Function - checkTraceFilterCVE202699236
# ID: checkTraceFilterCVE202699236
# Author: Chack Agent
# Last Update: 14-12-2026
# Description: Passively triage the Linux trace-event filter out-of-bounds access (CVE-2026-99236).
# License: GNU GPL
# Version: 1.1
# Mitre: T1068
# Functions Used: lp_version_lt, print_3title, print_info
# Global Variables: $ROOT_FOLDER, $SEARCH_IN_FOLDER
# Initial Functions:
# Generated Global Variables: $tf99236_release, $tf99236_base, $tf99236_fixed, $tf99236_perf, $tf99236_cfg, $tf99236_config, $tf99236_config_lines, $tf99236_config_state
# Fat linpeas: 0
# Small linpeas: 1

tf99236_upstream_status() {
  tf99236_base=${1%%-*}
  case "$tf99236_base" in
    *[!0-9.]*|''|.*|*..*|*.) printf '%s\n' unknown; return ;;
  esac
  case "$tf99236_base" in
    *.*.*) ;;
    *.*) tf99236_base="$tf99236_base.0" ;;
    *) printf '%s\n' unknown; return ;;
  esac
  if lp_version_lt "$tf99236_base" 4.17; then
    printf '%s\n' not-affected
    return
  fi
  if ! lp_version_lt "$tf99236_base" 7.4; then
    printf '%s\n' fixed
    return
  fi
  tf99236_fixed=
  case "$tf99236_base" in
    5.10.*) tf99236_fixed=5.10.273 ;;
    5.15.*) tf99236_fixed=5.15.224 ;;
    6.1.*) tf99236_fixed=6.1.191 ;;
    6.6.*) tf99236_fixed=6.6.161 ;;
    6.12.*) tf99236_fixed=6.12.115 ;;
    6.18.*) tf99236_fixed=6.18.60 ;;
    7.2.*) tf99236_fixed=7.2.14 ;;
    7.3.*) tf99236_fixed=7.3.1 ;;
  esac
  if [ -n "$tf99236_fixed" ] && ! lp_version_lt "$tf99236_base" "$tf99236_fixed"; then
    printf '%s\n' fixed
  else
    printf '%s\n' candidate
  fi
}

# The collected config contains only complete matching lines. Wrap it with
# newlines so shell patterns retain grep's exact line boundaries and priority.
tf99236_classify_config() {
  tf99236_config_lines="
$tf99236_config
"
  case "$tf99236_config_lines" in
    *'
# CONFIG_EVENT_TRACING is not set
'*|*'
# CONFIG_PERF_EVENTS is not set
'*|*'
CONFIG_EVENT_TRACING=n
'*|*'
CONFIG_PERF_EVENTS=n
'*) return 1 ;;
  esac
  case "$tf99236_config_lines" in *'
CONFIG_EVENT_TRACING=y
'*) ;;
    *) return 0 ;;
  esac
  case "$tf99236_config_lines" in *'
CONFIG_PERF_EVENTS=y
'*) tf99236_config_state='event tracing and perf enabled' ;;
  esac
  return 0
}

checkTraceFilterCVE202699236() {
  [ -z "$SEARCH_IN_FOLDER" ] && [ "${ROOT_FOLDER:-/}" = / ] || return 0
  [ "$(uname -s 2>/dev/null)" = Linux ] || return 0
  tf99236_release=$(uname -r 2>/dev/null) || return 0
  [ "$(tf99236_upstream_status "$tf99236_release")" = candidate ] || return 0

  # A self-targeted perf tracepoint can reach the parser without tracefs write access.
  # A counter with exclude_kernel=1 can still compile a filter at paranoid=2.
  # Higher values have distro-specific semantics, so avoid a positive there.
  tf99236_perf=$(cat /proc/sys/kernel/perf_event_paranoid 2>/dev/null)
  case "$tf99236_perf" in
    -[0-9]*|[0-9]*) ;;
    *) return 0 ;;
  esac
  [ "$tf99236_perf" -le 2 ] 2>/dev/null || return 0

  tf99236_config_state=unknown
  tf99236_config=
  for tf99236_cfg in "/boot/config-$tf99236_release" /proc/config.gz; do
    [ -r "$tf99236_cfg" ] || continue
    case "$tf99236_cfg" in
      *.gz) command -v gzip >/dev/null 2>&1 || continue
            tf99236_config=$(gzip -dc "$tf99236_cfg" 2>/dev/null | grep -E '^(CONFIG_EVENT_TRACING|CONFIG_PERF_EVENTS)=|^# CONFIG_(EVENT_TRACING|PERF_EVENTS) is not set$') ;;
      *) tf99236_config=$(grep -E '^(CONFIG_EVENT_TRACING|CONFIG_PERF_EVENTS)=|^# CONFIG_(EVENT_TRACING|PERF_EVENTS) is not set$' "$tf99236_cfg" 2>/dev/null) ;;
    esac
    [ -n "$tf99236_config" ] && break
  done
  tf99236_classify_config || return 0

  print_3title 'Trace-event filter CVE-2026-99236: local privilege-escalation candidate' 'T1068'
  print_info 'https://lists.openwall.net/linux-cve-announce/2026/11/02/4'
  printf 'Running kernel: %s (upstream candidate; distribution backport not verified)\n' "$tf99236_release"
  printf 'Unprivileged perf gate: kernel.perf_event_paranoid=%s (<=2; filter parser may remain reachable)\n' "$tf99236_perf"
  printf 'Kernel configuration: %s\n' "$tf99236_config_state"
  printf '%s\n' 'Check the running vendor kernel package for a backported fix; no filter or perf event was submitted.'
}
