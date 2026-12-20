#!/usr/bin/env bash
# Rebuild Fretloom.Desktop/Native/linux-x64/libSDL2-2.0.so.0 from source.
#
# Why: the Linux bundle must play audio without the user installing ffmpeg,
# mpv, paplay or aplay. We bundle an audio-enabled SDL2 2.0.10 (zlib license).
# It is built on Ubuntu 20.04 (glibc 2.31) with only audio + events + timers
# enabled; ALSA and PulseAudio are loaded dynamically at runtime (no link-time
# dependency), and the disk/dummy drivers are built in as safe fallbacks.
#
# Usage:  bash scripts/build-linux-sdl2.sh
# Needs:  Docker with internet access to archive.ubuntu.com.
#         Optional: SDL2_OUT=.tmp-sdl-out to write to a scratch directory.
#
# The resulting shared library needs only libc/libm/libdl/libpthread and
# glibc >= 2.29 (verified with `ldd` + a GLIBC_ symbol scan).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT_REL="${SDL2_OUT:-Fretloom.Desktop/Native/linux-x64}"
mkdir -p "$ROOT/$OUT_REL"

# Git Bash on Windows would otherwise rewrite the container paths /tmp and
# /repo into Windows paths; convert only the bind-mount source explicitly.
HOST_ROOT="$ROOT"
case "$(uname -s)" in
  MINGW*|MSYS*) HOST_ROOT="$(cygpath -w "$ROOT")"; export MSYS_NO_PATHCONV=1 ;;
esac

docker run --rm \
  -v "$HOST_ROOT:/repo" \
  -e "SDL2_OUT=$OUT_REL" \
  -w /tmp \
  ubuntu:20.04 bash -lc '
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive

# focal ships SDL 2.0.10; fetch its source plus the headers needed to compile
# the ALSA and PulseAudio backends.
sed -i "s/^deb /deb-src /" /etc/apt/sources.list
{
  echo "deb http://archive.ubuntu.com/ubuntu/ focal main restricted universe multiverse"
  echo "deb http://archive.ubuntu.com/ubuntu/ focal-updates main restricted universe multiverse"
  echo "deb http://security.ubuntu.com/ubuntu/ focal-security main restricted universe multiverse"
} >> /etc/apt/sources.list
apt-get update -qq
apt-get install -y -qq --no-install-recommends \
  build-essential xz-utils ca-certificates libasound2-dev libpulse-dev
apt-get source -qq libsdl2

# Depending on whether dpkg-dev was already present, apt either unpacks the
# patched source tree (libsdl2-*) or only downloads the upstream tarball.
SRC="$(ls -d libsdl2-* 2>/dev/null | head -n 1 || true)"
if [ -z "$SRC" ]; then
  tar xf libsdl2_*.orig.tar.xz
  SRC="$(ls -d SDL2-* | head -n 1)"
fi
cd "$SRC"
./configure --prefix=/opt/sdl2 \
  --disable-video --disable-render --disable-joystick --disable-haptic \
  --disable-sensor --disable-power --disable-filesystem \
  --enable-audio --enable-alsa-shared --enable-pulseaudio-shared \
  --disable-jack --disable-esd --disable-nas --disable-sndio --disable-arts --disable-oss
grep -E "Audio drivers" config.log || true
make -j"$(nproc)"
strip --strip-unneeded build/.libs/libSDL2-2.0.so.0.10.0

cp build/.libs/libSDL2-2.0.so.0.10.0 "/repo/$SDL2_OUT/libSDL2-2.0.so.0"
cp COPYING.txt "/repo/$SDL2_OUT/SDL2-LICENSE.txt"
echo "Rebuilt SDL2 2.0.10 (audio only) into $SDL2_OUT"
'
