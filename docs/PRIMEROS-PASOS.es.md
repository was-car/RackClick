# Primeros pasos con RackClick · fuentes 52

Si Windows PowerShell 5.1 falla al extraer la referencia RC9 en una ruta larga, elige una carpeta corta para el clon, por ejemplo `C:\src\RackClick`.

**[English](FIRST-STEPS.en.md) · [Deutsch](ERSTE-SCHRITTE.de.md) · [Español](PRIMEROS-PASOS.es.md)**

2 de diciembre de 2026. Esta guía permite probar la interfaz actual con **50 empresas ficticias**. No requiere una cuenta de GitHub, una base PostgreSQL previa ni credenciales de otro servidor. Los números de las capturas señalan controles reales del recorrido; no son pasos ejecutados automáticamente.

## 1. Elegir el recorrido

| Quieres | Usa |
|---|---|
| Ver los cambios actuales del esquema 52 y recorrer 50 clientes | Esta demo de fuentes en Windows x64, en una sesión normal. |
| Probar el instalador Windows Server histórico Online20 | Su [manual propio](INSTALACION20-PASO-A-PASO.md), esquema 48. No incluye todas las funciones nuevas del 52. |
| Actualizar un servidor con datos o desplegar en producción | Un paquete y procedimiento de actualización revisados para esa instalación. Esta demo no actualiza servidores. |

La demo usa HTTP sólo en `127.0.0.1`, desactiva expresamente MFA y no instala servicios ni abre el cortafuegos. Mantén su dirección en el propio equipo. El MFA nativo requiere el despliegue Windows, HTTPS y su almacén de claves; aquí no se ensaya.

## 2. Preparar Windows y abrir PowerShell

Necesitas Windows x64, Internet, [Git para Windows](https://git-scm.com/downloads/win) y [Python 3.12 o posterior](https://www.python.org/downloads/windows/) con el lanzador `py`. Los binarios PostgreSQL para Windows necesitan el [Visual C++ x64 oficial de Microsoft](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170). Instalar ese requisito puede pedir administrador y reinicio; después abre la demo desde una **sesión normal, no elevada**.

1. Pulsa **Inicio**, escribe **Windows PowerShell** y ábrela con un clic normal. No elijas «Ejecutar como administrador».
2. Comprueba los requisitos:

```powershell
git --version
py -3 --version
```

3. Usa una carpeta nueva. Este ejemplo conserva cualquier carpeta que ya exista:

```powershell
$ErrorActionPreference = 'Stop'
$carpetaRackClick = Join-Path $env:USERPROFILE 'RackClick_Prueba52'
if (Test-Path -LiteralPath $carpetaRackClick) {
    throw 'La carpeta ya existe. Consérvala y elige otro nombre.'
}
git -c core.longpaths=true clone https://github.com/was-car/RackClick.git $carpetaRackClick
if ($LASTEXITCODE -ne 0) { throw 'La descarga no terminó correctamente.' }
Set-Location -LiteralPath $carpetaRackClick
```

No pongas tokens o contraseñas en la URL de Git. La descarga actual del repositorio es pública.

## 3. Preparar las herramientas fijadas y compilar

Desde la misma consola, en la raíz del clon:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
& .\tools\windows\Initialize-Toolchain.ps1 -Component @('dotnet','postgresql','node')
py -3 -B .\tools\start_demo50.py --build-only
if ($LASTEXITCODE -ne 0) { throw 'La compilacion fallo; conserva el diagnostico privado.' }
```

La política sólo cambia para esa consola. El auxiliar adquiere herramientas oficiales con los hashes fijados. La compilación usa los locks y crea salidas privadas nuevas bajo `.local`; no cambies `global.json`, versiones o comprobaciones de integridad para forzarla. No necesitas instalar manualmente otro SDK o Node global.

**Esperado:** código de salida 0 y una publicación de demo lista. Las descargas y el primer build pueden tardar; no hay una promesa de duración. Los logs/binlogs son privados y no deben copiarse a GitHub.

## 4. Comprobar y abrir los 50 clientes

Primero realiza una comprobación breve y automática:

```powershell
py -3 -B .\tools\start_demo50.py --smoke
if ($LASTEXITCODE -ne 0) { throw 'La comprobacion fallo. No continuar ni repetir cargas manualmente.' }
```

**Esperado:** la comprobación confirma 50 clientes, datos servidos y MFA desactivado; detiene sus procesos al acabar. No utiliza una instalación existente.

Para el recorrido interactivo:

```powershell
py -3 -B .\tools\start_demo50.py
```

La consola comunica una URL como `http://127.0.0.1:puerto` y la ubicación de **ACCESO-PRIVADO.json**. Abre ese archivo localmente con Bloc de notas: contiene el acceso generado para esa ejecución. No existe una contraseña común. No publiques el archivo ni hagas una captura de su contenido.

Abre la URL de **esa misma ejecución** en Edge o Chrome del mismo equipo. Elige español en el formulario de acceso y usa los datos del archivo privado. Mantén PowerShell abierta.

![Lista de clientes con flechas numeradas](images/guide51/01-clients-es.png)

1. **Todos los clientes** vuelve al listado de clientes disponibles en tu ámbito.
2. Abre una tarjeta para entrar en la infraestructura de ese cliente.
3. El selector de idioma cambia la interfaz; no traduce los nombres de las empresas.

La demo ya cargó los ejemplos. No vuelvas a pulsar **Cargar 50 clientes**: sólo está disponible con inventario vacío. Sus empresas ficticias tienen 17 nombres ingleses, 17 alemanes y 16 españoles. El conjunto contiene 180 racks, 1563 equipos, 20665 puertos y 2207 conexiones.

## 5. Abrir un rack y reconocer sus caras

Entra en un cliente, pulsa **Gestionar infraestructura** cuando corresponda y abre un rack de su sala. Puedes desplegar la información de ubicación sin perder la vista principal del rack.

![Rack y controles de cara](images/guide51/02-rack-es.png)

1. El rack seleccionado pertenece al cliente y ubicación actuales.
2. **Frontal / Trasera** muestra los conectores guardados para cada cara; un número repetido en otra cara no es el mismo puerto.
3. Las herramientas de inventario permiten consultar, editar y exportar el ámbito seleccionado.

Los dibujos muestran equipos, bandejas, puertos y relaciones de montaje. Sus indicadores no son telemetría y no comprueban que un equipo físico esté encendido.

## 6. Buscar equipos sin una lista interminable

En un rack, pulsa **Añadir hardware de referencia**. Escribe un fabricante o modelo en **Perfil de referencia**, por ejemplo `Fortinet`, `Aruba`, `Synology`, `FRITZ` o `DrayTek`. Selecciona un resultado y revisa sus datos.

![Búsqueda del catálogo y resultados filtrados](images/guide51/03-catalogue-es.png)

1. El campo de búsqueda contiene `FRITZ` y abre resultados filtrados en un desplegable, no una lista permanente de todos los modelos.
2. El nombre del modelo aparece en el primer resultado; compruébalo antes de elegir.
3. La línea pequeña identifica el SKU o clave y la revisión del resultado. El catálogo actual tiene 884 revisiones para 877 modelos distintos; incluye la selección original de 506.

Después de elegir un modelo, revisa destino, dimensiones y montaje. Un equipo de sobremesa puede necesitar una bandeja compatible con alojamiento libre.

Para este primer recorrido puedes pulsar **Cancelar** después de revisar: elegir una plantilla no guarda un equipo. Para crearlo, proporciona nombre y destino válidos y espera la confirmación del servidor. Si faltan espacio o soporte compatibles, no se guarda por el mero hecho de seleccionar el modelo.

## 7. Documentar un cable con Click–Click

Usa únicamente los datos sintéticos. Localiza dos puertos **libres y compatibles**, preferentemente en dos equipos distintos. El primer clic selecciona el origen; el segundo solicita guardar la conexión. Un puerto ocupado, deshabilitado o defectuoso no equivale a uno libre; los reservados exigen confirmación.

![Extremos y trazado de un cable existente inspeccionado](images/guide51/04-ports-es.png)

1. Puerto de origen del cable mostrado.
2. Puerto de destino del mismo cable.
3. Trazado resaltado del cable existente que se está inspeccionando. La captura no muestra la creación de otra conexión.

Para crear un cable nuevo, usa los dos puertos libres y compatibles indicados arriba y espera **Guardado por el servidor** antes de recargar. Si hay conflicto o resultado incierto, conserva la operación y consulta su resultado; no crees otro cable para eludirlo.

Una edición normal se aplica al cliente seleccionado y autorizado, no a todos los clientes. **Deshacer/Rehacer** sólo se ofrece para operaciones admitidas y elegibles tras los controles del servidor; no restaura a ciegas un estado anterior sobre cambios de otro usuario.

## 8. Descargar una copia antes de terminar

Abre **Usuarios → Datos y copias de inventario**. Pulsa **Crear copia de inventario**, espera el recibo y después **Descargar copia de inventario verificada**. Localiza el archivo descargado y consérvalo fuera de la carpeta de la demo.

![Panel de copias de inventario](images/guide51/05-inventory-backups-es.png)

1. El panel distingue datos de inventario de la administración de cuentas.
2. Crear la copia captura el inventario confirmado de todos los clientes autorizados por esta operación global.
3. El recibo y la verificación preceden a la descarga. El JSON contiene inventario, no cuentas, sesiones, MFA, plantillas privadas ni la configuración de Windows.

Para exportar sólo un cliente, abre su herramienta **JSON de inventario**, reconoce el contenido, pulsa **Preparar JSON actual** y después **Descargar JSON confirmado**. Los CSV/XLSX/SVG disponibles son informes o intercambios con su propio alcance, no copias completas del servidor.

## 9. Distinguir restauración por cliente y global

- **Un cliente:** en **Importar JSON a este cliente**, comprueba el UUID de destino, la estrategia de identidades, el impacto y su rescate. Reemplazar conserva los demás clientes y exige los permisos correspondientes; ser técnico no otorga por sí solo todos esos permisos.
- **Todos los clientes:** en administración despliega **Reemplazar inventario global desde copia nativa**. Selecciona una copia nativa y pulsa **Crear vista previa global**. La vista previa todavía no restaura.

![Vista previa global sin aplicar](images/guide51/06-global-preview-es.png)

1. **Impacto para cada cliente** distingue coincidentes, nuevos y ausentes. Un cliente actual ausente conserva ficha/nombre/seguridad, pero su inventario quedaría vacío al confirmar.
2. Descarga y localiza el rescate global verificado antes de considerar un reemplazo.
3. La aplicación requiere reconocimiento y el texto exacto `REPLACE GLOBAL INVENTORY`. **No es necesario aplicarla para conocer la interfaz**: termina con **Cerrar esta vista previa confirmada localmente**.

No utilices una restauración global para corregir sólo un cliente. El [manual de restauración global y por cliente](P05-RESTAURACION-GLOBAL-Y-POR-CLIENTE.md) detalla permisos, conflictos, recibos y cancelación. Las [herramientas de inventario](P05-HERRAMIENTAS-RC9-126-131.md) explican instantáneas y recuperación.

## 10. Cerrar y volver otro día

Regresa a PowerShell, pulsa **Ctrl+C** una vez y espera la parada. Sólo se detienen los procesos creados por esa ejecución. Los archivos del laboratorio se conservan; **la siguiente ejecución crea otra demo nueva**, no reabre automáticamente tus cambios anteriores. Descarga la copia de inventario antes de cerrar si quieres conservarlos para una restauración posterior revisada.

| Si ocurre esto | Qué hacer |
|---|---|
| Falta `git` o `py` | Instalar la herramienta oficial y abrir otra PowerShell normal. |
| El script rechaza una consola elevada | Cerrar esa consola y usar Windows PowerShell sin administrador. |
| PostgreSQL no inicia | Comprobar Visual C++ y cualquier reinicio solicitado; conservar el diagnóstico privado. No apuntar la demo a otra base. |
| Falla un hash o hay archivos de build añadidos/modificados | Detenerse, conservar el resultado y reconstruir con las fuentes/locks correctos; no desactivar la comprobación. |
| La URL dejó de responder | Comprobar que la consola de esa ejecución sigue abierta; otro arranque utiliza otro laboratorio y puede usar otro puerto. |
| Un cambio no tiene confirmación | Consultar la operación original. No confundir «sin recibo» con cancelación o reversión. |

La instalación persistente, el acceso desde otros equipos, HTTPS, MFA nativo y la recuperación de PostgreSQL completo tienen procedimientos separados. La demo no es una actualización ni una adopción para producción.
