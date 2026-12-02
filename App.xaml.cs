using ClubControlAcceso.Data;
using ClubControlAcceso.Views;
using System;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace ClubControlAcceso
{
    public partial class App : System.Windows.Application
    {
        public static VentanaSocio? PantallaSocio { get; internal set; }
        public static VentanaSocio? PantallaSocioDuplicada { get; private set; }

        private DispatcherTimer? _vigilanciaVentanasTimer;
        private bool _cerrandoApp = false;

        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
                System.Windows.MessageBox.Show(args.ExceptionObject.ToString(), "Error Fatal");

            DispatcherUnhandledException += (s, args) =>
            {
                System.Windows.MessageBox.Show(args.Exception.ToString(), "Error UI");
                args.Handled = true;
            };

            base.OnStartup(e);

            try
            {
                using (var db = new ClubDbContext())
                {
                    db.Inicializar();
                }

                MainWindow = CrearVentanaAdmin();
                MainWindow.Show();
                MainWindow.WindowState = WindowState.Maximized;

                AsegurarPantallaSocioAbierta();
                IniciarVigilanciaVentanas();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.ToString(), "Error al iniciar", MessageBoxButton.OK, MessageBoxImage.Error);
                _cerrandoApp = true;
                Shutdown();
            }
        }

        private static MainWindow CrearVentanaAdmin()
        {
            var areaTrabajo = SystemParameters.WorkArea;
            return new MainWindow
            {
                Left = areaTrabajo.Left + 20,
                Top = areaTrabajo.Top + 20,
                Width = areaTrabajo.Width - 40,
                Height = areaTrabajo.Height - 40
            };
        }

        public static void AsegurarPantallaSocioAbierta()
        {
            if (PantallaSocio == null || !PantallaSocio.IsLoaded)
            {
                PantallaSocio = CrearVentanaSocio();
                PantallaSocio.Show();

                if (Forms.Screen.AllScreens.Length > 1)
                    PantallaSocio.WindowState = WindowState.Maximized;
            }
            else
            {
                if (PantallaSocio.WindowState == WindowState.Minimized)
                    PantallaSocio.WindowState = WindowState.Normal;

                if (!PantallaSocio.IsVisible)
                    PantallaSocio.Show();

                PantallaSocio.Activate();
            }

            PantallaSocio.CargarIdentidadClub();
        }

        public static void AbrirDuplicadoEnMonitor1()
        {
            if (PantallaSocioDuplicada == null || !PantallaSocioDuplicada.IsLoaded)
            {
                var areaTrabajo = SystemParameters.WorkArea;
                double ancho = Math.Min(680, areaTrabajo.Width * 0.6);
                double alto = Math.Min(500, areaTrabajo.Height * 0.7);

                var copia = new VentanaSocio
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    WindowStyle = WindowStyle.SingleBorderWindow,
                    ResizeMode = ResizeMode.CanResize,
                    Width = ancho,
                    Height = alto,
                    Left = areaTrabajo.Left + (areaTrabajo.Width - ancho) / 2,
                    Top = areaTrabajo.Top + (areaTrabajo.Height - alto) / 2,
                    Title = "VISTA SOCIO (Duplicado Monitor 1)"
                };

                copia.Closed += (s, e) => PantallaSocioDuplicada = null;
                PantallaSocioDuplicada = copia;
                copia.Show();
            }
            else
            {
                if (PantallaSocioDuplicada.WindowState == WindowState.Minimized)
                    PantallaSocioDuplicada.WindowState = WindowState.Normal;

                if (!PantallaSocioDuplicada.IsVisible)
                    PantallaSocioDuplicada.Show();

                PantallaSocioDuplicada.Activate();
            }

            PantallaSocioDuplicada.CargarIdentidadClub();
        }

        private static VentanaSocio CrearVentanaSocio()
        {
            var ventana = new VentanaSocio();
            var areaTrabajo = SystemParameters.WorkArea;
            var pantallas = Forms.Screen.AllScreens;

            if (pantallas.Length > 1)
            {
                var monitorSecundario = pantallas[1];
                ventana.WindowStartupLocation = WindowStartupLocation.Manual;
                ventana.Left = monitorSecundario.WorkingArea.Left;
                ventana.Top = monitorSecundario.WorkingArea.Top;
            }
            else
            {
                ventana.WindowStyle = WindowStyle.SingleBorderWindow;
                ventana.ResizeMode = ResizeMode.CanResize;
                ventana.Width = 560;
                ventana.Height = 440;
                ventana.Left = areaTrabajo.Right - 580;
                ventana.Top = areaTrabajo.Bottom - 460;
                ventana.Title = "VISTA MONITOR 2 (Pantalla del Socio)";
            }

            return ventana;
        }

        private void IniciarVigilanciaVentanas()
        {
            _vigilanciaVentanasTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1500)
            };

            _vigilanciaVentanasTimer.Tick += (s, e) =>
            {
                if (_cerrandoApp) return;

                if (MainWindow == null || !MainWindow.IsLoaded)
                {
                    var nuevaAdmin = CrearVentanaAdmin();
                    MainWindow = nuevaAdmin;
                    nuevaAdmin.Show();
                    nuevaAdmin.WindowState = WindowState.Maximized;
                }

                if (PantallaSocio == null || !PantallaSocio.IsLoaded)
                {
                    AsegurarPantallaSocioAbierta();
                }
            };

            _vigilanciaVentanasTimer.Start();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _cerrandoApp = true;
            _vigilanciaVentanasTimer?.Stop();
            base.OnExit(e);
        }
    }
}