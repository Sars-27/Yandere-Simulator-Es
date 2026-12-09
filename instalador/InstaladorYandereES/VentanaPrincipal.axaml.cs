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

    private readonly string _version;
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
        Opened += async (_, _) => await BuscarAsync();
    }

    private void Registrar(string linea) => Dispatcher.UIThread.Post(() =>
    {
        TxtRegistro.Text += linea + Environment.NewLine;
        ScrRegistro.ScrollToEnd();
    });

    private async Task BuscarAsync()
    {
        TxtEstado.Text = "Buscando el juego…";
        BtnBuscar.IsEnabled = false;
        var encontrados = new List<string>();
        try { encontrados = await Task.Run(Instalacion.Buscar); }
        catch (Exception ex) { Registrar("No se pudo buscar el juego: " + ex.Message); }
        finally { BtnBuscar.IsEnabled = !_ocupado; }

        // Si mientras tanto empezó una instalación, no se cambia la carpeta elegida.
        if (_ocupado) return;
        CmbEncontrados.ItemsSource = encontrados;
        CmbEncontrados.IsVisible = encontrados.Count > 1;
        if (encontrados.Count > 0)
        {
            TxtCarpeta.Text = encontrados[0];
            CmbEncontrados.SelectedIndex = 0;
        }
        // Siempre: si la ruta encontrada es la misma que ya estaba, TextChanged no se dispara
        // y el estado se quedaría en "Buscando el juego…".
        ActualizarEstado();
        if (encontrados.Count == 0 && string.IsNullOrWhiteSpace(TxtCarpeta.Text))
            TxtEstado.Text = "No se encontró el juego automáticamente. Usa «Examinar…» y elige la carpeta que contiene YandereSimulator.exe.";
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
            TxtEstado.Text = carpeta.Length == 0 ? "Elige la carpeta del juego." : "Esa carpeta no tiene YandereSimulator.exe y YandereSimulator_Data.";
            BtnInstalar.IsEnabled = BtnDesinstalar.IsEnabled = false;
            BtnInstalar.Content = "Instalar";
            return;
        }
        var unity = est.VersionUnity ?? "desconocida";
        var aviso = Instalacion.UnityEsProbada(est.VersionUnity) ? "" : "  ⚠ Versión del juego distinta a la probada; podría no funcionar.";
        TxtEstado.Text = est.VersionMod switch
        {
            null => $"✔ Juego encontrado (Unity {unity}). El mod no está instalado.{aviso}",
            "manual" => $"✔ Juego encontrado (Unity {unity}). Hay una instalación manual del mod; se actualizará.{aviso}",
            var v when v == _version => $"✔ Juego encontrado (Unity {unity}). El mod {v} ya está instalado.{aviso}",
            var v => $"✔ Juego encontrado (Unity {unity}). Mod instalado: {v} → se actualizará a {_version}.{aviso}",
        };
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
        MostrarResultado(ok, mensaje);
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

    private void MostrarResultado(bool ok, string texto)
    {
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
