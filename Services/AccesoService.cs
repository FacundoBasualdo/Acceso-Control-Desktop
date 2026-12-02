using ClubControlAcceso.Data;
using ClubControlAcceso.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ClubControlAcceso.Services
{
    public class ResultadoAcceso
    {
        public bool AccesoPermitido { get; set; }
        public string MensajePrincipal { get; set; } = string.Empty;
        public Socio? Titular { get; set; }
        public List<Socio> IntegrantesGrupo { get; set; } = new();
    }

    public class AccesoService
    {
        public ResultadoAcceso ValidarIngreso(string codigoODni, bool esIngresoPorDni = false)
        {
            using var db = new ClubDbContext();

            Socio? socioEncontrado = esIngresoPorDni
                ? db.Socios.Include(s => s.Vinculados).Include(s => s.Tutor).ThenInclude(t => t!.Vinculados)
                    .FirstOrDefault(s => s.Dni == codigoODni.Trim())
                : db.Socios.Include(s => s.Vinculados).Include(s => s.Tutor).ThenInclude(t => t!.Vinculados)
                    .FirstOrDefault(s => s.CodigoRfid == codigoODni.Trim());

            if (socioEncontrado == null)
            {
                RegistrarEnHistorial(db, null, codigoODni, esIngresoPorDni ? "DNI Manual" : "RFID", false, "Credencial o DNI no registrado");
                return new ResultadoAcceso
                {
                    AccesoPermitido = false,
                    MensajePrincipal = "CREDENCIAL NO REGISTRADA"
                };
            }

            Socio titular = socioEncontrado.Tutor ?? socioEncontrado;

            var grupo = new List<Socio> { titular };
            if (titular.Vinculados != null && titular.Vinculados.Any())
            {
                grupo.AddRange(titular.Vinculados.Where(v => v.Activo));
            }

            var vencidos = grupo.Where(m => !m.TieneCuotaAlDia).ToList();
            bool todoAlDia = vencidos.Count == 0 && titular.Activo;

            string tipo = grupo.Count > 1
                ? (esIngresoPorDni ? "Grupo Familiar (DNI)" : "Grupo Familiar (RFID)")
                : (esIngresoPorDni ? "DNI Manual" : "RFID");

            string motivo = todoAlDia
                ? (grupo.Count > 1 ? $"Ingreso grupal ({grupo.Count} personas)" : "Cuota al día")
                : $"Cuota vencida: {string.Join(", ", vencidos.Select(v => v.Nombre))}";

            foreach (var miembro in grupo)
            {
                RegistrarEnHistorial(db, miembro.Id, miembro.NombreCompleto, tipo, todoAlDia, motivo);
            }

            return new ResultadoAcceso
            {
                AccesoPermitido = todoAlDia,
                Titular = titular,
                IntegrantesGrupo = grupo,
                MensajePrincipal = todoAlDia
                    ? (grupo.Count > 1 ? $"BIENVENIDOS ({grupo.Count} INTEGRANTES)" : $"BIENVENIDO, {titular.Nombre.ToUpper()}")
                    : $"ACCESO DENEGADO — CUOTA VENCIDA ({vencidos.First().Nombre.ToUpper()})"
            };
        }

        public void RegistrarAperturaManual(string motivo = "Apertura manual por operador")
        {
            using var db = new ClubDbContext();
            RegistrarEnHistorial(db, null, "Invitado / Manual", "Apertura Manual", true, motivo);
        }

        private void RegistrarEnHistorial(ClubDbContext db, int? socioId, string nombre, string tipo, bool permitido, string motivo)
        {
            db.Ingresos.Add(new RegistroIngreso
            {
                SocioId = socioId,
                NombrePersona = nombre,
                FechaHora = DateTime.Now,
                TipoIngreso = tipo,
                Permitido = permitido,
                Motivo = motivo
            });
            db.SaveChanges();
        }
    }
}