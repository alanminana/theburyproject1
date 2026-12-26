# Diccionario de columnas de las planillas

> Generado desde las definiciones de columnas del código (`Services/Planillas`): no se edita a mano. Para regenerarlo,
> desde la raíz del repositorio: `BURY_DICCIONARIO_OUT="$PWD/docs/planillas/diccionario-columnas.md" dotnet test TheBuryProyect.Tests --filter DiccionarioPlanillasTests`.
> La prueba `DiccionarioPlanillasTests` falla si este documento y el código difieren.

Lo común a todas: Excel (`.xlsx`, hoja «Datos») o CSV separado por punto y coma, con la misma lectura; hasta 5.000 filas y 5 MB; la primera fila es el encabezado y no se agregan, quitan ni mueven columnas. Los importes van con coma decimal y 2 decimales como máximo (no se redondea); las fechas, día/mes/año. En Excel, las hojas «Instrucciones» y «Listas válidas» salen de estas mismas definiciones.

En «Obligatoria»: *Referencia* es una columna que trae el ERP y no se cambia; *No (vacía: no cambia)* es una columna que se puede cambiar y, vacía, deja el dato como está; *Sí, tal como se bajó* es la firma de la fila.

## Cambiar datos

Planillas de cada maestro › «Cambiar datos con una planilla»: se baja con los registros filtrados y solo modifica esos registros.

### Clientes

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| Documento | Referencia | Texto |  | De referencia: no la cambies. |
| Apellido | No (vacía: no cambia) | Texto |  | Solo letras. |
| Nombre | No (vacía: no cambia) | Texto |  | Solo letras. |
| Domicilio | No (vacía: no cambia) | Texto |  | Calle y número. |
| Localidad | No (vacía: no cambia) | Texto |  |  |
| Provincia | No (vacía: no cambia) | Texto |  | Por ejemplo: Buenos Aires, CABA, Córdoba, Santa Fe. |
| Código postal | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  | Cuatro números o el código nuevo (por ejemplo B1638). |
| Teléfono | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  | Con código de área, por ejemplo 011 4567-8900. |
| Teléfono alternativo | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  |  |
| Email | No (vacía: no cambia) | Email |  |  |
| Condición frente al IVA | No (vacía: no cambia) | Un valor de la lista | Consumidor Final, Responsable Inscripto, Responsable Monotributo, IVA Exento | Una de la lista «Condición frente al IVA». |
| Fecha de nacimiento | No (vacía: no cambia) | Fecha día/mes/año |  | Día/mes/año, por ejemplo 25/05/1965. |
| Empleador | No (vacía: no cambia) | Texto |  |  |
| Teléfono laboral | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  |  |
| Observaciones | No (vacía: no cambia) | Texto |  | Hasta 500 caracteres. |
| Activo | No (vacía: no cambia) | Un valor de la lista | SI, NO | SI: se puede usar. NO: deja de usarse (no se borra y se puede volver a habilitar). |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

### Proveedores

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| CUIT | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  | Los 11 números, con o sin guiones (por ejemplo 30-12345678-1). Se controla el dígito verificador y que no lo tenga otro proveedor. |
| Razón social | No (vacía: no cambia) | Texto |  |  |
| Nombre de fantasía | No (vacía: no cambia) | Texto |  |  |
| Teléfono | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  | Con código de área, por ejemplo 011 4567-8900. |
| Email | No (vacía: no cambia) | Email |  |  |
| Dirección | No (vacía: no cambia) | Texto |  |  |
| Ciudad | No (vacía: no cambia) | Texto |  |  |
| Provincia | No (vacía: no cambia) | Texto |  | Por ejemplo: Buenos Aires, CABA, Córdoba, Santa Fe. |
| Código postal | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  |  |
| Contacto | No (vacía: no cambia) | Texto |  | Nombre de la persona de contacto. |
| Aclaraciones | No (vacía: no cambia) | Texto |  | Hasta 2.000 caracteres. |
| Activo | No (vacía: no cambia) | Un valor de la lista | SI, NO | SI: se puede usar. NO: deja de usarse (no se borra y se puede volver a habilitar). |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

### Productos

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| Código | Referencia | Texto |  | De referencia: no la cambies. |
| Nombre | No (vacía: no cambia) | Texto |  | Hasta 200 caracteres. |
| Descripción | No (vacía: no cambia) | Texto |  | Hasta 1.000 caracteres. |
| Categoría (código) | No (vacía: no cambia) | Un valor de la lista | Los de la hoja «Listas válidas», columna «Categorías» (salen del ERP al bajar la planilla) | El código de una categoría de la lista «Categorías». Si el producto tiene subcategoría, cambiala también. |
| Subcategoría (código) | No (vacía: no cambia) | Un valor de la lista | Los de la hoja «Listas válidas», columna «Subcategorías» (salen del ERP al bajar la planilla) | El código de una subcategoría de la categoría del producto (lista «Subcategorías»). |
| Marca (código) | No (vacía: no cambia) | Un valor de la lista | Los de la hoja «Listas válidas», columna «Marcas» (salen del ERP al bajar la planilla) | El código de una marca de la lista «Marcas». |
| Código de barras | No (vacía: no cambia) | Números (teléfono, CUIT, código postal o de barras) |  | EAN o UPC con su dígito verificador. Varios, separados por « \| ». |
| Stock mínimo | No (vacía: no cambia) | Número con coma decimal |  | Cantidad desde la que avisa que hay poco stock. |
| Comisión del vendedor (%) | No (vacía: no cambia) | Número con coma decimal |  | Entre 0 y 100. |
| Activo | No (vacía: no cambia) | Un valor de la lista | SI, NO | SI: se vende. NO: deja de venderse (no se borra). Para volver a venderlo necesita un precio de venta. |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

## Cambiar precios de productos

Planillas de productos › «Cambiar precios»: el costo con IVA y el precio de venta base, todo junto o nada.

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

Planillas de productos › «Cargar el stock»: el stock contado de los productos activos. El producto queda con lo contado y la diferencia se registra como un ajuste de stock, fila por fila.

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Id | Referencia | Número entero |  | De referencia: no la cambies. |
| Código | Referencia | Texto |  | De referencia. En el CSV podés agregar una fila al final con solo el código y el stock contado: el producto se busca por su código. |
| Producto | Referencia | Texto |  | De referencia: no la cambies. |
| Stock actual | Referencia | Número entero |  | De referencia: el stock que tenía el producto al descargar la planilla. |
| Stock contado | No (vacía: no cambia) | Número entero |  | Las unidades que contaste: un número entero, 0 o más. El producto queda con ese stock y se registra la diferencia como un ajuste de stock. Vacía: el stock no cambia. |
| Control (no modificar) | Sí, tal como se bajó | Firma del ERP |  | La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta. |

## Dar de alta

Planillas de cada maestro › «Dar de alta con una planilla»: se baja vacía, un registro nuevo por fila, todo junto o nada. Un código, CUIT o documento que ya existe es un conflicto en su fila (la planilla no modifica lo que ya existe). La planilla de las filas para corregir trae al final «Qué hay que corregir», que al subirla no se lee.

### Categorías

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Código | Sí | Hasta 20 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo (por ejemplo CAT-01) |  | No se puede repetir: si ya hay una categoría con ese código, la fila no se crea. |
| Nombre | Sí | Texto de hasta 100 caracteres |  |  |
| Descripción | No | Texto de hasta 500 caracteres |  |  |
| Categoría padre (código) | No | El código de una categoría principal | Los de la hoja «Listas válidas», columna «Categorías» (salen del ERP al bajar la planilla) | Vacía: es una categoría principal. Con un código: es una subcategoría de esa categoría, que ya tiene que estar en el ERP o en otra fila de esta planilla. |

### Marcas

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Código | Sí | Hasta 20 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo (por ejemplo CAT-01) |  | No se puede repetir: si ya hay una marca con ese código, la fila no se crea. |
| Nombre | Sí | Texto de hasta 100 caracteres |  |  |
| Descripción | No | Texto de hasta 500 caracteres |  |  |
| País de origen | No | Texto de hasta 100 caracteres |  |  |

### Proveedores

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| CUIT | Sí | 11 números, con o sin guiones |  | Tiene que ser un CUIT real, con su dígito verificador correcto: el provisional (00000000000) no se acepta en la planilla (ese proveedor se da de alta desde su pantalla). No se puede repetir: si ya hay un proveedor con ese CUIT, la fila no se crea. |
| Razón social | Sí | Texto de hasta 200 caracteres |  |  |
| Nombre de fantasía | No | Texto de hasta 200 caracteres |  |  |
| Email | No | Una dirección de email, de hasta 100 caracteres |  |  |
| Teléfono | No | Con código de área, por ejemplo 011 4567-8900 |  |  |
| Dirección | No | Texto de hasta 300 caracteres |  |  |
| Ciudad | No | Texto de hasta 100 caracteres |  |  |
| Provincia | No | Texto de hasta 100 caracteres, solo letras |  |  |
| Código postal | No | Cuatro números o el código nuevo (por ejemplo B1638) |  |  |
| Contacto | No | El nombre de la persona de contacto, solo letras |  |  |
| Aclaraciones | No | Texto de hasta 2.000 caracteres |  |  |

### Productos

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Código | Sí | Hasta 50 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo |  | No se puede repetir: si ya hay un producto con ese código, la fila no se crea. |
| Nombre | Sí | Texto de hasta 200 caracteres |  |  |
| Descripción | No | Texto de hasta 1.000 caracteres |  |  |
| Categoría (código) | Sí | El código de una categoría principal activa | Los de la hoja «Listas válidas», columna «Categorías» (salen del ERP al bajar la planilla) | Lista «Categorías». |
| Subcategoría (código) | No | El código de una subcategoría de la categoría de la fila | Los de la hoja «Listas válidas», columna «Subcategorías» (salen del ERP al bajar la planilla) | Lista «Subcategorías». |
| Marca (código) | Sí | El código de una marca activa | Los de la hoja «Listas válidas», columna «Marcas» (salen del ERP al bajar la planilla) | Lista «Marcas». |
| Alícuota de IVA (código) | Sí | El código de una alícuota activa (por ejemplo IVA_21) | Los de la hoja «Listas válidas», columna «Alícuotas de IVA» (salen del ERP al bajar la planilla) | Lista «Alícuotas de IVA». |
| Costo con IVA | No | Importe con hasta 2 decimales, sin separador de miles (por ejemplo 15000 o 15000,50) |  | Lo que se le paga al proveedor, con IVA. Vacía: 0 (se carga después con la planilla de precios o en la pantalla del producto). |
| Precio de venta | Sí | Importe con hasta 2 decimales, sin separador de miles (por ejemplo 15000 o 15000,50), mayor que cero |  | El precio de venta base, con IVA. |
| Stock mínimo | No | Un número entre 0 y 999999,99 |  | Vacía: 0. El stock arranca en 0: se carga después con una compra o un ajuste de stock. |
| Requiere número de serie | No | SI o NO | SI, NO | Vacía: NO. |

### Clientes

| Columna | Obligatoria | Formato | Valores válidos | Notas |
|---|---|---|---|---|
| Tipo de documento | Sí | Uno de la lista: DNI, LE, LC, CI, PASAPORTE, EXTRANJERO, CUIT, CUIL, CDI | DNI, LE, LC, CI, PASAPORTE, EXTRANJERO, CUIT, CUIL, CDI | Lista «Tipos de documento». |
| Número de documento | Sí | Según el tipo: DNI, 7 u 8 números; LE, de 1 a 8 números; LC, de 1 a 8 números; CI, hasta 20 letras o números; Pasaporte, de 3 a 20 letras o números; Doc. extranjero, de 3 a 20 letras o números; CUIT, 11 números con el dígito verificador correcto; CUIL, 11 números con el dígito verificador correcto; CDI, 11 números |  | Con o sin puntos. No se puede repetir con su tipo: si ya hay un cliente con ese documento, la fila no se crea. |
| CUIL/CUIT | No | 11 números con su dígito verificador |  | Con DNI, LE o LC tiene que contener el número de documento. Con CUIT, CUIL o CDI como tipo de documento, dejala vacía: es el mismo número. |
| Apellido | Sí | Solo letras, hasta 100 caracteres |  |  |
| Nombre | Sí | Solo letras, hasta 100 caracteres |  |  |
| Domicilio | Sí | Calle y número, hasta 200 caracteres |  |  |
| Localidad | No | Texto de hasta 100 caracteres |  |  |
| Provincia | No | Solo letras, hasta 100 caracteres (por ejemplo Buenos Aires, CABA, Córdoba) |  |  |
| Código postal | No | Cuatro números o el código nuevo (por ejemplo B1638) |  |  |
| Teléfono | No | Con código de área, por ejemplo 011 4567-8900 |  |  |
| Teléfono alternativo | No | Con código de área |  |  |
| Email | No | Una dirección de email, de hasta 100 caracteres |  |  |
| Condición frente al IVA | Sí | Una de la lista: Consumidor Final, Responsable Inscripto, Responsable Monotributo, IVA Exento | Consumidor Final, Responsable Inscripto, Responsable Monotributo, IVA Exento | Lista «Condición frente al IVA». |
| Fecha de nacimiento | No | Día/mes/año, por ejemplo 25/05/1965 |  | Entre el 01/01/1900 y hoy. |
| Observaciones | No | Texto de hasta 500 caracteres |  |  |
