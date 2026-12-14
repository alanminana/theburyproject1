using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.Models.Enums
{
    public enum EstadoVenta
    {
        [Display(Name = "Cotización")]
        Cotizacion = 0,             // Cotización sin compromiso
        Presupuesto = 1,            // Presupuesto formal
        Confirmada = 2,             // Venta confirmada
        Facturada = 3,              // Facturada
        Entregada = 4,              // Entregada
        Cancelada = 5,              // Cancelada
        [Display(Name = "Pendiente de requisitos")]
        PendienteRequisitos = 6,    // Esperando documentación, autorización u otros requisitos
        [Display(Name = "Pendiente de financiación")]
        PendienteFinanciacion = 7   // Crédito personal: esperando configuración del financiamiento
    }
}