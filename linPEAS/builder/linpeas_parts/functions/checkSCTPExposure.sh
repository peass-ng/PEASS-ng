# Title: Functions - checkSCTPExposure
# ID: checkSCTPExposure
# Author: HT Bot
# Last Update: 30-12-2026
# Description: Read-only SCTP runtime, build and loading-policy inventory for kernel attack-surface review, including nginx2root.
# License: GNU GPL
# Version: 1.0
# Mitre: T1068
# Functions Used: print_3title, print_info
# Global Variables: $E, $ROOT_FOLDER, $SEARCH_IN_FOLDER, $SED_YELLOW
# Initial Functions:
# Generated Global Variables: $sctpa_root, $sctpa_kernel, $sctpa_runtime, $sctpa_build, $sctpa_config, $sctpa_config_data, $sctpa_module, $sctpa_modules_disabled, $sctpa_rule
# Fat linpeas: 0
# Small linpeas: 1

checkSCTPExposure() {
  [ "$(uname -s 2>/dev/null)" = "Linux" ] || return 0
  [ -z "$SEARCH_IN_FOLDER" ] || return 0

  sctpa_root="${ROOT_FOLDER:-/}"
  case "$sctpa_root" in */) ;; *) sctpa_root="${sctpa_root}/" ;; esac
  sctpa_kernel="$(cat "${sctpa_root}proc/sys/kernel/osrelease" 2>/dev/null)"
  if [ -z "$sctpa_kernel" ] && [ "$sctpa_root" = / ]; then
    sctpa_kernel="$(uname -r 2>/dev/null)"
  fi

  sctpa_runtime="unknown (no visible runtime evidence)"
  if grep -q '^sctp[[:space:]]' "${sctpa_root}proc/modules" 2>/dev/null; then
    sctpa_runtime="loaded module"
  elif grep -Eq '^SCTP(v6)?[[:space:]]' "${sctpa_root}proc/net/protocols" 2>/dev/null; then
    sctpa_runtime="registered in the current network namespace"
  elif [ -d "${sctpa_root}sys/module/sctp" ]; then
    sctpa_runtime="present in sysfs (loaded or built-in)"
  fi

  sctpa_config_data=""
  for sctpa_config in \
    "${sctpa_root}boot/config-${sctpa_kernel}" \
    "${sctpa_root}proc/config.gz" \
    "${sctpa_root}lib/modules/${sctpa_kernel}/config"; do
    [ -r "$sctpa_config" ] || continue
    case "$sctpa_config" in
      *.gz)
        if command -v gzip >/dev/null 2>&1; then
          sctpa_config_data="$(gzip -cd "$sctpa_config" 2>/dev/null | grep -E '^(CONFIG_IP_SCTP=|# CONFIG_IP_SCTP is not set$)')"
        fi
        ;;
      *) sctpa_config_data="$(grep -E '^(CONFIG_IP_SCTP=|# CONFIG_IP_SCTP is not set$)' "$sctpa_config" 2>/dev/null)" ;;
    esac
    [ -n "$sctpa_config_data" ] && break
  done

  sctpa_build="unknown"
  case "$sctpa_config_data" in
    CONFIG_IP_SCTP=y) sctpa_build="built-in" ;;
    CONFIG_IP_SCTP=m) sctpa_build="module configured (loading unverified)" ;;
    CONFIG_IP_SCTP=n|'# CONFIG_IP_SCTP is not set') sctpa_build="disabled in kernel config" ;;
  esac
  if [ "$sctpa_build" = unknown ] && [ -n "$sctpa_kernel" ]; then
    if grep -Eq '(^|/)sctp\.ko(\.(gz|xz|zst))?$' "${sctpa_root}lib/modules/${sctpa_kernel}/modules.builtin" 2>/dev/null; then
      sctpa_build="built-in"
    elif grep -Eq '(^|/)sctp\.ko(\.(gz|xz|zst))?:' "${sctpa_root}lib/modules/${sctpa_kernel}/modules.dep" 2>/dev/null; then
      sctpa_build="module installed (loading unverified)"
    elif [ "$sctpa_root" = / ] && command -v modinfo >/dev/null 2>&1; then
      sctpa_module="$(modinfo -F filename sctp 2>/dev/null)"
      case "$sctpa_module" in
        '(builtin)') sctpa_build="built-in" ;;
        /*) sctpa_build="module installed (loading unverified)" ;;
      esac
    fi
  fi

  print_3title "SCTP kernel attack surface (nginx2root review)" "T1068"
  print_info "https://xint.io/blog/nginx2root-remote-code-execution"
  printf 'SCTP runtime: %s; build support: %s\n' "$sctpa_runtime" "$sctpa_build"
  sctpa_modules_disabled="$(cat "${sctpa_root}proc/sys/kernel/modules_disabled" 2>/dev/null)"
  printf 'kernel.modules_disabled: %s (1 prevents future module loading only)\n' "${sctpa_modules_disabled:-unknown}"

  # Show policy evidence, not a verdict: file precedence and install commands vary.
  echo "SCTP module policy evidence (not proof of effective blocking):"
  for sctpa_rule in \
    "${sctpa_root}"etc/modprobe.d/*.conf \
    "${sctpa_root}"run/modprobe.d/*.conf \
    "${sctpa_root}"usr/local/lib/modprobe.d/*.conf \
    "${sctpa_root}"usr/lib/modprobe.d/*.conf \
    "${sctpa_root}"lib/modprobe.d/*.conf; do
    [ -r "$sctpa_rule" ] || continue
    grep -HE '^[[:space:]]*(blacklist|install)[[:space:]]+sctp([[:space:]]|$)' "$sctpa_rule" 2>/dev/null
  done
  if [ -r "${sctpa_root}proc/cmdline" ]; then
    tr ' ' '\n' < "${sctpa_root}proc/cmdline" \
      | grep -E '^(module_blacklist|modprobe\.blacklist|modprobe\.mask|rd\.driver\.blacklist)=' \
      | grep -E '(^|[=,])sctp(,|$)'
  fi

  echo "Unverified SCTP kernel-UAF exposure: support alone does not prove vulnerability or socket access; confirm vendor kernel fixes." | sed -${E} "s,.*,${SED_YELLOW},"
  echo "Blacklists alone may not block explicit loading; install sctp /bin/false does not disable loaded or built-in SCTP."
  echo "Container reachability is unverified; review the container, namespace, capabilities, seccomp and SELinux/AppArmor checks. No sockets are created or modules loaded."
}
