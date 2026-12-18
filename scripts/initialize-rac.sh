#!/bin/sh
# Builds the rac command in a container and puts it in .rac/bin, like Initialize-Rac.ps1.
# It needs only Podman or Docker. Set RAC_ENGINE to choose one, or RAC_IMAGE to use another .NET 11 SDK image.
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
image=${RAC_IMAGE:-mcr.microsoft.com/dotnet/sdk:11.0}

engine=${RAC_ENGINE:-}
# .container.local.yaml, which Git ignores, changes .container.yaml on this computer, so it comes first.
for file in "$root/.container.local.yaml" "$root/.container.yaml"; do
    if [ -z "$engine" ] && [ -f "$file" ]; then
        engine=$(sed -n "s/^[[:space:]{]*[\"']\{0,1\}engine[\"']\{0,1\}[[:space:]]*:[[:space:]]*[\"']\{0,1\}\(podman\|docker\)[^a-z].*/\1/p; s/^engine:[[:space:]]*\(podman\|docker\)$/\1/p" "$file" | head -n 1)
    fi
done
if [ -z "$engine" ]; then
    for candidate in podman docker; do
        if "$candidate" info >/dev/null 2>&1; then engine=$candidate; break; fi
    done
fi
case $engine in
    podman | docker) ;;
    *) echo "No container engine answers. Start Podman or Docker, or set RAC_ENGINE to podman or docker." >&2; exit 1 ;;
esac

case $(uname -s) in
    Linux) system=linux; for file in /lib/ld-musl-*; do if [ -e "$file" ]; then system=linux-musl; fi; done ;;
    Darwin) system=osx ;;
    *) echo "Use scripts/Initialize-Rac.ps1 on this system." >&2; exit 1 ;;
esac
case $(uname -m) in
    x86_64 | amd64) runtime=$system-x64 ;;
    aarch64 | arm64) runtime=$system-arm64 ;;
    *) echo "There is no .NET runtime for $(uname -m)." >&2; exit 1 ;;
esac

# The container sees the sources read-only. It can write only to the folder that receives rac.
mkdir -p "$root/.rac/bin"
set -- --mount "type=bind,source=$root/.rac/bin,target=/out" --mount "type=bind,source=$root/src,target=/work/src,readonly" \
    --mount "type=bind,source=$root/Registries,target=/work/Registries,readonly"
for file in "$root"/Directory.*; do
    set -- "$@" --mount "type=bind,source=$file,target=/work/${file##*/},readonly"
done
container=$("$engine" run --detach --stop-timeout 0 --user 0:0 --security-opt label=disable --workdir /work \
    --env UseArtifactsOutput=true --env ArtifactsPath=/work/artifacts \
    --volume rac-cache-nuget:/var/cache/rac/rac-cache-nuget --env NUGET_PACKAGES=/var/cache/rac/rac-cache-nuget "$@" --entrypoint sleep "$image" infinity | tail -n 1)
trap '"$engine" rm -f "$container" >/dev/null' EXIT
trap 'exit 130' INT TERM
"$engine" exec -w /work "$container" dotnet publish src/RaC.Cli -c Release -f net11.0 -r "$runtime" \
    --self-contained -p:PublishSingleFile=true -p:DebugType=none -o /out --nologo -v quiet
# With Docker on Linux, the file belongs to root. Give it to the owner of the sources.
"$engine" exec "$container" sh -c 'chown "$(stat -c %u:%g /work/src)" /out/rac' || true
echo "$root/.rac/bin/rac"
