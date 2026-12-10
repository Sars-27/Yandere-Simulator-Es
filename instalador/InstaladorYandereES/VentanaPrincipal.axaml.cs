using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace InstaladorYandereES;

public partial class VentanaPrincipal : Window
{
    // Iconos de la franja de resultado (trazos de Material Design).
    private static readonly Geometry IconoExito = Geometry.Parse("M9 16.2 4.8 12l-1.4 1.4L9 19 21 7l-1.4-1.4L9 16.2z");
    private static readonly Geometry IconoError = Geometry.Parse(
        "M11 15h2v2h-2zm0-8h2v6h-2zm1-5C6.47 2 2 6.5 2 12a10 10 0 0 0 10 10 10 10 0 0 0 10-10A10 10 0 0 0 12 2zm0 18a8 8 0 0 1-8-8 8 8 0 0 1 8-8 8 8 0 0 1 8 8 8 8 0 0 1-8 8z");

    private static readonly Geometry IconoInfo = Geometry.Parse(
        "M11 7h2v2h-2zm0 4h2v6h-2zm1-9C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm0 18c-4.41 0-8-3.59-8-8s3.59-8 8-8 8 3.59 8 8-3.59 8-8 8z");
    private static readonly Geometry IconoAviso = Geometry.Parse("M1 21h22L12 2 1 21zm12-3h-2v-2h2v2zm0-4h-2v-4h2v4z");

    private static readonly IBrush ColorExito = new SolidColorBrush(Color.Parse("#9BE5B6"));
    private static readonly IBrush ColorAviso = new SolidColorBrush(Color.Parse("#F2C46D"));

    private enum Estado { Info, Listo, Aviso }

    private readonly string _version;
    private string _carpetaInstalada = "";
    private bool _ocupado;

    public VentanaPrincipal()
    {
        InitializeComponent();
        _version = Instalacion.VersionPaquete;
        TxtVersion.Text = $"Mod de idioma · versión {_version}";

        // Las opciones de Wine solo tienen sentido en Linux.
        ChkAcceso.IsVisible = ChkFuentes.IsVisible = Instalacion.EsLinux;

        TxtCarpeta.TextChanged += (_, _) =>
        {
            // El resultado anterior era de otra carpeta: ya no aplica.
            if (!_ocupado) PanelResultado.IsVisible = false;
            ActualizarEstado();
        };
        CmbEncontrados.SelectionChanged += (_, _) =>
        {
            if (CmbEncontrados.SelectedItem is string s) TxtCarpeta.Text = s;
        };
        BtnExaminar.Click += Examinar;
        BtnBuscar.Click += async (_, _) => await BuscarAsync();
        BtnInstalar.Click += async (_, _) => await EjecutarAsync(true);
        BtnDesinstalar.Click += async (_, _) =>
        {
            if (await ConfirmarDesinstalarAsync()) await EjecutarAsync(false);
        };
        BtnCopiar.Click += async (_, _) => await CopiarRegistroAsync();
        BtnJugar.Click += (_, _) => Jugar();
        Opened += async (_, _) => await BuscarAsync();
    }

    private void MostrarEstado(Estado tipo, string texto)
    {
        IcoEstado.Data = tipo switch { Estado.Listo => IconoExito, Estado.Aviso => IconoAviso, _ => IconoInfo };
        var tenue = (IBrush?)this.FindResource("Tenue");
        IcoEstado.Foreground = tipo switch { Estado.Listo => ColorExito, Estado.Aviso => ColorAviso, _ => tenue };
        TxtEstado.Foreground = tipo == Estado.Aviso ? ColorAviso : tenue;
        TxtEstado.Text = texto;
    }

    private void ActualizarRegistroVacio()
    {
        bool vacio = string.IsNullOrEmpty(TxtRegistro.Text);
        TxtRegistroVacio.IsVisible = vacio;
        BtnCopiar.IsEnabled = !vacio;
    }

    private async Task CopiarRegistroAsync()
    {
        var portapapeles = TopLevel.GetTopLevel(this)?.Clipboard;
        if (portapapeles == null || string.IsNullOrEmpty(TxtRegistro.Text)) return;
        await portapapeles.SetTextAsync(TxtRegistro.Text);
        BtnCopiar.Content = "Copiado";
        await Task.Delay(1500);
        BtnCopiar.Content = "Copiar registro";
    }

    private void Jugar()
    {
        try { Instalacion.Jugar(_carpetaInstalada); }
        catch (Exception ex)
        {
            Registrar("No se pudo abrir el juego: " + ex.Message);
            MostrarResultado(false, "No se pudo abrir el juego desde aquí. Ábrelo como siempre"
                + (Instalacion.EsLinux ? " con «Jugar en Español.sh»." : " con YandereSimulator.exe."));
        }
    }

    private void Registrar(string linea) => Dispatcher.UIThread.Post(() =>
    {
        TxtRegistro.Text += linea + Environment.NewLine;
        ActualizarRegistroVacio();
        ScrRegistro.ScrollToEnd();
    });

    private async Task BuscarAsync()
    {
        MostrarEstado(Estado.Info, "Buscando el juego…");
        BtnBuscar.IsEnabled = false;
        var encontrados = new List<string>();
        try { encontrados = await Task.Run(Instalacion.Buscar); }
        catch (Exception ex) { Registrar("No se pudo buscar el juego: " + ex.Message); }
        finally { BtnBuscar.IsEnabled = !_ocupado; }

        // Si mientras tanto empezó una instalación, no se cambia la carpeta elegida.
        if (_ocupado) return;
        CmbEncontrados.ItemsSource = encontrados;
        CmbEncontrados.IsVisible = TxtCopias.IsVisible = encontrados.Count > 1;
        TxtCopias.Text = $"Se encontraron {encontrados.Count} copias del juego. Elige cuál usar:";
        if (encontrados.Count > 0)
        {
            TxtCarpeta.Text = encontrados[0];
            CmbEncontrados.SelectedIndex = 0;
        }
        // Siempre: si la ruta encontrada es la misma que ya estaba, TextChanged no se dispara
        // y el estado se quedaría en "Buscando el juego…".
        ActualizarEstado();
        if (encontrados.Count == 0 && string.IsNullOrWhiteSpace(TxtCarpeta.Text))
            MostrarEstado(Estado.Info, "No se encontró el juego automáticamente. Usa «Examinar…» y elige la carpeta que contiene YandereSimulator.exe.");
    }

    private async void Examinar(object? sender, RoutedEventArgs e)
    {
        try
        {
            var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Elige la carpeta de Yandere Simulator (la que tiene YandereSimulator.exe)",
                AllowMultiple = false,
            });
            var ruta = r.FirstOrDefault()?.TryGetLocalPath();
            if (ruta != null) TxtCarpeta.Text = ruta;
        }
        catch (Exception ex)
        {
            MostrarResultado(false, "No se pudo abrir el selector de carpetas. Escribe o pega la ruta del juego en el campo de texto.");
            Registrar("Selector de carpetas: " + ex.Message);
        }
    }

    private void ActualizarEstado()
    {
        var carpeta = TxtCarpeta.Text?.Trim() ?? "";
        var est = Instalacion.Revisar(carpeta);
        if (!est.Valida)
        {
            MostrarEstado(Estado.Info, carpeta.Length == 0
                ? "Elige la carpeta del juego."
                : "Esa carpeta no tiene YandereSimulator.exe y YandereSimulator_Data. Elige la carpeta principal del juego.");
            BtnInstalar.IsEnabled = BtnDesinstalar.IsEnabled = false;
            BtnInstalar.Content = "Instalar";
            return;
        }
        var mod = est.VersionMod switch
        {
            null => "El mod no está instalado.",
            "manual" => "Tiene una versión antigua del mod instalada a mano; se reemplazará.",
            var v when v == _version => $"El mod {v} ya está instalado.",
            var v => $"Tiene el mod {v}; se actualizará a {_version}.",
        };
        // Los detalles técnicos (versión de Unity) quedan en el registro al instalar.
        if (!Instalacion.UnityEsProbada(est.VersionUnity))
            MostrarEstado(Estado.Aviso, $"Juego encontrado. {mod} Esta versión del juego cambió mucho respecto a la probada: el mod podría no funcionar.");
        else if (est.BuildProbada == false)
            MostrarEstado(Estado.Aviso, $"Juego encontrado. {mod} Esta versión del juego es más nueva que la probada: debería funcionar, pero algunos textos nuevos pueden salir en inglés.");
        else
            MostrarEstado(Estado.Listo, $"Juego encontrado. {mod}");
        BtnInstalar.Content = est.VersionMod == null ? "Instalar" : est.VersionMod == _version ? "Reinstalar" : "Actualizar";
        BtnInstalar.IsEnabled = !_ocupado;
        BtnDesinstalar.IsEnabled = !_ocupado && est.VersionMod != null && est.VersionMod != "manual";
    }

    /// Mientras se instala no se puede cambiar nada: los cambios no tendrían efecto.
    private void Bloquear(bool ocupado)
    {
        _ocupado = ocupado;
        Progreso.IsVisible = ocupado;
        TxtCarpeta.IsEnabled = CmbEncontrados.IsEnabled = !ocupado;
        ChkRespaldo.IsEnabled = ChkAcceso.IsEnabled = ChkFuentes.IsEnabled = !ocupado;
        BtnExaminar.IsEnabled = BtnBuscar.IsEnabled = !ocupado;
        if (ocupado) BtnInstalar.IsEnabled = BtnDesinstalar.IsEnabled = false;
    }

    private async Task EjecutarAsync(bool instalar)
    {
        var carpeta = TxtCarpeta.Text?.Trim() ?? "";
        var op = new OpcionesInstalacion
        {
            RespaldarPartidas = ChkRespaldo.IsChecked == true,
            CrearAccesoDirecto = ChkAcceso.IsChecked == true,
            InstalarFuentes = ChkFuentes.IsChecked == true,
        };
        Bloquear(true);
        PanelResultado.IsVisible = false;
        TxtRegistro.Text = "";
        ActualizarRegistroVacio();
        bool ok = false;
        string mensaje;
        try
        {
            ok = await Task.Run(() =>
            {
                var inst = new Instalacion(Registrar);
                if (!instalar) return inst.Desinstalar(carpeta);
                inst.Instalar(carpeta, op);
                return true;
            });
            mensaje = !ok
                ? "No había nada que desinstalar en esa carpeta. Revisa el registro de abajo."
                : !instalar
                    ? "Listo: se quitó el mod. Tus partidas no se tocaron y el juego vuelve a estar en inglés."
                    : Instalacion.EsLinux
                        ? $"Listo: se instaló el mod {_version}. Juega con «Jugar en Español.sh» en la carpeta del juego"
                          + (op.CrearAccesoDirecto ? " o con el acceso directo del menú de aplicaciones." : ".")
                        : $"Listo: se instaló el mod {_version}. Abre el juego como siempre; el idioma se cambia en Opciones → Juego → Idioma.";
        }
        catch (Exception ex)
        {
            Registrar("ERROR: " + ex.Message);
            mensaje = MensajeDeError(ex, instalar);
        }
        finally
        {
            Bloquear(false);
            ActualizarEstado();
        }
        _carpetaInstalada = carpeta;
        MostrarResultado(ok, mensaje, jugar: ok && instalar);
    }

    /// Explica el error en lenguaje simple y dice qué hacer.
    private static string MensajeDeError(Exception ex, bool instalar)
    {
        var accion = instalar ? "instalar" : "desinstalar";
        // Códigos de Windows (los últimos 16 bits del HResult): 32/33 = archivo en uso, 39/112 = disco lleno.
        int codigo = ex.HResult & 0xFFFF;
        return ex switch
        {
            InvalidOperationException => $"No se pudo {accion}. {ex.Message}",
            UnauthorizedAccessException => $"No se pudo {accion}: no hay permiso para escribir en la carpeta del juego. "
                + (Instalacion.EsLinux ? "Revisa los permisos de la carpeta." : "Mueve el juego fuera de «Archivos de programa» o abre el instalador como administrador."),
            IOException when codigo is 32 or 33 => $"No se pudo {accion}: un archivo del juego está en uso. Cierra Yandere Simulator y vuelve a intentarlo.",
            IOException when codigo is 39 or 112 => $"No se pudo {accion}: no queda espacio en el disco. Libera espacio y vuelve a intentarlo.",
            _ => $"No se pudo {accion}. Revisa el registro de abajo y, si el problema sigue, abre un issue en GitHub con ese texto.",
        };
    }

    private void MostrarResultado(bool ok, string texto, bool jugar = false)
    {
        BtnJugar.IsVisible = jugar;
        // Tintes del mismo tono que el texto, sobre el fondo oscuro de la ventana.
        var (fondo, borde, color) = ok
            ? (Color.Parse("#132A1D"), Color.Parse("#2E7D4F"), Color.Parse("#9BE5B6"))
            : (Color.Parse("#33121D"), Color.Parse("#B0304A"), Color.Parse("#FFA3B6"));
        PanelResultado.Background = new SolidColorBrush(fondo);
        PanelResultado.BorderBrush = new SolidColorBrush(borde);
        IcoResultado.Data = ok ? IconoExito : IconoError;
        IcoResultado.Foreground = TxtResultado.Foreground = new SolidColorBrush(color);
        TxtResultado.Text = texto;
        PanelResultado.IsVisible = true;
    }

    private async Task<bool> ConfirmarDesinstalarAsync()
    {
        var cancelar = new Button
        {
            Content = "Cancelar", MinWidth = 110, HorizontalContentAlignment = HorizontalAlignment.Center,
            IsDefault = true, IsCancel = true,
        };
        var desinstalar = new Button { Content = "Desinstalar", MinWidth = 110, HorizontalContentAlignment = HorizontalAlignment.Center };
        var dlg = new Window
        {
            Title = "Desinstalar el mod",
            Icon = Icon,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Background,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(24, 20),
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "¿Quitar el mod de esta carpeta?", FontSize = 18, FontWeight = FontWeight.SemiBold },
                    new TextBlock
                    {
                        Text = "Se borran solo los archivos del mod. Tus partidas guardadas no se tocan y el juego vuelve a estar en inglés.",
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = (IBrush?)this.FindResource("Tenue"),
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Avalonia.Thickness(0, 12, 0, 0),
                        Children = { cancelar, desinstalar },
                    },
                },
            },
        };
        cancelar.Click += (_, _) => dlg.Close(false);
        desinstalar.Click += (_, _) => dlg.Close(true);
        dlg.Opened += (_, _) => cancelar.Focus();
        return await dlg.ShowDialog<bool>(this);
    }
}
