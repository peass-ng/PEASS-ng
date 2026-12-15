# Title: Software Information - X.Org Server local privilege escalation review
# ID: SI_Xorg_server
# Author: HT Bot
# Last Update: 15-12-2026
# Description: Passively inventory Xorg/XQuartz and privilege context for CVE-2026-93523, CVE-2026-50256 and CVE-2026-50264; verify vendor backports before assessing patch status.
# License: GNU GPL
# Version: 1.2
# Mitre: T1068
# Functions Used: lp_extract_upstream_version, lp_version_lt, print_2title, print_info
# Global Variables: $SEARCH_IN_FOLDER, $MACPEAS, $HOME
# Initial Functions:
# Generated Global Variables: $xorg_bin, $xorg_candidate, $xorg_packages, $xorg_pkg, $xorg_record, $xorg_version, $xorg_upstream, $xorg_pids, $xorg_pid, $xorg_uid, $xorg_exe, $xorg_display, $xorg_socket, $xorg_auth, $xorg_root, $xquartz_bin, $xquartz_pkg, $xquartz_version, $xquartz_processes
# Fat linpeas: 0
# Small linpeas: 1

if [ -z "$SEARCH_IN_FOLDER" ] && [ -z "$MACPEAS" ] && [ "$(uname -s 2>/dev/null)" = Linux ]; then
  xorg_bin=""
  for xorg_candidate in /usr/lib/xorg/Xorg /usr/lib64/xorg/Xorg /usr/bin/Xorg /usr/libexec/Xorg /usr/X11R6/bin/Xorg; do
    if [ -x "$xorg_candidate" ]; then
      xorg_bin="$xorg_candidate"
      break
    fi
  done
  if [ -z "$xorg_bin" ]; then
    xorg_candidate=$(command -v Xorg 2>/dev/null)
    [ -x "$xorg_candidate" ] && xorg_bin="$xorg_candidate"
  fi

  # Query exact server package names only; do not scan the package database.
  xorg_packages=""
  xorg_version=""
  if command -v dpkg-query >/dev/null 2>&1; then
    for xorg_pkg in xserver-xorg-core xorg-server; do
      xorg_record=$(dpkg-query -W -f='$''{Status} $''{Version}\n' "$xorg_pkg" 2>/dev/null)
      case "$xorg_record" in
        'install ok installed '*)
          [ -n "$xorg_version" ] || xorg_version=${xorg_record#install ok installed }
          xorg_packages="${xorg_packages}${xorg_pkg}: ${xorg_record#install ok installed }
" ;;
      esac
    done
  elif command -v rpm >/dev/null 2>&1; then
    for xorg_pkg in xorg-x11-server-Xorg xorg-x11-server xorg-server; do
      xorg_record=$(rpm -q --qf '%{NAME} %{VERSION}-%{RELEASE}\n' "$xorg_pkg" 2>/dev/null) || continue
      [ -n "$xorg_version" ] || xorg_version=${xorg_record#* }
      xorg_packages="${xorg_packages}${xorg_record}
"
    done
  elif command -v pacman >/dev/null 2>&1; then
    xorg_packages=$(pacman -Q xorg-server 2>/dev/null)
    xorg_version=${xorg_packages##* }
  elif command -v apk >/dev/null 2>&1; then
    xorg_packages=$(apk info -v xorg-server 2>/dev/null)
    xorg_version=${xorg_packages#xorg-server-}
  fi

  xorg_pids=""
  if [ -d /proc ]; then
    if command -v pgrep >/dev/null 2>&1; then
      xorg_pids=$(pgrep -x Xorg 2>/dev/null | head -n 8)
    elif command -v ps >/dev/null 2>&1; then
      xorg_pids=$(ps -e -o pid= -o comm= 2>/dev/null | awk '$2 == "Xorg" { print $1; if (++n == 8) exit }')
    fi
  fi

  if [ -n "$xorg_bin" ] || [ -n "$xorg_packages" ] || [ -n "$xorg_pids" ]; then
    print_2title "X.Org Server local privilege escalation review" "T1068"
    print_info "https://www.zerodayinitiative.com/advisories/ZDI-26-768/"
    print_info "https://www.zerodayinitiative.com/advisories/ZDI-26-901/"
    print_info "https://www.zerodayinitiative.com/advisories/ZDI-26-903/"
    [ -z "$xorg_bin" ] || printf 'Installed Xorg executable: %s\n' "$xorg_bin"
    [ -z "$xorg_packages" ] || printf 'Installed Xorg package(s):\n%s\n' "$xorg_packages"
    xorg_upstream=$(lp_extract_upstream_version "$xorg_version")
    case "$xorg_upstream" in
      ''|*[!0-9.]*) printf '%s\n' 'Xorg version or CVE-2026-50256 patch status unknown; verify the installed package and running binary against vendor security metadata.' ;;
      *)
        if lp_version_lt "$xorg_upstream" 21.1.23; then
          printf 'Xorg upstream base %s predates the CVE-2026-50256 and CVE-2026-50264 fixes (21.1.23); a vendor backport may still make this package safe.\n' "$xorg_upstream"
        else
          printf 'Xorg upstream base %s includes the CVE-2026-50256 and CVE-2026-50264 fixes (21.1.23); confirm the running binary matches this package.\n' "$xorg_upstream"
        fi
        ;;
    esac

    xorg_root=0
    for xorg_pid in $xorg_pids; do
      [ -r "/proc/$xorg_pid/status" ] || continue
      xorg_uid=$(awk '$1 == "Uid:" { print $3; exit }' "/proc/$xorg_pid/status" 2>/dev/null)
      xorg_exe=$(readlink "/proc/$xorg_pid/exe" 2>/dev/null)
      [ -n "$xorg_exe" ] || xorg_exe="path unavailable"
      case "$xorg_uid" in
        0) xorg_root=1; printf 'Running Xorg PID %s: effective UID 0, executable %s\n' "$xorg_pid" "$xorg_exe" ;;
        ''|*[!0-9]*) printf 'Running Xorg PID %s: UID unavailable, executable %s\n' "$xorg_pid" "$xorg_exe" ;;
        *) printf 'Running Xorg PID %s: rootless (effective UID %s), executable %s\n' "$xorg_pid" "$xorg_uid" "$xorg_exe" ;;
      esac
    done

    if [ "$xorg_root" -eq 1 ]; then
      # This is only a session-access clue, not an authentication or exploit test.
      xorg_display=$(env | sed -n 's/^DISPLAY=//p' | head -n 1)
      case "$xorg_display" in
        :[0-9]*)
          xorg_display=${xorg_display#:}
          xorg_display=${xorg_display%%.*}
          case "$xorg_display" in
            ''|*[!0-9]*) ;;
            *)
              xorg_socket="/tmp/.X11-unix/X$xorg_display"
              xorg_auth=$(env | sed -n 's/^XAUTHORITY=//p' | head -n 1)
              [ -n "$xorg_auth" ] || xorg_auth="$HOME/.Xauthority"
              if [ -S "$xorg_socket" ]; then
                printf 'Current DISPLAY has local socket %s' "$xorg_socket"
                [ -r "$xorg_auth" ] && printf ' and readable Xauthority file'
                printf ' (server/authentication match unverified).\n'
              fi
              ;;
          esac
          ;;
      esac
    fi

    printf '%s\n' 'CVE-2026-93523 (XInput): verify the vendor package/backport and running binary contain upstream fix 37a1847a60c6; no affected-version range is published.'
    printf '%s\n' 'CVE-2026-50256 (font alias resolution): a stack buffer overflow may allow local privilege escalation when an accessible Xorg runs as root. Verify vendor backports of upstream fix bb5158f962dc935e58ef8b4b5fcb31be201a6e07; package version alone is not proof of vulnerability.'
    printf '%s\n' 'CVE-2026-50256 vendor status: https://security-tracker.debian.org/tracker/CVE-2026-50256 ; https://ubuntu.com/security/CVE-2026-50256 ; https://access.redhat.com/security/cve/CVE-2026-50256'
    printf '%s\n' 'CVE-2026-50264 (DRI2 ProcDRI2GetBuffers/do_get_buffers): crafted buffer-attachment requests can cause a heap out-of-bounds write; a root-run Xorg may permit local root code execution.'
    printf '%s\n' 'CVE-2026-50264 upstream fixes: 339c279514326134b0878fc23ce6e9520440ce7f, b7aa65cc3bb11b792ce2a3f511ba9b863acb11c8. Verify vendor backports and the running binary before treating a version as vulnerable or fixed.'
    printf '%s\n' 'Vendor security metadata: https://security-tracker.debian.org/tracker/CVE-2026-50264 ; https://ubuntu.com/security/CVE-2026-50264 ; https://access.redhat.com/security/cve/CVE-2026-50264'
    [ "$xorg_root" -eq 0 ] || printf '%s\n' 'A root-run Xorg process increases potential local privilege-escalation impact; socket presence alone does not establish access.'
    echo ""
  fi
fi

if [ -z "$SEARCH_IN_FOLDER" ] && [ -n "$MACPEAS" ] && [ "$(uname -s 2>/dev/null)" = Darwin ]; then
  xquartz_bin=""
  [ ! -x /opt/X11/bin/Xquartz ] || xquartz_bin=/opt/X11/bin/Xquartz
  xquartz_version=""
  if command -v pkgutil >/dev/null 2>&1; then
    for xquartz_pkg in org.xquartz.X11 org.macosforge.xquartz.X11 org.macosforge.xquartz.pkg; do
      xquartz_version=$(pkgutil --pkg-info "$xquartz_pkg" 2>/dev/null | awk '$1 == "version:" { print $2; exit }')
      [ -z "$xquartz_version" ] || break
    done
  fi
  xquartz_processes=""
  if command -v ps >/dev/null 2>&1; then
    xquartz_processes=$(ps -axo pid=,euid=,comm= 2>/dev/null | awk '$3 ~ /(^|\/)Xquartz$/ { print "Running Xquartz PID " $1 ": effective UID " $2; if (++n == 8) exit }')
  fi
  if [ -n "$xquartz_bin" ] || [ -n "$xquartz_version" ] || [ -n "$xquartz_processes" ]; then
    print_2title "XQuartz X.Org Server review" "T1068"
    print_info "https://www.zerodayinitiative.com/advisories/ZDI-26-903/"
    [ -z "$xquartz_bin" ] || printf 'Installed XQuartz executable: %s\n' "$xquartz_bin"
    [ -z "$xquartz_version" ] || printf 'XQuartz package version: %s\n' "$xquartz_version"
    [ -z "$xquartz_processes" ] || printf '%s\n' "$xquartz_processes"
    printf '%s\n' 'CVE-2026-50256 (font alias resolution): XQuartz patch status unknown; confirm its X server source includes bb5158f962dc935e58ef8b4b5fcb31be201a6e07. XQuartz package versions do not follow xorg-server version numbers; privilege escalation requires a privileged, locally accessible server.'
    echo ""
  fi
fi
