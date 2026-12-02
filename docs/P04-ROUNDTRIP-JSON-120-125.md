# Ida/vuelta JSON · inventario y procedencia

01.12.2026 · pasos120–125. Contrato técnico de la candidata, independiente de su instalación o de la aceptación final de Wascar. No se modifica D ni el laboratorio manual con50 clientes.

## Qué archivo elegir

| Archivo | Entrada normal admitida | Salida actual | Identidad y alcance |
|---|---|---|---|
| Proyecto RC9 `version:"0.8"` | Proyecto con racks y crossConns; mapeo explícito de cada rack a clientes nuevos | Inventario nativo convertido y original exacto separado | Los IDs legacy son opacos; la jerarquía se decide en el plan, nunca por homonimia |
| Rack RC9 `version:"0.8-rack"` | devs/conns y metadatos de ese rack | Inventario nativo convertido y original exacto separado | Un rack, sin reconstrucción del JSON RC9 actual |
| Rack RC9 legacy | Sin version; devs/conns | Igual que el anterior | No se adivina una versión ni una identidad a partir de gn |
| `RackClickInventory-v1` | Cliente, formatVersion1, scope customer | Cliente actual | UUID de la fuente y ocho colecciones;4MiB/100000 filas de salida |
| `RackClickInventory-v2` | Igual, formatVersion2 y features internalTopologyV1 | Cliente con pasos internos tipados | También se mapean IDs de nodos y sus referencias a puertos |
| `RackClickInventoryRack-v1/v2` | Rack, scope rack, closure connectedComponentV1 | Rack y su componente conectado | Cables con ambos extremos, montajes y antecesores completos; puede incluir otros racks/salas.4MiB/100000 filas de salida; fuente32MiB |
| `RackClickInventoryBackup-v1` | formatVersion1, schemaVersion48 | Copia global de inventario sin topología interna | Clientes con nombre, UUID, revisión y ocho colecciones |
| `RackClickInventoryBackup-v2` | formatVersion2, schemaVersion51 y features internalTopologyV1 | Copia global de inventario con topología interna |32MiB/500 clientes/100000 filas. No es copia de cuentas, MFA, PostgreSQL o configuración Windows |
| Original exacto de una etapa | Se archiva antes de convertir, dentro del límite de entrada32MiB | Descargar original exacto, con sus mismos bytes | UUID de etapa, SHA256 y longitud; sólo su actor con permisos globales actuales |
| CSV/XLS/HTML/SVG | No son entradas del importador de inventario | Informes/impresión | No son backups ni formatos de ida/vuelta |

Las versiones/perfiles nativos son cerrados: una clave estructural desconocida no se elimina silenciosamente para aceptar el archivo. Las extensiones pertenecen a properties; portGroups no tiene ese contenedor. Formato2 exige exactamente features:["internalTopologyV1"]. Una fuente no compatible puede conservarse en staging y descargarse, pero eso no autoriza su commit.

## Dos recorridos de identidad distintos

**Importar en clientes nuevos** genera UUID nuevos y guarda un identityMap explícito por plan. Dos clientes con el mismo nombre continúan siendo dos clientes. Grupos distintos pueden tener gn repetido; sus puertos se distinguen por UUID/grupo. La nueva revisión y el nombre destino explícito son diferencias admitidas. No se importa sobre un cliente existente ni se promete un merge.

**Restaurar inventario en un destino vacío** usa la copia global y conserva UUID, nombres y revisiones del inventario exportado. No sustituye cuentas, factores MFA o configuración del servidor. Una instalación con inventario existente se rechaza; no vaciarla para intentar la prueba. El operador necesita las capacidades globales del panel administrativo.

El comparador de pruebas sigue únicamente PK/FK conocidas y nodos de topología mediante el mapa. Compara los demás campos íntegros, incluidas propiedades anidadas, null y orden de arrays. Las colecciones de filas se comparan por identidad, no por el orden de SELECT. No se eliminan campos con nombre id/fecha ni se reemplazan cadenas UUID dentro de extensiones. Fechas de generación del archivo, nueva revisión y elección explícita del nombre cliente no se confunden con pérdida de inventario.

## Conservar también los metadatos globales del offline

El JSON actual de cliente/rack y la copia global nativa contienen inventario. **Por sí solos no transportan los metadatos globales del proyecto RC9 original.** Entre ellos pueden estar Systemhaus, logos, técnicos, historial, rackclickLocations, rackclickClientMeta y extensiones desconocidas de la raíz. Son contenido archivado; no configuran ni conceden permisos en el servidor destino.

Para trasladar todo ese contexto se conservan **el JSON actual y todos los originales de procedencia pertinentes** (dos archivos si hay un solo origen):

1. JSON actual nativo, exportado desde SQL después del commit y con su recibo/hash.
2. Cada archivo original exacto de sus etapas de importación, descargado aparte con UUID, hash y longitud. No asociarlo al actual por un nombre de cliente: registrar el UUID de etapa origen, UUID de operación/plan y ambos hashes.

El vínculo lo establece este protocolo contrastado y sus recibos; no hay una asociación automática nueva en SQL. Si falta un original pertinente, no se puede afirmar conservación del contexto completo.

El panel permite descargar el original de la etapa/plan/recibo actualmente mostrado; no ofrece un catálogo global de todas las procedencias. Descárguelo antes de cerrar esa referencia. Una etapa histórica requiere conservar su UUID y consultar la ruta autorizada con el actor propietario y permisos actuales, o disponer de la copia exacta ya guardada. Si no se puede recuperar un original pertinente, este protocolo no demuestra el contexto completo. No se concede acceso a etapas ajenas por ser administrador.

En el destino nuevo, importar el JSON actual mediante preview/mapeo/commit. Archivar además el original exacto con staging y verificar su descarga/hash; **no hacer un segundo commit de ese original**, que duplicaría clientes. Registrar el nuevo UUID de etapa y el vínculo documental de los dos archivos. El resultado combina inventario actual y contexto original archivado; no dice que el original incorpore cambios posteriores. El original y el recibo siguen protegidos por permisos globales y actor, aunque el inventario convertido se consulte por cliente.

Copiar la raíz global del proyecto dentro de cada rack expondría información de otros clientes. Esa propuesta preliminar se descartó antes de implementar. Una futura cápsula única que reúna ambos contenidos con export/import globales sería otro formato y otra revisión; este lote no la anuncia ni cierra el paquete de campo P06.

## Extensiones locales y edición

Los desconocidos de rack/equipo/puerto/conexión RC9 se guardan en properties. El alias rc9OriginalId conserva el ID exportable legacy. Si el origen usa ya esa clave, el objeto completo de desconocidos se conserva primero bajo rc9PreservedSourceFields, incluido el valor original de esa misma clave si lo había. El alias generado no destruye el valor aportado. El hint local rackclickLocation queda como dato; la ubicación efectiva procede del mapeo explícito.

En una edición, los campos conocidos cambian por los comandos existentes. Un patch de properties mezcla objetos recursivamente y conserva hermanos no mencionados. Un array, escalar o null explícito sustituye sólo esa clave; null es dato, no orden de borrado. La topología tipada se edita por su comando propio, no como una extensión arbitraria. El límite8KiB UTF8 se aplica a las propiedades finales, incluida la procedencia; no se truncan datos para aceptar el archivo.

## Verificación y límites

48/48 pruebas nuevas y118/118 de regresión pertinente pasan sobre la candidata51-P04-01. Su alcance y la revisión independiente se registran en [los resultados del lote](../evidence/s1-20261201/p04-120-125/RESULTADOS.md). El plan de trabajo es [PLAN-P04-PASOS-120-125.md](PLAN-P04-PASOS-120-125.md). El cierre técnico requiere además dictamen distinto; la aceptación de Wascar permanece separada. Los ensayos se realizan en bases sintéticas independientes, sin tocar D, otras VM o la sesión manual de Wascar. No equivalen a instalación limpia, reinicio Windows, TLS/MFA del servicio ni aceptación visual personal.
