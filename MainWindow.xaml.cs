using ClubControlAcceso.Data;
using ClubControlAcceso.Models;
using ClubControlAcceso.Services;
using ClubControlAcceso.Views;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ClubControlAcceso
{
    public partial class MainWindow : Window
    {
        private readonly AccesoService _accesoService = new();
        private readonly ReleService _releService = new();
        private readonly SheetsSyncService _sheetsService = new();
        private readonly BackupService _backupService = new();

        private int? _socioEditandoId = null;
        private int? _tutorSeleccionadoId = null;
        private Socio? _socioPagoSeleccionado = null;
        private string? _rutaFotoSeleccionada = null;
        private string _bufferLectorRfid = string.Empty;
        private DateTime _ultimaTeclaRfid = DateTime.MinValue;
        private DispatcherTimer? _finLecturaRfidTimer;
        private string? _rutaLogoClubSeleccionado = null;

        public MainWindow()
        {
            InitializeComponent();
            DpVencimiento.SelectedDate = DateTime.Today.AddMonths(1);
            DpNuevoVencimiento.SelectedDate = DateTime.Today.AddMonths(1);

            DpEstadisticaDesde.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            DpEstadisticaHasta.SelectedDate = DateTime.Today;

            TxtCarpetaRespaldo.Text = Path.Combine(BackupService.CarpetaLocalApp, "Respaldos");

            _finLecturaRfidTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            _finLecturaRfidTimer.Tick += async (s, e) =>
            {
                _finLecturaRfidTimer.Stop();
                string codigo = _bufferLectorRfid.Trim();
                _bufferLectorRfid = string.Empty;

                if (codigo.Length >= 4)
                    await ProcesarAccesoAsync(codigo, esDni: false);
            };

            CargarDatosIniciales();
        }

        private void CargarDatosIniciales()
        {
            using var db = new ClubDbContext();
            var config = db.Configuracion.Find(1);
            if (config != null)
            {
                TxtNombreClub.Text = config.NombreClub;
                TxtDiasAviso.Text = config.DiasAvisoVencimiento.ToString();
                TxtSegundosRele.Text = config.SegundosAperturaRele.ToString();
                TxtGoogleSheetUrl.Text = config.GoogleSheetId ?? "";
                TxtRutaCredenciales.Text = config.RutaCredencialesGoogle ?? "";
                ChkSyncAuto.IsChecked = config.SincronizacionAutomaticaActiva;
                TxtRutaLogoClub.Text = string.IsNullOrEmpty(config.RutaLogoClub)
                    ? "Sin logo seleccionado"
                    : Path.GetFileName(config.RutaLogoClub);

                AplicarLogoEnAdmin(config.RutaLogoClub, config.NombreClub);
            }

            RefrescarGrillas();
            CalcularEstadisticas();
            TxtEstadoRele.Text = $" • Relé USB: {_releService.EstadoHardware}";
        }

        private void RefrescarGrillas(string filtro = "")
        {
            using var db = new ClubDbContext();

            var querySocios = db.Socios.AsQueryable();
            if (!string.IsNullOrWhiteSpace(filtro))
            {
                string f = filtro.ToLower();
                querySocios = querySocios.Where(s =>
                    s.Nombre.ToLower().Contains(f) ||
                    s.Apellido.ToLower().Contains(f) ||
                    s.Dni.Contains(f) ||
                    (s.CodigoRfid != null && s.CodigoRfid.Contains(f)));
            }

            GridSocios.ItemsSource = querySocios.OrderBy(s => s.Apellido).ToList();
            GridPagos.ItemsSource = db.Pagos.Include(p => p.Socio).OrderByDescending(p => p.FechaPago).Take(100).ToList();
            GridPasesDia.ItemsSource = db.PasesDia.OrderByDescending(p => p.FechaHora).Take(100).ToList();
            GridIngresos.ItemsSource = db.Ingresos.OrderByDescending(i => i.FechaHora).Take(150).ToList();
        }

        // --- ALTA DE SOCIO: TOGGLE COBRO INICIAL Y DESPLEGABLES DE PERÍODO ---

        private void ChkCobrarAlCrear_Changed(object sender, RoutedEventArgs e)
        {
            if (ControlesCuotaInicial != null)
            {
                ControlesCuotaInicial.Visibility = (ChkCobrarAlCrear.IsChecked == true)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private void CmbPeriodoAlta_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DpVencimiento == null || CmbPeriodoAlta.SelectedItem is not ComboBoxItem item) return;

            if (int.TryParse(item.Tag?.ToString(), out int meses) && meses > 0)
            {
                DpVencimiento.SelectedDate = DateTime.Today.AddMonths(meses);
            }
        }

        private void CmbPeriodoPago_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DpNuevoVencimiento == null || CmbPeriodoPago.SelectedItem is not ComboBoxItem item) return;

            if (int.TryParse(item.Tag?.ToString(), out int meses) && meses > 0)
            {
                DateTime baseFecha = (_socioPagoSeleccionado?.FechaVencimientoCuota.HasValue == true &&
                                      _socioPagoSeleccionado.FechaVencimientoCuota.Value > DateTime.Today)
                    ? _socioPagoSeleccionado.FechaVencimientoCuota.Value
                    : DateTime.Today;

                DpNuevoVencimiento.SelectedDate = baseFecha.AddMonths(meses);
            }
        }

        // --- BUSCADOR INTUITIVO Y DESVINCULACIÓN DE TUTOR ---

        private void TxtBuscarTutor_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                string q = TxtBuscarTutor.Text.Trim().ToLower();
                if (q.Length < 2)
                {
                    ListaResultadosTutor.Visibility = Visibility.Collapsed;
                    return;
                }

                using var db = new ClubDbContext();
                var resultados = db.Socios
                    .Where(s => s.TutorId == null && s.Activo && s.Id != _socioEditandoId &&
                                ((s.Dni != null && s.Dni.Contains(q)) ||
                                 (s.Nombre != null && s.Nombre.ToLower().Contains(q)) ||
                                 (s.Apellido != null && s.Apellido.ToLower().Contains(q))))
                    .Take(8)
                    .ToList();

                ListaResultadosTutor.ItemsSource = resultados;
                ListaResultadosTutor.Visibility = resultados.Any() ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error al buscar tutor: {ex.Message}", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ListaResultadosTutor_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ListaResultadosTutor.SelectedItem is Socio tutor)
            {
                _tutorSeleccionadoId = tutor.Id;
                TxtTutorActual.Text = $"Vinculado a Tutor: {tutor.NombreCompleto} (DNI {tutor.Dni})";
                BtnDesvincularTutor.Visibility = Visibility.Visible;
                ListaResultadosTutor.Visibility = Visibility.Collapsed;
                TxtBuscarTutor.Clear();
            }
        }

        private void BtnDesvincularTutor_Click(object sender, RoutedEventArgs e)
        {
            _tutorSeleccionadoId = null;
            TxtTutorActual.Text = "Estado: Socio Titular (sin tutor asignado)";
            BtnDesvincularTutor.Visibility = Visibility.Collapsed;
            TxtBuscarTutor.Clear();
        }

        // --- BUSCADOR RÁPIDO Y LIMPIEZA EN COBRO DE CUOTAS ---

        private void TxtBuscarSocioPago_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                string q = TxtBuscarSocioPago.Text.Trim().ToLower();
                if (q.Length < 2)
                {
                    ListaResultadosSocioPago.Visibility = Visibility.Collapsed;
                    return;
                }

                using var db = new ClubDbContext();
                var resultados = db.Socios
                    .Where(s => (s.Dni != null && s.Dni.Contains(q)) ||
                                (s.Nombre != null && s.Nombre.ToLower().Contains(q)) ||
                                (s.Apellido != null && s.Apellido.ToLower().Contains(q)))
                    .Take(8)
                    .ToList();

                ListaResultadosSocioPago.ItemsSource = resultados;
                ListaResultadosSocioPago.Visibility = resultados.Any() ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error al buscar socio: {ex.Message}", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ListaResultadosSocioPago_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ListaResultadosSocioPago.SelectedItem is Socio socio)
            {
                SeleccionarSocioParaCobro(socio);
            }
        }

        private void SeleccionarSocioParaCobro(Socio socio)
        {
            _socioPagoSeleccionado = socio;
            string vencTxt = socio.FechaVencimientoCuota.HasValue
                ? $"Vence: {socio.FechaVencimientoCuota.Value:dd/MM/yyyy}"
                : "Sin cuota activa";

            TxtSocioPagoSeleccionado.Text = $"Socio: {socio.NombreCompleto} (DNI {socio.Dni}) — {vencTxt}";
            BtnQuitarSocioPago.Visibility = Visibility.Visible;
            ListaResultadosSocioPago.Visibility = Visibility.Collapsed;
            TxtBuscarSocioPago.Clear();

            CmbPeriodoPago.SelectedIndex = 0;

            DateTime baseFecha = (socio.FechaVencimientoCuota.HasValue && socio.FechaVencimientoCuota.Value > DateTime.Today)
                ? socio.FechaVencimientoCuota.Value
                : DateTime.Today;
            DpNuevoVencimiento.SelectedDate = baseFecha.AddMonths(1);
        }

        private void BtnLimpiarPago_Click(object sender, RoutedEventArgs e)
        {
            _socioPagoSeleccionado = null;
            TxtSocioPagoSeleccionado.Text = "Ningún socio seleccionado";
            BtnQuitarSocioPago.Visibility = Visibility.Collapsed;
            TxtBuscarSocioPago.Clear();
            ListaResultadosSocioPago.Visibility = Visibility.Collapsed;
            CmbPeriodoPago.SelectedIndex = 0;
            DpNuevoVencimiento.SelectedDate = DateTime.Today.AddMonths(1);
            TxtMontoPago.Clear();
            CmbMetodoPago.SelectedIndex = 0;
        }

        // --- CÁMARA Y SELECCIÓN DE FOTO ---

        private void BtnTomarFotoCamara_Click(object sender, RoutedEventArgs e)
        {
            var camWindow = new VentanaCamara { Owner = this };
            if (camWindow.ShowDialog() == true && !string.IsNullOrEmpty(camWindow.RutaFotoGuardada))
            {
                _rutaFotoSeleccionada = camWindow.RutaFotoGuardada;
                TxtRutaFoto.Text = $"📸 Foto capturada ({Path.GetFileName(_rutaFotoSeleccionada)})";
            }
        }

        private void BtnSeleccionarFoto_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.jpg;*.jpeg;*.png" };
            if (dlg.ShowDialog() == true)
            {
                string carpetaFotos = Path.Combine(BackupService.CarpetaLocalApp, "Fotos");
                Directory.CreateDirectory(carpetaFotos);

                string destino = Path.Combine(carpetaFotos, $"{Guid.NewGuid()}{Path.GetExtension(dlg.FileName)}");
                File.Copy(dlg.FileName, destino, true);

                _rutaFotoSeleccionada = destino;
                TxtRutaFoto.Text = $"📁 Archivo: {Path.GetFileName(dlg.FileName)}";
            }
        }

        // --- PROCESO DE INGRESO (RFID / DNI / APERTURA MANUAL) ---

        private async void TxtRfid_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;

            string codigo = TxtRfid.Text.Trim();
            if (string.IsNullOrWhiteSpace(codigo)) return;

            bool existeOtroSocio;
            using (var db = new ClubDbContext())
            {
                existeOtroSocio = db.Socios.Any(s =>
                    s.CodigoRfid != null &&
                    s.CodigoRfid == codigo &&
                    s.Id != _socioEditandoId);
            }

            if (existeOtroSocio)
            {
                TxtRfid.Clear();
                e.Handled = true;
                await ProcesarAccesoAsync(codigo, esDni: false);
            }
        }

        private async Task ProcesarAccesoAsync(string valor, bool esDni)
        {
            if (string.IsNullOrWhiteSpace(valor)) return;

            var resultado = _accesoService.ValidarIngreso(valor, esDni);
            App.PantallaSocio?.MostrarResultado(resultado);
            App.PantallaSocioDuplicada?.MostrarResultado(resultado);

            if (resultado.AccesoPermitido)
            {
                int seg = int.TryParse(TxtSegundosRele.Text, out int s) ? s : 3;
                await _releService.AbrirPuertaAsync(seg);
                TxtEstadoRele.Text = $" • Relé USB: {_releService.EstadoHardware}";
            }

            RefrescarGrillas(TxtBuscarSocio.Text);
            CalcularEstadisticas();
            _ = Task.Run(() => _sheetsService.SincronizarTodoAsync());
        }

        private async void BtnValidarDni_Click(object sender, RoutedEventArgs e)
        {
            string dni = TxtIngresoRapido.Text.Trim();
            TxtIngresoRapido.Clear();
            await ProcesarAccesoAsync(dni, esDni: true);
        }

        private async void BtnSimularRfid_Click(object sender, RoutedEventArgs e)
        {
            string rfid = TxtIngresoRapido.Text.Trim();
            TxtIngresoRapido.Clear();
            await ProcesarAccesoAsync(rfid, esDni: false);
        }

        private async void TxtIngresoRapido_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                string val = TxtIngresoRapido.Text.Trim();
                TxtIngresoRapido.Clear();
                bool esDni = val.Length <= 8;
                await ProcesarAccesoAsync(val, esDni);
            }
        }

        private void BtnAbrirMonitor2_Click(object sender, RoutedEventArgs e)
        {
            App.AbrirDuplicadoEnMonitor1();
        }

        private async void BtnAbrirManual_Click(object sender, RoutedEventArgs e)
        {
            _accesoService.RegistrarAperturaManual();
            App.PantallaSocio?.MostrarAperturaManual();
            App.PantallaSocioDuplicada?.MostrarAperturaManual();
            RefrescarGrillas(TxtBuscarSocio.Text);
            CalcularEstadisticas();

            int seg = int.TryParse(TxtSegundosRele.Text, out int s) ? s : 3;
            await _releService.AbrirPuertaAsync(seg);
            _ = Task.Run(() => _sheetsService.SincronizarTodoAsync());
        }

        private async void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.F12)
            {
                BtnAbrirManual_Click(sender, e);
                e.Handled = true;
                return;
            }

            // Si el usuario está escribiendo en cualquier TextBox, no capturamos teclas en segundo plano
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox)
                return;

            double msDesdeUltima = (DateTime.Now - _ultimaTeclaRfid).TotalMilliseconds;
            if (msDesdeUltima > 150)
                _bufferLectorRfid = string.Empty;

            _ultimaTeclaRfid = DateTime.Now;

            if (e.Key == Key.Enter && _bufferLectorRfid.Length >= 4)
            {
                _finLecturaRfidTimer?.Stop();
                string codigo = _bufferLectorRfid;
                _bufferLectorRfid = string.Empty;
                e.Handled = true;
                await ProcesarAccesoAsync(codigo, esDni: false);
                return;
            }

            if ((e.Key >= Key.D0 && e.Key <= Key.D9) || (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9))
            {
                char digito = (e.Key >= Key.D0 && e.Key <= Key.D9)
                    ? (char)('0' + (e.Key - Key.D0))
                    : (char)('0' + (e.Key - Key.NumPad0));

                _bufferLectorRfid += digito;
                _finLecturaRfidTimer?.Stop();
                _finLecturaRfidTimer?.Start();
            }
        }

        // --- GUARDADO Y EDICIÓN DE SOCIOS ---

        private void BtnGuardarSocio_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtNombre.Text) || string.IsNullOrWhiteSpace(TxtApellido.Text) || string.IsNullOrWhiteSpace(TxtDni.Text))
            {
                System.Windows.MessageBox.Show("Nombre, Apellido y DNI son obligatorios.", "Faltan datos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool esAltaNueva = !_socioEditandoId.HasValue;
            decimal montoInicial = 0;

            if (esAltaNueva && ChkCobrarAlCrear.IsChecked == true)
            {
                if (!decimal.TryParse(TxtMontoInicial.Text, out montoInicial))
                {
                    System.Windows.MessageBox.Show("Ingresá un monto numérico válido para la primera cuota (o destildá la opción para dejarlo pendiente).", "Monto inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            try
            {
                using var db = new ClubDbContext();
                Socio socio = esAltaNueva
                    ? new Socio()
                    : db.Socios.Find(_socioEditandoId!.Value) ?? new Socio();

                socio.Nombre = TxtNombre.Text.Trim();
                socio.Apellido = TxtApellido.Text.Trim();
                socio.Dni = TxtDni.Text.Trim();
                socio.Email = TxtEmail.Text.Trim();
                socio.Telefono = TxtTelefono.Text.Trim();
                socio.Genero = CmbGenero.Text;
                socio.Categoria = CmbCategoria.Text;
                socio.Actividad = CmbActividad.Text;
                socio.Rol = CmbRol.Text;
                socio.CodigoRfid = string.IsNullOrWhiteSpace(TxtRfid.Text) ? null : TxtRfid.Text.Trim();
                socio.Activo = ChkActivo.IsChecked ?? true;
                socio.TutorId = (_tutorSeleccionadoId.HasValue && _tutorSeleccionadoId.Value != socio.Id) ? _tutorSeleccionadoId : null;

                if (!string.IsNullOrEmpty(_rutaFotoSeleccionada))
                    socio.RutaFoto = _rutaFotoSeleccionada;

                if (esAltaNueva)
                {
                    if (ChkCobrarAlCrear.IsChecked == true)
                    {
                        socio.FechaVencimientoCuota = DpVencimiento.SelectedDate ?? DateTime.Today.AddMonths(1);
                    }
                    else
                    {
                        var tutor = socio.TutorId.HasValue ? db.Socios.Find(socio.TutorId.Value) : null;
                        socio.FechaVencimientoCuota = tutor?.FechaVencimientoCuota;
                    }

                    db.Socios.Add(socio);
                    db.SaveChanges();

                    if (ChkCobrarAlCrear.IsChecked == true && socio.FechaVencimientoCuota.HasValue)
                    {
                        db.Pagos.Add(new Pago
                        {
                            SocioId = socio.Id,
                            FechaPago = DateTime.Now,
                            NuevoVencimiento = socio.FechaVencimientoCuota.Value,
                            Monto = montoInicial,
                            MetodoPago = CmbMetodoInicial.Text
                        });
                        db.SaveChanges();
                    }
                }
                else
                {
                    db.SaveChanges();
                }

                LimpiarFormularioSocio();
                RefrescarGrillas(TxtBuscarSocio.Text);
                CalcularEstadisticas();
                _ = Task.Run(() => _sheetsService.SincronizarTodoAsync());
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"No se pudo guardar (verifique que el DNI no esté duplicado): {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void GridSocios_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GridSocios.SelectedItem is Socio s)
            {
                using var db = new ClubDbContext();
                var socioCompleto = db.Socios.Include(x => x.Tutor).FirstOrDefault(x => x.Id == s.Id);
                if (socioCompleto == null) return;

                _socioEditandoId = socioCompleto.Id;
                TxtTituloFormSocio.Text = $"Editando: {socioCompleto.NombreCompleto}";
                TxtNombre.Text = socioCompleto.Nombre;
                TxtApellido.Text = socioCompleto.Apellido;
                TxtDni.Text = socioCompleto.Dni;
                TxtEmail.Text = socioCompleto.Email;
                TxtTelefono.Text = socioCompleto.Telefono;
                CmbGenero.Text = socioCompleto.Genero;
                CmbCategoria.Text = socioCompleto.Categoria;
                CmbActividad.Text = socioCompleto.Actividad;
                CmbRol.Text = socioCompleto.Rol;
                TxtRfid.Text = socioCompleto.CodigoRfid;
                ChkActivo.IsChecked = socioCompleto.Activo;
                TxtRutaFoto.Text = string.IsNullOrEmpty(socioCompleto.RutaFoto) ? "Sin foto cargada" : Path.GetFileName(socioCompleto.RutaFoto);
                _rutaFotoSeleccionada = null;

                PanelAltaCuotaInicial.Visibility = Visibility.Collapsed;
                PanelEdicionEstadoCuota.Visibility = Visibility.Visible;
                TxtEstadoCuotaEdicion.Text = socioCompleto.TextoEstado;

                if (socioCompleto.Tutor != null)
                {
                    _tutorSeleccionadoId = socioCompleto.Tutor.Id;
                    TxtTutorActual.Text = $"Vinculado a Tutor: {socioCompleto.Tutor.NombreCompleto} (DNI {socioCompleto.Tutor.Dni})";
                    BtnDesvincularTutor.Visibility = Visibility.Visible;
                }
                else
                {
                    BtnDesvincularTutor_Click(sender, e);
                }
            }
        }

        private void BtnIrACobrarSocioEditado_Click(object sender, RoutedEventArgs e)
        {
            if (!_socioEditandoId.HasValue) return;

            using var db = new ClubDbContext();
            var socio = db.Socios.Find(_socioEditandoId.Value);
            if (socio != null)
            {
                SeleccionarSocioParaCobro(socio);
                TabPrincipal.SelectedIndex = 1;
            }
        }

        private void BtnLimpiarForm_Click(object sender, RoutedEventArgs e) => LimpiarFormularioSocio();

        private void LimpiarFormularioSocio()
        {
            _socioEditandoId = null;
            _tutorSeleccionadoId = null;
            _rutaFotoSeleccionada = null;
            TxtTituloFormSocio.Text = "Nuevo Socio";
            TxtNombre.Clear();
            TxtApellido.Clear();
            TxtDni.Clear();
            TxtEmail.Clear();
            TxtTelefono.Clear();
            TxtRfid.Clear();
            TxtRutaFoto.Text = "Sin foto cargada";
            CmbPeriodoAlta.SelectedIndex = 0;
            DpVencimiento.SelectedDate = DateTime.Today.AddMonths(1);
            TxtMontoInicial.Clear();
            CmbMetodoInicial.SelectedIndex = 0;
            ChkCobrarAlCrear.IsChecked = true;
            ChkActivo.IsChecked = true;

            PanelAltaCuotaInicial.Visibility = Visibility.Visible;
            PanelEdicionEstadoCuota.Visibility = Visibility.Collapsed;

            TxtTutorActual.Text = "Estado: Socio Titular (sin tutor asignado)";
            BtnDesvincularTutor.Visibility = Visibility.Collapsed;
            TxtBuscarTutor.Clear();
            ListaResultadosTutor.Visibility = Visibility.Collapsed;
            GridSocios.SelectedItem = null;
        }

        private void TxtBuscarSocio_TextChanged(object sender, TextChangedEventArgs e) => RefrescarGrillas(TxtBuscarSocio.Text);

        // --- REGISTRO DE PAGOS ---

        private void BtnRegistrarPago_Click(object sender, RoutedEventArgs e)
        {
            if (_socioPagoSeleccionado == null || !decimal.TryParse(TxtMontoPago.Text, out decimal monto))
            {
                System.Windows.MessageBox.Show("Buscá y seleccioná un socio primero, y verificá el monto.", "Datos incompletos");
                return;
            }

            DateTime nuevoVenc = DpNuevoVencimiento.SelectedDate ?? DateTime.Today.AddMonths(1);

            using var db = new ClubDbContext();
            var socio = db.Socios.Include(s => s.Vinculados).FirstOrDefault(s => s.Id == _socioPagoSeleccionado.Id);
            if (socio == null) return;

            socio.FechaVencimientoCuota = nuevoVenc;

            if (ChkRenovarVinculados.IsChecked == true && socio.Vinculados.Any())
            {
                foreach (var hijo in socio.Vinculados)
                    hijo.FechaVencimientoCuota = nuevoVenc;
            }

            db.Pagos.Add(new Pago
            {
                SocioId = socio.Id,
                FechaPago = DateTime.Now,
                NuevoVencimiento = nuevoVenc,
                Monto = monto,
                MetodoPago = CmbMetodoPago.Text
            });

            db.SaveChanges();
            BtnLimpiarPago_Click(sender, e);
            RefrescarGrillas(TxtBuscarSocio.Text);
            CalcularEstadisticas();
            _ = Task.Run(() => _sheetsService.SincronizarTodoAsync());
            System.Windows.MessageBox.Show($"Pago registrado. Nueva vigencia hasta {nuevoVenc:dd/MM/yyyy}.", "Pago Exitoso");
        }

        // --- PASE POR DÍA (NO SOCIOS) ---

        private async void BtnRegistrarPaseDia_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtPaseMonto.Text) || !decimal.TryParse(TxtPaseMonto.Text, out decimal monto) || monto < 0)
            {
                System.Windows.MessageBox.Show("Ingresá un monto válido para el pase del día.", "Monto inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string visitante = string.IsNullOrWhiteSpace(TxtPaseVisitante.Text) ? "Visitante Pase Día" : TxtPaseVisitante.Text.Trim();
            string? dni = string.IsNullOrWhiteSpace(TxtPaseDni.Text) ? null : TxtPaseDni.Text.Trim();
            string genero = CmbPaseGenero.Text;
            string metodo = CmbPaseMetodo.Text;

            using var db = new ClubDbContext();
            db.PasesDia.Add(new PaseDia
            {
                FechaHora = DateTime.Now,
                FechaValidez = DateTime.Today,
                Visitante = visitante,
                Dni = dni,
                Genero = genero,
                Monto = monto,
                MetodoPago = metodo
            });

            db.Ingresos.Add(new RegistroIngreso
            {
                FechaHora = DateTime.Now,
                SocioId = null,
                NombrePersona = string.IsNullOrEmpty(dni) ? visitante : $"{visitante} (DNI {dni})",
                TipoIngreso = "Pase por Día",
                Permitido = true,
                Motivo = $"Pase día ({metodo}) - ${monto:N0}"
            });

            db.SaveChanges();

            TxtPaseMonto.Clear();
            TxtPaseVisitante.Clear();
            TxtPaseDni.Clear();

            RefrescarGrillas(TxtBuscarSocio.Text);
            CalcularEstadisticas();

            int seg = int.TryParse(TxtSegundosRele.Text, out int s) ? s : 3;
            await _releService.AbrirPuertaAsync(seg);
            TxtEstadoRele.Text = $" • Relé USB: {_releService.EstadoHardware}";

            System.Windows.MessageBox.Show($"Pase por día registrado para {visitante}. Ingreso habilitado.", "Pase por Día");
        }

        // --- HISTORIAL INTERACTIVO (VISUALIZAR EN VENTANA CON X / ESC) ---

        private void GridIngresos_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GridIngresos.SelectedItem is not RegistroIngreso registro) return;

            var modalSocio = new VentanaSocio
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.SingleBorderWindow,
                ResizeMode = ResizeMode.CanResize,
                Title = "Vista Previa de Ingreso (Esc o X para cerrar)",
                Width = 960,
                Height = 620
            };
            modalSocio.KeyDown += (s, args) => { if (args.Key == Key.Escape) modalSocio.Close(); };

            GridIngresos.SelectedItem = null;

            if (registro.TipoIngreso == "Apertura Manual")
            {
                modalSocio.MostrarAperturaManual();
                modalSocio.Show();
                return;
            }

            if (registro.SocioId.HasValue)
            {
                using var db = new ClubDbContext();
                var socio = db.Socios
                    .Include(s => s.Tutor)
                    .Include(s => s.Vinculados)
                    .FirstOrDefault(s => s.Id == registro.SocioId.Value);

                if (socio != null)
                {
                    var titular = socio.TutorId.HasValue
                        ? db.Socios.Include(t => t.Vinculados).FirstOrDefault(t => t.Id == socio.TutorId.Value) ?? socio
                        : socio;

                    var grupo = new List<Socio> { titular };
                    if (titular.Vinculados != null && titular.Vinculados.Any())
                        grupo.AddRange(titular.Vinculados);

                    var vistaPrevia = new ResultadoAcceso
                    {
                        AccesoPermitido = registro.Permitido,
                        MensajePrincipal = registro.Permitido
                            ? $"BIENVENIDO/A {titular.Nombre.ToUpper()}"
                            : $"INGRESO DENEGADO — {registro.Motivo}",
                        Titular = titular,
                        IntegrantesGrupo = grupo
                    };

                    modalSocio.MostrarResultado(vistaPrevia);
                    modalSocio.TxtSubmensaje.Text = $"Registro del {registro.FechaHora:dd/MM/yyyy HH:mm:ss} — {modalSocio.TxtSubmensaje.Text}";
                    modalSocio.Show();
                    return;
                }
            }

            modalSocio.MostrarResultado(new ResultadoAcceso
            {
                AccesoPermitido = registro.Permitido,
                MensajePrincipal = registro.Permitido
                    ? registro.NombrePersona.ToUpper()
                    : "TARJETA / DNI NO REGISTRADO",
                Titular = null,
                IntegrantesGrupo = new List<Socio>()
            });
            modalSocio.Show();
        }

        // --- ESTADÍSTICAS Y EXPORTACIÓN EXCEL (CSV) ---

        private (DateTime desde, DateTime hasta) ObtenerRangoEstadisticas()
        {
            DateTime d = (DpEstadisticaDesde.SelectedDate ?? DateTime.Today).Date;
            DateTime h = (DpEstadisticaHasta.SelectedDate ?? DateTime.Today).Date.AddDays(1).AddTicks(-1);
            if (h < d) h = d.AddDays(1).AddTicks(-1);
            return (d, h);
        }

        private void BtnFiltroHoy_Click(object sender, RoutedEventArgs e)
        {
            DpEstadisticaDesde.SelectedDate = DateTime.Today;
            DpEstadisticaHasta.SelectedDate = DateTime.Today;
            CalcularEstadisticas();
        }

        private void BtnFiltroEsteMes_Click(object sender, RoutedEventArgs e)
        {
            DpEstadisticaDesde.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            DpEstadisticaHasta.SelectedDate = DateTime.Today;
            CalcularEstadisticas();
        }

        private void BtnFiltroMesAnterior_Click(object sender, RoutedEventArgs e)
        {
            var primerDiaMesActual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var primerDiaAnterior = primerDiaMesActual.AddMonths(-1);
            var ultimoDiaAnterior = primerDiaMesActual.AddDays(-1);

            DpEstadisticaDesde.SelectedDate = primerDiaAnterior;
            DpEstadisticaHasta.SelectedDate = ultimoDiaAnterior;
            CalcularEstadisticas();
        }

        private void BtnActualizarEstadisticas_Click(object sender, RoutedEventArgs e) => CalcularEstadisticas();

        private void CalcularEstadisticas()
        {
            try
            {
                var (desde, hasta) = ObtenerRangoEstadisticas();
                DateTime inicioHoy = DateTime.Today;
                DateTime finHoy = DateTime.Today.AddDays(1).AddTicks(-1);

                using var db = new ClubDbContext();

                decimal pagosHoy = db.Pagos.Where(p => p.FechaPago >= inicioHoy && p.FechaPago <= finHoy).Sum(p => (decimal?)p.Monto) ?? 0m;
                decimal pasesHoy = db.PasesDia.Where(p => p.FechaHora >= inicioHoy && p.FechaHora <= finHoy).Sum(p => (decimal?)p.Monto) ?? 0m;
                decimal recaudadoHoy = pagosHoy + pasesHoy;

                decimal pagosPeriodo = db.Pagos.Where(p => p.FechaPago >= desde && p.FechaPago <= hasta).Sum(p => (decimal?)p.Monto) ?? 0m;
                decimal pasesPeriodo = db.PasesDia.Where(p => p.FechaHora >= desde && p.FechaHora <= hasta).Sum(p => (decimal?)p.Monto) ?? 0m;
                decimal recaudadoPeriodo = pagosPeriodo + pasesPeriodo;

                var ingresosPeriodo = db.Ingresos.Where(i => i.FechaHora >= desde && i.FechaHora <= hasta).ToList();
                int ingresosOk = ingresosPeriodo.Count(i => i.Permitido);

                var sociosMap = db.Socios.ToDictionary(s => s.Id, s => s.Genero ?? "Otro");
                int masc = 0, fem = 0, otro = 0;

                foreach (var ing in ingresosPeriodo.Where(i => i.Permitido))
                {
                    if (ing.SocioId.HasValue && sociosMap.TryGetValue(ing.SocioId.Value, out string? gen) && gen != null)
                    {
                        if (gen.Equals("Masculino", StringComparison.OrdinalIgnoreCase)) masc++;
                        else if (gen.Equals("Femenino", StringComparison.OrdinalIgnoreCase)) fem++;
                        else otro++;
                    }
                }

                var pasesRango = db.PasesDia.Where(p => p.FechaHora >= desde && p.FechaHora <= hasta).ToList();
                foreach (var p in pasesRango)
                {
                    if (p.Genero.Equals("Masculino", StringComparison.OrdinalIgnoreCase)) masc++;
                    else if (p.Genero.Equals("Femenino", StringComparison.OrdinalIgnoreCase)) fem++;
                    else otro++;
                }

                int totalSocios = db.Socios.Count();
                int sociosActivos = db.Socios.Count(s => s.Activo);

                TxtStatRecaudadoHoy.Text = $"${recaudadoHoy:N0}";
                TxtStatRecaudadoPeriodo.Text = $"${recaudadoPeriodo:N0}";
                TxtStatIngresosOk.Text = ingresosOk.ToString();
                TxtStatSocios.Text = $"{sociosActivos} / {totalSocios}";
                TxtStatGenero.Text = $"Masculino: {masc} | Femenino: {fem} | Otro/No esp.: {otro}";
                TxtStatCobrosDetalle.Text = $"Cuotas: ${pagosPeriodo:N0} | Pases por Día: ${pasesPeriodo:N0}";
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error al calcular estadísticas: {ex.Message}", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void GuardarCsvParaExcel(string nombreSugerido, IEnumerable<string[]> filas, string[] encabezados)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Archivo CSV (Excel)|*.csv",
                FileName = $"{nombreSugerido}_{DateTime.Now:yyyy-MM-dd}.csv"
            };

            if (dlg.ShowDialog() != true) return;

            var sb = new StringBuilder();
            sb.AppendLine(string.Join(";", encabezados.Select(EscaparCsv)));
            foreach (var fila in filas)
            {
                sb.AppendLine(string.Join(";", fila.Select(EscaparCsv)));
            }

            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            System.Windows.MessageBox.Show("Archivo exportado correctamente para Excel.", "Exportación Lista");
        }

        private static string EscaparCsv(string? valor)
        {
            string v = valor ?? string.Empty;
            if (v.Contains(';') || v.Contains('"') || v.Contains('\n'))
                return $"\"{v.Replace("\"", "\"\"")}\"";
            return v;
        }

        private void BtnExportarIngresos_Click(object sender, RoutedEventArgs e)
        {
            var (desde, hasta) = ObtenerRangoEstadisticas();
            using var db = new ClubDbContext();
            var datos = db.Ingresos
                .Where(i => i.FechaHora >= desde && i.FechaHora <= hasta)
                .OrderByDescending(i => i.FechaHora)
                .ToList()
                .Select(i => new[]
                {
                    i.FechaHora.ToString("dd/MM/yyyy HH:mm:ss"),
                    i.NombrePersona,
                    i.TipoIngreso,
                    i.Permitido ? "Permitido" : "Denegado",
                    i.Motivo ?? ""
                });

            GuardarCsvParaExcel("Ingresos", datos, new[] { "FechaHora", "Persona", "Tipo", "Estado", "Motivo" });
        }

        private void BtnExportarPagos_Click(object sender, RoutedEventArgs e)
        {
            var (desde, hasta) = ObtenerRangoEstadisticas();
            using var db = new ClubDbContext();

            var filas = new List<string[]>();

            var pagos = db.Pagos.Include(p => p.Socio)
                .Where(p => p.FechaPago >= desde && p.FechaPago <= hasta)
                .ToList();

            foreach (var p in pagos)
            {
                filas.Add(new[]
                {
                    p.FechaPago.ToString("dd/MM/yyyy HH:mm"),
                    "Cuota Socio",
                    p.Socio?.NombreCompleto ?? "",
                    p.Socio?.Dni ?? "",
                    p.Monto.ToString("0.##", CultureInfo.InvariantCulture),
                    p.MetodoPago,
                    p.NuevoVencimiento.ToString("dd/MM/yyyy")
                });
            }

            var pases = db.PasesDia
                .Where(p => p.FechaHora >= desde && p.FechaHora <= hasta)
                .ToList();

            foreach (var pd in pases)
            {
                filas.Add(new[]
                {
                    pd.FechaHora.ToString("dd/MM/yyyy HH:mm"),
                    "Pase por Día",
                    pd.Visitante ?? "Visitante",
                    pd.Dni ?? "",
                    pd.Monto.ToString("0.##", CultureInfo.InvariantCulture),
                    pd.MetodoPago,
                    pd.FechaValidez.ToString("dd/MM/yyyy")
                });
            }

            GuardarCsvParaExcel("Cobros_y_Pases", filas.OrderByDescending(x => x[0]),
                new[] { "FechaHora", "Concepto", "Nombre", "DNI", "Monto", "MetodoPago", "Vigencia" });
        }

        private void BtnExportarSocios_Click(object sender, RoutedEventArgs e)
        {
            using var db = new ClubDbContext();
            var datos = db.Socios
                .OrderBy(s => s.Apellido)
                .ToList()
                .Select(s => new[]
                {
                    s.Id.ToString(),
                    s.Apellido,
                    s.Nombre,
                    s.Dni,
                    s.Genero,
                    s.Categoria,
                    s.Actividad,
                    s.Rol,
                    s.CodigoRfid ?? "",
                    s.Activo ? "Activo" : "Inactivo",
                    s.FechaVencimientoCuota?.ToString("dd/MM/yyyy") ?? "Sin cuota"
                });

            GuardarCsvParaExcel("Socios", datos,
                new[] { "Id", "Apellido", "Nombre", "DNI", "Genero", "Categoria", "Actividad", "Rol", "RFID", "Estado", "Vencimiento" });
        }

        // --- RESPALDO ZIP (BD + FOTOS) ---

        private void BtnElegirCarpetaRespaldo_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Seleccioná cualquier archivo dentro de la carpeta destino (o escribí la ruta)",
                CheckFileExists = false,
                FileName = "seleccionar_carpeta"
            };

            if (dlg.ShowDialog() == true)
            {
                string? dir = Path.GetDirectoryName(dlg.FileName);
                if (!string.IsNullOrWhiteSpace(dir))
                    TxtCarpetaRespaldo.Text = dir;
            }
        }

        private void BtnGenerarBackupZip_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string rutaZip = _backupService.CrearRespaldoZip(TxtCarpetaRespaldo.Text);
                System.Windows.MessageBox.Show($"Respaldo creado correctamente:\n{rutaZip}", "Respaldo .ZIP", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"No se pudo generar el respaldo: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // --- CONFIGURACIÓN Y GOOGLE SHEETS ---

        private void BtnBuscarJsonGoogle_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Archivo JSON Google|*.json" };
            if (dlg.ShowDialog() == true)
                TxtRutaCredenciales.Text = dlg.FileName;
        }

        private void BtnGuardarConfig_Click(object sender, RoutedEventArgs e)
        {
            using var db = new ClubDbContext();
            var config = db.Configuracion.Find(1)!;
            config.NombreClub = TxtNombreClub.Text.Trim();
            config.DiasAvisoVencimiento = int.TryParse(TxtDiasAviso.Text, out int dias) ? dias : 5;
            config.SegundosAperturaRele = int.TryParse(TxtSegundosRele.Text, out int seg) ? seg : 3;
            config.GoogleSheetId = SheetsSyncService.ExtraerSpreadsheetId(TxtGoogleSheetUrl.Text);
            config.RutaCredencialesGoogle = TxtRutaCredenciales.Text.Trim();
            config.SincronizacionAutomaticaActiva = ChkSyncAuto.IsChecked ?? false;

            if (!string.IsNullOrEmpty(_rutaLogoClubSeleccionado))
                config.RutaLogoClub = _rutaLogoClubSeleccionado;

            db.SaveChanges();

            AplicarLogoEnAdmin(config.RutaLogoClub, config.NombreClub);
            App.PantallaSocio?.CargarIdentidadClub();
            App.PantallaSocioDuplicada?.CargarIdentidadClub();

            System.Windows.MessageBox.Show("Configuración guardada.", "Listo");
        }

        private async void BtnVincularSheets_Click(object sender, RoutedEventArgs e)
        {
            BtnGuardarConfig_Click(sender, e);
            var res = await _sheetsService.InicializarEstructuraAsync(TxtGoogleSheetUrl.Text, TxtRutaCredenciales.Text);
            System.Windows.MessageBox.Show(res.mensaje, res.exito ? "Google Sheets Vinculado" : "Error");
        }

        private void AplicarLogoEnAdmin(string? rutaLogo, string nombreClub)
        {
            TxtHeaderNombreClub.Text = nombreClub.ToUpper();
            if (!string.IsNullOrEmpty(rutaLogo) && File.Exists(rutaLogo))
            {
                var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(rutaLogo, UriKind.Absolute);
                bitmap.EndInit();
                ImgLogoAdmin.Source = bitmap;
                TxtAdminPlaceholderLogo.Visibility = Visibility.Collapsed;
            }
            else
            {
                ImgLogoAdmin.Source = null;
                TxtAdminPlaceholderLogo.Visibility = Visibility.Visible;
            }
        }

        private void BtnSeleccionarLogoClub_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.jpg;*.jpeg;*.png" };
            if (dlg.ShowDialog() == true)
            {
                string carpeta = BackupService.CarpetaLocalApp;
                Directory.CreateDirectory(carpeta);

                string destino = Path.Combine(carpeta, $"logo_club{Path.GetExtension(dlg.FileName)}");
                File.Copy(dlg.FileName, destino, true);

                _rutaLogoClubSeleccionado = destino;
                TxtRutaLogoClub.Text = Path.GetFileName(dlg.FileName);
            }
        }
    }
}