#!/usr/bin/env bash
set -euo pipefail
dir=$(mktemp -d)
trap 'rm -rf -- "$dir"' EXIT
agent="$(dirname "$0")/../scripts/cryowsl-agent.sh"
export CRYOLAB_BRIDGE="$dir"
for task in cargo gcc g++ tsc npm vite go make pytest "node /tmp/node_modules/.bin/tsc" "npm run build"; do
    printf '%s\n' "$task" | bash "$agent" --sample
    [[ -f $dir/build ]]
done
printf '%s\n' 'chrome' 'vim cargo.toml' 'node unrelated.js' 'gopher' | bash "$agent" --sample
[[ ! -f $dir/build ]]
printf "%s\n" "npm exec @model/agent" "node /usr/lib/npm-cli.js exec persistent" "npm run dev" "vite --host" | bash "$agent" --sample
[[ ! -f $dir/build ]]
printf "%s\n" "npm exec tsc" | bash "$agent" --sample
[[ -f $dir/build ]]
echo 'WSL samples passed'
