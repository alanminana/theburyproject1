using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.Models.Enums
{
    public enum EstadoVenta
    {
        // «Presupuesto» y «Cotización» nombran, para el usuario, la cotización guardada y su documento: una venta empezada es «Por confirmar».
        [Display(Name = "Por confirmar")]
        Cotizacion = 0,             // Venta cargada, sin compromiso
        [Display(Name = "Por confirmar (crédito con plan)")]
        Presupuesto = 1,            // Crédito personal con el plan ya configurado
        Confirmada = 2,             // Venta confirmada
        Facturada = 3,              // Facturada
        Entregada = 4,              // Entregada
        Cancelada = 5,              // Cancelada
        [Display(Name = "Faltan requisitos")]
        PendienteRequisitos = 6,    // Esperando documentación, autorización u otros requisitos
        [Display(Name = "Falta el plan de crédito")]
        PendienteFinanciacion = 7   // Crédito personal: esperando configuración del financiamiento
    }
}