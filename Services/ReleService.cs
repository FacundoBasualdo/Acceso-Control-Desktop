using System;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Threading.Tasks;

namespace ClubControlAcceso.Services
{
    public class ReleService
    {
        public string EstadoHardware { get; private set; } = "No detectado (Modo Simulación)";

        private string? DetectarPuertoRele()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_PnPEntity WHERE Caption LIKE '%(COM%'");

                foreach (var obj in searcher.Get())
                {
                    string nombre = obj["Caption"]?.ToString() ?? "";
                    string deviceId = obj["DeviceID"]?.ToString() ?? "";

                    // Detecta chip CH340 / CH341 estándar de módulos relé USB
                    if (deviceId.Contains("VID_1A86") || nombre.Contains("CH340"))
                    {
                        int inicio = nombre.LastIndexOf("(COM") + 1;
                        int fin = nombre.LastIndexOf(")");
                        if (inicio > 0 && fin > inicio)
                        {
                            string com = nombre.Substring(inicio, fin - inicio);
                            EstadoHardware = $"Conectado en {com}";
                            return com;
                        }
                    }
                }
            }
            catch { }

            EstadoHardware = "Relé USB no conectado (Modo Simulación)";
            return null;
        }

        public async Task AbrirPuertaAsync(int segundos = 3)
        {
            string? puertoCom = DetectarPuertoRele();
            if (string.IsNullOrEmpty(puertoCom))
            {
                // En desarrollo sin hardware físico, simplemente no tira error
                await Task.Delay(200);
                return;
            }

            try
            {
                using var puerto = new SerialPort(puertoCom, 9600, Parity.None, 8, StopBits.One);
                puerto.Open();

                // Trama estándar hexadecimal para activar Relé 1 (CH340): A0 01 01 A2
                byte[] abrir = { 0xA0, 0x01, 0x01, 0xA2 };
                puerto.Write(abrir, 0, abrir.Length);

                await Task.Delay(segundos * 1000);

                // Trama para desactivar Relé 1: A0 01 00 A1
                byte[] cerrar = { 0xA0, 0x01, 0x00, 0xA1 };
                puerto.Write(cerrar, 0, cerrar.Length);

                puerto.Close();
            }
            catch (Exception ex)
            {
                EstadoHardware = $"Error en {puertoCom}: {ex.Message}";
            }
        }
    }
}