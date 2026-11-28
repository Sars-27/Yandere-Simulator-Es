using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace InstaladorYandereES;

public partial class VentanaPrincipal : Window
{
    private readonly string _version;
    private bool _ocupado;

    public VentanaPrincipal()
    {
        InitializeComponent();
        _version = Instalacion.VersionPaquete;
        TxtVersion.Text = $"Mod de idioma · versión {_version}";

        // Las opciones de Wine solo tienen sentido en Linux.
        ChkAcceso.IsVisible = ChkFuentes.IsVisible = Instalacion.EsLinux;

        TxtCarpeta.TextChanged += (_, _) => ActualizarEstado();
        CmbEncontrados.SelectionChanged += (_, _) =>
        {
            if (CmbEncontrados.SelectedItem is string s) TxtCarpeta.Text = s;
        };
        BtnExaminar.Click += Examinar;
        BtnBuscar.Click += async (_, _) => await BuscarAsync();
        BtnInstalar.Click += async (_, _) => await EjecutarAsync(true);
        BtnDesinstalar.Click += async (_, _) => await EjecutarAsync(false);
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
        List<string> encontrados;
        try { encontrados = await Task.Run(Instalacion.Buscar); }
        finally { BtnBuscar.IsEnabled = true; }

        CmbEncontrados.ItemsSource = encontrados;
        CmbEncontrados.IsVisible = encontrados.Count > 1;
        if (encontrados.Count > 0)
        {
            TxtCarpeta.Text = encontrados[0];
            CmbEncontrados.SelectedIndex = 0;
        }
        else
        {
            ActualizarEstado();
            if (string.IsNullOrWhiteSpace(TxtCarpeta.Text))
                TxtEstado.Text = "No encontré el juego automáticamente. Usa «Examinar…» y elige la carpeta que contiene YandereSimulator.exe.";
        }
    }

    private async void Examinar(object? sender, RoutedEventArgs e)
    {
        var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Elige la carpeta de Yandere Simulator (la que tiene YandereSimulator.exe)",
            AllowMultiple = false,
        });
        var ruta = r.FirstOrDefault()?.TryGetLocalPath();
        if (ruta != null) TxtCarpeta.Text = ruta;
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

    private async Task EjecutarAsync(bool instalar)
    {
        var carpeta = TxtCarpeta.Text?.Trim() ?? "";
        var op = new OpcionesInstalacion
        {
            RespaldarPartidas = ChkRespaldo.IsChecked == true,
            CrearAccesoDirecto = ChkAcceso.IsChecked == true,
            InstalarFuentes = ChkFuentes.IsChecked == true,
        };
        _ocupado = true;
        Progreso.IsVisible = true;
        BtnInstalar.IsEnabled = BtnDesinstalar.IsEnabled = BtnExaminar.IsEnabled = BtnBuscar.IsEnabled = false;
        TxtRegistro.Text = "";
        try
        {
            await Task.Run(() =>
            {
                var inst = new Instalacion(Registrar);
                if (instalar) inst.Instalar(carpeta, op);
                else inst.Desinstalar(carpeta);
            });
        }
        catch (Exception ex)
        {
            Registrar("ERROR: " + ex.Message);
        }
        finally
        {
            _ocupado = false;
            Progreso.IsVisible = false;
            BtnExaminar.IsEnabled = BtnBuscar.IsEnabled = true;
            ActualizarEstado();
        }
    }
}
