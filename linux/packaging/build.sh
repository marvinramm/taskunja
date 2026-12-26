#!/usr/bin/env bash
# Builds the Linux packages: AppImage, .deb and .rpm.
# Usage: linux/packaging/build.sh <x64|arm64> <version> [output folder]
# Needs: .NET 10 SDK, squashfs-tools, dpkg-deb, rpmbuild, curl
set -euo pipefail

arch=${1:?x64 or arm64}
version=${2:?version, e.g. 0.8.0}
# Real path: with a symlink in it, the build silently leaves out libraries of the shared core.
root=$(cd "$(dirname "$0")/../.." && pwd -P)
out=$(mkdir -p "${3:-$root/dist}" && cd "${3:-$root/dist}" && pwd)
id=io.github.marvinramm.taskunja

# AppImage runtime: fixed version, checked before use
runtime_url=https://github.com/AppImage/type2-runtime/releases/download/20251108
case $arch in
  x64)   machine=x86_64;  deb_arch=amd64; runtime_sha=2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d ;;
  arm64) machine=aarch64; deb_arch=arm64; runtime_sha=00cbdfcf917cc6c0ff6d3347d59e0ca1f7f45a6df1a428a0d6d8a78664d87444 ;;
  *) echo "Unknown architecture: $arch" >&2; exit 1 ;;
esac

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

echo "== Publish ($arch, $version)"
dotnet publish "$root/linux/Taskunja.Linux/Taskunja.Linux.csproj" -c Release -r "linux-$arch" -p:Version="$version" \
  --artifacts-path "$work/artifacts" -o "$work/publish" -v quiet -nologo

echo "== File tree"
tree=$work/tree
app=$tree/usr/lib/taskunja
mkdir -p "$app" "$tree/usr/bin" "$tree/usr/share/applications" "$tree/usr/share/metainfo" \
  "$tree/usr/share/icons/hicolor/scalable/apps" "$tree/usr/share/icons/hicolor/256x256/apps"
cp -r "$work/publish/." "$app/"
find "$app" -name '*.pdb' -delete
find "$tree" -type d -exec chmod 755 {} +
find "$tree" -type f -exec chmod 644 {} +
chmod 755 "$app/taskunja"
ln -s ../lib/taskunja/taskunja "$tree/usr/bin/taskunja"
install -m644 "$root/linux/packaging/$id.desktop" "$tree/usr/share/applications/"
sed -e "s/@VERSION@/$version/" -e "s/@DATE@/$(date -u +%F)/" "$root/linux/packaging/$id.metainfo.xml" > "$tree/usr/share/metainfo/$id.metainfo.xml"
chmod 644 "$tree/usr/share/metainfo/$id.metainfo.xml"
install -m644 "$root/docs/logo.svg" "$tree/usr/share/icons/hicolor/scalable/apps/$id.svg"
install -m644 "$root/linux/Taskunja.Linux/Assets/Logo.png" "$tree/usr/share/icons/hicolor/256x256/apps/$id.png"

echo "== AppImage"
appdir=$work/AppDir
cp -a "$tree" "$appdir"
ln -s usr/lib/taskunja/taskunja "$appdir/AppRun"
ln -s "usr/share/applications/$id.desktop" "$appdir/$id.desktop"
ln -s "usr/share/icons/hicolor/256x256/apps/$id.png" "$appdir/$id.png"
ln -s "$id.png" "$appdir/.DirIcon"
curl -fsSL --retry 3 -o "$work/runtime" "$runtime_url/runtime-$machine"
echo "$runtime_sha  $work/runtime" | sha256sum --check --quiet
mksquashfs "$appdir" "$work/app.squashfs" -root-owned -noappend -comp zstd -Xcompression-level 19 -quiet -no-progress
appimage=$out/Taskunja-v$version-$machine.AppImage
cat "$work/runtime" "$work/app.squashfs" > "$appimage"
chmod 755 "$appimage"

echo "== deb"
deb=$work/deb
cp -a "$tree" "$deb"
mkdir -p "$deb/DEBIAN" "$deb/usr/share/doc/taskunja"
cp "$root/LICENSE" "$deb/usr/share/doc/taskunja/copyright"
cat > "$deb/DEBIAN/control" <<EOF
Package: taskunja
Version: $version
Architecture: $deb_arch
Maintainer: Marvin Ramm <marvin@ramm-eng.de>
Installed-Size: $(du -sk "$tree" | cut -f1)
Depends: libc6 (>= 2.27), libgcc-s1, libstdc++6, libssl3t64 | libssl3, ca-certificates, libfontconfig1, libx11-6, libice6, libsm6, libxext6, libxi6, libxrandr2, libxcursor1, xdg-utils
Section: utils
Priority: optional
Homepage: https://github.com/marvinramm/taskunja
Description: Fast, offline-first client for Vikunja
 Shows and edits the tasks of a Vikunja server: today, upcoming, calendar,
 list and Kanban views, quick add, reminders. Works offline.
EOF
dpkg-deb --root-owner-group -Zxz --build "$deb" "$out/Taskunja-v$version-$deb_arch.deb" > /dev/null

echo "== rpm"
cat > "$work/taskunja.spec" <<EOF
Name: taskunja
Version: $version
Release: 1
Summary: Fast, offline-first client for Vikunja
License: Apache-2.0
URL: https://github.com/marvinramm/taskunja
AutoReqProv: no
Requires: glibc >= 2.27, libgcc, libstdc++, openssl-libs, ca-certificates, fontconfig, libX11, libICE, libSM, libXext, libXi, libXrandr, libXcursor, xdg-utils
%description
Shows and edits the tasks of a Vikunja server: today, upcoming, calendar,
list and Kanban views, quick add, reminders. Works offline.
%install
cp -a "$tree/." "%{buildroot}/"
%files
%license /usr/lib/taskunja/LICENSE
/usr/lib/taskunja
/usr/bin/taskunja
/usr/share/applications/$id.desktop
/usr/share/metainfo/$id.metainfo.xml
/usr/share/icons/hicolor/scalable/apps/$id.svg
/usr/share/icons/hicolor/256x256/apps/$id.png
EOF
# The files are finished: no stripping, no debug packages, no build id links.
rpmbuild -bb --quiet --target "$machine" --define "_topdir $work/rpm" --define "_rpmdir $work/rpms" --define "_build_id_links none" \
  --define "debug_package %{nil}" --define "__os_install_post %{nil}" --define "_binary_payload w19.zstdio" "$work/taskunja.spec"
cp "$work/rpms/$machine/"*.rpm "$out/Taskunja-v$version-$machine.rpm"

ls -lh "$out"
