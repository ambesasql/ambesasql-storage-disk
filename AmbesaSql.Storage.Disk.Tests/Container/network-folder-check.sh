#!/usr/bin/env bash
# The network folders of the disk on Linux, against real mounts instead of a written table: Samba shares a folder inside one privileged
# container, which mounts it by CIFS several times, with tmpfs mounts and symbolic links around them, and NetworkFolderCheck.cs asks the
# public detector of DiskStorage about each folder. It needs Docker. About two minutes.
# Run it from the root of the repository: bash AmbesaSql.Storage.Disk.Tests/Container/network-folder-check.sh
# With AMBESASQL_PACKAGES, a folder of packages, the AmbesaSQL packages come from there too, and not only from nuget.org.
set -euo pipefail
export MSYS_NO_PATHCONV=1

here="$(cd "$(dirname "$0")" && (pwd -W 2>/dev/null || pwd))"
packages=()
if [ -n "${AMBESASQL_PACKAGES:-}" ]; then packages=(--mount "type=bind,source=$AMBESASQL_PACKAGES,target=/packages,readonly"); fi

docker run --rm -i --privileged \
    --mount "type=bind,source=$here/NetworkFolderCheck,target=/check,readonly" \
    ${packages[@]+"${packages[@]}"} \
    mcr.microsoft.com/dotnet/sdk:11.0 bash -s <<'INSIDE'
set -euo pipefail
apt-get update -qq > /dev/null
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq samba cifs-utils > /dev/null

mkdir -p /srv/datos/local /srv/datos/ventas
chmod -R 0777 /srv/datos
cat > /etc/samba/smb.conf <<'SAMBA'
[global]
map to guest = Bad User
server min protocol = SMB3
[datos]
path = /srv/datos
guest ok = yes
read only = no
SAMBA
smbd --daemon
sleep 2

share() { mkdir -p "$1"; mount -t cifs //127.0.0.1/datos "$1" -o guest,vers=3.1.1; }
share /mnt/samba
share "/mnt/con espacios"
mount -t tmpfs tmpfs /mnt/samba/local
mkdir -p /mnt/tapado && mount -t tmpfs tmpfs /mnt/tapado && share /mnt/tapado
mkdir -p /mnt/memoria && mount -t tmpfs tmpfs /mnt/memoria
mkdir -p /mnt/samba-parecida /data/ventas

mkdir -p /work/target/inner
ln -s target /work/first
ln -s /work/first/inner /work/second
ln -s /mnt/samba/ventas /work/to-the-share
grep -E 'cifs|tmpfs' /proc/self/mounts | grep -v '^tmpfs /dev' || true

mkdir -p /run/check && cp /check/NetworkFolderCheck.cs /run/check/
if [ -d /packages ]; then
    cat > /run/check/nuget.config <<'NUGET'
<configuration><packageSources><add key="local" value="/packages" /></packageSources></configuration>
NUGET
fi
cd /run/check
dotnet run NetworkFolderCheck.cs -- \
    network:/mnt/samba network:/mnt/samba/ventas network:/mnt/samba/does/not/exist "network:/mnt/con espacios/ventas" \
    network:/mnt/tapado/datos network:/work/to-the-share network:/work/to-the-share/does/not/exist \
    local:/mnt/samba/local/datos local:/mnt/memoria/datos local:/mnt/samba-parecida/datos local:/data/ventas \
    local:/work/second local:/work/second/nueva local:/tmp
INSIDE
