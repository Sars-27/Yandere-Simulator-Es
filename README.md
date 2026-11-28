# Yandere Simulator en Español

Mod de fans que agrega el **idioma español** a Yandere Simulator: menús, interfaz,
notificaciones y subtítulos. Las voces se mantienen en inglés.

- Opción **Idioma** en *Opciones → Juego* para cambiar entre Español e English.
- Traducción instantánea (sin parpadeo de texto en inglés).
- Funciona en Windows y en Linux (Wine).

> Proyecto no oficial. No incluye archivos del juego; necesitas descargar
> Yandere Simulator desde su página oficial.

## Instalación
*(Próximamente: instalador `.exe` para Windows y `.AppImage` para Linux en Releases.)*

## Estructura del repositorio
| Carpeta | Contenido |
|---|---|
| `mod/` | Código del plugin de BepInEx (C#) |
| `traducciones/es/` | Archivos de traducción (`original=traducción`) |
| `config/` | Configuración base de XUnity.AutoTranslator y del mod |
| `lanzadores/linux/` | Lanzador para Wine con escritorio virtual (evita el crash de Alt+Tab) |
| `herramientas/` | Scripts para extraer y revisar textos |
| `instalador/` | Instalador gráfico (Windows y Linux) |

## Compilar el mod
Requiere .NET SDK y una copia del juego con BepInEx y XUnity.AutoTranslator instalados:
```
dotnet build mod -c Release -p:GameDir=/ruta/al/juego
```

## Traducciones
Prioridad de carga (la última gana): `Traduccion_previa*` → otros archivos →
`Plantillas.txt` → `Interfaz.txt` (revisado a mano).
Formato: `Texto original=Texto traducido`; escapes `\n`, `\=`, `\\`;
expresiones regulares: `r:"^...$"=... $1`.

## Licencia
MIT (ver `LICENSE`). Componentes de terceros en `THIRD_PARTY_NOTICES.md`.
