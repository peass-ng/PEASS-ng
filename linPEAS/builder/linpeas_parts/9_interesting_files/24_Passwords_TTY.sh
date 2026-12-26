# Title: Interesting Files - TTY passwords
# ID: IF_Passwords_TTY
# Author: Carlos Polop
# Last Update: 22-08-2023
# Description: TTY passwords
# License: GNU GPL
# Version: 1.0
# Mitre: T1552.001
# Functions Used: print_2title, bounded_command
# Global Variables: $SEARCH_IN_FOLDER
# Initial Functions:
# Generated Global Variables:
# Fat linpeas: 0
# Small linpeas: 1


if ! [ "$SEARCH_IN_FOLDER" ]; then
  print_2title "Checking for TTY (sudo/su) passwords in audit logs" "T1552.001"
  bounded_command 30 aureport --tty 2>/dev/null | grep -E "su |sudo " | sed -${E} "s,su|sudo,${SED_RED},g"
  find /var/log/ -type f -exec grep -E 'comm="su"|comm="sudo"' '{}' \; 2>/dev/null | sed -${E} "s,\"su\"|\"sudo\",${SED_RED},g" | sed -${E} "s,data=.*,${SED_RED},g"
  echo ""
fi
