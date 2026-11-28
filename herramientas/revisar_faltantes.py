#!/usr/bin/env python3
"""Limpia el registro de frases sin traducir que crea el mod mientras juegas.

Uso:  python3 herramientas/revisar_faltantes.py <BepInEx/Faltantes_es.txt> [salida.txt]

Quita las frases que ya están traducidas (exactas o por patrón), los pedazos de
textos que aparecen letra por letra y los duplicados. La salida tiene el formato
'frase=' listo para completar y pegar en traducciones/es/Interfaz.txt.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from comun import cargar_carpeta  # noqa: E402


def main():
    if len(sys.argv) < 2:
        print(__doc__); sys.exit(2)
    raiz = Path(__file__).resolve().parent.parent
    exactas, patrones = cargar_carpeta(raiz / "traducciones" / "es")
    traducidas = set(exactas.values())
    frases = []
    for linea in Path(sys.argv[1]).read_text(encoding="utf-8-sig").splitlines():
        f = linea.replace("\\n", "\n").strip()
        if f and f not in frases:
            frases.append(f)
    quedan = []
    for f in frases:
        if f in exactas or f in traducidas:
            continue
        if any(p.fullmatch(f) for p, _ in patrones):
            continue
        # Pedazo de un texto letra por letra: es el inicio de otra frase más larga del registro.
        if any(o != f and o.startswith(f) for o in frases):
            continue
        quedan.append(f)
    def escapar(s):
        return s.replace("\\", "\\\\").replace("=", "\\=").replace("\n", "\\n")
    salida = "".join(escapar(f) + "=\n" for f in quedan)
    if len(sys.argv) > 2:
        Path(sys.argv[2]).write_text(salida, encoding="utf-8")
        print(f"{len(quedan)} frases por traducir (de {len(frases)}) -> {sys.argv[2]}")
    else:
        sys.stdout.write(salida)
        print(f"\n# {len(quedan)} frases por traducir (de {len(frases)})", file=sys.stderr)


if __name__ == "__main__":
    main()
