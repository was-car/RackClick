# Revisión independiente · fichas de inventario, ronda1

02.12.2026 · Revisor `/root/p05_global_review`, distinto del autor. Sólo lectura de producto/autoría; informe y sondas documentales propios.

## Resultado

Las43 fichas contienen181 campos,197 acciones y161 estados. Las630 referencias corresponden a541 sitios AST únicos; todos existen y los33 módulos referenciados conservan las huellas del AST. Los54 `fieldInstanceIds` y19 `operationDefinitionIds` están enlazados. Estos números **no bastan para aceptar la semántica**: se reproducen agrupaciones erróneas y una validación incorrecta. Autor avisado con las ubicaciones; corrección en curso. No se acepta todavía cobertura total.

### INV-DOC-01 · P2 · Añadir y retirar grupos se describen como seleccionar una fila

Dos fichas agrupan acciones opuestas bajo una explicación de selección:

- `ManualPortGroups`, acción clave `InventoryCatalogFields.jsx:11:737`, enlaza también `:11:883`. El primero elimina del borrador el grupo indicado mediante `form.groups.filter`; el segundo añade `{type:'rj45',count:1,name:'',prefix:''}`. La ficha dice «Seleccionar la fila/objeto ... para ver su detalle» y que «se fija una selección concreta».
- `InventoryPanel`, acción clave `InventoryPanel.jsx:214:1665`, enlaza también `:214:1821`. El primero retira el grupo del borrador y el segundo añade uno con `retainedPortIds:[]` y `addCount:1`. Reciben la misma explicación de selección.

No son clicks equivalentes por repetirse en una lista. Deben explicar por separado añadir/retirar, valores iniciales, efecto sobre el borrador y revisión de puertos/cables antes de guardar. La existencia de ambos enlaces y un resultado genérico no los documenta correctamente.

### INV-DOC-02 · P2 · Agrupación por palabras del handler cambia lectura/visibilidad por envío o selección

Contraejemplos concretos comunicados al autor:

- `HardwareProfilePicker`, acción `:21:9`, agrupa el contenedor `onBlur` que cierra el desplegable/restablece índice activo con el `li :26:34` que ejecuta `choose(profile)`. Ambos están descritos como elegir un objeto. Salir del control no elige un modelo.
- `InventoryJsonExport.jsx:82:3` sólo ejecuta `setExpanded(value=>!value)`; su ficha dice seleccionar una fila/objeto. Es plegar/desplegar el panel, sin elegir una exportación.
- El autor detectó además `InventoryCatalogBrowser.jsx:20:420`, `data-catalog-retry`, descrito como reenviar intención idempotente. El nodo AST confirma `setRetry` para repetir la lectura del catálogo; no es reintento de POST de inventario.
- `InventoryPanel.jsx:241:100`, `showHierarchy`, está agrupado con editores bajo «Abrir el editor». La llamada abre la jerarquía; no inicia por sí misma edición. Los otros sitios del grupo sí abren editores concretos.

Se revisaron las agrupaciones de selección y las acciones de reintento/edición/creación contra sus handlers AST. No toda agrupación es incorrecta: botones y envío de un mismo formulario, nodos repetidos por objeto y variantes expresamente descritas pueden compartir ficha. Lo que debe preservarse es el efecto real del callback, no una coincidencia léxica de su nombre.

### INV-DOC-03 · P2 · Retirar un paso y vaciar todos los pasos comparten un alcance individual

`InternalTopologyEditor`, acción `InventoryInternalTopology.jsx:18:538`, enlaza también `:19:455`. El primero retira un nodo por ID; `data-internal-clear` reemplaza `topology.nodes` por `[]`. La ficha sólo explica retirar la fila/grupo/paso identificado y añade una nota de repetición por objeto. Deben distinguirse retirada individual y vaciado completo, con su confirmación de retiradas al guardar.

Las altas de pasos pasivos y AC también comparten ficha: la primera sólo se ofrece sin perfil de hardware; la segunda requiere puertos `power` con roles inlet y outlet. Ambas respetan el límite256. Esas variantes de disponibilidad deben quedar expresas aunque puedan conservar una introducción común. Los pasos AC documentales no acreditan circuito energizado; la referencia sí conserva ese límite.

### INV-DOC-04 · P2 · Se exige nombre no vacío donde un grupo admite vacío

`ManualPortGroups` campo `:11:514`, el nombre del grupo en `InventoryPanel :214:416`, y `InventoryPrivateTemplateEditor/data-config-group-name` reutilizan el texto «Introduce un nombre no vacío» del nombre de dispositivo/plantilla.

El grupo tiene otro contrato. `InventoryDevices.cs:114` usa `InventoryJson.Text(input,"name",100)`, y `InventoryJson.cs:59–63` devuelve explícitamente la cadena vacía sin rechazarla. Las plantillas validan `freeText(g.name,100)` (`private-templates.ts:10,20`), no `validPrivateTemplateName`; sus valores iniciales también contienen `name:''`.

Distinguir nombre obligatorio de la plantilla/dispositivo de nombre opcional del grupo. Conservar su límite y reglas de caracteres según el contexto, sin inventar una obligatoriedad.

### INV-DOC-05 · P3 · La ficha CSV hereda una condición de un modo de reemplazo inexistente allí

`InventoryCsvImport.permissions` termina «Reemplazar exige también inventory.delete del destino» en los tres idiomas. Es una condición del reemplazo de inventario por cliente, no un modo del importador CSV del rack. La propia ficha explica correctamente que CSV conecta extremos existentes y no crea equipos. Retirar esa cláusula o remitir expresamente al flujo separado para no sugerir que el CSV ofrece reemplazo de cliente. Las cinco capacidades globales del importador y los permisos del cliente se mantienen; no se propone relajarlos.

## Integridad del universo y pendientes explícitos

Sonda Python propia sobre `surface.json` y las fichas:

| Dominio | Enlazado en inventario | Total AST | Límite |
|---|---:|---:|---|
| Sitios JSX |541 únicos /630 referencias|—|Todos conocidos, huellas33 módulos exactas|
| Instancias de campos |54|54|Conjunto completo, sin IDs desconocidos|
| Definiciones de operación |19|19|Conjunto completo, sin IDs desconocidos|
| Descriptor IDs, incluidas expansiones |36|42|Seis sin vínculo en esta fotografía|
| Llamadas de fábricas |59|64|Dos de administración y tres de montaje fuera de esta ficha|

Descriptores todavía sin vínculo en esta fotografía: `InventoryPanel.jsx:58:47`, `:59:47`; `InventoryPrivateTemplateEditor.jsx:42:5541`; `InventoryPrivateTemplates.jsx:29:431`; `private-template-config-editor.ts:5:262`, `:6:362`. Corresponde al coordinador contrastarlos como definición/objeto auxiliar o contrato y ligarlos o clasificarlos explícitamente. No se asume que cada literal sea un control visible nuevo.

Las llamadas de fábrica no ligadas aquí son `AdminGroupRelations.jsx:49:301`, `:49:782` y `MountedPhysicalRack.jsx:56:58`, `:63:298`, `:67:226`. Autor y coordinador ya identificaron esas rutas. No deben desaparecer silenciosamente del denominador ni convertirse por conteo en funciones instaladas.

## Otros contrastes útiles y límites

Se contrastaron montajes de sobremesa/sharedU/vertical0U, selectores de rack/sala/soporte, puertos por grupo/UUID, máscaras de retención y alta de puertos, campos de estado/PoE/vatios/cara/rol, archivo y literal de importación por cliente, topología pasiva/AC y operaciones de exportación. Se preservan en las fichas inspeccionadas: ID distinto de número visible; radio/IDC no equivalentes a RJ45; vacíos PoE desconocidos distintos de cero; nombres propios sin traducción; datos de inventario separados de seguridad/MFA; reservas no habilitan un puerto averiado; y el resultado de servidor distinto de iniciar una descarga.

Fuentes principales: `InventoryCatalogFields.jsx`, `HardwareCreationFields.jsx`, `HardwareProfilePicker.jsx`, `ConnectionBatchFields.jsx`, `MountedPhysicalRack.jsx`, `InventoryPanel.jsx`, `InventoryInternalTopology.jsx`, `InventoryClientImport.jsx`, `InventoryCsvImport.jsx`, `InventoryJsonExport.jsx`, `InventoryRackJsonExport.jsx`, `InventoryPrivateTemplateEditor.jsx`, `InventorySharedTemplates.jsx`, `InventorySnapshots.jsx`; validadores `InventoryJson.cs`, `InventoryDevices.cs`, `private-templates.ts`, `InventoryImport.cs`, `InventoryCsvImport.cs`, `InventoryClientImport.cs`.

Ejecutado: lectura de código/JSON; cruce puro de referencias contra AST; SHA256 de módulos; inspección de callbacks y validadores. No se ejecutó producto, React, servidor, DB, build, servicio, VM, mantenimiento de claves ni importación. No se abrió material privado de usuarios. Las conclusiones son documentales/estáticas. La prueba real, el HTML final y la aceptación del usuario son ámbitos separados.

| Referencia inicial | SHA256 |
|---|---|
| `docs/manual/reference/inventory-contracts.json` | `c89d34095777b063acba088018705342dbe365d11d2ddd073ffd726b1f102ba5` |
| `docs/manual/reference/surface.json` | `eef8bdd55317b154e620e643bcaee881cd2ea56d4338cd38cd13530002c0d38a` |

P = `C:/RackClick_SVR/.local/github-update-20261202/repository`. Se conserva esta ronda aunque el autor corrija concurrentemente. Gate de cobertura total no aceptado; sin crédito en ledger.
