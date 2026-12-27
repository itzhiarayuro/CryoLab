#!/usr/bin/env bash
set -euo pipefail
umask 077
mode=${1:-run}
case "$mode" in
    run|--sample|--once) ;;
    --drop-caches)
        [[ $EUID == 0 && -n ${CRYOLAB_BRIDGE:-} && $(uname -r) == *WSL2* ]] ||
            { echo 'Requires WSL2, root and explicit CRYOLAB_BRIDGE' >&2; exit 2; } ;;
    *) exit 2 ;;
esac
if [[ -z ${CRYOLAB_BRIDGE:-} ]]; then
    local_app=$(powershell.exe -NoProfile -Command '$env:LOCALAPPDATA' | tr -d '\r')
    CRYOLAB_BRIDGE="$(wslpath -u "$local_app")/CryoLab/Omni"
fi
dir=$CRYOLAB_BRIDGE
mkdir -p -- "$dir"
signal_build() {
    local pending
    pending=$(mktemp "$dir/.build.XXXXXX")
    mv -fT -- "$pending" "$dir/build"
}
matches() {
    awk '
      {
        cmd=$1; sub(/^.*\//,"",cmd)
        arg=$2; sub(/^.*\//,"",arg)
        extra=$3
        if (cmd=="node" || cmd=="nodejs") {
          cmd=arg; arg=$3; extra=$4
          if (cmd=="npm-cli.js") cmd="npm"
          if (cmd=="vite.js") cmd="vite"
        }
        if (cmd ~ /^(cargo|rustc|gcc|g\+\+|tsc|go|make|pytest|cc1|cc1plus)$/ && arg!="--watch") busy=1
        if (cmd ~ /^python[0-9.]*$/ && (arg=="pytest" || (arg=="-m" && extra=="pytest"))) busy=1
        if (cmd=="vite" && (arg=="" || arg=="build")) busy=1
        if (cmd=="npm" && (arg=="" || arg=="ci" || arg=="install" || arg=="test" ||
            ((arg=="run" || arg=="exec") && extra ~ /^(build(:.*)?|test|tsc|compile)$/))) busy=1
      }
      END {exit !busy}'
}
idle=0
last_write=-2
released=0
if [[ $mode != --sample ]]; then rm -f -- "$dir/build"; fi
while [[ -f $0 ]]; do
    if [[ $mode == --sample ]]; then
        if matches; then signal_build; else rm -f -- "$dir/build"; fi
        exit
    fi
    if ps -eo args= | matches; then
        if (( last_write < 0 || SECONDS > last_write )); then signal_build; last_write=$SECONDS; fi
        idle=$SECONDS
        released=0
    else
        if (( last_write >= 0 )) || [[ $mode == --once ]]; then rm -f -- "$dir/build"; last_write=-2; fi
        if [[ $mode == --drop-caches && $released == 0 && -f $dir/host && ! -L $dir/host ]] &&
           (( SECONDS - idle >= 120 && $(date +%s) - $(stat -c %Y "$dir/host") < 12 )) &&
           [[ $(head -c 16 "$dir/host") == CryoDeep ]] &&
           awk '{exit !($1<0.25)}' /proc/loadavg; then
            sync
            echo 1 > /proc/sys/vm/drop_caches
            released=1
        fi
    fi
    if [[ $mode == --once ]]; then break; fi
    sleep 0.15
done
