"""Lectura del formato de traducción (compartido por las herramientas)."""
import re
from pathlib import Path


def buscar_igual(linea):
    i = 0
    while i < len(linea):
        if linea[i] == "\\":
            i += 2
            continue
        if linea[i] == "=":
            return i
        i += 1
    return -1


def desescapar(s):
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            n = s[i + 1]
            out.append({"n": "\n", "r": "\r", "t": "\t"}.get(n, n))
            i += 2
        else:
            out.append(c)
            i += 1
    return "".join(out)


def leer(archivo):
    """Devuelve [(num_linea, clave, valor, es_patron)]."""
    filas = []
    for n, linea in enumerate(Path(archivo).read_text(encoding="utf-8-sig").splitlines(), 1):
        if not linea or linea.startswith("//"):
            continue
        k = buscar_igual(linea)
        if k <= 0:
            filas.append((n, linea, None, False))
            continue
        clave, valor = linea[:k], linea[k + 1:]
        if clave.startswith('r:"') and clave.endswith('"'):
            filas.append((n, clave[3:-1], desescapar(valor), True))  # el patrón se usa tal cual
        else:
            filas.append((n, desescapar(clave), desescapar(valor), False))
    return filas


def cargar_carpeta(carpeta):
    exactas, patrones = {}, []
    def prioridad(f):  # el mismo orden que usa el mod (el último gana)
        n = f.name
        if n.startswith("Traduccion_previa"): return 1
        if n == "Plantillas.txt": return 3
        if n == "Interfaz.txt": return 4
        return 2
    for f in sorted(Path(carpeta).glob("*.txt"), key=lambda f: (prioridad(f), f.name)):
        if f.name.startswith("_"):
            continue
        for _, k, v, pat in leer(f):
            if v is None:
                continue
            if pat:
                try:
                    patrones.insert(0, (re.compile(k), v))
                except re.error:
                    pass
            else:
                exactas[k] = v
    return exactas, patrones
