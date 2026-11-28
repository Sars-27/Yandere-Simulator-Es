#!/usr/bin/env python3
"""Revisa los archivos de traducción y falla (código 1) si hay errores.

Uso:  python3 herramientas/validar_traducciones.py [carpeta]
Errores: líneas sin '=', patrones regex inválidos, valores vacíos.
Avisos: claves con espacios al inicio/fin, saltos de línea o etiquetas [..] que no coinciden.
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from comun import leer  # noqa: E402

ETIQUETA = re.compile(r"\[[0-9A-Fa-f]{6}\]|\[-\]|\[/?[bius]\]|\{\d+\}")


def main():
    carpeta = Path(sys.argv[1] if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent / "traducciones" / "es")
    errores = avisos = 0
    for f in sorted(carpeta.glob("*.txt")):
        for n, k, v, pat in leer(f):
            donde = f"{f.name}:{n}"
            if v is None:
                print(f"ERROR {donde}: línea sin '=': {k[:60]}"); errores += 1; continue
            if v == "":
                print(f"ERROR {donde}: traducción vacía para {k[:60]!r}"); errores += 1; continue
            if pat:
                try:
                    re.compile(k)
                except re.error as e:
                    print(f"ERROR {donde}: patrón inválido ({e})"); errores += 1
                continue
            if k != k.strip():
                print(f"AVISO {donde}: la clave tiene espacios al inicio/fin: {k[:60]!r}"); avisos += 1
            if k.count("\n") != v.count("\n"):
                print(f"AVISO {donde}: distinto número de saltos de línea: {k[:60]!r}"); avisos += 1
            if sorted(ETIQUETA.findall(k)) != sorted(ETIQUETA.findall(v)):
                print(f"AVISO {donde}: etiquetas de color/formato distintas: {k[:60]!r}"); avisos += 1
    print(f"\n{errores} errores, {avisos} avisos.")
    sys.exit(1 if errores else 0)


if __name__ == "__main__":
    main()
