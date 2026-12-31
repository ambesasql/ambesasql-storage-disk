#!/usr/bin/env bash
# The battery of the disk on Linux: the contract tests and the tests of the disk, in mcr.microsoft.com/dotnet/sdk:11.0, run by a user that
# is not root, so a folder without permission to read cannot be opened and the tests of the folders the disk forces run (root opens every
# folder). About five minutes. It needs Docker, and ambesasql-abstractions cloned next to this repository.
# Run it from the root of the repository: bash AmbesaSql.Storage.Disk.Tests/Container/disk-tests-on-linux.sh [filter]
# With AMBESASQL_PACKAGES, a folder of packages, the AmbesaSQL packages come from there too, and not only from nuget.org.
set -euo pipefail
export MSYS_NO_PATHCONV=1

here="$(cd "$(dirname "$0")" && (pwd -W 2>/dev/null || pwd))"
repository="$here/../.."
filter="${1:-}"
packages=()
if [ -n "${AMBESASQL_PACKAGES:-}" ]; then packages=(--mount "type=bind,source=$AMBESASQL_PACKAGES,target=/source/packages,readonly"); fi

docker run --rm -i \
    ${packages[@]+"${packages[@]}"} \
    --mount "type=bind,source=$repository/../ambesasql-abstractions/AmbesaSql.Storage.ContractTests,target=/source/contract,readonly" \
    --mount "type=bind,source=$repository/AmbesaSql.Storage.Disk,target=/source/storage,readonly" \
    --mount "type=bind,source=$repository/AmbesaSql.Storage.Disk.Tests,target=/source/disk,readonly" \
    --mount "type=bind,source=$repository/EULA.txt,target=/source/EULA.txt,readonly" \
    --mount "type=bind,source=$repository/EULA.en.txt,target=/source/EULA.en.txt,readonly" \
    -e "FILTER=$filter" -e "VERBOSITY=${VERBOSITY:-q}" \
    mcr.microsoft.com/dotnet/sdk:11.0 bash -s <<'INSIDE'
set -euo pipefail
useradd --create-home tester
work=/home/tester/work
disk="$work/ambesasql-storage-disk"
copy() { mkdir -p "$2"; (cd "$1" && find . -type f -not -path './bin/*' -not -path './obj/*' -not -path './TestResults/*' -exec cp --parents {} "$2" \;); }
copy /source/contract "$work/ambesasql-abstractions/AmbesaSql.Storage.ContractTests"
copy /source/storage "$disk/AmbesaSql.Storage.Disk"
copy /source/disk "$disk/AmbesaSql.Storage.Disk.Tests"
cp /source/EULA.txt /source/EULA.en.txt "$disk"
if [ -d /source/packages ]; then
    cp -r /source/packages "$work/packages"
    cat > "$work/nuget.config" <<'NUGET'
<configuration><packageSources><add key="local" value="packages" /></packageSources></configuration>
NUGET
fi
chown -R tester:tester /home/tester
arguments="--nologo -v $VERBOSITY"
if [ -n "$FILTER" ]; then arguments="$arguments --filter $FILTER"; fi
su tester -c "cd $disk/AmbesaSql.Storage.Disk.Tests && dotnet test $arguments"
INSIDE
