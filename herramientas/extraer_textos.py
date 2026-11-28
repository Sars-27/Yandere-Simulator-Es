#!/usr/bin/env python3
"""Extrae los textos de las escenas y assets del juego (campos de texto de los MonoBehaviour).

Requiere un entorno con:  pip install UnityPy TypeTreeGeneratorAPI
Uso:  python extraer_textos.py <carpeta_del_juego> <salida.json>

Recorre todos los MonoBehaviour (etiquetas NGUI, subtítulos, diálogos, descripciones…)
y guarda cada texto con el script y campo de donde salió: {"texto": ["Script.campo", ...]}.
"""
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

# Campos de Unity/NGUI que nunca son texto visible.
IGNORAR_CAMPOS = {
    "m_Name", "mSpriteName", "mFont", "m_Script", "mAtlas", "functionName", "methodName",
    "m_MethodName", "m_TypeName", "m_AssemblyTypeName", "eventReceiver", "callWhenFinished",
    "m_ObjectArgumentAssemblyTypeName", "m_StringArgument", "spriteName", "animationName",
    "AnimName", "clipName", "m_TargetAssemblyTypeName",
}
PARECE_TEXTO = re.compile(r"[A-Za-z]{2}")
PARECE_IDENTIFICADOR = re.compile(r"^[A-Za-z0-9_./\\-]+$")  # nombres de anim., rutas, etc.


def recorrer(valor, ruta, salida):
    if isinstance(valor, str):
        salida.append((ruta, valor))
    elif isinstance(valor, dict):
        for k, v in valor.items():
            if k not in IGNORAR_CAMPOS:
                recorrer(v, k, salida)
    elif isinstance(valor, list):
        for v in valor:
            recorrer(v, ruta, salida)


def main():
    juego, destino = Path(sys.argv[1]), Path(sys.argv[2])
    datos = juego / "YandereSimulator_Data"
    gen = TypeTreeGenerator("6000.2.8f1")
    gen.load_local_dll_folder(str(datos / "Managed"))

    textos = defaultdict(set)
    archivos = sorted(p for p in datos.iterdir()
                      if p.is_file() and (p.name.startswith(("level", "sharedassets", "resources"))
                                          or p.name == "globalgamemanagers.assets")
                      and not p.name.endswith((".resS", ".resource")))
    for i, f in enumerate(archivos, 1):
        try:
            env = UnityPy.load(str(f))
            env.typetree_generator = gen
        except Exception as e:  # noqa: BLE001
            print(f"[{i}/{len(archivos)}] {f.name}: no se pudo abrir ({e})", file=sys.stderr)
            continue
        n = 0
        for o in env.objects:
            if o.type.name != "MonoBehaviour":
                continue
            try:
                arbol = o.read_typetree()
            except Exception:  # noqa: BLE001
                continue
            try:
                script = o.read(check_read=False).m_Script.read().m_ClassName
            except Exception:  # noqa: BLE001
                script = "?" if "mText" not in arbol else "UILabel"
            encontrados = []
            recorrer(arbol, "", encontrados)
            for campo, t in encontrados:
                t2 = t.strip()
                if len(t2) < 2 or not PARECE_TEXTO.search(t2):
                    continue
                if " " not in t2 and PARECE_IDENTIFICADOR.match(t2) and not t2[:1].isupper():
                    continue
                textos[t].add(f"{script}.{campo}")
                n += 1
        print(f"[{i}/{len(archivos)}] {f.name}: {n} textos", file=sys.stderr)

    destino.write_text(json.dumps({k: sorted(v) for k, v in sorted(textos.items())},
                                  ensure_ascii=False, indent=0), encoding="utf-8")
    print(f"{len(textos)} textos distintos -> {destino}", file=sys.stderr)


if __name__ == "__main__":
    main()
