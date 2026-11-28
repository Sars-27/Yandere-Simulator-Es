#!/usr/bin/env bash
# Genera los instaladores en dist/:
#   InstaladorYandereES-<versión>-Windows.exe
#   InstaladorYandereES-<versión>-x86_64.AppImage
# Requiere: .NET SDK 10, curl, python3. (appimagetool se descarga solo.)
set -euo pipefail
cd "$(dirname "$0")/.."
RAIZ=$PWD
./herramientas/armar_paquete.sh
VERSION=$(cat dist/paquete/BepInEx/YandereES/version.txt)
PROY=instalador/InstaladorYandereES/InstaladorYandereES.csproj

echo "Publicando para Windows..."
dotnet publish "$PROY" -c Release -r win-x64 -o dist/win -nologo -v quiet -p:Version="$VERSION"
cp dist/win/InstaladorYandereES.exe "dist/InstaladorYandereES-$VERSION-Windows.exe"

echo "Publicando para Linux..."
dotnet publish "$PROY" -c Release -r linux-x64 -o dist/linux -nologo -v quiet -p:Version="$VERSION"

echo "Armando AppImage..."
APPDIR=dist/AppDir; rm -rf "$APPDIR"; mkdir -p "$APPDIR/usr/bin"
cp dist/linux/InstaladorYandereES "$APPDIR/usr/bin/"
cp instalador/recursos/icono.svg "$APPDIR/yandere-es-instalador.svg"
cat > "$APPDIR/yandere-es-instalador.desktop" <<DESK
[Desktop Entry]
Type=Application
Name=Instalador Yandere Simulator en Español
Exec=InstaladorYandereES
Icon=yandere-es-instalador
Categories=Utility;
Terminal=false
DESK
cat > "$APPDIR/AppRun" <<'RUN'
#!/bin/sh
exec "$(dirname "$(readlink -f "$0")")/usr/bin/InstaladorYandereES" "$@"
RUN
chmod +x "$APPDIR/AppRun" "$APPDIR/usr/bin/InstaladorYandereES"

TOOL=dist/cache/appimagetool-x86_64.AppImage
if [ ! -x "$TOOL" ]; then
  curl -fsSL -o "$TOOL" https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage
  chmod +x "$TOOL"
fi
# --appimage-extract-and-run: funciona aunque no haya FUSE (por ejemplo en GitHub Actions).
ARCH=x86_64 "$TOOL" --appimage-extract-and-run --no-appstream "$APPDIR" "dist/InstaladorYandereES-$VERSION-x86_64.AppImage" >/dev/null

(cd dist && sha256sum "InstaladorYandereES-$VERSION-Windows.exe" "InstaladorYandereES-$VERSION-x86_64.AppImage" > "SHA256SUMS-$VERSION.txt")
echo
ls -lh dist/InstaladorYandereES-"$VERSION"-* dist/SHA256SUMS-"$VERSION".txt
