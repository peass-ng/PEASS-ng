# Title: System Information - Kernel Modules
# ID: SY_Kernel_Modules
# Author: Carlos Polop
# Last Update: 31-12-2026
# Description: Check for kernel module vulnerabilities and misconfigurations that could lead to privilege escalation:
#   - Loaded kernel modules with known vulnerabilities
#   - Kernel modules with weak permissions that could be modified
#   - Ability to load kernel modules as unprivileged user
#   - Missing kernel module signing requirements
#   - CIFSwitch (CVE-2026-46243) attack-chain exposure
#   - Passive USB/UVC CVE-2024-53104 exposure and vendor-fix review
#   - Generic SCTP runtime/build/loading-policy inventory (nginx2root review)
#   - DiagSpill (CVE-2026-74469) SCTP diagnostic exposure
#   - CVE-2026-53264 net/sched action UAF exposure
#   - Exploitation methods:
#     * Vulnerable modules: Use known exploits for vulnerable kernel modules
#     * Weak permissions: Modify kernel modules to inject malicious code
#     * Module loading: Load malicious kernel modules to get root access
#     * Common vulnerable modules: nf_tables, eBPF, overlayfs, etc.
# License: GNU GPL
# Version: 1.5
# Mitre: T1547.006,T1068
# Functions Used: checkCIFSwitchCVE202646243, checkDiagSpillCVE202674469, checkNetSchedCVE202653264, checkSCTPExposure, checkUVCCVE202453104, print_2title, print_3title
# Global Variables: 
# Initial Functions:
# Generated Global Variables:
# Fat linpeas: 0
# Small linpeas: 1

echo ""
print_2title "Kernel Modules Information" "T1547.006"
checkSCTPExposure
checkUVCCVE202453104
checkCIFSwitchCVE202646243
checkDiagSpillCVE202674469
checkNetSchedCVE202653264
# List loaded kernel modules
if [ "$EXTRA_CHECKS" ] || [ "$DEBUG" ]; then
    print_3title "Loaded kernel modules" "T1547.006"
    if [ -f "/proc/modules" ]; then
        if command -v lsmod >/dev/null 2>&1; then
            lsmod
        else
            cat /proc/modules
        fi
    else
        echo_not_found "/proc/modules"
    fi
fi

# Check for kernel modules with weak permissions
print_3title "Kernel modules with weak perms?" "T1547.006"
if [ -d "/lib/modules" ]; then
    find /lib/modules -type f -name "*.ko" -ls 2>/dev/null | grep -Ev "root\s+root" | sed -${E} "s,.*,${SED_RED},g"
    if [ $? -eq 1 ]; then
        echo "No kernel modules with weak permissions found"
    fi
else
    echo_not_found "/lib/modules"
fi
echo ""

# Check for kernel modules that can be loaded by unprivileged users
print_3title "Kernel modules loadable? " "T1547.006"
if [ -f "/proc/sys/kernel/modules_disabled" ]; then
    if [ "$(cat /proc/sys/kernel/modules_disabled)" = "0" ]; then
        echo "Modules can be loaded" | sed -${E} "s,.*,${SED_RED},g"
    else
        echo "Modules cannot be loaded" | sed -${E} "s,.*,${SED_GREEN},g"
    fi
else
    echo_not_found "/proc/sys/kernel/modules_disabled"
fi

# Check for module signature enforcement
print_3title "Module signature enforcement? " "T1547.006"
if [ -f "/proc/sys/kernel/module_sig_enforce" ]; then
    if [ "$(cat /proc/sys/kernel/module_sig_enforce)" = "1" ]; then
        echo "Enforced" | sed -${E} "s,.*,${SED_GREEN},g"
    else
        echo "Not enforced" | sed -${E} "s,.*,${SED_RED},g"
    fi
elif [ -f "/sys/module/module/parameters/sig_enforce" ]; then
    if [ "$(cat /sys/module/module/parameters/sig_enforce)" = "Y" ]; then
        echo "Enforced" | sed -${E} "s,.*,${SED_GREEN},g"
    else
        echo "Not enforced" | sed -${E} "s,.*,${SED_RED},g"
    fi
else
    echo_not_found "module_sig_enforce"
fi


echo "" 
