using System;
using System.Linq;
using Avalonia;

namespace InstaladorYandereES;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Modo sin ventana (para pruebas y usuarios avanzados):
        //   --buscar | --instalar RUTA [--sin-respaldo] [--sin-acceso] [--sin-fuentes] | --desinstalar RUTA
        if (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal))
            return Consola(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();

    private static int Consola(string[] args)
    {
        var inst = new Instalacion(Console.WriteLine);
        try
        {
            switch (args[0])
            {
                case "--buscar":
                    foreach (var c in Instalacion.Buscar())
                    {
                        var e = Instalacion.Revisar(c);
                        var build = e.BuildProbada switch { true => "probada", false => "no probada", null => "?" };
                        Console.WriteLine($"{c}  (Unity {e.VersionUnity ?? "?"}, build {build}, mod {e.VersionMod ?? "no instalado"})");
                    }
                    return 0;
                case "--instalar" when args.Length > 1:
                    inst.Instalar(args[1], new OpcionesInstalacion
                    {
                        RespaldarPartidas = !args.Contains("--sin-respaldo"),
                        CrearAccesoDirecto = !args.Contains("--sin-acceso"),
                        InstalarFuentes = !args.Contains("--sin-fuentes"),
                    });
                    return 0;
                case "--desinstalar" when args.Length > 1:
                    inst.Desinstalar(args[1]);
                    return 0;
                case "--version":
                    Console.WriteLine(Instalacion.VersionPaquete);
                    return 0;
                default:
                    Console.WriteLine("Uso: --buscar | --instalar RUTA [--sin-respaldo] [--sin-acceso] [--sin-fuentes] | --desinstalar RUTA | --version");
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            return 1;
        }
    }
}
