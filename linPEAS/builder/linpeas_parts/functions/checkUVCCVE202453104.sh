# Title: Function - checkUVCCVE202453104
# ID: checkUVCCVE202453104
# Author: HT Bot
# Last Update: 31-12-2026
# Description: Passively review USB Video Class support and kernel fix evidence for CVE-2024-53104.
# License: GNU GPL
# Version: 1.0
# Mitre: T1068
# Functions Used: lp_version_lt, print_3title, print_info
# Global Variables: $ROOT_FOLDER, $SEARCH_IN_FOLDER
# Initial Functions:
# Generated Global Variables: $uvc53104_release, $uvc53104_base, $uvc53104_status, $uvc53104_fixed, $uvc53104_config, $uvc53104_config_data, $uvc53104_support, $uvc53104_runtime, $uvc53104_os, $uvc53104_os_version, $uvc53104_package, $uvc53104_source, $uvc53104_package_version
# Fat linpeas: 0
# Small linpeas: 1

checkUVCCVE202453104() {
  [ "$(uname -s 2>/dev/null)" = Linux ] || return 0
  [ "${ROOT_FOLDER:-/}" = / ] && [ -z "$SEARCH_IN_FOLDER" ] || return 0

  uvc53104_release="$(uname -r 2>/dev/null)"
  uvc53104_base="${uvc53104_release%%-*}"
  uvc53104_status="unknown (unrecognized or prerelease kernel)"
  uvc53104_fixed=""
  # Linux CNA record: branches must be compared independently, not as one range.
  # https://www.cve.org/CVERecord?id=CVE-2024-53104
  if printf '%s\n' "$uvc53104_base" | grep -Eq '^[0-9]+\.[0-9]+(\.[0-9]+)?$' \
    && ! printf '%s\n' "$uvc53104_release" | grep -q -- '-rc'; then
    uvc53104_status="possible candidate; vendor backports unverified"
    case "$uvc53104_base" in
      4.19.*) uvc53104_fixed=4.19.324 ;;
      5.4.*) uvc53104_fixed=5.4.286 ;;
      5.10.*) uvc53104_fixed=5.10.230 ;;
      5.15.*) uvc53104_fixed=5.15.172 ;;
      6.1.*) uvc53104_fixed=6.1.117 ;;
      6.6.*) uvc53104_fixed=6.6.61 ;;
      6.11.*) uvc53104_fixed=6.11.8 ;;
      6.12.*) uvc53104_fixed=6.12.1 ;;
    esac
    if lp_version_lt "$uvc53104_base" 2.6.26; then
      uvc53104_status="predates upstream vulnerable code"
    elif ! lp_version_lt "$uvc53104_base" 6.13 \
      || { [ -n "$uvc53104_fixed" ] && ! lp_version_lt "$uvc53104_base" "$uvc53104_fixed"; }; then
      uvc53104_status="upstream fix indicated by version (custom changes/Livepatch unverified)"
    fi
  fi

  print_3title "USB Video Class exposure (CVE-2024-53104)" "T1068"
  print_info "https://www.cve.org/CVERecord?id=CVE-2024-53104"
  printf 'Running kernel: %s; architecture: %s\n' "$uvc53104_release" "$(uname -m 2>/dev/null)"

  # Match the running image, never the newest installed kernel or a metapackage.
  # Do not use a container's package database to classify its host kernel.
  uvc53104_package=""
  uvc53104_package_version=""
  uvc53104_source=""
  uvc53104_fixed=""
  if [ ! -e /.dockerenv ] && [ ! -e /run/.containerenv ] \
    && ! grep -Eq '(docker|kubepods|containerd|libpod|lxc)' /proc/self/cgroup /proc/1/cgroup 2>/dev/null; then
    uvc53104_os="$(sed -n 's/^ID=//p' /etc/os-release 2>/dev/null | head -n 1 | tr -d '\"')"
    uvc53104_os_version="$(sed -n 's/^VERSION_ID=//p' /etc/os-release 2>/dev/null | head -n 1 | tr -d '\"')"
    # Only the listed GA flavors/releases have a package threshold here.
    # https://ubuntu.com/security/CVE-2024-53104
    # https://security-tracker.debian.org/tracker/CVE-2024-53104
    case "$uvc53104_os:$uvc53104_os_version:$uvc53104_release" in
      ubuntu:20.04:5.4.*-generic) uvc53104_fixed=5.4.0-208.228 ;;
      ubuntu:22.04:5.15.*-generic) uvc53104_fixed=5.15.0-133.144 ;;
      ubuntu:24.04:6.8.*-generic) uvc53104_fixed=6.8.0-55.57 ;;
      ubuntu:24.10:6.11.*-generic) uvc53104_fixed=6.11.0-18.18 ;;
      debian:11:5.10.*) uvc53104_fixed=5.10.234-1 ;;
      debian:12:6.1.*) uvc53104_fixed=6.1.119-1 ;;
    esac
    if command -v dpkg-query >/dev/null 2>&1; then
      uvc53104_package="$(dpkg-query -S "/boot/vmlinuz-$uvc53104_release" 2>/dev/null | sed 's/: .*//' | head -n 1)"
      case "$uvc53104_package" in
        linux-image-*)
          uvc53104_package_version="$(dpkg-query -W -f='$''{Version}' "$uvc53104_package" 2>/dev/null)"
          uvc53104_source="$(dpkg-query -W -f='$''{source:Package}' "$uvc53104_package" 2>/dev/null)"
          case "$uvc53104_os:$uvc53104_source" in
            ubuntu:linux|ubuntu:linux-signed|debian:linux|debian:linux-signed-amd64|debian:linux-signed-arm64|debian:linux-signed-i386) ;;
            *) uvc53104_fixed="" ;;
          esac ;;
        *) uvc53104_fixed="" ;;
      esac
      if [ -n "$uvc53104_fixed" ] && [ -n "$uvc53104_package_version" ] && command -v dpkg >/dev/null 2>&1; then
        if dpkg --compare-versions "$uvc53104_package_version" ge "$uvc53104_fixed"; then
          uvc53104_status="vendor package fix indicated (Livepatch/custom builds unverified)"
        else
          uvc53104_status="package below published vendor fix; possible candidate"
        fi
      fi
    elif command -v rpm >/dev/null 2>&1; then
      uvc53104_package="$(rpm -qf "/boot/vmlinuz-$uvc53104_release" 2>/dev/null)"
    fi
  fi
  printf 'Kernel package: %s %s\n' "${uvc53104_package:-unknown (possibly container or custom kernel)}" "$uvc53104_package_version"
  [ -z "$uvc53104_fixed" ] || printf 'Selected vendor fixed-package threshold: %s\n' "$uvc53104_fixed"
  printf 'Patch assessment: %s\n' "$uvc53104_status"

  uvc53104_support="unknown"
  uvc53104_config_data=""
  for uvc53104_config in "/boot/config-$uvc53104_release" /proc/config.gz "/lib/modules/$uvc53104_release/config"; do
    [ -r "$uvc53104_config" ] || continue
    case "$uvc53104_config" in
      *.gz)
        if command -v gzip >/dev/null 2>&1; then
          uvc53104_config_data="$(gzip -cd "$uvc53104_config" 2>/dev/null | grep -E '^(CONFIG_USB_VIDEO_CLASS=|# CONFIG_USB_VIDEO_CLASS is not set$)')"
        fi ;;
      *) uvc53104_config_data="$(grep -E '^(CONFIG_USB_VIDEO_CLASS=|# CONFIG_USB_VIDEO_CLASS is not set$)' "$uvc53104_config" 2>/dev/null)" ;;
    esac
    [ -n "$uvc53104_config_data" ] && break
  done
  case "$uvc53104_config_data" in
    CONFIG_USB_VIDEO_CLASS=y) uvc53104_support="built-in" ;;
    CONFIG_USB_VIDEO_CLASS=m) uvc53104_support="module configured (loading unverified)" ;;
    CONFIG_USB_VIDEO_CLASS=n|'# CONFIG_USB_VIDEO_CLASS is not set') uvc53104_support="disabled in kernel config" ;;
  esac
  if [ "$uvc53104_support" = unknown ]; then
    if grep -Eq '(^|/)uvcvideo\.ko(\.(gz|xz|zst))?$' "/lib/modules/$uvc53104_release/modules.builtin" 2>/dev/null; then
      uvc53104_support="built-in (module metadata)"
    elif grep -Eq '(^|/)uvcvideo\.ko(\.(gz|xz|zst))?:' "/lib/modules/$uvc53104_release/modules.dep" 2>/dev/null; then
      uvc53104_support="module installed (loading unverified)"
    fi
  fi
  uvc53104_runtime="not observed (not proof of absence)"
  if grep -q '^uvcvideo[[:space:]]' /proc/modules 2>/dev/null || [ -d /sys/module/uvcvideo ]; then
    uvc53104_runtime="present (loaded or built-in)"
  fi
  printf 'UVC build support: %s; runtime: %s\n' "$uvc53104_support" "$uvc53104_runtime"
  printf 'kernel.modules_disabled: %s (1 blocks future loading only)\n' "$(cat /proc/sys/kernel/modules_disabled 2>/dev/null || printf unknown)"
  echo "Requires a malicious USB/UVC device and physical USB access; device authorization, module loading and exploitability are unverified."
  echo "Support alone is not a vulnerability. Confirm vendor fixes; blacklisting does not disable loaded or built-in drivers. No devices are opened or modules loaded."
}
