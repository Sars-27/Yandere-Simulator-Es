#!/usr/bin/env bash
# Arma dist/paquete.zip: todo lo que el instalador copia a la carpeta del juego.
# Descarga BepInEx y XUnity (versiones fijas, verificadas con SHA256), compila el mod
# y junta traducciones, configuración, lanzador de Linux y licencias.
set -euo pipefail
cd "$(dirname "$0")/.."
RAIZ=$PWD
CACHE=$RAIZ/dist/cache
PAQ=$RAIZ/dist/paquete
mkdir -p "$CACHE"; rm -rf "$PAQ" "$RAIZ/dist/paquete.zip"; mkdir -p "$PAQ"

descargar() { # url sha256 archivo
  local destino="$CACHE/$3"
  if [ ! -f "$destino" ] || ! echo "$2  $destino" | sha256sum -c --quiet - 2>/dev/null; then
    echo "Descargando $3..."; curl -fsSL -o "$destino" "$1"
  fi
  echo "$2  $destino" | sha256sum -c --quiet - || { echo "SHA256 incorrecto: $3"; exit 1; }
}
descargar https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip \
  6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755 BepInEx.zip
descargar https://github.com/bbepis/XUnity.AutoTranslator/releases/download/v5.6.3.1/XUnity.AutoTranslator-BepInEx-5.6.3.1.zip \
  6c3ff03aafe9708f25c2115c0c04c255b6a9d88e716896ae7bacb590a8777609 XUnity.zip
for l in "BepInEx/BepInEx/v5.4.23.6/LICENSE BepInEx-LICENSE.txt" "bbepis/XUnity.AutoTranslator/v5.6.3.1/LICENSE XUnity-LICENSE.txt"; do
  set -- $l; [ -f "$CACHE/$2" ] || curl -fsSL -o "$CACHE/$2" "https://raw.githubusercontent.com/$1"
done

unzip -q "$CACHE/BepInEx.zip" -d "$PAQ" -x changelog.txt   # changelog.txt chocaría con el del juego
unzip -q "$CACHE/XUnity.zip" -d "$PAQ"

echo "Compilando el mod..."
dotnet build mod -c Release -o "$RAIZ/dist/mod" -v quiet -nologo
mkdir -p "$PAQ/BepInEx/plugins/YandereIdioma" "$PAQ/BepInEx/config" "$PAQ/BepInEx/Translation/es/Text" "$PAQ/BepInEx/YandereES"
cp "$RAIZ/dist/mod/YandereIdioma.dll" "$PAQ/BepInEx/plugins/YandereIdioma/"
cp traducciones/es/*.txt "$PAQ/BepInEx/Translation/es/Text/"
cp config/AutoTranslatorConfig.ini config/yandere.idioma.cfg "$PAQ/BepInEx/config/"
cp "lanzadores/linux/Jugar en Español.sh" "$PAQ/BepInEx/YandereES/"
cp LICENSE "$PAQ/BepInEx/YandereES/LICENSE.txt"
cp THIRD_PARTY_NOTICES.md "$CACHE/BepInEx-LICENSE.txt" "$CACHE/XUnity-LICENSE.txt" "$PAQ/BepInEx/YandereES/"
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' mod/YandereIdioma.csproj)
echo "$VERSION" > "$PAQ/BepInEx/YandereES/version.txt"

python3 -I -c "import shutil,sys; shutil.make_archive(sys.argv[1], 'zip', sys.argv[2])" "$RAIZ/dist/paquete" "$PAQ"
echo "Listo: dist/paquete.zip (versión $VERSION, $(du -h "$RAIZ/dist/paquete.zip" | cut -f1))"
