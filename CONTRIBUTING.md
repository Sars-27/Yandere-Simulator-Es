# Cómo contribuir

## Corregir o agregar traducciones
Las traducciones están en `traducciones/es/`. Cada línea es:

```
Texto original en inglés=Texto en español
```

- Escapes: `\n` = salto de línea, `\=` = signo igual literal, `\\` = barra.
- Patrones (para textos con partes variables):
  `r:"^Day (\d+)$"=Día $1`. El patrón es una expresión regular de .NET; `$1`, `$2`… son los grupos.
- Las líneas que empiezan con `//` son comentarios.

### ¿En qué archivo?
| Archivo | Uso | Prioridad |
|---|---|---|
| `Interfaz.txt` | **Revisado a mano.** Pon aquí tus correcciones | Máxima |
| `Plantillas.txt` | Patrones generados desde el código del juego | Alta |
| `Traduccion_previa*.txt` | Traducción automática inicial | Baja |

Si una frase está en varios archivos, gana el de mayor prioridad. Para corregir una traducción
automática, **agrega la línea corregida en `Interfaz.txt`** (no hace falta borrarla del otro).

### Reglas de estilo
- Español neutro. Tuteo (*"Pulsa"*, *"Tienes"*).
- Los nombres propios no se traducen (Ayano, Senpai, Akademi, Info-chan).
- Conserva mayúsculas, signos y saltos de línea del original. Los botones (A, B, X, LB…) no se traducen.
- Respeta las etiquetas de color de NGUI como `[FF0000]` y `[-]`.

### Antes de enviar
```bash
python3 herramientas/validar_traducciones.py
```
Debe terminar con `0 errores`.

## Reportar frases sin traducir
Mientras juegas, el mod anota en `BepInEx/Faltantes_es.txt` lo que no encontró. Puedes limpiarlo con
`python3 herramientas/revisar_faltantes.py BepInEx/Faltantes_es.txt faltan.txt` y adjuntar
`faltan.txt` en un *issue*, o traducirlas tú y mandar un *pull request*.

## Reportar errores
Abre un *issue* con: sistema (Windows/Linux + Wine), versión del juego, versión del mod y el archivo
`BepInEx/LogOutput.log`.
