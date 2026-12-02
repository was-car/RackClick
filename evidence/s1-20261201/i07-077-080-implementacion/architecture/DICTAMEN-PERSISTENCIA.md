# I07 · dictamen de persistencia y compensación

01.12.2026. Revisión estática acotada; sin implementación ni prueba de producto. Fuente: `C:/RackClick_SVR/.local/github-installable-20261112/worktree`, estado concurrente con cambios previos. Ownership exclusivo de este informe. Decisión nueva comunicada por coordinador: primera entrega incluye datos completos y relaciones internas AC documentales. La exclusión AC de la propuesta anterior queda superada; E1–E4 y sus invariantes continúan.

## Dictamen

**Recomiendo B, propiedad reservada tipada en la fila de dispositivo, con constraints diferidos PostgreSQL y un preflight de colisión obligatorio.** No añadir una columna: las filas nativas49 tienen listas de columnas exactas y una columna nueva también obligaría a versionar el diario. B reduce el cambio del transporte de compensación, no elimina el trabajo de integridad, impacto y consumidores. Una implementación sólo de DTO/GUI o de captura Undo no satisface80.

La key propuesta `rackclickInternalTopologyV1` no tiene autoridad por su nombre. SQL051 debe comprobar, antes de instalar sus reglas, que **ningún** `inventory_device.properties` legado contiene esa key. Una colisión rechaza toda la transacción de migración, sin borrar, renombrar, reinterpretar o activar el valor. No basta comprobar si el valor parece válido. La resolución de un legado colisionado queda como trabajo explícito y reversible separado; no se atribuye éxito al upgrade rechazado.

Después de051, todos los caminos de escritura ordinaria deben rechazar la key reservada en `properties`, incluso null, anidamientos de patch y copias. Sólo el DTO tipado que valida el servidor y los caminos de restore/import explícitamente validados pueden introducirla. La DB debe comprobar el contenido final independientemente del navegador. La lectura funcional exige051 instalado. No hace falta una tabla witness ni un cambio de filas del diario para este modelo si se cumple esa puerta de migración.

## Contrato de la propiedad

Objeto versionado, tamaño acotado y claves cerradas; colección de nodos con UUID de relación estable, clase cerrada, miembros UUID de puertos y procedencia explícita. Los terminales pertenecen al mismo dispositivo/Systemhaus/cliente. Autoridad de catálogo: clave+revisión sellada+grupos/puertos físicos exactos; declaración genérica/AC: intención explícita, sin deducir distribución sólo porque el SKU tenga entradas y salidas.

- `data1to1`: exactamente un terminal de entrada y uno de salida, distintos. Matriz interna propia; RJ45–IDC no cambia la compatibilidad de cables externos. Cada terminal aparece una sola vez en el conjunto interno del dispositivo.
- `acDistribution`: un input y uno o más outputs. El input figura una sola vez como miembro del nodo; no se repite en N pares sometidos a una falsa unicidad1:1.
- `acAlternatives`: dos inputs alternativos y outputs explícitos; el trazado devuelve alternativas desconocidas. No une inputA con inputB, no selecciona fuente activa y no infiere transferencia, fases, circuitos, UPS energizada ni estado ATS.
- La unicidad de pertenencia se valida sobre TODOS los nodos y roles, no sólo dentro de cada array. Un terminal puede conservar un cable externo y una pertenencia interna separada. No se toca `inventory_connection_endpoint` ni su UNIQUE externo.
- PoE conserva declaraciones propias, sin energización/certificación o potencia end-to-end deducida.

Catálogo compilado consultado para la matriz inicial: `InventoryHardwareProfiles.Generated.cs:10`, `CommercialHardwareProfiles.Generated.cs:8` y `Selected506JHardwareProfiles.Generated.cs:9,10,12,15,16,17` declaran Passthrough RJ45–RJ45. `Selected506KHardwareProfiles.Generated.cs:9,22,27,31,49,54` y `Selected506LHardwareProfiles.Generated.cs:14` declaran RJ45–IDC. No encontré un `Passthrough = new(...)` óptico en esos cinco archivos, únicos encontrados por esa búsqueda en el directorio servidor. `Selected506LHardwareProfiles.Generated.cs:15,61` conserva RJ45–IPC/REVConnect como `ContinuitiesJson` con tracingAvailable:false y Passthrough:null: no convertirlo en fibra ni activarlo sólo por parecer continuidad. La óptica sin mapa positivo conserva E4. Esta búsqueda no demuestra que nunca exista otra forma de declaración en datos externos.

## Integridad nativa y concurrencia

SQL051 aditivo: validador cerrado de JSON, UUID no vacíos, membresía, cardinalidades, compatibilidad/roles y procedencia. Triggers diferidos sobre dispositivo y sobre cambios relevantes de puerto/grupo deben validar el **estado final** del aparato, incluidas reducción, borrado, retype, movimiento de propietario y cambio de roles/metadatos. Sin bypass por restaurar desde SQL.

Las escrituras API ya toman `InventoryInverseAuthority.AcquireAsync` por cliente. Los triggers necesitan además una disciplina de lock consistente para la fila propietaria del dispositivo cuando cambien puertos/mapa, evitando validar una referencia mientras otra transacción elimina o cambia el puerto. La pertenencia es local a una única fila de dispositivo, por lo que un UPDATE serializado y validación del conjunto impiden(A,B)+(B,C). Deben probarse también escrituras SQL directas con runtime; el lock de la API por sí solo no prueba constraints.

Esto ofrece integridad mediante triggers; **no equivale a declarar FK/UNIQUE relacionales sobre los UUID contenidos en JSON**. Si el contrato exige literalmente FK/UNIQUE por cada relación en tablas, corresponde A. La recomendación B acepta expresamente constraints nativos equivalentes comprobados con PG real.

## Reutilización comprobada y extensiones exactas

1. `InventoryStore.cs:93–173`, `Command`, `Apply`, `Snapshot`: transacción Npgsql, revisión de cliente, idempotencia, audit y receipt antes de commit; `Snapshot` ya lleva properties. Reutilizar, sin segundo almacén del navegador. Nuevo parcial `InventoryInternalTopology.cs` para DTO/validación/materialización/trazado; integración compartida mínima coordinada.
2. `InventoryDevices.cs:32`, `Device`; `InventoryHardwareMounting.cs:63`, `UpdateHardware`: el hardware admite sólo id/name/properties y notes/color. Extender mediante entrada tipada y validación estrecha; no aceptar properties libres como mapa y no abrir perfil, dimensiones, montaje o conectores sellados.
3. `049-inventory-compensation-v2.sql:2020`, `rc_comp_journal_effect_valid`: `device.update` ya permite properties genéricas, pero hardware sólo notes/color. Wrapper051, siguiendo el patrón aditivo050, debe aceptar únicamente la nueva key validada más notes/color, conservando el resto exacto. No regenerar049/050. El efecto debe seguir siendo un UPDATE de dispositivo, no mutaciones ocultas de otras tablas.
4. `049...:992`, `rc_comp_journal_row_valid`; `:1288–1296`, triggers de captura; `:2184`, `rc_comp_journal_transition_profile`: la fila existente ya incluye properties, captura su imagen completa y la restaura. No hay un símbolo `CaptureUndo`/`captureUndo` en las fuentes inspeccionadas; la ruta real es `BeginAsync`/`PublishForwardCompensationEvidence` y transición nativa. Con B no se cambia `inventory48-journal-v2` por guardar el mapa dentro de properties.
5. `049...:1743–1853`, `_rc_comp_journal_root_table`, `_rc_comp_journal_scope_seeds`, `_rc_comp_journal_scope_neighbors`: `device.update` usa raíz dispositivo y scope de puertos/grupos/cables incidentes. Reutilizar para el mapa local; verificar las anclas para edición/reducción de grupos y port retype. No declarar dependencia externa nueva sin incluirla en scope/impacto.
6. `InventoryInversePhysicalValidation.cs:115`, validación física virtual: validar también el mapa objetivo y sus referencias contra la imagen virtual de puertos/grupos, antes de consentimiento/aplicación. Los triggers finales dan una segunda barrera; no sustituyen el preview inverso correcto.
7. `InventoryImpact.cs`, `ImpactFor`, `ImpactToken`, `DeleteInventory`, `EditPortGroups`: añadir las relaciones al impacto visible y token cuando se retiran/cambian puertos o se retira una continuidad. Device.delete conserva el mapa en su fila capturada; no borrar silenciosamente relaciones al reducir grupos. Conservar evidencia antes/después y evitar un efecto oculto Udevice en un journal de grupos que no lo contempla. Camino mínimo: rechazar la reducción mientras haya nodos incidentes y ofrecer retirada explícita con su impacto/commit; si se promete eliminación conjunta, ampliar perfil de grupos y probarlo.
8. `InventoryJson.cs:106`, `Properties`: límite actual8192bytes y merge recursivo. No tratar esa capacidad como suficiente para48/96 relaciones con UUID/procedencia y metadatos de catálogo. Separar presupuesto acotado de la key tipada del límite de propiedades libres; adaptar también la validación de archivo, que vuelve a llamar `Properties`. La propiedad tipada se reemplaza completa, sin merge parcial de arrays/versiones.
9. `InventoryDuplicate.cs:10`, `DuplicateRack`: copia properties literalmente y ya construye `portMap`. Rebind completo al acabar de generar puertos, UUID nuevos para relaciones e input/output IDs nuevos; o rechazo explícito en preview. No reset/copia parcial silenciosa. Las plantillas privadas/compartidas y cualquier capturador de propiedades requieren el mismo filtro; una definición reutilizable conserva claves físicas, nunca UUID de otra instancia. Este informe no auditó en detalle todos esos capturadores.
10. `InventoryDataAdministrationArchive.cs`, `DataKeys`, `ParseInventoryData`, `InventoryDataProfile`; `InventoryDataAdministration.cs:185`, `InsertInventoryData`: el formato es cerrado y ordena devices antes que ports. Declarar feature/versión de topología en export51 e import51; validar relaciones tras reunir todos los sets y permitir comprobación diferida al insertar. Archivo legado sin declaración nunca promueve una key coincidente: se rechaza atómicamente. No asumir que pasar JSON por properties ya valida referencias. Export de inventario no contiene todo el journal.
11. `CompensationBackupRestoreContract.cs`: backup excluye sólo DATA de tres colas de validación; preserva esquema, capturas originales, consentimientos y resto. B no añade tablas de topología, pero exige comprobar pg_dump/restore051 y revalidación; el contrato de export/import de inventario es distinto del backup nativo. `SchemaMigrations.LatestVersion` está en50; empaquetadores/lectores aún49 no se actualizan por este informe.

## Comparación de coste

| Alternativa | Trabajo específico | Coste relativo |
|---|---|---|
| A: tres tablas de relaciones/miembros | FK compuestas/UNIQUE reales y cardinalidades; añadir tablas a captura, row-valid, scope, efectos, transición, admisión física, snapshot, import/export e impacto | Alto: los9tipos/36frames cerrados de49 pasarían a12tipos/48frames en un perfilv3; mantener lectura/compensación delv2 histórico y compatibilidad de backups. No es sólo añadir3CREATE TABLE. |
| B: propiedad reservada tipada | Preflight ausencia; forma/autoridad/triggers; excepción hardware estrecha; tamaño; impacto/virtual inverso; clonado/rebind e import tipado | Menor: conserva las9tablas/36frames y la transición de properties; mismos límites de concurrencia/PG/QA que A. El coste real se concentra en consumidores y reglas, no en un ORM/librería. |

No doy horas sin implementar/probar. B conserva mejor el recorrido existente para relaciones estrictamente internas del mismo aparato. Si se amplía luego a relaciones entre aparatos/clientes o a grandes grafos consultables por SQL, reevaluar A y la migración de versión; no introducirlo ahora por anticipación.

## Asignación sugerida sin pisar archivos

- DB: exclusivamente nueva `database/051-internal-topology.sql` y fixtures SQL propios. Coordinar con backend la firma/forma JSON y nombres de errores antes de editar. SQL001–050 intactos.
- Backend: nuevos parciales `InventoryInternalTopology.cs`/validador dominio; integración puntual en `Device`/`UpdateHardware`, impacto, física inversa e import bajo un solo dueño. Reservar `SchemaMigrations.cs` y los archivos comunes al coordinador para evitar ediciones simultáneas.
- Frontend: componente nuevo y adaptador tipado; editor separado de Click-Click, ramas AC alternativas visibles y EN/DE/ES. Integraciones a `InventoryPanel.jsx`/`inventory-api.ts` por dueño único, reutilizando operaciones/compensación existentes. No autoridad desde hidden fields.

## Hallazgos y límites

- **Alta:** key legada coincidente puede activar una continuidad inventada al upgrade; preflight total y rechazo de import legado resuelven sin tocar datos.
- **Alta:** arrays sin comprobación global o triggers sólo de device permiten referencias rotas/reutilizadas tras retype/delete; validar ambos lados y concurrencia nativa.
- **Alta:** copiar properties actuales conserva UUID del original; duplicación/plantillas requieren rebind explícito o rechazo.
- **Alta:** aceptar un mapa de hardware exige extender dos barreras separadas(UpdateHardware y efecto SQL), conservando el sellado restante.
- **Media:** límite8KB puede rechazar modelos grandes/importaciones; presupuesto tipado independiente y pruebas reales de tamaño.
- **Media:** reducción de grupos no puede esconder una mutación de device; optar por retirada previa explícita o ampliar perfil dedicado.

Ejecutado: lectura de código/documentos, `git status --short`, búsquedas `rg`, lecturas PowerShell. No ejecutado: tests, build, PostgreSQL, navegador, instalaciones, restore ni migraciones. Algunos glob de rutas Windows fallaron y se sustituyeron por lecturas literales/`rg -g`; no cuentan como pruebas. El índice de memoria disponible apunta a otra copia(`CodebaseMemory/source`), por lo que las citas provienen de archivos locales de R, no de un grafo supuesto actualizado. Investigación externa reutilizada de la propuesta01.12(NetBox/METZ); no incorporado código, dependencia o nueva licencia.

Revisión no acredita77–80 ni80done, no cambia pesos ni porcentaje global; referencia vigente43,50/100 del cierre restante. Quedan implementación, pruebas PG17/runtime, inverse/replay, export/import/backuprestore, interfaces y revisión independiente de la misma candidata. D/VM/QA/ledger/producto sin cambios por este agente.
