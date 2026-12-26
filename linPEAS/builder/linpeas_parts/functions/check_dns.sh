# Title: LinPeasBase - check_dns
# ID: check_dns
# Author: Carlos Polop
# Last Update: 22-08-2023
# Description: Check if the DNS is available
# License: GNU GPL
# Version: 1.0
# Functions Used:
# Global Variables:
# Initial Functions:
# Generated Global Variables: $TIMEOUT_INTERNET_SECONDS_DNS
# Fat linpeas: 0
# Small linpeas: 1

check_dns(){
  local TIMEOUT_INTERNET_SECONDS_DNS=$1
  if ! [ -f "/bin/bash" ]; then
    echo "  /bin/bash not found"
    return
  fi

  # Bash's timed read bounds the UDP receive without timeout/gtimeout or an
  # orphanable dd process. Return as soon as the first response byte arrives.
  bash -c '(
    echo cfc9 0100 0001 0000 0000 0000 0a64 7563 6b64 7563 6b67 6f03 636f 6d00 0001 0001 | xxd -p -r >&3
    LC_ALL=C IFS= read -r -t "$1" -n 1 dns_byte <&3
  ) 3>/dev/udp/1.1.1.1/53' bash "$TIMEOUT_INTERNET_SECONDS_DNS" 2>/dev/null &&
    echo "DNS accessible" || echo "DNS is not accessible"
}