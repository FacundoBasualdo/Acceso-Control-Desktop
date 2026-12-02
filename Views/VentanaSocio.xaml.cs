using ClubControlAcceso.Data;
using ClubControlAcceso.Services;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace ClubControlAcceso.Views
{
    public partial class VentanaSocio : Window
    {
        private readonly DispatcherTimer _relojTimer;
        private readonly DispatcherTimer _resetPantallaTimer;
        private int _diasAviso = 5;

        public VentanaSocio()
        {
            InitializeComponent();
            CargarIdentidadClub();

            _relojTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _relojTimer.Tick += (s, e) => TxtReloj.Text = DateTime.Now.ToString("HH:mm:ss");
            _relojTimer.Start();
            TxtReloj.Text = DateTime.Now.ToString("HH:mm:ss");

            _resetPantallaTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _resetPantallaTimer.Tick += (s, e) =>
            {
                _resetPantallaTimer.Stop();
                VolverAReposo();
            };

            Closed += (s, e) =>
            {
                _relojTimer.Stop();
                _resetPantallaTimer.Stop();
            };
        }

        public void CargarIdentidadClub()
        {
            using var db = new ClubDbContext();
            var config = db.Configuracion.Find(1);
            if (config == null) return;

            TxtNombreClubReposo.Text = config.NombreClub.ToUpper();
            _diasAviso = config.DiasAvisoVencimiento;

            if (!string.IsNullOrEmpty(config.RutaLogoClub) && File.Exists(config.RutaLogoClub))
            {
                var logo = CargarBitmap(config.RutaLogoClub);
                ImgLogoClubReposo.Source = logo;
                ImgLogoClubHeader.Source = logo;
                TxtPlaceholderLogo.Visibility = Visibility.Collapsed;
            }
            else
            {
                ImgLogoClubReposo.Source = null;
                ImgLogoClubHeader.Source = null;
                TxtPlaceholderLogo.Visibility = Visibility.Visible;
            }
        }

        private BitmapImage CargarBitmap(string ruta)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(ruta, UriKind.Absolute);
            bitmap.EndInit();
            return bitmap;
        }

        public void MostrarResultado(ResultadoAcceso resultado)
        {
            _resetPantallaTimer.Stop();

            PanelReposo.Visibility = Visibility.Collapsed;
            PanelResultado.Visibility = Visibility.Visible;

            bool hayPorVencer = resultado.AccesoPermitido &&
                                resultado.IntegrantesGrupo.Any(m => m.EstaPorVencer(_diasAviso));

            // 3 Estados visuales: Rojo (Denegado), Ámbar/Amarillo (Por vencer), Verde (Todo al día)
            if (!resultado.AccesoPermitido)
            {
                FondoPrincipal.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C"));
                TxtEstadoTitulo.Text = resultado.MensajePrincipal;
            }
            else if (hayPorVencer)
            {
                int minDias = resultado.IntegrantesGrupo.Min(m => m.DiasRestantes);
                FondoPrincipal.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309"));
                TxtEstadoTitulo.Text = minDias == 0
                    ? "⚠️ ATENCIÓN: TU CUOTA VENCE HOY"
                    : $"⚠️ ATENCIÓN: TU CUOTA VENCE EN {minDias} DÍA(S)";
            }
            else
            {
                FondoPrincipal.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#15803D"));
                TxtEstadoTitulo.Text = resultado.MensajePrincipal;
            }

            if (resultado.Titular != null)
            {
                TxtNombreTitular.Text = resultado.Titular.NombreCompleto;
                TxtCategoriaActividad.Text = $"{resultado.Titular.Categoria} • {resultado.Titular.Actividad}";
                TxtVencimientoTitular.Text = resultado.Titular.FechaVencimientoCuota.HasValue
                    ? $"Cuota vence: {resultado.Titular.FechaVencimientoCuota.Value:dd/MM/yyyy}"
                    : "Sin cuota activa registrada";

                BrushFotoSocio.ImageSource = (!string.IsNullOrEmpty(resultado.Titular.RutaFoto) && File.Exists(resultado.Titular.RutaFoto))
                    ? CargarBitmap(resultado.Titular.RutaFoto)
                    : null;

                TxtTituloVinculados.Text = resultado.IntegrantesGrupo.Count > 1
                    ? $"GRUPO FAMILIAR VINCULADO ({resultado.IntegrantesGrupo.Count} PERSONAS)"
                    : "MEMBRESÍA INDIVIDUAL";
                ListaVinculados.ItemsSource = resultado.IntegrantesGrupo;

                if (!resultado.AccesoPermitido)
                    TxtSubmensaje.Text = "Por favor, acercate a administración para regularizar tu cuota.";
                else if (hayPorVencer)
                    TxtSubmensaje.Text = "Puerta destrabada — Recordá renovar tu cuota antes del vencimiento.";
                else
                    TxtSubmensaje.Text = "Puerta destrabada — ¡Que tengas una excelente jornada!";
            }
            else
            {
                TxtNombreTitular.Text = "Tarjeta / DNI Desconocido";
                TxtCategoriaActividad.Text = "";
                TxtVencimientoTitular.Text = "";
                BrushFotoSocio.ImageSource = null;
                ListaVinculados.ItemsSource = null;
                TxtSubmensaje.Text = "Consulte en recepción.";
            }

            _resetPantallaTimer.Start();
        }

        public void MostrarAperturaManual()
        {
            _resetPantallaTimer.Stop();
            PanelReposo.Visibility = Visibility.Collapsed;
            PanelResultado.Visibility = Visibility.Visible;

            FondoPrincipal.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0369A1"));
            TxtEstadoTitulo.Text = "PUERTA ABIERTA POR RECEPCIÓN";
            TxtNombreTitular.Text = "Ingreso Autorizado";
            TxtCategoriaActividad.Text = "Apertura Manual";
            TxtVencimientoTitular.Text = "";
            BrushFotoSocio.ImageSource = null;
            ListaVinculados.ItemsSource = null;
            TxtSubmensaje.Text = "Adelante.";

            _resetPantallaTimer.Start();
        }

        private void VolverAReposo()
        {
            PanelResultado.Visibility = Visibility.Collapsed;
            PanelReposo.Visibility = Visibility.Visible;
            FondoPrincipal.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F172A"));
        }
    }
}