using OpenCvSharp;
using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Window = System.Windows.Window;

namespace ClubControlAcceso.Views
{
    public partial class VentanaCamara : Window
    {
        private VideoCapture? _capture;
        private Mat? _frameActual;
        private readonly DispatcherTimer _timer;
        public string? RutaFotoGuardada { get; private set; }

        public VentanaCamara()
        {
            InitializeComponent();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _timer.Tick += Timer_Tick;
            IniciarCamara();
        }

        private void IniciarCamara()
        {
            try
            {
                _capture = new VideoCapture(0);
                if (!_capture.IsOpened())
                {
                    System.Windows.MessageBox.Show("No se detectó ninguna cámara web conectada.", "Cámara no disponible", MessageBoxButton.OK, MessageBoxImage.Warning);
                    Close();
                    return;
                }
                _frameActual = new Mat();
                _timer.Start();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error al abrir cámara: {ex.Message}", "Error");
                Close();
            }
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (_capture != null && _capture.IsOpened() && _frameActual != null)
            {
                _capture.Read(_frameActual);
                if (!_frameActual.Empty())
                {
                    // Efecto espejo para que sea natural encuadrar
                    Cv2.Flip(_frameActual, _frameActual, FlipMode.Y);
                    ImgPreview.Source = ConvertirMatABitmap(_frameActual);
                }
            }
        }

        private BitmapSource ConvertirMatABitmap(Mat mat)
        {
            int stride = mat.Cols * mat.Channels();
            return BitmapSource.Create(
                mat.Cols, mat.Rows, 96, 96,
                PixelFormats.Bgr24, null,
                mat.Data, stride * mat.Rows, stride);
        }

        private void CapturarYGuardar()
        {
            if (_frameActual == null || _frameActual.Empty()) return;

            string carpetaFotos = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ClubControlAcceso", "Fotos");
            Directory.CreateDirectory(carpetaFotos);

            string destino = Path.Combine(carpetaFotos, $"{Guid.NewGuid()}.jpg");
            Cv2.ImWrite(destino, _frameActual);

            RutaFotoGuardada = destino;
            DialogResult = true;
            Close();
        }

        private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Space)
            {
                e.Handled = true;
                CapturarYGuardar();
            }
            else if (e.Key == Key.Escape)
            {
                Close();
            }
        }

        private void BtnCapturar_Click(object sender, RoutedEventArgs e) => CapturarYGuardar();
        private void BtnCancelar_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_Closed(object? sender, EventArgs e)
        {
            _timer.Stop();
            _capture?.Release();
            _capture?.Dispose();
            _frameActual?.Dispose();
        }
    }
}