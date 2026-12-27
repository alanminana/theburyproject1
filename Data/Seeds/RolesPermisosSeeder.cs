// Data/Seeds/RolesPermisosSeeder.cs
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data.Seeds;

/// <summary>
/// Seeder para roles, módulos, acciones y permisos iniciales del sistema.
/// Soporta soft-delete (revive) usando IgnoreQueryFilters y canoniza claves/claimValue.
/// </summary>
public static class RolesPermisosSeeder
{
    public static async Task SeedAsync(AppDbContext context, RoleManager<IdentityRole> roleManager)
    {
        await SeedRolesAsync(roleManager);
        await SeedModulosYAccionesAsync(context);
        await SeedPermisosAsync(context);
    }

    private static string Canon(string value)
        => (value ?? string.Empty).Trim().ToLowerInvariant();

    private static string ClaimValue(string moduloClave, string accionClave)
        => $"{Canon(moduloClave)}.{Canon(accionClave)}";

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        var roles = Models.Constants.Roles.GetAllRoles();

        foreach (var roleName in roles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new IdentityRole(roleName));
        }
    }

    private static async Task SeedModulosYAccionesAsync(AppDbContext context)
    {
        var modulosData = new List<(string Nombre, string Clave, string Categoria, string Icono, int Orden, List<(string Nombre, string Clave, int Orden)> Acciones)>
        {
            // CATÁLOGO
            ("Productos", "productos", "Catálogo", "bi-box-seam", 1, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4),
                ("Exportar", "export", 5),
                // Costo de envío del producto: valor fijo, solo editable por quien tenga este
                // permiso (Admin/SuperAdmin lo reciben por AsignarTodosLosPermisosAsync; el resto
                // de los roles lo ve en solo lectura salvo que se les asigne en Seguridad).
                ("Editar costo de envío", "editshippingcost", 6),
                // Planillas (D6, 2026-12-24; Q-43, 2026-12-26): «Subir planilla», que crea y cambia. Solo SuperAdmin y Administrador
                // por defecto; se asigna desde Seguridad > Roles. Además hace falta «Crear» o el permiso de edición del maestro. Solo
                // cambió el nombre visible (la clave sigue «importar»): al arrancar, el seeder lo actualiza en las bases existentes.
                ("Planillas: subir planillas (crear o cambiar datos)", "importar", 7)
            }),
            ("Categorías", "categorias", "Catálogo", "bi-tags", 2, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4)
            }),
            ("Marcas", "marcas", "Catálogo", "bi-award", 3, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4)
            }),
            ("Precios", "precios", "Catálogo", "bi-currency-dollar", 4, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Simular Cambio", "simulate", 2),
                ("Aprobar Cambio", "approve", 3),
                ("Aplicar Cambio", "apply", 4),
                ("Revertir Cambio", "revert", 5),
                ("Crear Lista", "create", 6),
                ("Editar Lista", "update", 7),
                ("Eliminar Lista", "delete", 8),
                ("Ver Historial", "history", 9),
                // T5 (planillas de precios, D6): cambiar costos y precios de productos, o los precios de una lista, con una planilla.
                // Solo SuperAdmin y Administrador por defecto (N-34: Gerente no lo recibe por el bloque del módulo).
                ("Planillas: cambiar precios por planilla", "importar", 10)
            }),

            // CLIENTES
            ("Clientes", "clientes", "Clientes", "bi-people", 10, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4),
                ("Ver Documentos", "viewdocs", 5),
                ("Subir Documentos", "uploaddocs", 6),
                ("Exportar", "export", 7),
                ("Administrar límites de crédito por puntaje", "managecreditlimits", 8),
                ("Configurar crédito del cliente", "configurecredit", 9),
                ("Consultar BCRA", "consultbcra", 10),
                // DEF-01: verificar, rechazar y eliminar documentos del cliente dejan de colgar de «Editar»; cada uno tiene su permiso.
                ("Verificar documentos", "verifydocs", 11),
                ("Rechazar documentos", "rejectdocs", 12),
                ("Eliminar documentos", "deletedocs", 13),
                ("Planillas: subir planillas (crear o cambiar datos)", "importar", 14)
            }),
            ("Evaluación Crédito", "evaluacioncredito", "Clientes", "bi-clipboard-check", 11, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Evaluar", "evaluate", 2),
                ("Aprobar", "approve", 3),
                ("Rechazar", "reject", 4)
            }),

            // VENTAS
            ("Ventas", "ventas", "Ventas", "bi-cart", 20, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4),
                ("Autorizar", "authorize", 5),
                ("Rechazar", "reject", 6),
                ("Facturar", "invoice", 7),
                ("Cancelar", "cancel", 8),
                ("Exportar", "export", 9),
                ("Solicitar Excepción", "requestexception", 10),
                // Descuentos comerciales manuales (línea/general): permiso independiente. Ni
                // ventas.create/update/invoice ni el grant en bloque del módulo para Gerente lo
                // otorgan (ver exclusión en SeedPermisosAsync).
                ("Aplicar descuentos", "discount", 11),
                // Fase 4.9 (circuito de permisos): editar solo los borradores propios o asignados (Venta.VendedorUserId = usuario), validado en el
                // servidor. ventas.update sigue editando cualquier venta editable.
                ("Editar borradores propios", "editdraft", 12),
                // Fase 4.9: confirmar y cobrar una venta preparada desde la pantalla de confirmación de solo lectura, con turno propio, sin crear ni
                // editar ventas (facturar sigue exigiendo ventas.invoice). ventas.create conserva la facultad de confirmar.
                ("Confirmar y cobrar", "confirm", 13),
                // Tanda de permisos de dólares (2026-12-19): elegir la moneda comercial en dólares en una venta o un presupuesto (pacto USD). Solo
                // SuperAdmin por defecto (ni Administrador ni Gerente lo reciben en bloque). Confirmar una venta ya pactada no lo exige (sigue
                // ventas.confirm, circuito Vendedor → Cajero → Gerente). El criterio fiscal VP-05 sigue cerrando fuera del laboratorio.
                ("Pactar en dólares", "pactardolares", 14)
            }),
            ("Cotizaciones", "cotizaciones", "Ventas", "bi-file-text", 21, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Convertir a Venta", "convert", 4),
                ("Anular", "cancel", 5)
            }),
            ("Créditos", "creditos", "Créditos", "bi-credit-card-2-front", 22, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Simular", "simulate", 3),
                ("Aprobar", "approve", 4),
                ("Ver Cuotas", "viewinstallments", 5),
                ("Reprogramar", "reschedule", 6),
                ("Eliminar", "delete", 7),
                // Configurar el plan de un crédito (monto, cuotas, estado de crédito y venta):
                // mutación distinta de "view". Admin/SuperAdmin/Gerente lo reciben por grant de
                // módulo; Vendedor por grant específico (arma el crédito en el wizard de Venta).
                // Cajero y Contador quedan solo lectura.
                ("Configurar", "configure", 8),
                // Fase 4.5 (C-15): otorgar un crédito NUEVO en dólares. Desactivado por defecto: solo SuperAdmin lo tiene de entrada (ni Administrador ni
                // Gerente lo reciben por los grants en bloque); se asigna o revoca a mano desde Seguridad > Roles. Cobrar un crédito en dólares ya
                // otorgado NO depende de este permiso (usa cobranzas.payinstallment).
                ("Otorgar en dólares", "otorgardolarizado", 9)
            }),
            ("Cobranzas", "cobranzas", "Ventas", "bi-cash-stack", 23, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Pagar Cuota", "payinstallment", 2),
                ("Ver Moras", "viewarrears", 3),
                ("Aplicar Punitorio", "applyfine", 4),
                ("Ver Alertas", "viewalerts", 5),
                ("Anular Punitorio", "revertfine", 6)
            }),
            // Dashboard/gestión de mora (MoraController): módulo agregado para que los
            // permisos "mora.view/manage/config" que el controller ya exige por método
            // sean administrables desde /Seguridad (antes no existía y quedaban inalcanzables
            // salvo para SuperAdmin). Gerente: ver y gestionar; Cajero y Contador: solo ver; la
            // configuración queda para Administrador/SuperAdmin.
            ("Mora", "mora", "Ventas", "bi-alarm", 24, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Gestionar", "manage", 2),
                ("Configurar", "config", 3)
            }),

            // COMPRAS
            ("Proveedores", "proveedores", "Compras", "bi-building", 30, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4),
                ("Exportar", "export", 5),
                ("Planillas: subir planillas (crear o cambiar datos)", "importar", 6)
            }),
            ("Órdenes de Compra", "ordenescompra", "Compras", "bi-clipboard-data", 31, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Recepcionar", "receive", 4),
                ("Cancelar", "cancel", 5)
            }),
            ("Cheques", "cheques", "Compras", "bi-file-earmark-text", 32, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Depositar", "deposit", 4),
                ("Anular", "cancel", 5),
                ("Eliminar", "delete", 6)
            }),

            // D-03: libro administrativo de cuentas por pagar (sin Caja, stock, costo ni IVA calculado).
            // Admin lo recibe por el grant "todo salvo la lista"; Contador solo ve; Gerente no lo recibe implícitamente.
            ("Cuentas por Pagar", "cuentasporpagar", "Compras", "bi-cash-stack", 33, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Registrar comprobantes", "createinvoice", 2),
                ("Registrar pagos", "pay", 3),
                ("Anular", "cancel", 4)
            }),

            // D-03 Tesorería administrativa (separada de la Caja de ventas): ver el resumen de egresos por origen de fondos y configurar el
            // catálogo de orígenes. Registrar pagos y anticipos sigue siendo cuentasporpagar.pay. Admin lo recibe por el grant "todo salvo la
            // lista"; Contador solo ve; Gerente no lo recibe implícitamente.
            ("Tesorería", "tesoreria", "Compras", "bi-bank", 34, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Configurar orígenes de fondos", "configure", 2)
            }),

            // R-03: valoración gerencial del stock (solo lectura). Permiso propio: Administrador lo recibe por el grant "todo salvo
            // la lista", Contador solo ve y Gerente/Repositor/resto no lo reciben implícitamente (no está en el módulo "stock").
            ("Valoración de stock", "valoracionstock", "Stock", "bi-currency-dollar", 42, new List<(string, string, int)>
            {
                ("Ver", "view", 1)
            }),

            // STOCK
            ("Stock", "stock", "Stock", "bi-boxes", 40, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Ver Kardex", "viewkardex", 2),
                ("Ajustar", "adjust", 3),
                ("Transferir", "transfer", 4),
                ("Ver Alertas", "viewalerts", 5)
            }),
            ("Movimientos", "movimientos", "Stock", "bi-arrow-left-right", 41, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Registrar", "create", 2)
            }),

            // DEVOLUCIONES
            ("Devoluciones", "devoluciones", "Devoluciones", "bi-arrow-return-left", 50, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Aprobar", "approve", 3),
                ("Rechazar", "reject", 4),
                ("Completar", "complete", 5)
            }),
            ("Garantías", "garantias", "Devoluciones", "bi-shield-check", 51, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Actualizar", "update", 3)
            }),
            ("RMAs", "rmas", "Devoluciones", "bi-truck", 52, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Actualizar Estado", "updatestatus", 3)
            }),
            ("Notas de Crédito", "notascredito", "Devoluciones", "bi-file-earmark-check", 53, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Aplicar", "apply", 2),
                ("Cancelar", "cancel", 3),
                // P-02 / P3: vincular la nota de crédito interna con la NC FISCAL emitida por el sistema externo. Permiso propio, distinto de
                // devoluciones.approve. Asignación inicial mínima: SuperAdmin y Administrador (grant «todo salvo la lista»); Gerente, Contador,
                // Técnico y el resto NO lo reciben implícitamente (se asigna a mano desde Seguridad > Roles).
                ("Vincular NC fiscal externa", "linkfiscal", 4)
            }),

            // CAJA
            ("Caja", "caja", "Caja", "bi-cash-coin", 60, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Abrir", "open", 2),
                ("Cerrar", "close", 3),
                ("Movimientos", "movements", 4),
                ("Ver Historial", "history", 5),
                ("Crear", "create", 6),
                ("Editar", "update", 7),
                ("Eliminar", "delete", 8),
                // Tanda de permisos de dólares (2026-12-19): operar DÓLARES BILLETE (fondo inicial, recibir, cobro USD/mixto, movimientos, traslados,
                // declarar un cobro). Solo SuperAdmin por defecto. El arqueo en dólares del cierre (caja.close), descartar un cobro declarado
                // (caja.movements) y el reembolso de una devolución (devoluciones.complete) NO lo exigen: nunca bloquea cerrar ni devolver.
                ("Operar dólares billete", "dolares", 9)
            }),

            // AUTORIZACIONES
            ("Autorizaciones", AutorizacionesConstants.Modulo, "Autorizaciones", "bi-check2-circle", 70, new List<(string, string, int)>
            {
                ("Ver", AutorizacionesConstants.Acciones.Ver, 1),
                ("Aprobar", AutorizacionesConstants.Acciones.Aprobar, 2),
                ("Rechazar", AutorizacionesConstants.Acciones.Rechazar, 3),
                ("Gestionar Umbrales", AutorizacionesConstants.Acciones.GestionarUmbrales, 4)
            }),

            // REPORTES
            ("Reportes", "reportes", "Reportes", "bi-graph-up", 80, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Ventas", "sales", 2),
                ("Márgenes", "margins", 3),
                ("Morosidad", "arrears", 4),
                ("Stock", "stock", 5),
                ("Exportar", "export", 6),
                // Comisiones: cualquier usuario ve las suyas; las de otros vendedores (Venta/Details y
                // reporte de comisiones) solo con este permiso.
                ("Ver comisiones de todos", "viewallcommissions", 7)
            }),
            ("Dashboard", "dashboard", "Reportes", "bi-speedometer2", 81, new List<(string, string, int)>
            {
                ("Ver", "view", 1)
            }),
            ("Notificaciones", "notificaciones", "Sistema", "bi-bell", 82, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Marcar Leidas", "update", 2),
                ("Eliminar", "delete", 3)
            }),

            // CONFIGURACIÓN
            ("Acciones", "acciones", "Configuración", "bi-list-check", 90, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4)
            }),
            ("Módulos", "modulos", "Configuración", "bi-diagram-3", 91, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4)
            }),
            // DOCUMENTOS (motor documental: contratos, pagarés, recibos, presupuestos, ...)
            ("Documentos", "documentos", "Documentos", "bi-file-earmark-text", 23, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Generar", "generate", 2),
                ("Reimprimir", "reprint", 3),
                ("Firmar", "sign", 4),
                ("Cancelar", "cancel", 5),
                ("Administrar plantillas", "managetemplates", 6),
                ("Administrar reglas", "managerules", 7),
                ("Administrar tipos", "managetypes", 8),
                // DEF-01: regenerar un documento ya firmado (lo reemplaza) exige este permiso además de «Generar».
                ("Regenerar firmados", "regeneratesigned", 9)
            }),
            ("Configuración", "configuracion", "Configuración", "bi-gear", 92, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Editar", "update", 2),
                ("Ver Punitorios", "viewpunitorio", 3),
                ("Gestionar Punitorios", "managepunitorio", 4),
                ("Vigencia Retroactiva de Punitorios", "retroactivepunitorio", 5),
                // PUN-ML10-G: recálculo masivo de scoring de TODOS los clientes — operación de
                // mantenimiento de máximo privilegio (mismo trato que managepunitorio/
                // retroactivepunitorio: excluida del grant en bloque de Admin más abajo).
                ("Recalcular Scoring Global", "recalcularscoringglobal", 6)
            }),
            // Calidad de datos: consultar qué maestros tienen datos por completar, exportarlos, corregirlos por archivo y pedir la
            // revisión integral. La corrección por archivo exige además el permiso de edición de cada maestro.
            ("Calidad de datos", "calidaddatos", "Configuración", "bi-clipboard-check", 95, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Exportar", "export", 2),
                ("Corregir por archivo", "correct", 3),
                ("Revisar todo", "revalidate", 4)
            }),
            ("Moneda y cotizaciones", "moneda", "Configuración", "bi-currency-exchange", 98, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                // Consultar la fuente, cargar/quitar la cotización manual y confirmar variaciones retenidas.
                ("Actualizar cotización", "updaterate", 2),
                // Fuente, frecuencia y límites de la actualización: solo SuperAdmin por defecto (como configuracion.update).
                ("Configurar", "configure", 3),
                // D-13 (ajustada 2026-12-19): activar y revertir la dolarización exige este permiso (antes, además, el rol SuperAdmin). Solo
                // SuperAdmin lo tiene por defecto; se delega desde Seguridad > Roles. Motivo y auditoría obligatorios.
                ("Activar o revertir dolarización", "activate", 4),
                ("Aplicar cotización a precios", "revalue", 5)
            }),
            ("Usuarios", "usuarios", "Configuración", "bi-person", 93, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4),
                ("Asignar Roles", "assignroles", 5),
                ("Resetear Contraseña", "resetpassword", 6)
            }),
            ("Roles", "roles", "Configuración", "bi-shield", 94, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Eliminar", "delete", 4),
                ("Asignar Permisos", "assignpermissions", 5)
            }),

            // TICKETS INTERNOS
            ("Tickets", "tickets", "Sistema", "bi-ticket-perforated", 100, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Crear", "create", 2),
                ("Editar", "update", 3),
                ("Cambiar Estado", "changestatus", 4),
                ("Resolver", "resolve", 5),
                ("Eliminar", "delete", 6)
            }),

            // INTEGRACIONES
            ("Mercado Libre", "mercadolibre", "Integraciones", "bi-shop", 110, new List<(string, string, int)>
            {
                ("Ver", "view", 1),
                ("Conectar/Desconectar", "connect", 2),
                ("Sincronizar", "sync", 3),
                ("Vincular Productos", "link", 4),
                ("Configurar", "config", 5),
                ("Gestionar Órdenes", "orders", 6),
                // D2 (decisión del propietario, 2026-12-17): pasar a modo real o volver a simulación; solo SuperAdmin por defecto.
                ("Activar o desactivar el modo real", "realmode", 7)
            })
        };

        foreach (var (nombre, claveRaw, categoria, icono, orden, acciones) in modulosData)
        {
            var clave = Canon(claveRaw);

            var modulo = await context.ModulosSistema
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(m => m.Clave == clave);

            var isNewModulo = false;

            if (modulo == null)
            {
                modulo = new ModuloSistema
                {
                    Nombre = nombre,
                    Clave = clave,
                    Categoria = categoria,
                    Icono = icono,
                    Orden = orden,
                    Activo = true,
                    IsDeleted = false
                };
                context.ModulosSistema.Add(modulo);
                isNewModulo = true;
            }
            else
            {
                // revive + upsert metadata
                modulo.Nombre = nombre;
                modulo.Clave = clave;
                modulo.Categoria = categoria;
                modulo.Icono = icono;
                modulo.Orden = orden;
                modulo.Activo = true;
                modulo.IsDeleted = false;
            }

            // Para módulos nuevos, no puede haber acciones existentes.
            Dictionary<string, AccionModulo>? accionesExistentes = null;

            if (!isNewModulo)
            {
                var list = await context.AccionesModulo
                    .IgnoreQueryFilters()
                    .Where(a => a.ModuloId == modulo.Id)
                    .ToListAsync();

                accionesExistentes = list.ToDictionary(a => Canon(a.Clave), a => a);
            }

            foreach (var (nombreAccion, claveAccionRaw, ordenAccion) in acciones)
            {
                var claveAccion = Canon(claveAccionRaw);

                if (isNewModulo)
                {
                    context.AccionesModulo.Add(new AccionModulo
                    {
                        Modulo = modulo,
                        Nombre = nombreAccion,
                        Clave = claveAccion,
                        Orden = ordenAccion,
                        Activa = true,
                        IsDeleted = false
                    });
                    continue;
                }

                if (accionesExistentes != null && accionesExistentes.TryGetValue(claveAccion, out var accionExistente))
                {
                    // revive + upsert metadata
                    accionExistente.Nombre = nombreAccion;
                    accionExistente.Clave = claveAccion;
                    accionExistente.Orden = ordenAccion;
                    accionExistente.Activa = true;
                    accionExistente.IsDeleted = false;
                }
                else
                {
                    context.AccionesModulo.Add(new AccionModulo
                    {
                        ModuloId = modulo.Id,
                        Nombre = nombreAccion,
                        Clave = claveAccion,
                        Orden = ordenAccion,
                        Activa = true,
                        IsDeleted = false
                    });
                }
            }
        }

        await context.SaveChangesAsync();
    }

    private static async Task SeedPermisosAsync(AppDbContext context)
    {
        var roles = await context.Roles.AsNoTracking().ToListAsync();
        var modulos = await context.ModulosSistema
            .Include(m => m.Acciones)
            .AsNoTracking()
            .ToListAsync();

        var superAdminRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.SuperAdmin);
        if (superAdminRole != null)
            await AsignarTodosLosPermisosAsync(context, superAdminRole.Id, modulos);

        // ventas.discount: Administrador lo recibe por el grant "todo salvo la lista" (igual que
        // productos.editshippingcost) — única asignación inicial a un rol no-SuperAdmin.
        var adminRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Administrador);
        if (adminRole != null)
            await AsignarTodosLosPermisosAsync(context, adminRole.Id, modulos, exceptoAcciones: new[]
            {
                "usuarios.delete", "roles.delete", "configuracion.update",
                // PUN-ML8: crear/versionar la configuración de punitorios es una operación
                // administrativa distinta de "configuracion.update" (que ya excluye a Admin en
                // este mismo seeder) — mismo trato restrictivo, solo SuperAdmin. Admin conserva
                // "configuracion.viewpunitorio" (no está en esta lista, igual que "configuracion.view").
                "configuracion.managepunitorio", "configuracion.retroactivepunitorio",
                // PUN-ML10-G: recálculo global de scoring — máximo privilegio, solo SuperAdmin
                // (mismo criterio que las dos líneas de arriba).
                "configuracion.recalcularscoringglobal",
                "moneda.configure", "moneda.activate", "moneda.revalue",
                // Fase 4.5 (C-15): otorgar créditos en dólares se asigna a mano; nadie más que SuperAdmin lo tiene por defecto.
                "creditos.otorgardolarizado",
                // Tanda de permisos de dólares: operar dólares billete y pactar en dólares se asignan a mano (D-1).
                "caja.dolares", "ventas.pactardolares",
                // D2: el modo real de Mercado Libre lo cambia solo SuperAdmin por defecto; se asigna a mano desde Seguridad > Roles.
                "mercadolibre.realmode"
            });

        var gerenteRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Gerente);
        if (gerenteRole != null)
        {
            var modulosGerente = new[]
            {
                "ventas", "cotizaciones", "creditos", "cobranzas", "clientes", "evaluacioncredito",
                "proveedores", "ordenescompra", "stock", "movimientos",
                "devoluciones", "garantias", "rmas", "notascredito",
                AutorizacionesConstants.Modulo,
                "reportes", "dashboard", "notificaciones",
                // Gestión de cobranza y política de precios: tareas de gerencia (antes quedaban solo para Admin).
                "mora", "precios"
            };
            // ventas.discount queda fuera del grant en bloque del módulo "ventas": los descuentos son
            // un permiso independiente y Gerente no lo recibe implícitamente (decisión pendiente de
            // negocio: se asigna a mano desde Seguridad > Roles).
            await AsignarPermisosModulosAsync(context, gerenteRole.Id, modulos, modulosGerente,
                exceptoAcciones: new[]
                {
                    VentaConstants.PermisoDescuento.Claim,
                    // La configuración de mora y el alta/edición/baja de listas de precios siguen siendo administrativas.
                    "mora.config", "precios.create", "precios.update", "precios.delete",
                    // Regla aprobada: la baja de clientes se reserva a Administrador/SuperAdmin (Gerente cancela ventas, no da de baja clientes).
                    "clientes.delete",
                    // D6 (planillas, 2026-12-24): subir planillas es de SuperAdmin y Administrador; se asigna a mano.
                    "clientes.importar", "proveedores.importar",
                    // N-34: tampoco los precios por planilla, aunque recibe el resto del módulo «precios».
                    "precios.importar",
                    // P-02 / P3: el vínculo con la NC fiscal externa no entra en el grant en bloque del módulo «notascredito».
                    "notascredito.linkfiscal",
                    // Fase 4.5 (C-15): otorgar créditos en dólares no entra en el grant en bloque de «creditos».
                    "creditos.otorgardolarizado",
                    // Tanda de permisos de dólares (D-1): pactar en dólares no entra en el grant en bloque de «ventas».
                    "ventas.pactardolares"
                });

            // Documentos: gestiona plantillas y reglas, pero no los tipos documentales (alta/baja de clases de documento).
            // DEF-01: «Regenerar firmados» y los permisos de documentos de cliente se otorgan por equivalencia (ver PermisosPorEquivalencia).
            // Q-13: ve el catálogo y baja sus planillas de consulta; no edita productos.
            await AsignarPermisosEspecificosAsync(context, gerenteRole.Id, modulos, new Dictionary<string, string[]>
            {
                { "documentos", new[] { "view", "generate", "reprint", "sign", "cancel", "managetemplates", "managerules" } },
                { "productos", new[] { "view", "export" } }
            });
        }

        var vendedorRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Vendedor);
        if (vendedorRole != null)
        {
            await AsignarPermisosEspecificosAsync(context, vendedorRole.Id, modulos, new Dictionary<string, string[]>
            {
                // Fase 4.9 (circuito de permisos): prepara y edita SUS borradores (editdraft); confirmar, cobrar y facturar es del Cajero.
                // Sin ventas.invoice (el seeder solo agrega: en bases existentes, quitarlo es manual desde Seguridad > Roles).
                { "ventas", new[] { "view", "create", "requestexception", VentaConstants.PermisoEditarBorrador.Accion } },
                { "creditos", new[] { "view", "viewinstallments", "configure" } },
                { "cotizaciones", new[] { "view", "create", "update", "convert" } },
                // DEF-01: verificar, rechazar y eliminar documentos (antes colgaban de «update») y «Regenerar firmados» (antes de
                // «generate») le llegan por equivalencia (ver PermisosPorEquivalencia), así no pierde acceso el día del cambio.
                { "clientes", new[] { "view", "create", "update", "viewdocs", "uploaddocs" } },
                { "documentos", new[] { "view", "generate", "reprint", "sign" } },
                { "productos", new[] { "view" } },
                { "categorias", new[] { "view" } },
                { "marcas", new[] { "view" } },
                { "stock", new[] { "view" } },
                { "dashboard", new[] { "view" } },
                { "notificaciones", new[] { "view", "update", "delete" } }
            });
        }

        var cajeroRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Cajero);
        if (cajeroRole != null)
        {
            await AsignarPermisosEspecificosAsync(context, cajeroRole.Id, modulos, new Dictionary<string, string[]>
            {
                // Fase 4.9 (circuito de permisos): confirma, cobra y factura ventas preparadas con turno propio, sin crear ni editar ventas ni
                // configurar créditos (el crédito se ve en solo lectura en la pantalla de confirmación).
                { "ventas", new[] { "view", VentaConstants.PermisoConfirmar.Accion, "invoice" } },
                { "creditos", new[] { "view" } },
                { "cobranzas", new[] { "view", "payinstallment", "viewarrears", "viewalerts" } },
                { "mora", new[] { "view" } },
                { "caja", new[] { "view", "open", "close", "movements", "history" } },
                { "documentos", new[] { "view", "reprint" } },
                { "clientes", new[] { "view" } },
                { "dashboard", new[] { "view" } },
                { "notificaciones", new[] { "view", "update", "delete" } }
            });
        }

        var repositorRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Repositor);
        if (repositorRole != null)
        {
            await AsignarPermisosEspecificosAsync(context, repositorRole.Id, modulos, new Dictionary<string, string[]>
            {
                { "stock", new[] { "view", "viewkardex", "adjust", "transfer", "viewalerts" } },
                { "movimientos", new[] { "view", "create" } },
                { "productos", new[] { "view" } },
                { "devoluciones", new[] { "view" } },
                { "dashboard", new[] { "view" } },
                { "notificaciones", new[] { "view", "update", "delete" } }
            });
        }

        var tecnicoRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Tecnico);
        if (tecnicoRole != null)
        {
            await AsignarPermisosEspecificosAsync(context, tecnicoRole.Id, modulos, new Dictionary<string, string[]>
            {
                { "devoluciones", new[] { "view", "create", "approve", "reject", "complete" } },
                { "garantias", new[] { "view", "create", "update" } },
                { "rmas", new[] { "view", "create", "updatestatus" } },
                { "notascredito", new[] { "view" } },
                { "productos", new[] { "view" } },
                { "stock", new[] { "view", "viewkardex" } },
                { "dashboard", new[] { "view" } },
                { "notificaciones", new[] { "view", "update", "delete" } }
            });
        }

        var contadorRole = roles.FirstOrDefault(r => r.Name == Models.Constants.Roles.Contador);
        if (contadorRole != null)
        {
            await AsignarPermisosEspecificosAsync(context, contadorRole.Id, modulos, new Dictionary<string, string[]>
            {
                { "ventas", new[] { "view" } },
                { "creditos", new[] { "view", "viewinstallments" } },
                { "cobranzas", new[] { "view", "viewarrears", "viewalerts" } },
                { "mora", new[] { "view" } },
                { "clientes", new[] { "view" } },
                { "proveedores", new[] { "view" } },
                { "ordenescompra", new[] { "view" } },
                { "cuentasporpagar", new[] { "view" } },
                { "tesoreria", new[] { "view" } },
                { "valoracionstock", new[] { "view" } },
                { "reportes", new[] { "view", "sales", "margins", "arrears", "stock", "export", "viewallcommissions" } },
                { "dashboard", new[] { "view" } },
                { "notificaciones", new[] { "view", "update", "delete" } }
            });
        }

        // Tickets: todos los roles pueden crear y ver; solo Admin/SuperAdmin/Gerente pueden resolver y eliminar
        var todosLosRoles = new[] { gerenteRole, vendedorRole, cajeroRole, repositorRole, tecnicoRole, contadorRole };
        foreach (var rol in todosLosRoles.Where(r => r != null))
        {
            await AsignarPermisosEspecificosAsync(context, rol!.Id, modulos, new Dictionary<string, string[]>
            {
                { "tickets", new[] { "view", "create", "update", "changestatus" } }
            });
        }

        await context.SaveChangesAsync();

        await OtorgarPermisosPorEquivalenciaAsync(context, modulos);
    }

    /// <summary>
    /// DEF-01: acciones que separan una capacidad que antes daba otro permiso. No se asignan por nombre de rol sino por
    /// EQUIVALENCIA, con la misma regla que <c>scripts/sql/def01-permisos-documentales.sql</c>: las recibe cualquier rol (del
    /// sistema o creado desde Seguridad) que tenga VIGENTE el permiso con el que hacía la acción y ninguna fila del permiso nuevo
    /// (si se la quitaron desde Seguridad, se respeta). Así nadie gana ni pierde acceso aunque los roles se hayan ajustado: un
    /// rol al que le quitaron «clientes.update» no recibe «clientes.verifydocs».
    /// P6 (decisión del propietario, cierre integral): el rol del sistema Vendedor NO los recibe en una instalación nueva (verificar,
    /// rechazar y eliminar documentos de cliente y regenerar firmados quedan para Gerente y Administrador). El sembrador solo agrega:
    /// en una base donde el Vendedor ya los tiene, no se le quitan (se ajusta desde Seguridad > Roles).
    /// </summary>
    private static readonly (string Permiso, string[] Equivalentes)[] PermisosPorEquivalencia =
    {
        ("clientes.verifydocs", new[] { "clientes.update", "clientes.edit" }),
        ("clientes.rejectdocs", new[] { "clientes.update", "clientes.edit" }),
        ("clientes.deletedocs", new[] { "clientes.update", "clientes.edit" }),
        ("documentos.regeneratesigned", new[] { "documentos.generate" })
    };

    private static readonly string[] RolesSinPermisosPorEquivalencia = { Roles.Vendedor };

    private static bool SeOtorgaPorEquivalencia(string claimValue) =>
        PermisosPorEquivalencia.Any(p => string.Equals(p.Permiso, claimValue, StringComparison.Ordinal));

    private static async Task OtorgarPermisosPorEquivalenciaAsync(AppDbContext context, List<ModuloSistema> modulos)
    {
        var todas = await context.RolPermisos.IgnoreQueryFilters().ToListAsync();
        var rolesExistentes = (await context.Roles.AsNoTracking()
                .Where(r => r.Name == null || !RolesSinPermisosPorEquivalencia.Contains(r.Name))
                .Select(r => r.Id).ToListAsync())
            .ToHashSet(StringComparer.Ordinal);

        foreach (var (permiso, equivalentes) in PermisosPorEquivalencia)
        {
            var partes = permiso.Split('.');
            var modulo = modulos.FirstOrDefault(m => Canon(m.Clave) == partes[0]);
            var accion = modulo?.Acciones.FirstOrDefault(a => Canon(a.Clave) == partes[1] && !a.IsDeleted && a.Activa);
            if (modulo == null || accion == null)
                continue;

            var candidatos = todas
                .Where(rp => !rp.IsDeleted && equivalentes.Contains(Canon(rp.ClaimValue ?? string.Empty)) && rolesExistentes.Contains(rp.RoleId))
                .Select(rp => rp.RoleId)
                .Distinct(StringComparer.Ordinal)
                .ToList(); // se materializa: el bucle agrega a «todas»

            foreach (var roleId in candidatos)
            {
                var yaTieneFila = todas.Any(rp => rp.RoleId == roleId
                    && (rp.AccionId == accion.Id || Canon(rp.ClaimValue ?? string.Empty) == permiso));
                if (yaTieneFila)
                    continue;

                var nuevo = new RolPermiso
                {
                    RoleId = roleId,
                    ModuloId = modulo.Id,
                    AccionId = accion.Id,
                    ClaimValue = permiso,
                    IsDeleted = false
                };
                context.RolPermisos.Add(nuevo);
                todas.Add(nuevo);
            }
        }

        await context.SaveChangesAsync();
    }

    private static async Task<Dictionary<(int ModuloId, int AccionId), RolPermiso>> LoadPermisosRoleAsync(AppDbContext context, string roleId)
    {
        var list = await context.RolPermisos
            .IgnoreQueryFilters()
            .Where(rp => rp.RoleId == roleId)
            .ToListAsync();

        return list.ToDictionary(rp => (rp.ModuloId, rp.AccionId), rp => rp);
    }

    private static async Task EnsurePermisoAsync(
        AppDbContext context,
        string roleId,
        ModuloSistema modulo,
        AccionModulo accion,
        Dictionary<(int ModuloId, int AccionId), RolPermiso> existingByKey)
    {
        var key = (modulo.Id, accion.Id);
        var claimValue = ClaimValue(modulo.Clave, accion.Clave);

        // DEF-01: estas acciones nunca se crean por nombre de rol (tampoco en los grants en bloque); ver PermisosPorEquivalencia.
        if (SeOtorgaPorEquivalencia(claimValue))
            return;

        if (!existingByKey.TryGetValue(key, out var permiso))
        {
            permiso = new RolPermiso
            {
                RoleId = roleId,
                ModuloId = modulo.Id,
                AccionId = accion.Id,
                ClaimValue = claimValue,
                IsDeleted = false
            };
            context.RolPermisos.Add(permiso);
            existingByKey[key] = permiso;
            return;
        }

        // Ya existe: no forzar revive. Si el permiso fue destildado explícitamente
        // desde Seguridad > Permisos de Rol (IsDeleted=true), respetar esa decisión;
        // el seeder solo crea el permiso la primera vez que aparece para el rol.
        permiso.ClaimValue = claimValue;
    }

    private static async Task AsignarTodosLosPermisosAsync(AppDbContext context, string roleId, List<ModuloSistema> modulos, string[]? exceptoAcciones = null)
    {
        var excepto = (exceptoAcciones ?? Array.Empty<string>())
            .Select(Canon) // "usuarios.delete" ya viene con punto; Canon lo baja a lower/trim
            .ToHashSet(StringComparer.Ordinal);

        var existing = await LoadPermisosRoleAsync(context, roleId);

        foreach (var modulo in modulos)
        {
            foreach (var accion in modulo.Acciones)
            {
                var claimValue = ClaimValue(modulo.Clave, accion.Clave);
                if (excepto.Contains(claimValue))
                    continue;

                await EnsurePermisoAsync(context, roleId, modulo, accion, existing);
            }
        }
    }

    private static async Task AsignarPermisosModulosAsync(
        AppDbContext context, string roleId, List<ModuloSistema> modulos, string[] modulosClaves, string[]? exceptoAcciones = null)
    {
        var set = modulosClaves.Select(Canon).ToHashSet(StringComparer.Ordinal);
        var excepto = (exceptoAcciones ?? Array.Empty<string>()).Select(Canon).ToHashSet(StringComparer.Ordinal);
        var existing = await LoadPermisosRoleAsync(context, roleId);

        foreach (var modulo in modulos)
        {
            if (!set.Contains(Canon(modulo.Clave)))
                continue;

            foreach (var accion in modulo.Acciones)
            {
                if (excepto.Contains(ClaimValue(modulo.Clave, accion.Clave)))
                    continue;

                await EnsurePermisoAsync(context, roleId, modulo, accion, existing);
            }
        }
    }

    private static async Task AsignarPermisosEspecificosAsync(AppDbContext context, string roleId, List<ModuloSistema> modulos, Dictionary<string, string[]> permisosEspecificos)
    {
        var existing = await LoadPermisosRoleAsync(context, roleId);

        foreach (var (moduloClaveRaw, accionesClavesRaw) in permisosEspecificos)
        {
            var moduloClave = Canon(moduloClaveRaw);
            var modulo = modulos.FirstOrDefault(m => Canon(m.Clave) == moduloClave);
            if (modulo == null) continue;

            var accionesSet = accionesClavesRaw.Select(Canon).ToHashSet(StringComparer.Ordinal);
            foreach (var accion in modulo.Acciones)
            {
                if (!accionesSet.Contains(Canon(accion.Clave)))
                    continue;

                await EnsurePermisoAsync(context, roleId, modulo, accion, existing);
            }
        }
    }
}
