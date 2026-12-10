using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace InstaladorYandereES;

/// Información de una carpeta del juego.
/// BuildProbada: null si no se pudo leer; false si el código del juego no coincide con ninguna build probada.
public sealed record EstadoJuego(string Carpeta, bool Valida, string? VersionUnity, string? VersionMod, bool? BuildProbada = null);

public sealed class OpcionesInstalacion
{
    public bool RespaldarPartidas { get; set; } = true;
    public bool CrearAccesoDirecto { get; set; } = true;   // solo Linux
    public bool InstalarFuentes { get; set; } = true;      // solo Linux
}

/// Todo lo que el instalador hace en disco. No depende de la interfaz gráfica.
public sealed class Instalacion
{
    public const string CarpetaMod = "BepInEx/YandereES";
    private const string Manifiesto = CarpetaMod + "/manifiesto.txt";
    private const string Lanzador = "Jugar en Español.sh";
    private const string UnityProbada = "6000.2.8f1";

    // SHA-256 de YandereSimulator_Data/Managed/Assembly-CSharp.dll de cada build del juego
    // con la que se probó el mod. Agregar la huella nueva al comprobar una actualización del juego.
    private static readonly HashSet<string> BuildsProbadas = new(StringComparer.OrdinalIgnoreCase)
    {
        "ba1cad558f9a7661e7e8da093cf071d9ecca313beab3d2ab96134a2a7c3708a4", // 14 nov 2026
        "91e30532a34d1b297eb267af85cdfb5f3ca24c490c65b82410a4b8476133b376", // 1 dic 2026
    };

    private const int RespaldosGuardados = 10;

    // Archivos de configuración del usuario: si ya existen no se pisan.
    private static readonly HashSet<string> ConservarSiExiste = new(StringComparer.OrdinalIgnoreCase)
    {
        "BepInEx/config/yandere.idioma.cfg",
    };

    private readonly Action<string> _log;

    public Instalacion(Action<string> log) => _log = log;

    public static bool EsLinux => OperatingSystem.IsLinux();

    // ---------------------------------------------------------------- Paquete

    public static string VersionPaquete
    {
        get
        {
            using var zip = AbrirPaquete();
            var e = zip.GetEntry(CarpetaMod + "/version.txt");
            if (e == null) return "?";
            using var r = new StreamReader(e.Open());
            return r.ReadToEnd().Trim();
        }
    }

    private static ZipArchive AbrirPaquete()
    {
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paquete.zip")
                ?? throw new InvalidOperationException("El instalador está dañado: no contiene el paquete del mod.");
        return new ZipArchive(s, ZipArchiveMode.Read);
    }

    // ---------------------------------------------------------------- Detección

    public static bool EsCarpetaDelJuego(string? d) =>
        !string.IsNullOrWhiteSpace(d)
        && File.Exists(Path.Combine(d, "YandereSimulator.exe"))
        && Directory.Exists(Path.Combine(d, "YandereSimulator_Data", "Managed"));

    public static EstadoJuego Revisar(string carpeta)
    {
        if (!EsCarpetaDelJuego(carpeta)) return new EstadoJuego(carpeta, false, null, null);
        return new EstadoJuego(carpeta, true, LeerVersionUnity(carpeta), LeerVersionMod(carpeta), EsBuildProbada(carpeta));
    }

    // Revisar se llama en cada cambio del campo de texto: la huella se guarda por archivo, tamaño y fecha.
    private static readonly Dictionary<string, (long, DateTime, bool?)> HuellasLeidas = new();

    public static bool? EsBuildProbada(string carpeta)
    {
        try
        {
            var dll = new FileInfo(Path.Combine(carpeta, "YandereSimulator_Data", "Managed", "Assembly-CSharp.dll"));
            if (!dll.Exists) return null;
            lock (HuellasLeidas)
            {
                if (HuellasLeidas.TryGetValue(dll.FullName, out var c) && c.Item1 == dll.Length && c.Item2 == dll.LastWriteTimeUtc)
                    return c.Item3;
            }
            using var s = dll.OpenRead();
            bool? probada = BuildsProbadas.Contains(Convert.ToHexString(SHA256.HashData(s)));
            lock (HuellasLeidas) HuellasLeidas[dll.FullName] = (dll.Length, dll.LastWriteTimeUtc, probada);
            return probada;
        }
        catch { return null; }
    }

    /// Lee la versión de Unity de la cabecera de globalgamemanagers (p. ej. "6000.2.8f1").
    public static string? LeerVersionUnity(string carpeta)
    {
        try
        {
            var f = Path.Combine(carpeta, "YandereSimulator_Data", "globalgamemanagers");
            var buf = new byte[256];
            using (var s = File.OpenRead(f)) s.ReadExactly(buf, 0, (int)Math.Min(buf.Length, s.Length));
            var m = Regex.Match(Encoding.ASCII.GetString(buf), @"\d{4}\.\d+\.\d+[abfp]\d+");
            return m.Success ? m.Value : null;
        }
        catch { return null; }
    }

    public static string? LeerVersionMod(string carpeta)
    {
        var f = Path.Combine(carpeta, CarpetaMod, "version.txt");
        if (File.Exists(f)) return File.ReadAllText(f).Trim();
        // Instalación manual anterior al instalador.
        return File.Exists(Path.Combine(carpeta, "BepInEx", "plugins", "YandereIdioma", "YandereIdioma.dll")) ? "manual" : null;
    }

    public static bool UnityEsProbada(string? v) => v == null || v == UnityProbada;

    /// Busca el juego en los lugares típicos (Descargas, Escritorio, prefijos de Wine, Lutris, Bottles…).
    public static List<string> Buscar()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var raices = new List<string>();
        void Agregar(params string[] partes) => raices.Add(Path.Combine(partes));
        foreach (var n in new[] { "Downloads", "Descargas", "Desktop", "Escritorio", "Documents", "Documentos", "Games", "Juegos" })
            Agregar(home, n);
        if (EsLinux)
        {
            Agregar(home, ".wine", "drive_c");
            Agregar(home, ".local", "share", "bottles", "bottles");
            Agregar(home, ".var", "app", "com.usebottles.bottles", "data", "bottles", "bottles");
            Agregar(home, ".local", "share", "lutris");
            Agregar(home, ".steam", "steam", "steamapps", "compatdata");
        }
        else
        {
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                Agregar(d.RootDirectory.FullName, "Games");
                Agregar(d.RootDirectory.FullName, "Juegos");
                Agregar(d.RootDirectory.FullName, "YandereSimulator");
            }
            Agregar(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            Agregar(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        }

        var encontrados = new List<string>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        int revisadas = 0;
        foreach (var raiz in raices.Distinct())
        {
            if (!Directory.Exists(raiz)) continue;
            var cola = new Queue<(string, int)>();
            cola.Enqueue((raiz, 0));
            while (cola.Count > 0 && revisadas < 30000)
            {
                var (dir, nivel) = cola.Dequeue();
                revisadas++;
                if (EsCarpetaDelJuego(dir))
                {
                    var completa = Path.GetFullPath(dir);
                    if (vistos.Add(completa)) encontrados.Add(completa);
                    continue;
                }
                if (nivel >= 6) continue;
                try
                {
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        var nombre = Path.GetFileName(sub);
                        if (nombre.StartsWith('.') || nombre is "windows" or "node_modules" or "YandereSimulator_Data") continue;
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                        cola.Enqueue((sub, nivel + 1));
                    }
                }
                catch { /* sin permiso: se ignora */ }
            }
        }
        return encontrados;
    }

    // ---------------------------------------------------------------- Instalar

    public void Instalar(string carpeta, OpcionesInstalacion op)
    {
        if (!EsCarpetaDelJuego(carpeta))
            throw new InvalidOperationException("Esa carpeta no tiene YandereSimulator.exe y YandereSimulator_Data.");
        carpeta = Path.GetFullPath(carpeta);
        var estado = Revisar(carpeta);
        _log($"Juego: {carpeta}");
        _log($"Unity: {estado.VersionUnity ?? "desconocida"}");
        if (!UnityEsProbada(estado.VersionUnity))
            _log($"AVISO: el mod se probó con Unity {UnityProbada}. Si el juego se actualizó, podría fallar.");
        else if (estado.BuildProbada == false)
            _log("AVISO: esta versión del juego es distinta a las probadas con el mod. Debería funcionar, pero si ves errores, avísanos.");

        ComprobarEscritura(carpeta);
        if (op.RespaldarPartidas) RespaldarPartidas(carpeta);

        var anteriores = LeerManifiesto(carpeta);
        if (estado.VersionMod == "manual")
        {
            // Instalación manual del mod (antes del instalador): sus archivos se consideran nuestros
            // para que "Desinstalar" los pueda quitar después.
            using var z = AbrirPaquete();
            foreach (var e in z.Entries)
                if (!string.IsNullOrEmpty(e.Name)) anteriores.Add(e.FullName.Replace('\\', '/'));
            _log("Se detectó una instalación manual del mod: se reemplazará por esta versión.");
        }
        var nuevos = new SortedSet<string>(StringComparer.Ordinal);
        int copiados = 0, conservados = 0;

        using (var zip = AbrirPaquete())
        {
            foreach (var e in zip.Entries)
            {
                if (string.IsNullOrEmpty(e.Name)) continue;   // carpeta
                var rel = e.FullName.Replace('\\', '/');
                if (rel.Contains("..")) continue;
                var destino = Path.Combine(carpeta, rel);
                bool existia = File.Exists(destino);

                if (existia && ConservarSiExiste.Contains(rel))
                {
                    conservados++;
                    if (anteriores.Contains(rel)) nuevos.Add(rel);
                    continue;
                }
                // Si había un archivo que no era nuestro (otra instalación), se guarda una copia.
                if (existia && !anteriores.Contains(rel) && rel.StartsWith("BepInEx/config/", StringComparison.Ordinal))
                    File.Copy(destino, destino + ".antes_de_YandereES", true);

                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                e.ExtractToFile(destino, true);
                copiados++;
                // Solo se apunta para desinstalar lo que instalamos nosotros.
                if (!existia || anteriores.Contains(rel)) nuevos.Add(rel);
            }
        }
        _log($"Copiados {copiados} archivos ({conservados} de configuración se conservaron).");

        // Archivos de una versión anterior que ya no vienen en el paquete.
        foreach (var viejo in anteriores.Where(a => !nuevos.Contains(a) && !EsExtra(a)))
        {
            BorrarArchivo(carpeta, viejo);
            _log($"Eliminado archivo obsoleto: {viejo}");
        }

        if (EsLinux) ConfigurarLinux(carpeta, op, nuevos);

        EscribirManifiesto(carpeta, nuevos);
        _log($"Listo: Yandere Simulator en Español {VersionPaquete} instalado.");
        _log(EsLinux
            ? $"Para jugar usa \"{Lanzador}\" en la carpeta del juego o el acceso directo del menú."
            : "Abre el juego como siempre (YandereSimulator.exe). El idioma se cambia en Opciones > Juego > Idioma.");
    }

    private static bool EsExtra(string rel) => rel == Lanzador || rel.StartsWith("~/", StringComparison.Ordinal);

    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    private void ConfigurarLinux(string carpeta, OpcionesInstalacion op, SortedSet<string> manifiesto)
    {
        // Lanzador con escritorio virtual de Wine (evita el cierre con Alt+Tab).
        var lanzador = Path.Combine(carpeta, Lanzador);
        File.Copy(Path.Combine(carpeta, CarpetaMod, Lanzador), lanzador, true);
        File.SetUnixFileMode(lanzador, (UnixFileMode)0b111_101_101);
        manifiesto.Add(Lanzador);
        _log($"Creado el lanzador \"{Lanzador}\".");

        if (!HayPrograma("wine"))
            _log("AVISO: no se encontró Wine. Instálalo con el gestor de paquetes de tu distribución.");

        if (op.CrearAccesoDirecto)
        {
            var apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "applications");
            Directory.CreateDirectory(apps);
            var desktop = Path.Combine(apps, "yandere-simulator-es.desktop");
            File.WriteAllText(desktop,
                "[Desktop Entry]\n" +
                "Type=Application\n" +
                "Name=Yandere Simulator (Español)\n" +
                "Comment=Yandere Simulator con el mod de idioma español\n" +
                $"Exec=\"{lanzador.Replace("\"", "\\\"")}\"\n" +
                $"Path={carpeta}\n" +
                "Icon=wine\n" +
                "Terminal=false\n" +
                "Categories=Game;\n");
            File.SetUnixFileMode(desktop, (UnixFileMode)0b111_101_101);
            manifiesto.Add("~/.local/share/applications/yandere-simulator-es.desktop");
            _log("Creado el acceso directo en el menú de aplicaciones.");
        }

        if (op.InstalarFuentes)
        {
            var prefijo = Environment.GetEnvironmentVariable("WINEPREFIX");
            if (string.IsNullOrEmpty(prefijo))
                prefijo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wine");
            var arial = Path.Combine(prefijo, "drive_c", "windows", "Fonts", "arial.ttf");
            if (File.Exists(arial))
                _log("Las fuentes de Wine ya están instaladas.");
            else if (!HayPrograma("winetricks"))
                _log("AVISO: faltan las fuentes de Wine (los textos pueden verse vacíos). Instala 'winetricks' y ejecuta: winetricks corefonts");
            else
            {
                _log("Instalando fuentes de Wine (winetricks corefonts). Puede tardar unos minutos...");
                int codigo = Ejecutar("winetricks", "-q corefonts");
                _log(codigo == 0 ? "Fuentes instaladas." : $"AVISO: winetricks terminó con código {codigo}. Ejecuta 'winetricks corefonts' a mano.");
            }
        }
    }

    // ---------------------------------------------------------------- Desinstalar

    /// Devuelve false si en esa carpeta no había nada instalado con este instalador.
    public bool Desinstalar(string carpeta)
    {
        carpeta = Path.GetFullPath(carpeta);
        var lista = LeerManifiesto(carpeta);
        if (lista.Count == 0)
        {
            _log("No hay una instalación hecha con este instalador en esa carpeta.");
            if (LeerVersionMod(carpeta) == "manual")
                _log("Se detectó una instalación manual: bórrala a mano (winhttp.dll, doorstop_config.ini, BepInEx).");
            return false;
        }
        foreach (var rel in lista) BorrarArchivo(carpeta, rel);
        BorrarArchivo(carpeta, Manifiesto);
        // Carpetas vacías que quedaron.
        foreach (var d in new[] { CarpetaMod, "BepInEx/plugins/YandereIdioma", "BepInEx/plugins/XUnity.AutoTranslator/Translators/FullNET",
                     "BepInEx/plugins/XUnity.AutoTranslator/Translators", "BepInEx/plugins/XUnity.AutoTranslator",
                     "BepInEx/plugins/XUnity.ResourceRedirector", "BepInEx/plugins", "BepInEx/core", "BepInEx/config" })
            BorrarSiVacia(Path.Combine(carpeta, d));
        _log($"Desinstalado: se borraron {lista.Count} archivos. Se conservaron tus partidas y las traducciones generadas al jugar (BepInEx/Translation).");
        _log("El juego vuelve a estar en inglés.");
        return true;
    }

    // ---------------------------------------------------------------- Utilidades

    private void ComprobarEscritura(string carpeta)
    {
        var prueba = Path.Combine(carpeta, ".prueba_escritura_yandere_es");
        try { File.WriteAllText(prueba, ""); File.Delete(prueba); }
        catch (UnauthorizedAccessException)
        {
            throw new InvalidOperationException("No hay permiso para escribir en la carpeta del juego. " +
                (EsLinux ? "Revisa los permisos de la carpeta." : "Mueve el juego fuera de 'Archivos de programa' o abre el instalador como administrador."));
        }
    }

    private void RespaldarPartidas(string carpeta)
    {
        var origen = Path.Combine(carpeta, "YandereSimulator_Data", "StreamingAssets");
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(docs)) docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var destino = Path.Combine(docs, "Yandere Simulator - respaldos", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
        int n = 0;
        foreach (var sub in new[] { "SaveData", "SaveFiles" })
        {
            var d = Path.Combine(origen, sub);
            if (Directory.Exists(d)) n += CopiarCarpeta(d, Path.Combine(destino, sub));
        }
        _log(n > 0 ? $"Respaldo de partidas: {n} archivos en {destino}" : "No hay partidas guardadas que respaldar.");
        if (n > 0) LimpiarRespaldos(Path.GetDirectoryName(destino)!);
    }

    /// Conserva solo los últimos respaldos (las carpetas con fecha que crea este instalador).
    private void LimpiarRespaldos(string carpetaRespaldos)
    {
        try
        {
            var viejos = Directory.GetDirectories(carpetaRespaldos)
                .Where(d => Regex.IsMatch(Path.GetFileName(d), @"^\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}$"))
                .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal)
                .Skip(RespaldosGuardados)
                .ToList();
            foreach (var d in viejos) Directory.Delete(d, true);
            if (viejos.Count > 0)
                _log($"Se borraron {viejos.Count} respaldos antiguos (se guardan los últimos {RespaldosGuardados}).");
        }
        catch (Exception ex) { _log("AVISO: no se pudieron borrar los respaldos antiguos: " + ex.Message); }
    }

    /// Abre el juego: en Linux con el lanzador de Wine, en Windows con el .exe.
    public static void Jugar(string carpeta)
    {
        var psi = EsLinux
            ? new ProcessStartInfo(Path.Combine(carpeta, Lanzador)) { UseShellExecute = false }
            : new ProcessStartInfo(Path.Combine(carpeta, "YandereSimulator.exe")) { UseShellExecute = true };
        psi.WorkingDirectory = carpeta;
        Process.Start(psi)?.Dispose();
    }

    private static int CopiarCarpeta(string origen, string destino)
    {
        int n = 0;
        foreach (var f in Directory.EnumerateFiles(origen, "*", SearchOption.AllDirectories))
        {
            var d = Path.Combine(destino, Path.GetRelativePath(origen, f));
            Directory.CreateDirectory(Path.GetDirectoryName(d)!);
            File.Copy(f, d, true);
            n++;
        }
        return n;
    }

    private static string RutaReal(string carpeta, string rel) =>
        rel.StartsWith("~/", StringComparison.Ordinal)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), rel[2..])
            : Path.Combine(carpeta, rel);

    private static void BorrarArchivo(string carpeta, string rel)
    {
        try { var f = RutaReal(carpeta, rel); if (File.Exists(f)) File.Delete(f); } catch { }
    }

    private static void BorrarSiVacia(string d)
    {
        try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
    }

    private static SortedSet<string> LeerManifiesto(string carpeta)
    {
        var f = Path.Combine(carpeta, Manifiesto);
        var s = new SortedSet<string>(StringComparer.Ordinal);
        if (File.Exists(f))
            foreach (var l in File.ReadAllLines(f))
                if (l.Length > 0 && !l.StartsWith('#')) s.Add(l);
        return s;
    }

    private static void EscribirManifiesto(string carpeta, IEnumerable<string> archivos)
    {
        var f = Path.Combine(carpeta, Manifiesto);
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        File.WriteAllLines(f, new[] { "# Archivos instalados por Yandere Simulator en Español (para desinstalar)." }.Concat(archivos));
    }

    private static bool HayPrograma(string nombre) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Any(p => File.Exists(Path.Combine(p, nombre)));

    private int Ejecutar(string programa, string argumentos)
    {
        try
        {
            var psi = new ProcessStartInfo(programa, argumentos)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using var p = Process.Start(psi)!;
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _log("  " + e.Data); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _log("  " + e.Data); };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            p.WaitForExit();
            return p.ExitCode;
        }
        catch (Exception ex)
        {
            _log("  " + ex.Message);
            return -1;
        }
    }
}
