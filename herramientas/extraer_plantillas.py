#!/usr/bin/env python3
"""Busca en el código descompilado los textos que se arman uniendo partes
(p. ej. Label.text = Name + " ha desaparecido.") y lista los que el diccionario no cubre.

Uso:  python3 extraer_plantillas.py <carpeta_descompilada> <salida.tsv>

Cada fila: patrón regex propuesto <TAB> ejemplo <TAB> archivo:línea
Para saber si ya está cubierto, se arma un ejemplo reemplazando cada parte variable
por un nombre ("Kokona") y por un número ("7") y se prueba contra el diccionario.
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from comun import cargar_carpeta  # noqa: E402

ASIGNACION = re.compile(r"\b(?:[A-Za-z_][\w\[\]\.]*\.)?(?:text|Text|mText)\s*(\+?=)\s*(.+);\s*$")
LITERAL = re.compile(r'"((?:[^"\\]|\\.)*)"')


def partes(expr):
    """Divide 'a + "x" + b' en literales y variables (respetando paréntesis y comillas)."""
    trozos, nivel, actual, i = [], 0, "", 0
    while i < len(expr):
        c = expr[i]
        if c == '"':
            j = i + 1
            while j < len(expr) and expr[j] != '"':
                j += 2 if expr[j] == "\\" else 1
            actual += expr[i:j + 1]
            i = j + 1
            continue
        if c in "([{":
            nivel += 1
        elif c in ")]}":
            nivel -= 1
        if c == "+" and nivel == 0:
            trozos.append(actual.strip()); actual = ""
        else:
            actual += c
        i += 1
    trozos.append(actual.strip())
    return trozos


def desescapar(s):
    return s.replace('\\"', '"').replace("\\n", "\n").replace("\\t", "\t").replace("\\\\", "\\")


def main():
    carpeta, destino = Path(sys.argv[1]), Path(sys.argv[2])
    raiz = Path(__file__).resolve().parent.parent
    exactas, patrones = cargar_carpeta(raiz / "traducciones" / "es")

    def cubierto(t):
        n = t.strip()
        return n in exactas or any(p.fullmatch(n) for p, _ in patrones)

    vistos, filas = set(), []
    for f in sorted(carpeta.rglob("*.cs")):
        for num, linea in enumerate(f.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            m = ASIGNACION.search(linea)
            if not m or '"' not in m.group(2) or "+" not in m.group(2):
                continue
            trozos = partes(m.group(2))
            if m.group(1) == "+=":
                trozos = ["<prev>"] + trozos
            regex, ej_nombre, ej_num, grupos, texto_fijo = "", "", "", 0, ""
            for t in trozos:
                lit = LITERAL.fullmatch(t)
                if lit:
                    v = desescapar(lit.group(1))
                    regex += re.escape(v).replace("\\ ", " ")
                    ej_nombre += v; ej_num += v; texto_fijo += v
                else:
                    if regex.endswith("(.+?)"):
                        continue
                    grupos += 1
                    regex += "(.+?)"
                    ej_nombre += "Kokona"; ej_num += "7"
            if len(re.findall(r"[A-Za-z]{2,}", texto_fijo)) < 2:
                continue  # casi todo variable: no vale la pena
            regex = "^" + regex.strip() + "$"
            if regex in vistos:
                continue
            vistos.add(regex)
            if cubierto(ej_nombre) or cubierto(ej_num):
                continue
            filas.append((f.stem, num, regex, ej_nombre))
    filas.sort()
    destino.write_text("".join(
        f"{r.replace(chr(10), '\\n')}\t{e.replace(chr(10), '\\n')}\t{a}:{n}\n" for a, n, r, e in filas),
        encoding="utf-8")
    print(f"{len(filas)} plantillas sin cubrir -> {destino}")


if __name__ == "__main__":
    main()
