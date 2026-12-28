# Diccionario de columnas de las planillas

> Generado desde las definiciones de columnas del código (`Services/Planillas`): no se edita a mano. Para regenerarlo,
> desde la raíz del repositorio: `BURY_DICCIONARIO_OUT="$PWD/docs/planillas/diccionario-columnas.md" dotnet test TheBuryProyect.Tests --filter DiccionarioPlanillasTests`.
> La prueba `DiccionarioPlanillasTests` falla si este documento y el código difieren.

Lo común a todas: Excel (`.xlsx`, hoja «Datos») o CSV separado por punto y coma, con la misma lectura; hasta 5.000 filas y 5 MB; la primera fila es el encabezado y no se agregan, quitan ni mueven columnas. Los importes van con coma decimal y 2 decimales como máximo (no se redondea); las fechas, día/mes/año. En Excel, las hojas «Instrucciones» y «Listas válidas» salen de estas mismas definiciones.

## Importar planilla (crear o cambiar)

«Importar / Exportar» de cada listado › «Importar planilla»: una sola planilla que **crea lo que no existe y cambia lo que ya existe**. Se baja con lo filtrado («Exportar», para cambiar; también se pueden sumar filas nuevas) o vacía (para cargar registros nuevos). Antes de aplicarla se ve qué pasa con cada fila, y se aplica toda junta o nada.

Cada fila se identifica así, en este orden:

1. Con «Id» y su «Control (no modificar)» tal como se bajaron: cambia ese registro.
2. Sin Id, si el código (productos, categorías y marcas), el tipo y número de documento (clientes) o el CUIT real (proveedores) ya está en el ERP: cambia ese registro.
3. Si no, crea un registro nuevo. El CUIT provisional (00000000000) nunca identifica: esa fila siempre crea un proveedor.

En «Qué hace»: *Identifica* es la clave del registro (con Id no se cambia, salvo el CUIT del proveedor); *Se cambia* se lee al crear y al cambiar (en un registro que ya existe, vacía no cambia el dato); *Solo al crear* se lee solo en una fila nueva: en un registro que ya existe no cambia nada y, si trae otro valor, la fila avisa; *Activo o Inactivo* es el estado (al crear, vacía es Activo; al cambiar, vacía no cambia); *Firma* es la firma de la fila.

En «Obligatoria al crear»: *Sí* quiere decir que sin ella la fila nueva no se crea; *No (provisional)*, que vacía se completa con el valor provisional, la fila lo avisa y Calidad de datos lo marca para completarlo.

La planilla de las filas con error trae al final «Qué hay que corregir», que al subirla no se lee. Las planillas «Cambiar datos» y «Dar de alta» de antes ya no se suben: «Es la planilla de antes: bajá la nueva en el paso 1 y pasale tus datos.»

### Categorías

| Columna | Qué hace | Obligatoria al crear | Formato | Valores válidos | Notas |
|---|---|---|---|---|---|
| Id | Identifica (con su firma) | No: vacía en una fila nueva | Número entero |  | Vacía en una fila nueva: la fila crea el registro. Con Id, la fila modifica ese registro: no lo cambies. |
| Código | Identifica | Sí | Texto |  | Obligatoria al crear. Hasta 20 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo (por ejemplo CAT-01). Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea. Con Id, no se cambia. |
| Nombre | Se cambia | Sí | Texto |  | Obligatoria al crear. Texto de hasta 100 caracteres. Al modificar, vacía: no cambia. |
| Descripción | Se cambia | No | Texto |  | Texto de hasta 500 caracteres. Al modificar, vacía: no cambia. |
| Categoría padre (código) | Solo al crear | No | Un valor de la lista | Los de la hoja «Listas válidas», columna «Categorías» (salen del ERP al bajar la planilla) | El código de una categoría principal. Solo al crear: no cambia lo que ya existe. |
| Estado | Activo o Inactivo | No | Un valor de la lista | Activo, Inactivo | Activo o Inactivo (también SI o NO). Inactivo deja de usarse: no se borra y se puede volver a habilitar. Al crear, vacía: Activo. Al modificar, vacía: no cambia. |
| Control (no modificar) | Firma | No: vacía en una fila nueva (en una que cambia, tal como se bajó) | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

### Marcas

| Columna | Qué hace | Obligatoria al crear | Formato | Valores válidos | Notas |
|---|---|---|---|---|---|
| Id | Identifica (con su firma) | No: vacía en una fila nueva | Número entero |  | Vacía en una fila nueva: la fila crea el registro. Con Id, la fila modifica ese registro: no lo cambies. |
| Código | Identifica | Sí | Texto |  | Obligatoria al crear. Hasta 20 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo (por ejemplo CAT-01). Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea. Con Id, no se cambia. |
| Nombre | Se cambia | Sí | Texto |  | Obligatoria al crear. Texto de hasta 100 caracteres. Al modificar, vacía: no cambia. |
| Descripción | Se cambia | No | Texto |  | Texto de hasta 500 caracteres. Al modificar, vacía: no cambia. |
| País de origen | Se cambia | No | Texto |  | Hasta 100 caracteres. Al modificar, vacía: no cambia. |
| Estado | Activo o Inactivo | No | Un valor de la lista | Activo, Inactivo | Activo o Inactivo (también SI o NO). Inactivo deja de usarse: no se borra y se puede volver a habilitar. Al crear, vacía: Activo. Al modificar, vacía: no cambia. |
| Control (no modificar) | Firma | No: vacía en una fila nueva (en una que cambia, tal como se bajó) | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

### Proveedores

| Columna | Qué hace | Obligatoria al crear | Formato | Valores válidos | Notas |
|---|---|---|---|---|---|
| Id | Identifica (con su firma) | No: vacía en una fila nueva | Número entero |  | Vacía en una fila nueva: la fila crea el registro. Con Id, la fila modifica ese registro: no lo cambies. |
| CUIT | Identifica (con Id, se corrige) | No (provisional) | Números (teléfono, CUIT, código postal o de barras) |  | 11 números, con o sin guiones. Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea. Con Id, se puede corregir. El CUIT provisional (00000000000) no identifica a ninguno: esa fila siempre crea un proveedor. Al crear, vacía: se completa con el valor provisional y Calidad de datos lo marca. |
| Razón social | Se cambia | Sí | Texto |  | Obligatoria al crear. Texto de hasta 200 caracteres. Al modificar, vacía: no cambia. |
| Nombre de fantasía | Se cambia | No | Texto |  | Texto de hasta 200 caracteres. Al modificar, vacía: no cambia. |
| Teléfono | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | Con código de área, por ejemplo 011 4567-8900. Al modificar, vacía: no cambia. |
| Email | Se cambia | No | Email |  | Una dirección de email, de hasta 100 caracteres. Al modificar, vacía: no cambia. |
| Dirección | Se cambia | No | Texto |  | Texto de hasta 300 caracteres. Al modificar, vacía: no cambia. |
| Ciudad | Se cambia | No | Texto |  | Texto de hasta 100 caracteres. Al modificar, vacía: no cambia. |
| Provincia | Se cambia | No | Texto |  | Por ejemplo: Buenos Aires, Ciudad Autónoma de Buenos Aires, Córdoba, Santa Fe. Al modificar, vacía: no cambia. |
| Código postal | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | Cuatro números o el código nuevo (por ejemplo B1638). Al modificar, vacía: no cambia. |
| Contacto | Se cambia | No | Texto |  | Nombre de la persona de contacto. Al modificar, vacía: no cambia. |
| Aclaraciones | Se cambia | No | Texto |  | Hasta 2.000 caracteres. Al modificar, vacía: no cambia. |
| Estado | Activo o Inactivo | No | Un valor de la lista | Activo, Inactivo | Activo o Inactivo (también SI o NO). Inactivo deja de usarse: no se borra y se puede volver a habilitar. Al crear, vacía: Activo. Al modificar, vacía: no cambia. |
| Control (no modificar) | Firma | No: vacía en una fila nueva (en una que cambia, tal como se bajó) | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

### Productos

| Columna | Qué hace | Obligatoria al crear | Formato | Valores válidos | Notas |
|---|---|---|---|---|---|
| Id | Identifica (con su firma) | No: vacía en una fila nueva | Número entero |  | Vacía en una fila nueva: la fila crea el registro. Con Id, la fila modifica ese registro: no lo cambies. |
| Código | Identifica | Sí | Texto |  | Obligatoria al crear. Hasta 50 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo. Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea. Con Id, no se cambia. |
| Nombre | Se cambia | Sí | Texto |  | Obligatoria al crear. Hasta 200 caracteres. Al modificar, vacía: no cambia. |
| Descripción | Se cambia | No | Texto |  | Hasta 1.000 caracteres. Al modificar, vacía: no cambia. |
| Categoría (código) | Se cambia | Sí | Un valor de la lista | Los de la hoja «Listas válidas», columna «Categorías» (salen del ERP al bajar la planilla) | Obligatoria al crear. El código de una categoría de la lista «Categorías». Si el producto tiene subcategoría, cambiala también. Al modificar, vacía: no cambia. |
| Subcategoría (código) | Se cambia | No | Un valor de la lista | Los de la hoja «Listas válidas», columna «Subcategorías» (salen del ERP al bajar la planilla) | El código de una subcategoría de la categoría del producto (lista «Subcategorías»). Al modificar, vacía: no cambia. |
| Marca (código) | Se cambia | Sí | Un valor de la lista | Los de la hoja «Listas válidas», columna «Marcas» (salen del ERP al bajar la planilla) | Obligatoria al crear. El código de una marca de la lista «Marcas». Al modificar, vacía: no cambia. |
| Código de barras | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | EAN o UPC con su dígito verificador. Varios, separados por « \| ». Al modificar, vacía: no cambia. |
| Stock mínimo | Se cambia | No | Número con coma decimal |  | Cantidad desde la que avisa que hay poco stock. Al modificar, vacía: no cambia. |
| Comisión del vendedor (%) | Se cambia | No | Número con coma decimal |  | Entre 0 y 100. Al modificar, vacía: no cambia. |
| Alícuota de IVA (código) | Solo al crear | Sí | Un valor de la lista | Los de la hoja «Listas válidas», columna «Alícuotas de IVA» (salen del ERP al bajar la planilla) | Obligatoria al crear. El código de una alícuota activa (por ejemplo IVA_21). Solo al crear: no cambia lo que ya existe. |
| Costo con IVA | Solo al crear | No | Número con coma decimal |  | Importe con hasta 2 decimales, sin separador de miles (por ejemplo 15000 o 15000,50). Solo al crear: no cambia lo que ya existe. |
| Precio de venta | Solo al crear | Sí | Número con coma decimal |  | Obligatoria al crear. Importe con hasta 2 decimales, sin separador de miles (por ejemplo 15000 o 15000,50), mayor que cero. Solo al crear: no cambia lo que ya existe. Un producto inactivo se puede crear sin precio. |
| Requiere número de serie | Solo al crear | No | Un valor de la lista | SI, NO | SI o NO. Solo al crear: no cambia lo que ya existe. |
| Estado | Activo o Inactivo | No | Un valor de la lista | Activo, Inactivo | Activo: se vende. Inactivo: deja de venderse (no se borra). Para venderlo necesita un precio de venta. Al crear, vacía: Activo. Al modificar, vacía: no cambia. |
| Control (no modificar) | Firma | No: vacía en una fila nueva (en una que cambia, tal como se bajó) | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

### Clientes

| Columna | Qué hace | Obligatoria al crear | Formato | Valores válidos | Notas |
|---|---|---|---|---|---|
| Id | Identifica (con su firma) | No: vacía en una fila nueva | Número entero |  | Vacía en una fila nueva: la fila crea el registro. Con Id, la fila modifica ese registro: no lo cambies. |
| Tipo de documento | Identifica | Sí | Un valor de la lista | DNI, LE, LC, CI, PASAPORTE, EXTRANJERO, CUIT, CUIL, CDI | Obligatoria al crear. Uno de la lista: DNI, LE, LC, CI, PASAPORTE, EXTRANJERO, CUIT, CUIL, CDI. Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea. Con Id, no se cambia. |
| Número de documento | Identifica | Sí | Texto |  | Obligatoria al crear. Según el tipo: DNI, 7 u 8 números; LE, de 1 a 8 números; LC, de 1 a 8 números; CI, hasta 20 letras o números; Pasaporte, de 3 a 20 letras o números; Doc. extranjero, de 3 a 20 letras o números; CUIT, 11 números con el dígito verificador correcto; CUIL, 11 números con el dígito verificador correcto; CDI, 11 números. Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea. Con Id, no se cambia. |
| Apellido | Se cambia | Sí | Texto |  | Obligatoria al crear. Solo letras. Al modificar, vacía: no cambia. |
| Nombre | Se cambia | Sí | Texto |  | Obligatoria al crear. Solo letras. Al modificar, vacía: no cambia. |
| Domicilio | Se cambia | No (provisional) | Texto |  | Calle y número. Al modificar, vacía: no cambia. Al crear, vacía: se completa con el valor provisional y Calidad de datos lo marca. |
| Localidad | Se cambia | No | Texto |  | Como en la lista oficial, por ejemplo San Miguel del Monte. Al modificar, vacía: no cambia. |
| Provincia | Se cambia | No | Texto |  | Por ejemplo: Buenos Aires, Ciudad Autónoma de Buenos Aires, Córdoba, Santa Fe. Al modificar, vacía: no cambia. |
| Código postal | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | Cuatro números o el código nuevo (por ejemplo B1638). Al modificar, vacía: no cambia. |
| Código de área | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | De 2 a 4 números, por ejemplo 11, 221 o 2271. 000 si todavía no se sabe (Calidad de datos lo marca). Al modificar, vacía: no cambia. |
| Teléfono | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | Sin el código de área: de 6 a 10 números, con el 15 si lo tiene. Los espacios y guiones se quitan solos. Al modificar, vacía: no cambia. |
| Código de área alternativo | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | De 2 a 4 números, por ejemplo 11, 221 o 2271. 000 si todavía no se sabe (Calidad de datos lo marca). Al modificar, vacía: no cambia. |
| Teléfono alternativo | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | Sin el código de área: de 6 a 10 números, con el 15 si lo tiene. Los espacios y guiones se quitan solos. Al modificar, vacía: no cambia. |
| Email | Se cambia | No | Email |  | Una dirección de email, de hasta 100 caracteres. Al modificar, vacía: no cambia. |
| Condición frente al IVA | Se cambia | No (provisional) | Un valor de la lista | Consumidor Final, Responsable Inscripto, Responsable Monotributo, IVA Exento, Pendiente de determinar | Una de la lista «Condición frente al IVA». Al modificar, vacía: no cambia. Al crear, vacía: se completa con el valor provisional y Calidad de datos lo marca. |
| Fecha de nacimiento | Se cambia | No | Fecha día/mes/año |  | Día/mes/año, por ejemplo 25/05/1965. Al modificar, vacía: no cambia. |
| Empleador | Se cambia | No | Texto |  | Al modificar, vacía: no cambia. |
| Teléfono laboral | Se cambia | No | Números (teléfono, CUIT, código postal o de barras) |  | Al modificar, vacía: no cambia. |
| Observaciones | Se cambia | No | Texto |  | Hasta 500 caracteres. Al modificar, vacía: no cambia. |
| CUIL/CUIT | Solo al crear | No | Texto |  | 11 números con su dígito verificador. Solo al crear: no cambia lo que ya existe. |
| Estado | Activo o Inactivo | No | Un valor de la lista | Activo, Inactivo | Activo o Inactivo (también SI o NO). Inactivo deja de usarse: no se borra y se puede volver a habilitar. Al crear, vacía: Activo. Al modificar, vacía: no cambia. |
| Control (no modificar) | Firma | No: vacía en una fila nueva (en una que cambia, tal como se bajó) | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

## Cambiar precios de productos

Inventario › Productos › Importar / Exportar › Importar precios: el costo con IVA y el precio de venta base, todo junto o nada.

En «Obligatoria»: *Referencia* es una columna que trae el ERP y no se cambia; *No (vacía: no cambia)* es una columna que se puede cambiar y, vacía, deja el dato como está; *Sí, tal como se bajó* es la firma de la fila. Lo mismo en la planilla de una lista y en la del stock.

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| Código | Referencia | Texto |  | De referencia: no la cambies. |
| Nombre | Referencia | Texto |  | De referencia: no la cambies. |
| Costo actual | Referencia | Número con coma decimal |  | El costo con IVA de hoy: lo que se le paga al proveedor, sin envío, percepciones ni otros costos. |
| Precio actual | Referencia | Número con coma decimal |  | El precio de venta base de hoy (con IVA). |
| Margen (%) | Referencia | Número con coma decimal |  | De referencia: el margen de hoy sobre el costo real (costo con IVA más envío, percepciones y otros costos). |
| Costo nuevo | No (vacía: no cambia) | Número con coma decimal |  | El costo con IVA nuevo. El envío, las percepciones y los otros costos del producto se le suman solos. Vacía: el costo no cambia. |
| Precio nuevo | No (vacía: no cambia) | Número con coma decimal |  | El precio de venta base nuevo, con IVA, mayor que cero. Vacía: el precio no cambia. |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

## Precios de una lista

Listas de precios › la planilla de una lista: el precio de cada producto en esa lista, todo junto o nada.

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| Código | Referencia | Texto |  | De referencia: no la cambies. |
| Nombre | Referencia | Texto |  | De referencia: no la cambies. |
| Precio actual en la lista | Referencia | Número con coma decimal |  | El precio de hoy en la lista. Vacía: el producto no tiene precio en esta lista y se vende al precio base. |
| Precio nuevo | No (vacía: no cambia) | Número con coma decimal |  | El precio nuevo en la lista, con IVA. En un producto sin precio en la lista, lo agrega. Vacía: no cambia. |
| Quitar de la lista | No (vacía: no cambia) | Texto | SI, NO | SI: el producto sale de la lista y se vende al precio base (dejá vacío «Precio nuevo»). NO: queda como está. |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

## Cargar el stock contado

Inventario › Productos › Importar / Exportar › Importar stock contado: el stock contado de los productos activos. El producto queda con lo contado y la diferencia se registra como un ajuste de stock, fila por fila.

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| Código | Referencia | Texto |  | De referencia. En el CSV podés agregar una fila al final con solo el código y el stock contado: el producto se busca por su código. |
| Producto | Referencia | Texto |  | De referencia: no la cambies. |
| Stock actual | Referencia | Número entero |  | De referencia: el stock que tenía el producto al descargar la planilla. |
| Stock contado | No (vacía: no cambia) | Número entero |  | Las unidades que contaste: un número entero, 0 o más. El producto queda con ese stock y se registra la diferencia como un ajuste de stock. Vacía: el stock no cambia. |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |
