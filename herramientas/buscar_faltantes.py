#!/usr/bin/env python3
"""Compara textos extraídos del juego con el diccionario y lista los que faltan.

Uso:  python3 buscar_faltantes.py <textos.json> <salida.tsv>

<textos.json> = {"texto": ["origen", ...]} (de extraer_textos.py o extraer_codigo.py).
La salida tiene: texto escapado <TAB> orígenes, ordenada por origen.
Aplica las mismas reglas que el mod: recorta espacios, prueba sin \\r y prueba los patrones.
"""
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from comun import cargar_carpeta  # noqa: E402

SOLO_SIMBOLOS = re.compile(r"^[\W\d_]*$")


def main():
    raiz = Path(__file__).resolve().parent.parent
    exactas, patrones = cargar_carpeta(raiz / "traducciones" / "es")
    traducidas = set(exactas.values())
    textos = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
    faltan = []
    for t, origen in textos.items():
        n = t.strip()
        if not n or SOLO_SIMBOLOS.match(n) or not re.search(r"[A-Za-z]{2}", n):
            continue
        if n in exactas or n.replace("\r", "") in exactas or n in traducidas:
            continue
        if any(p.fullmatch(n) for p, _ in patrones):
            continue
        faltan.append((",".join(origen[:3]), n))
    faltan.sort()
    esc = lambda s: s.replace("\\", "\\\\").replace("\r", "").replace("\n", "\\n").replace("\t", " ")
    Path(sys.argv[2]).write_text("".join(f"{esc(t)}\t{o}\n" for o, t in faltan), encoding="utf-8")
    print(f"{len(faltan)} de {len(textos)} textos sin traducción -> {sys.argv[2]}")


if __name__ == "__main__":
    main()
