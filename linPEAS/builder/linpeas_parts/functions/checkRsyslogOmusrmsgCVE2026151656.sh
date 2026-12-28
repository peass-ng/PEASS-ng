# Title: Functions - checkRsyslogOmusrmsgCVE2026151656
# ID: checkRsyslogOmusrmsgCVE2026151656
# Author: PEASS-ng contributors
# Last Update: 28-12-2026
# Description: Correlate a root rsyslogd with bounded broadcast omusrmsg configuration; never send a log message.
# License: GNU GPL
# Version: 1.0
# Mitre: T1068
# Functions Used: print_2title, print_info
# Global Variables: $MACPEAS, $ROOT_FOLDER, $SEARCH_IN_FOLDER
# Cached storage inputs (builder): $PSTORAGE_RSYSLOG
# Initial Functions:
# Generated Global Variables: $rs151656_version, $rs151656_status, $rs151656_findings, $rs151656_source, $rs151656_file, $rs151656_count, $rs151656_size
# Fat linpeas: 0
# Small linpeas: 0

# Package metadata only: do not invoke rsyslogd, even with -v or -N1.
rs151656_package_version() {
  if command -v dpkg-query >/dev/null 2>&1; then
    dpkg-query -W -f='$''{db:Status-Status} $''{Version}\n' rsyslog 2>/dev/null |
      awk 'NR == 1 && NF == 2 && $1 == "installed" && length($2) <= 96 && $2 ~ /^[0-9][A-Za-z0-9.+:~_-]*$/ { print $2 }'
  elif command -v rpm >/dev/null 2>&1; then
    rpm -q --qf '%{VERSION}-%{RELEASE}\n' rsyslog 2>/dev/null |
      awk 'NR == 1 && NF == 1 && length($1) <= 96 && $1 ~ /^[0-9][A-Za-z0-9.+:~_-]*$/ { print $1 }'
  fi
}

rs151656_upstream_status() {
  printf '%s\n' "$1" | awk '
    {
      sub(/^[0-9]+:/, "")
      # Pre-releases and unrecognised versions must not be called fixed.
      if ($0 !~ /^[0-9]+[.][0-9]+[.][0-9]+([-+][A-Za-z0-9.+_-]+)?$/) { print "unknown"; next }
      sub(/[-+].*$/, "")
      split($0, v, ".")
      if (v[1]+0 > 8 || (v[1]+0 == 8 && (v[2]+0 > 2612 || (v[2]+0 == 2612 && v[3]+0 >= 16)))) print "fixed"
      else print "affected"
    }
  '
}

# Only report a broadcast action, not a module load or a root-only recipient.
# This is a small lexer, not a configuration interpreter: includes, conditions,
# ruleset reachability and the daemon's selected configuration need human review.
# The byte/line limits also bound unterminated strings and comments.
rs151656_broadcast_rule() {
  [ ! -L "$1" ] && [ -f "$1" ] && [ -r "$1" ] || return 0
  rs151656_size=$(LC_ALL=C ls -ldn "$1" 2>/dev/null | awk 'NR == 1 { print $5 }')
  case "$rs151656_size" in ''|*[!0-9]*) return 0 ;; esac
  [ "${#rs151656_size}" -le 5 ] && [ "$rs151656_size" -le 65536 ] || return 0
  dd if="$1" bs=65536 count=1 2>/dev/null | LC_ALL=C awk '
    function token(value, kind) {
      if (depth) {
        if (kind == "p" && value == "(") { depth++; key = ""; return }
        if (kind == "p" && value == ")") {
          if (--depth == 0 && module == "omusrmsg" && users == "*") {
            print start ":RainerScript broadcast"; exit
          }
          key = ""; return
        }
        if (depth != 1) return
        if (kind == "w") { key = tolower(value); equals = 0 }
        else if (kind == "p" && value == "=") equals = 1
        else if (kind == "s" && equals) {
          if (key == "type") module = value
          if (key == "users") users = value
          key = ""; equals = 0
        } else { key = ""; equals = 0 }
      } else {
        if (pending && kind == "p" && value == "(") {
          depth = 1; start = action_line; module = users = key = ""; equals = 0
        }
        pending = (kind == "w" && tolower(value) == "action")
        if (pending) action_line = NR
      }
    }
    NR > 512 || length($0) > 2048 { exit }
    {
      plain = ""; word = ""
      for (i = 1; i <= length($0); i++) {
        c = substr($0, i, 1); pair = substr($0, i, 2)
        if (block) { if (pair == "*/") { block = 0; i++ }; continue }
        if (quote != "") {
          if (escaped) { quoted = quoted "\\" c; escaped = 0 }
          else if (c == "\\") escaped = 1
          else if (c == quote) { token(quoted, "s"); quote = "" }
          else quoted = quoted c
          continue
        }
        if (c ~ /[A-Za-z0-9_.-]/) { word = word c; plain = plain c; continue }
        if (word != "") { token(word, "w"); word = "" }
        if (pair == "/*") { block = 1; plain = plain " "; i++; continue }
        if (c == "#") break
        if (c == "\"" || c == sprintf("%c", 39)) {
          quote = c; quoted = ""; plain = plain "\"\""; continue
        }
        plain = plain c
        if (c !~ /[[:space:]]/) token(c, "p")
      }
      if (word != "") token(word, "w")
      # Traditional selector/action syntax, including the old bare * action.
      sub(/^[[:space:]]+/, "", plain)
      split(plain, fields, /[[:space:]]+/)
      if (fields[1] ~ /^[A-Za-z0-9*.,;!=]+$/ && fields[1] ~ /[.]/ &&
          (fields[2] ~ /^:omusrmsg:[*](;|$)/ || fields[2] ~ /^[*](;|$)/)) {
        print NR ":legacy broadcast"; exit
      }
    }
  ' 2>/dev/null
}

rs151656_config_findings() (
  rs151656_count=0
  # Cached discovery supplies only /etc/rsyslog.conf and /etc/rsyslog.d.
  # Never follow arbitrary includes or recurse into configuration directories.
  while IFS= read -r rs151656_source; do
    case "$rs151656_source" in
      */rsyslog.conf) set -- "$rs151656_source" ;;
      */rsyslog.d)
        [ -d "$rs151656_source" ] && [ ! -L "$rs151656_source" ] || continue
        set -- "$rs151656_source"/*.conf ;;
      *) continue ;;
    esac
    for rs151656_file do
      rs151656_count=$((rs151656_count + 1))
      [ "$rs151656_count" -le 32 ] || return 0
      rs151656_findings=$(rs151656_broadcast_rule "$rs151656_file")
      [ -n "$rs151656_findings" ] && printf '%s:%s\n' "$rs151656_file" "$rs151656_findings"
    done
  done
  return 0
)

checkRsyslogOmusrmsgCVE2026151656() { (
  [ -z "$MACPEAS" ] && [ -z "$SEARCH_IN_FOLDER" ] || return 0
  case "${ROOT_FOLDER:-/}" in /) ;; *) return 0 ;; esac
  [ "$(uname -s 2>/dev/null)" = Linux ] || return 0
  [ -n "$PSTORAGE_RSYSLOG" ] || return 0
  # Effective UID matters: Ubuntu normally drops to syslog, unlike RHEL/Fedora.
  command -v ps >/dev/null 2>&1 || return 0
  ps -eo euid=,comm= 2>/dev/null | awk '
    NR > 8192 { exit }
    $1 == "0" && $2 == "rsyslogd" { found = 1; exit }
    END { exit !found }
  ' || return 0

  rs151656_version=$(rs151656_package_version)
  rs151656_status=$(rs151656_upstream_status "$rs151656_version")
  [ "$rs151656_status" != fixed ] || return 0
  rs151656_findings=$(printf '%s\n' "$PSTORAGE_RSYSLOG" | head -n 8 | rs151656_config_findings | head -n 8)
  [ -n "$rs151656_findings" ] || return 0

  print_2title "Root rsyslog omusrmsg review candidate (CVE-2026-151656)" "T1068"
  print_info "https://github.com/rsyslog/rsyslog/security/advisories/GHSA-2vfx-pj53-8x2c"
  printf 'Root-effective-UID rsyslogd observed; broadcast declarations (paths and line numbers only):\n%s\n' "$rs151656_findings"
  printf 'Installed rsyslog package: %s; upstream fix: 8.2612.16. Vendor backports and running binary version unverified.\n' "${rs151656_version:-unknown}"
  printf 'Confirm loaded configuration, rule reachability, login-session backend/permissions and service confinement; this is not proof of exploitability.\n'
  printf 'Update the vendor package and ensure the fixed daemon is running, or disable omusrmsg broadcasts after administrative review.\n\n'
) ; }
