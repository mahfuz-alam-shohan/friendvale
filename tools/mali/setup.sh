#!/bin/bash
# Builds the open-source compiler for the test phone's graphics chip (Mali-G52, from Mesa's Panfrost driver), without the chip itself.
# Ubuntu 24.04 or newer; about five minutes, once. Goes to $MALI (default ~/.cache/friendvale-mali).
set -e
MALI=${MALI:-$HOME/.cache/friendvale-mali}; HERE=$(cd "$(dirname "$0")" && pwd)
[ -x "$MALI/pan" ] && [ "$MALI/pan" -nt "$HERE/pan.c" ] && { echo "Ready: $MALI"; exit 0; }
SUDO=$([ "$(id -u)" = 0 ] || echo sudo)
mkdir -p "$MALI"; cd "$MALI"
if [ ! -e build/src/egl/libEGL.so ]; then
    . /etc/os-release
    echo "deb-src http://archive.ubuntu.com/ubuntu $VERSION_CODENAME main universe
deb-src http://archive.ubuntu.com/ubuntu $VERSION_CODENAME-updates main universe" | $SUDO tee /etc/apt/sources.list.d/friendvale-src.list >/dev/null
    $SUDO apt-get update -q >/dev/null
    $SUDO apt-get install -y -q dpkg-dev glslang-tools spirv-cross ninja-build bison flex python3-venv python3-mako python3-yaml libdrm-dev libexpat1-dev zlib1g-dev libelf-dev pkg-config \
        spirv-tools spirv-headers llvm-20-dev libclang-20-dev libclang-cpp20-dev clang-20 libllvmspirvlib-20-dev libclc-20 libclc-20-dev llvm-spirv-20 >/dev/null
    apt-get source -q --download-only mesa >/dev/null
    mkdir -p src; tar xf mesa_*.orig.tar.xz -C src --strip-components=1
    python3 -m venv --system-site-packages venv; venv/bin/pip install -q 'meson>=1.4'
    export PATH=/usr/lib/llvm-20/bin:$PATH
    venv/bin/meson setup build src -Dbuildtype=release -Dgallium-drivers=panfrost -Dvulkan-drivers= -Dtools=panfrost,drm-shim -Dplatforms= -Dglx=disabled -Degl=enabled -Dgbm=enabled \
        -Dgles1=disabled -Dgles2=enabled -Dopengl=true -Dllvm=enabled -Dvideo-codecs= -Dgallium-va=disabled -Dvalgrind=disabled -Dlibunwind=disabled -Dlmsensors=disabled >/dev/null
    ninja -C build | tail -1
fi
venv/bin/meson install -C build --destdir "$MALI/out" --quiet >/dev/null
L=$MALI/out/usr/local/lib/$(uname -m)-linux-gnu
cc "$HERE/pan.c" -o pan -Isrc/include -Iout/usr/local/include "$L/libEGL.so" "$L/libGLESv2.so" "$L/libgbm.so" -Wl,-rpath-link,"$L" -w
echo "Ready: $MALI"
