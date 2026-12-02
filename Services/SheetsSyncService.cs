using ClubControlAcceso.Data;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ClubControlAcceso.Services
{
    public class SheetsSyncService
    {
        // Extrae el ID limpio aunque el administrador pegue la URL completa del navegador
        public static string ExtraerSpreadsheetId(string urlOId)
        {
            if (string.IsNullOrWhiteSpace(urlOId)) return string.Empty;
            var match = Regex.Match(urlOId, @"/spreadsheets/d/([a-zA-Z0-9-_]+)");
            return match.Success ? match.Groups[1].Value : urlOId.Trim();
        }

        private SheetsService? CrearCliente(string rutaJsonCredenciales)
        {
            if (string.IsNullOrWhiteSpace(rutaJsonCredenciales) || !File.Exists(rutaJsonCredenciales))
                return null;

            var credential = CredentialFactory.FromFile<ServiceAccountCredential>(rutaJsonCredenciales)
                .ToGoogleCredential()
                .CreateScoped(SheetsService.Scope.Spreadsheets);

            return new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = "ClubControlAcceso"
            });
        }

        // Botón inicial: crea las hojas "Socios", "Pagos", "Ingresos" con sus columnas
        public async Task<(bool exito, string mensaje)> InicializarEstructuraAsync(string urlOId, string rutaCredenciales)
        {
            try
            {
                string sheetId = ExtraerSpreadsheetId(urlOId);
                var service = CrearCliente(rutaCredenciales);
                if (service == null)
                    return (false, "No se encontró el archivo JSON de credenciales de Google.");

                var spreadsheet = await service.Spreadsheets.Get(sheetId).ExecuteAsync();
                var hojasExistentes = spreadsheet.Sheets.Select(s => s.Properties.Title).ToHashSet();

                string[] hojasRequeridas = { "Socios", "Pagos", "Ingresos" };
                var requests = new List<Request>();

                foreach (var nombreHoja in hojasRequeridas)
                {
                    if (!hojasExistentes.Contains(nombreHoja))
                    {
                        requests.Add(new Request
                        {
                            AddSheet = new AddSheetRequest
                            {
                                Properties = new SheetProperties { Title = nombreHoja }
                            }
                        });
                    }
                }

                if (requests.Any())
                {
                    await service.Spreadsheets.BatchUpdate(
                        new BatchUpdateSpreadsheetRequest { Requests = requests }, sheetId).ExecuteAsync();
                }

                // Escribir encabezados en la Fila 1 de cada hoja
                await EscribirFilaAsync(service, sheetId, "Socios!A1:N1", new List<object>
                {
                    "ID", "Nombre", "Apellido", "DNI", "Email", "Teléfono", "Género",
                    "Categoría", "Actividad", "Rol", "Código RFID", "Activo", "Vencimiento Cuota", "Tutor ID"
                });

                await EscribirFilaAsync(service, sheetId, "Pagos!A1:G1", new List<object>
                {
                    "ID Pago", "Socio", "DNI", "Fecha Pago", "Nuevo Vencimiento", "Monto", "Método"
                });

                await EscribirFilaAsync(service, sheetId, "Ingresos!A1:F1", new List<object>
                {
                    "ID", "Fecha y Hora", "Persona", "Tipo Ingreso", "Permitido", "Motivo"
                });

                // Subir todos los datos actuales de SQLite
                await SincronizarTodoAsync(sheetId, rutaCredenciales);

                return (true, "Planilla vinculada y estructura creada correctamente.");
            }
            catch (Exception ex)
            {
                return (false, $"Error al conectar con Google Sheets: {ex.Message}");
            }
        }

        // Sincronización silenciosa en segundo plano
        public async Task SincronizarTodoAsync(string? sheetIdOpcional = null, string? rutaCredOpcional = null)
        {
            try
            {
                using var db = new ClubDbContext();
                var config = db.Configuracion.Find(1);
                if (config == null) return;

                string sheetId = ExtraerSpreadsheetId(sheetIdOpcional ?? config.GoogleSheetId ?? "");
                string rutaCred = rutaCredOpcional ?? config.RutaCredencialesGoogle ?? "";

                if (string.IsNullOrEmpty(sheetId) || string.IsNullOrEmpty(rutaCred)) return;
                if (sheetIdOpcional == null && !config.SincronizacionAutomaticaActiva) return;

                var service = CrearCliente(rutaCred);
                if (service == null) return;

                // 1. Reemplazar hoja Socios completa (mantiene el estado actual exacto)
                var socios = db.Socios.OrderBy(s => s.Id).ToList();
                var filasSocios = new List<IList<object>>
                {
                    new List<object> { "ID", "Nombre", "Apellido", "DNI", "Email", "Teléfono", "Género", "Categoría", "Actividad", "Rol", "Código RFID", "Activo", "Vencimiento Cuota", "Tutor ID" }
                };

                foreach (var s in socios)
                {
                    filasSocios.Add(new List<object>
                    {
                        s.Id, s.Nombre, s.Apellido, s.Dni, s.Email ?? "", s.Telefono ?? "",
                        s.Genero, s.Categoria, s.Actividad, s.Rol, s.CodigoRfid ?? "",
                        s.Activo ? "Sí" : "No", s.FechaVencimientoCuota?.ToString("yyyy-MM-dd") ?? "Sin cuota",
                        s.TutorId?.ToString() ?? "Titular"
                    });
                }

                await service.Spreadsheets.Values.Clear(new ClearValuesRequest(), sheetId, "Socios!A:N").ExecuteAsync();
                var updateSocios = service.Spreadsheets.Values.Update(new ValueRange { Values = filasSocios }, sheetId, "Socios!A1");
                updateSocios.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
                await updateSocios.ExecuteAsync();

                // 2. Agregar pagos pendientes de sincronizar
                var pagosPendientes = db.Pagos.Include(p => p.Socio).Where(p => !p.SincronizadoSheets).ToList();
                if (pagosPendientes.Any())
                {
                    var filasPagos = pagosPendientes.Select(p => (IList<object>)new List<object>
                    {
                        p.Id, p.Socio.NombreCompleto, p.Socio.Dni,
                        p.FechaPago.ToString("dd/MM/yyyy HH:mm"),
                        p.NuevoVencimiento.ToString("dd/MM/yyyy"),
                        p.Monto, p.MetodoPago
                    }).ToList();

                    var appendPagos = service.Spreadsheets.Values.Append(new ValueRange { Values = filasPagos }, sheetId, "Pagos!A2");
                    appendPagos.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
                    await appendPagos.ExecuteAsync();

                    foreach (var p in pagosPendientes) p.SincronizadoSheets = true;
                    await db.SaveChangesAsync();
                }

                // 3. Agregar ingresos pendientes de sincronizar
                var ingresosPendientes = db.Ingresos.Where(i => !i.SincronizadoSheets).ToList();
                if (ingresosPendientes.Any())
                {
                    var filasIngresos = ingresosPendientes.Select(i => (IList<object>)new List<object>
                    {
                        i.Id, i.FechaHora.ToString("dd/MM/yyyy HH:mm:ss"),
                        i.NombrePersona, i.TipoIngreso,
                        i.Permitido ? "PERMITIDO" : "DENEGADO", i.Motivo
                    }).ToList();

                    var appendIngresos = service.Spreadsheets.Values.Append(new ValueRange { Values = filasIngresos }, sheetId, "Ingresos!A2");
                    appendIngresos.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
                    await appendIngresos.ExecuteAsync();

                    foreach (var i in ingresosPendientes) i.SincronizadoSheets = true;
                    await db.SaveChangesAsync();
                }
            }
            catch
            {
                // Si no hay internet, falla en silencio y reintenta en el próximo evento
            }
        }

        private async Task EscribirFilaAsync(SheetsService service, string sheetId, string rango, IList<object> valores)
        {
            var body = new ValueRange { Values = new List<IList<object>> { valores } };
            var req = service.Spreadsheets.Values.Update(body, sheetId, rango);
            req.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            await req.ExecuteAsync();
        }
    }
}