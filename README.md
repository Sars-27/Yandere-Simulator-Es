# Yandere Simulator en Español

Mod de fans que agrega el **idioma español** a Yandere Simulator: menús, interfaz,
notificaciones y subtítulos. Las voces se mantienen en inglés.

- Opción **Idioma** en *Opciones → Juego* para cambiar entre Español e English en cualquier momento.
- Traducción instantánea: los textos aparecen en español desde el primer momento, sin parpadeo en inglés.
- Más de 14 000 frases y 368 patrones (textos con números, nombres, horas…), todo incluido: no necesita internet.
- Funciona en **Windows** y en **Linux** (con Wine).

> Proyecto no oficial y sin relación con YandereDev. No incluye archivos del juego:
> descarga Yandere Simulator desde su página oficial.

## Instalación

Descarga el instalador desde **[Releases](../../releases/latest)**.

### Windows
1. Descarga `InstaladorYandereES-<versión>-Windows.exe` y ábrelo.
2. Si aparece *"Windows protegió su PC"*: **Más información → Ejecutar de todas formas**.
   (Pasa con cualquier programa sin firma digital de pago; puedes comprobar el archivo con `SHA256SUMS`.)
3. El instalador busca el juego solo. Si no lo encuentra, usa **Examinar…** y elige la carpeta que tiene `YandereSimulator.exe`.
4. Pulsa **Instalar** y abre el juego como siempre.

### Linux
1. Descarga `InstaladorYandereES-<versión>-x86_64.AppImage`.
2. Dale permiso de ejecución (clic derecho → Propiedades → Permisos, o `chmod +x InstaladorYandereES-*.AppImage`) y ábrelo.
3. Pulsa **Instalar**. Además del mod, el instalador:
   - crea `Jugar en Español.sh` en la carpeta del juego y un acceso directo en el menú de aplicaciones;
   - instala las fuentes de Wine si faltan (`winetricks corefonts`), sin ellas los textos se ven vacíos.
4. Juega con el acceso directo **Yandere Simulator (Español)**.

El lanzador usa un escritorio virtual de Wine en modo ventana sin bordes: así **Alt+Tab no cierra el juego**.

**¿Usas Lutris, Bottles o Steam (Proton)?** Instala el mod con el AppImage eligiendo la carpeta
del juego y agrega esta variable de entorno en la configuración del juego:
`WINEDLLOVERRIDES=winhttp=n,b`

### Actualizar o desinstalar
Abre el instalador de nuevo: **Actualizar** instala la versión nueva conservando tu configuración;
**Desinstalar** quita solo los archivos del mod (tus partidas no se tocan).

## Preguntas frecuentes

**Veo algunos textos en inglés.** El mod usa solo las traducciones incluidas (no se conecta a
internet), y todavía faltan algunas frases. Cada frase que falta se anota en
`BepInEx/Faltantes_es.txt` y se van agregando en las siguientes versiones. Si quieres ayudar,
¡mándalas! (ver *Contribuir*).

**El juego se actualizó y el mod dejó de funcionar.** El instalador avisa si la versión del juego
es distinta a la probada. Abre un *issue* con la versión del juego y el archivo `BepInEx/LogOutput.log`.

**¿Dónde quedan los respaldos de partidas?** En `Documentos/Yandere Simulator - respaldos/`.

## Contribuir
Las correcciones de traducción son bienvenidas. Lee [CONTRIBUTING.md](CONTRIBUTING.md).

## Para desarrolladores

| Carpeta | Contenido |
|---|---|
| `mod/` | Plugin de BepInEx (C#, net472). `mod/referencias` tiene solo las firmas de las clases del juego que se usan |
| `traducciones/es/` | Archivos de traducción |
| `config/` | Configuración base de XUnity.AutoTranslator y del mod |
| `lanzadores/linux/` | Lanzador para Wine |
| `instalador/` | Instalador gráfico (.NET 10 + Avalonia) |
| `herramientas/` | Scripts de empaquetado y de revisión de traducciones |

```bash
dotnet build mod -c Release                       # solo el mod (no necesita el juego)
./herramientas/armar_paquete.sh                   # dist/paquete.zip
./herramientas/publicar.sh                        # instaladores en dist/
python3 herramientas/validar_traducciones.py      # revisa los archivos de traducción
python3 herramientas/revisar_faltantes.py <BepInEx/Faltantes_es.txt> salida.txt
```

Cuando salga una actualización del juego y se compruebe que el mod funciona, agrega el SHA-256 de su
`YandereSimulator_Data/Managed/Assembly-CSharp.dll` a `BuildsProbadas` en `instalador/InstaladorYandereES/Instalacion.cs`
(`sha256sum`). Así el instalador no muestra el aviso de versión no probada.

Al subir una etiqueta `vX.Y.Z`, GitHub Actions genera los instaladores y publica el Release
(el texto sale de `NOVEDADES.md`). La versión se define en `mod/YandereIdioma.csproj`.

## Licencia
[MIT](LICENSE). Componentes de terceros en [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
