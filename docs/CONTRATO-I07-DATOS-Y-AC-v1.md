# Contrato I-07 · datos y alimentación AC · v1

01.12.2026. **Alcance elegido por Wascar: opciones1+2**, [decisión](DECISION-I07-DATOS-Y-AC-01-12-2026.md). Contrato de implementación autorizado por esa elección; decisiones técnicas siguientes del coordinador, contrastadas con arquitectura/network. No acredita ejecución o adopción por estar escrito.

## Alcance e invariantes

Ruta pasiva de datos completa y relaciones internas de alimentaciónAC documentadas. Conservar D/VM/QA previa, Click-Click, UUID/cables y reglas externas, idiomasEN/DE/ES. PoE/suministro/voltaje/fases/protección/conmutación no se infieren. No simulación eléctrica ni bridge de datos entre interfaces activas. No actualizaciones automáticas de dependencias, GitHub o instalaciones.

El terminal sigue siendo `inventory_port.id`. Un puerto admite una conexión externa. Un paso interno no es otro cable, no libera ese UNIQUE y no se deduce de `face` o `gn`. Las identidades de nodo son UUID dentro del aparato/ámbito; etiquetas/nombres nunca son autoridad.

## Persistencia y compatibilidad

Ruling: reutilizar `inventory_device.properties` con una **clave reservada tipada** `rackclickInternalTopologyV1`, sin cambiar columnas ni tablas del diario49. Razón: el diario nativo, compensación y transporte ya conservan properties; tres tablas nuevas exigirían otro perfil cerrado y compatibilidad del historial. La propiedad representa una relación distinta de los cables, validada tanto en C# como por PostgreSQL. No es un campo libre que active autoridad por aparecer en un archivo.

Migración051 aditiva: preflight exige que **ningún** dispositivo previo contenga esa clave. Cualquier colisión rechaza toda la migración sin borrar/renombrar/interpretar datos; no hay adopción automática de campos legados. Con51, todos los patches genéricos de `properties` rechazan la clave reservada, incluso null. Sólo la entrada tipada de dispositivo, el remapeo de duplicación y la importación de formato nuevo validado pueden establecerla. Importaciones antiguas no la promueven.

Validación nativa diferida de devices/ports/grupos: JSON cerrado, IDs/ámbito/aparato/tipos/roles y unicidad de terminal entre todos los nodos. Reducir, borrar o retipar un puerto relacionado requiere retirar explícitamente los nodos incidentes primero; el rechazo conserva operación/revisión/auditoría. Eliminar el aparato lleva sus nodos en la misma fila y journal. No borrar referencias silenciosamente para hacer pasar un grupo.

Budget propuesto:256 nodos,512 terminales totales por dispositivo, layout65536bytes; propiedades ordinarias conservan8192bytes separadamente. El request HTTP conserva su límite existente16KiB: el mapa de catálogo se genera por servidor desde una petición pequeña; una petición manual demasiado grande se rechaza sin efectos. No ampliar globalmente el presupuesto del servidor.

## Documento tipado

Entrada de `device.update`: `internalTopology`, además de los campos existentes, con una de estas dos formas excluyentes:

```json
{"version":1,"nodes":[
  {"id":"UUID","kind":"data","name":"Acoplador 1","source":"manual","ports":["UUID-A","UUID-B"]},
  {"id":"UUID","kind":"ac","name":"Distribución declarada","source":"manual","inputs":["UUID-IN"],"outputs":["UUID-OUT-1","UUID-OUT-2"],"selection":"unknown"}
]}
```

```json
{"fromCatalog":true}
```

Almacén siempre canónico `version:1/nodes`; `{fromCatalog:true}` se resuelve en servidor mediante revisión sellada exacta y los UUID de grupos/puertos presentes. No toma el mapa desde `declaredPassthrough` libre del navegador. Si ya hay nodos se rechaza409/internal_topology_exists, evitando reemplazo oculto. Vaciar es una intención explícita `{version:1,nodes:[]}` con confirmación visible del cambio.

`id` UUID no vacío y único dentro del documento. `name` validado como dato literal, máximo120caracteres. Campos adicionales, duplicados, arrays/IDs inválidos y versiones desconocidas se rechazan. Source`catalog` sólo para pares exactos de un hardware con correspondencia sellada; source`manual` en datos sólo para aparato genérico explícitamente documentado como pasivo. Un hardware activo sin mapa no puede declararse pasivo por su nombre. AC se declara manualmente: la cantidad de inlets/outlets del modelo no crea la distribución.

### Datos1:1

Dos puertos distintos del mismo dispositivo. Matriz inicial cerrada: RJ45/RJ45 (incluye aliasPoE conservandoUUID) y RJ45/IDC en ambas direcciones sólo como terminación interna declarada. No permitir RJ45/IDC como cable externo. Son las correspondencias positivas comprobadas del catálogo actual. Óptica/REVConnect/IPC sin correspondencia adoptada termina como no documentada; no se convierte por analogía en un paso. Su ampliación exige hechos y revisión propios, sin retirar el alcance general por silencio.

Un terminal no pertenece a dos nodos internos. Catálogo: parejas por claves físicas/grupos de la revisión y ordinal declarado, nunca por nombre o gn suelto. Generic: decisión explícita del editor, marcada manual y no como certificación de fabricante.

### AlimentaciónAC

Nodo de distribución/dependencia documentada con1–8inputs y1–256outputs, todos distintos, mismo aparato/ámbito. Puertos tipo`power` y roles `inlet` parainputs / `outlet` paraoutputs; no `power_dc` ni roles sin especificar. Un terminal pertenece a un solo nodo; un input puede alimentar varias salidas dentro de ese nodo.

`selection:"unknown"` obligatorio. Dos inputs de ATS son alternativas, **no** una unión eléctrica entre fuentes. El trazadoAC es dirigido: aguas arriba se pasa de una salida a los inputs candidatos; nunca de un input a otro. Aguas abajo se pasa de un input a outputs; no se elige una fuente activa. En UPS sólo se afirma la dependencia declarada; batería, bypass y conversión siguen desconocidos. Etiqueta siempre `energization:not_verified` y `activeFeed:not_determined`.

## Lectura y trazado

`GET /api/v1/customers/{customerId}/inventory/trace?portId=UUID&mode=data|ac-upstream|ac-downstream`, If-Match/ETag según la revisión de inventario actual. Reutiliza `ReadAuthorizedSnapshot`: mismo orden de locks/sesión/permisos, snapshot coherente y revalidación antes de entregar. Sin lectura del cliente/origen:404; edición requiere inventory.edit por la ruta existente.

Respuesta: `customerId,revision,originPortId,mode,status,paths,warnings,serviceVerification`. Paths con saltos tipados `cable`/`data-step`/`ac-dependency`, IDs reales, aparato/puertos y rutas jerárquicas actuales. AC puede devolver varias alternativas explícitas; no conectar fuentes entre sí ni elegir la primera. Presupuestos internos:256saltos por ruta,64rutas,4096expansiones; el límite se declara y no se presenta como final físico. Cancelación HTTP se respeta.

Estados: `documented_path`, `open_end`, `continuity_not_documented`, `cycle_detected`, `ambiguous_topology`, `limit_reached`. Servicio siempre`not_verified`. Reserved/disabled/faulty son advertencias de los elementos, no motivo para borrar un cable de la documentación. No inferir PSE/PD por alias/color/AP. PoE se conserva, no se multiplican watts por saltos ni se promete un cálculo end-to-end.

Click-Click crea únicamente cables externos como hoy. Un paso interno se configura en un panel separado de dispositivo. El trazado termina en interfaces activas o continuidad desconocida; no simula switching/routing/WLAN. Mover/renombrar conserva nodos y cambia sólo las rutas de ubicación. Detectar ciclos sin bucle infinito o éxito ficticio; no prohibir documentar un bucle físico válido sólo por existir.

## Consumidores afectados

- Hardware: permitir sólo el campo tipado adicional y notas/color actuales; sellado/perfil/dimensiones/puertos restantes inmutables. Wrapper051 del efecto journal amplía únicamente esa clave, conservando050/049 y sus bytes.
- Grupos/puertos: rechazo explícito si una reducción/retipo dejaría nodo inválido; retirar nodos mediante intención confirmada antes de reducir. Borrado de aparato/rack conserva los nodos en impacto/antes/después/compensación.
- Duplicación de rack genérico: IDs de nodos nuevos y remapeo completo de terminales usando portMap al terminar de copiar puertos; nunca alias al original ni reset silencioso. Hardware sigue su restricción de duplicación vigente.
- Plantillas privadas/compartidasV1: sólo proyección lógica autorizada; no arrastran UUID o mapas de instancia. Declarar límite; no presentar configuración física clonada.
- Import/export: nuevo formato declara feature/version de topología. Exportar/restaurar en destino vacío conserva IDs/mapas; validar todo antes del commit. Un formato legado con la clave reservada se rechaza, no se promueve ni se borra. Datos/seguridad y MFA se conservan según contrato existente.
- Backup PostgreSQL: layout en fila device, validación de integridad al restaurar y permisos de ejecución. Propagar lector de versión a50/51 y verificar round-trip real de51 en otro laboratorio, incluyendo evidencia/Undo. No equivale a instaladorWindows51 ni adopción deD.
- UI/consultas/informes/avisos: interfaz separada para configurar mapa y leer ruta; texto y campos EN/DE/ES, datos literales. Resultados de ruta con ambos tipos de salto y separación AC/datos. Informes nuevos reflejan mapa/rutas y límites, sin afirmar toda familia de formatos por un único test.

## Ejemplos y aceptación

D1: acoplador con2cables+1paso; D2: switch/panelIDC/fijoIDC/Dose/latiguillo/final con3cables+2pasos; D3:APcomoendpoint real, no paso interno, PoE no verificado; D4:sin mapa óptico→continuity_not_documented.

A1:PDUgenérica1input→2outputs, cables externos y dependencias distintas; A2:ATS2inputs alternativas→outputs sin unir fuentes ni elegiractiva; A3:UPSdependencia declarada, sin batería ficticia. AlimentaciónDC/datos/powerRoles inválidos se rechazan. No elección de polaridad/fase por la GUI.

Todos: creación/edición/retirada explícitas, recarga/segunda cuenta/reinicio propio, una ocupación externa, unicidad interna bilateral, literales, conflictos y replay, revocación, export/import y backup/restore. NativeSQL debe rechazar terminal ajeno/compartido aunque un cliente omita la GUI. Deshacer/Rehacer conserva intención y rechaza el estado actual incompatible sin aplicar parcialmente. Revisión independiente del conjunto antes de80done.

## Fuentes

Reutilización: [arquitectura](../evidence/s1-20261201/i07-077-080-implementacion/architecture/DICTAMEN-PERSISTENCIA.md), contratos I06/I07 y SQL017/040/049/050. [NetBox Front/Rear](https://netboxlabs.com/docs/netbox/models/dcim/frontport/) y [Power Outlets](https://netboxlabs.com/docs/netbox/models/dcim/poweroutlet/)/[Power Ports](https://netboxlabs.com/docs/netbox/models/dcim/powerport/) orientan separación de terminal y distribución. Consulta01.12.2026; no se adopta código/Django o una dependencia. Datos físicos METZ/Panduit/StarTech ya contrastados; no redistribuir fotos/PDF ni convertirlos en mediciones del cable instalado.
