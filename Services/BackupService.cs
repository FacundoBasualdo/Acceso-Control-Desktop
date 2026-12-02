using System;
using System.IO;
using System.IO.Compression;

namespace ClubControlAcceso.Services
{
    public class BackupService
    {
        public static string CarpetaLocalApp => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClubControlAcceso");

        public string CrearRespaldoZip(string? carpetaDestino = null)
        {
            string destinoFinal = string.IsNullOrWhiteSpace(carpetaDestino)
                ? Path.Combine(CarpetaLocalApp, "Respaldos")
                : carpetaDestino.Trim();

            Directory.CreateDirectory(destinoFinal);

            string tempDir = Path.Combine(Path.GetTempPath(), "ClubBackup_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                string rutaDb = Path.Combine(CarpetaLocalApp, "club.db");
                if (File.Exists(rutaDb))
                {
                    File.Copy(rutaDb, Path.Combine(tempDir, "club.db"), overwrite: true);
                }

                string carpetaFotos = Path.Combine(CarpetaLocalApp, "Fotos");
                if (Directory.Exists(carpetaFotos))
                {
                    CopiarDirectorioRecursivo(carpetaFotos, Path.Combine(tempDir, "Fotos"));
                }

                string nombreArchivo = $"Respaldo_Club_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.zip";
                string rutaZip = Path.Combine(destinoFinal, nombreArchivo);

                ZipFile.CreateFromDirectory(tempDir, rutaZip, CompressionLevel.Optimal, includeBaseDirectory: false);
                return rutaZip;
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
        }

        private static void CopiarDirectorioRecursivo(string origen, string destino)
        {
            Directory.CreateDirectory(destino);
            foreach (string archivo in Directory.GetFiles(origen))
            {
                File.Copy(archivo, Path.Combine(destino, Path.GetFileName(archivo)), overwrite: true);
            }
            foreach (string sub in Directory.GetDirectories(origen))
            {
                CopiarDirectorioRecursivo(sub, Path.Combine(destino, Path.GetFileName(sub)));
            }
        }
    }
}