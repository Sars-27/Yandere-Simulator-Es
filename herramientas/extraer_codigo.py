#!/usr/bin/env python3
"""Extrae textos visibles escritos en el código del juego (descompilado con ilspycmd -p).

Uso:  python3 extraer_codigo.py <carpeta_descompilada> <salida.json>

Toma las cadenas literales de los .cs y descarta las que claramente no se muestran
(nombres de animaciones, rutas, claves de guardado, mensajes de depuración…).
"""
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

CADENA = re.compile(r'(?<![@$])"((?:[^"\\\n]|\\.)*)"')
# Líneas donde las cadenas son nombres internos, no texto en pantalla.
LINEA_INTERNA = re.compile(
    r"Debug\.Log|CrossFade|\.Play\(|Animation\[|\.Blend\(|GetComponent|Find\(|FindWithTag|PlayerPrefs|"
    r"Resources\.Load|LoadLevel|LoadScene|SetTrigger|SetBool|SetFloat|SetInteger|GetBool|GetFloat|"
    r"Invoke\(|CancelInvoke|StartCoroutine|SendMessage|Shader\.|\.shader|SetTexture|GetTexture|"
    r"SetColor|mainTexture|material\.|\[\"|CompareTag|\.tag\b|\.name\b|GetKey|GetButton|GetAxis|"
    r"Input\.|SaveFile|Path\.Combine|File\.|Directory\.|Application\.|Regex|\.Contains\(\"|"
    r"StartsWith|EndsWith|IndexOf|Replace\(\"|Split\(|ToString\(\"|Format\(\"\{|\.Log\(|"
    r"AddComponent|ParseFloat|int\.Parse|Instantiate|LayerMask|SceneManager|Steam|Achievement|"
    r"Discord|WWW|UnityWebRequest|http|PlayClip|AudioClip|Profiler|Gizmos|EditorPrefs|OnGUI|GUI\."
)
INTERNO = re.compile(r"^[a-z0-9_]+$|^f02_|^[A-Za-z0-9]+_[A-Za-z0-9_]+$|^[A-Za-z]+\d+$|[/\\].*\.|^\W*$|^#|^<")
# Debe parecer texto en pantalla: dos letras y (espacio, o empezar con mayúscula).
VISIBLE = re.compile(r"[A-Za-z]{2}")


def desescapar(s):
    try:
        return bytes(s, "utf-8").decode("unicode_escape").encode("latin-1").decode("utf-8")
    except Exception:  # noqa: BLE001
        return s.replace('\\"', '"').replace("\\n", "\n").replace("\\\\", "\\")


def main():
    carpeta, destino = Path(sys.argv[1]), Path(sys.argv[2])
    textos = defaultdict(set)
    for f in sorted(carpeta.rglob("*.cs")):
        for linea in f.read_text(encoding="utf-8", errors="replace").splitlines():
            if LINEA_INTERNA.search(linea) or linea.lstrip().startswith(("//", "[", "case ")):
                continue
            for m in CADENA.finditer(linea):
                t = desescapar(m.group(1))
                n = t.strip()
                if len(n) < 2 or not VISIBLE.search(n) or INTERNO.search(n):
                    continue
                if " " not in n and not n[:1].isupper():
                    continue
                textos[t].add(f.stem)
    destino.write_text(json.dumps({k: sorted(v) for k, v in sorted(textos.items())},
                                  ensure_ascii=False, indent=0), encoding="utf-8")
    print(f"{len(textos)} textos distintos -> {destino}")


if __name__ == "__main__":
    main()
