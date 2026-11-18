# Paso55 · Ejecución continua hasta completar I-02.04

18.11.2026. Wascar pide completar el paso55, conservando D. Objetivo activo: no detener el trabajo después de otro componente aislado. El plan contractual [existente](PLAN-I0204-IMPLEMENTACION.md), catálogo33/8 y protocolos52–54 siguen rigiendo. No se modifica su alcance, métrica o aceptación. El registro privado de ejecución está en `.local/i0204-goal-20261118/`.

## Orden de integración

1. **G1, en curso:** productor y lector de evidencia de grupos completo, canónico y transaccional; filas/secciones/anclas/relaciones/deltas, raíz persistida y adaptador v1 con suplemento rotulado.
2. **G2, pendiente:** metadatos causales por recibo, capacidad según efecto, request→house SHARE→customer→actor, digest de consentimiento y preview/ACK/consumo/replay/cancelación.
3. **G3, pendiente:** variantes pendientes de grupos/puertos y Rehacer tipado, con persistencia y negativos reales.
4. **G4, pendiente:** restantes familias del catálogo33: jerarquía, equipos/perfiles/plantillas, movimiento/orden/duplicado, cables/lotes y borrados. Captura por raíz/efecto, sin inferirla ciegamente de createdIds/removedIds.
5. **G5, pendiente:** conectar migración/grants y API/DTO/OpenAPI/límites por tipo; conservar rutas/recibos v1. Actualizar disponibilidad/QA sólo según comportamiento accesible.
6. **G6, pendiente:** regresión por familia, datos/UUID/valores exactos, permisos tras esperas, cambios ajenos, corrupción, concurrencia/replay/rollback y revisión independiente. Sólo entonces evaluar I-02.04 como done. GUI/manual completo y revisión del cierre general mantienen sus puntos56/57.

No se crea otro piloto, no se instala ni publica, no se toca D/otras VM. Componentes ya revisados se reutilizan; pruebas antiguas siguen siendo antiguas si no se repiten. SDK10.0.401/PG17.11/Npgsql directo y binlogs privados. Sin dependencias nuevas.

## Decisión técnica G1 · filas canónicas en PostgreSQL

La evidencia debe admitir los volúmenes del forward sin un nuevo límite global8MiB ni materializar todo el conjunto en C#. Un JsonElement de fila no cumple eso por sí solo. Se implementará un repositorio append-only con:

- filas JSONB **capturadas con SELECT del servidor**, por tabla/sección y claves tipadas;
- fragmentos fuente de como máximo64KiB de la representación canónica `row_data::text` en PG17/UTF8;
- flujo de sección determinista: `[` + filas canónicas separadas por `,` + `]`, consumido por el transporte ya probado;
- partes y manifiestos del transporte existente, más cabecera/raíz documental; todo en la misma transacción del comando.

El lector comprobará forma/tipos/ámbito/relaciones/conteos en SQL sobre filas individuales, integridad de sus fragmentos canónicos y enlace con partes/manifiestos/raíz. Regenerará el flujo desde las filas para comparar su manifiesto con el guardado, sin un parser improvisado de JSON parcial ni agregado global. SQL puede operar sobre el valor de una fila como ya hace JSONB; no se afirma una cuota universal de memoria del motor PostgreSQL. En C# las lecturas/callbacks deben quedar acotadas por fragmento y cerrar el reader antes de usar la misma conexión para persistir.

La representación de captura se fija a PG17 JSONB/UTC. SHA256 de resultado original se calcula sobre los bytes de `operation.result_json::text` de ese perfil, no sobre una supuesta igualdad de bytes con el string .NET anterior al INSERT. La autoridad se obtiene de registros propios y permisos vigentes; hashes no son MAC contra el owner.

La variante de suplemento v1 enlaza el digest antiguo y la revisión causal inmediata observada. No reescribe auditoría ni presenta anclas actuales como historia remota. El original O puede conservar su evidencia; U/R nuevos apuntan al original y al recibo causal inmediato mediante metadatos tipados. No se habilita compensación recursiva de cualquier JSON.

Fuentes primarias: [JSONB y populate_record](https://www.postgresql.org/docs/17/functions-json.html), [SHA256/binarios](https://www.postgresql.org/docs/17/functions-binarystring.html), [triggers diferidos](https://www.postgresql.org/docs/17/sql-createtrigger.html). Populate_record valida conversiones, no NOTNULL/CHECK/columnas derivadas de una tabla por sí solo: requieren predicados explícitos. Ningún cambio automático de dependencia.

## Inspección reutilizable de integración · sólo lectura

Exploradores distintos contrastaron R físicamente; no ejecutaron producto/VM. El grafo MCP no indexa R y no sustituye esa lectura.

- `InventoryStore.Execute` genera `{customerId,revision,requestId,operationId,result}`. U v1 liga O mediante **result.compensatedOperationId**, no por el feed. Los tres validadores frontend v1 rechazan campos extra; conservar sus recibos literalmente.
- `InventoryStore.Execute` y `OperationCancellation.Cancel` comparten RequestDigest(customer,type,payload,expected). Replay confirmado ocurre antes de revisión nueva; el nuevo perfil debe incluir la referencia pública de consentimiento sin probar perfiles alternativos o borrar el contrato v1.
- Seams HTTP: Program commands/preview/status/cancel, en torno a695–704 de la fuente inicial. House SHARE está en `InventoryStore.DataHouseRevision`; administración de permisos toma house UPDATE. Cancel está en otra clase y necesita un helper compartido, no un acceso al private.
- Los33 comandos no tienen recibos homogéneos: create de jerarquía no da createdIds; device.update/move anuncian createdIds=[id] sin crear; devices.delete ResourceId=operationId y removedIds es objeto Impact; editPortGroups omite grupos/cables en removedIds. La captura será tipada por comando.
- Hierarchy.delete sólo borra una raíz sin hijos por FK, no cascada. Rack.delete/duplicate no tienen un máximo explícito de filas: no introducir uno en la evidencia. Devices.delete limita64IDs; createBatch128pares; reorder256IDs y conjunto exacto completo del rack. Grupos destino32×96; removedPortIds256. El techo16.384bytes HTTP no limita subgrafos derivados de un solo ID.
- Reorder debe conservar valores numéricos previos de sort_order, incluidos huecos; move/create no renumeran hermanos. Duplicado afecta al subgrafo **nuevo**, nunca a la fuente. Borrar cables elimina ambos endpoints y no libera reservas.
- Procedencia catálogo: key/versión/SHA/idioma; plantilla privada: house+owner+id, versión/SHA y colección personal; compartida: house+customer+id, versión/SHA, read+edit, sin exigir publish para crear. Hardware: key/revisión/SHA confiables y soporte/slot/perfil. Revalidar fuentes según el efecto real, no recrear desde latest.

Referencias: InventoryStore.cs, InventoryJson.cs, InventoryImpact.cs, InventoryDevices.cs, InventoryConnections.cs, InventoryDuplicate.cs, InventoryCompensation.cs, InventoryGroupGrowthCompensation.cs, InventoryGroupReductionCompensation.cs, InventoryCatalogDevices.cs, PrivateDeviceTemplates.cs, SharedDeviceTemplates.cs, InventoryHardwareCatalog.cs y pruebas existentes citadas en los contratos52–54.

## Decisión técnica para las restantes familias · revisión arquitectónica

Un arquitecto distinto leyó fuentes/contratos y documentación oficial, sin ejecutar producto ni pruebas. Dictamen favorable condicionado a captura **híbrida**, no un inversor genérico de JSON: triggers AFTER en las nueve tablas recogen OLD/NEW reales y cascadas; selectores centrales por perfil completan raíces, anclas, conjuntos y procedencia. Se evita capturar todo el cliente y se conservan los handlers forward existentes.

El contexto de transacción se fija sólo durante Execute con SET LOCAL: operación/request/actor/casa/cliente/comando cerrado, sin secretos. El GUC correlaciona, no autoriza. Log append-only con secuencia interna y FK diferida a recibo/metadatos propios; comprobar continuidad antes de reducir primeraOLD→últimaNEW. Un UPDATE igual conserva precondiciones, pero no convierte un no-op en candidata inversa. Reorder vacío necesita raíz explícita aunque no produzca eventos.

Cinco condiciones que deben cumplirse antes de integrar/cerrar:

1. Validar ámbito OLD/NEW, tabla/clave/columnas/comando, cabecera/auditoría/recibo y aislamiento del contexto por conexión/savepoint. No confiar en un GUC como credencial.
2. Perfil semántico por cada orden: raíces/pertenencias/columnas/forma del efecto, incluido duplicado sólo sobre subgrafo nuevo y no-op sin inversa de datos. No basta permitir una tabla.
3. Conjuntos/anclas fuera del journal: ambos padres/ubicaciones, descendientes/incidentales, soporte/ocupantes/hermanos, conjuntos vacíos y ausencia de extras. Reconnect exige cable completo, extremo retenido y unión de destinos antiguos/nuevos aunque sólo cambie una fila endpoint.
4. Aplicación tipada exacta y validadores físicos compartidos: PK ausente global, filas after completas, columnas generadas fuera del DML y comprobadas después, dispositivos por orden topológico, cascadas enumeradas, capacidad/conectores/PoE/roles/montajes. Sin volver a ejecutar un payload forward o normalizar valores.
5. Autoridad/causalidad antes del replay: request→house SHARE→customer→actor, fuente vigente y capacidad por efecto; después fence/evidencia/consentimiento. U/R propios con original y causal inmediato coherentes, sin recorrer historial ilimitado. Preview/ACK/cancel y mantenimiento comparten el protocolo.

Fuentes: [triggers AFTER](https://www.postgresql.org/docs/17/trigger-definition.html), [SET LOCAL](https://www.postgresql.org/docs/17/sql-set.html), [columnas generadas](https://www.postgresql.org/docs/17/ddl-generated-columns.html), matriz54 y handlers citados. Es una revisión de decisión técnica, no aprobación de código aún inexistente ni crédito del cierre.

## Obligación operativa de la cola interna G1

La validación costosa se encola una vez por evidencia/transacción superior; no se usa xmin porque los savepoints tienen subtransacciones. Publicar el documento es final: después se rechazan nuevas filas/fragmentos fuente, incluso si ya se forzó SET CONSTRAINTS IMMEDIATE. La cola contiene xid8 de contabilidad transitoria: el camino owner de backup/Restore debe excluir su carga de datos históricos y revalidar documentos/triggers al restaurar, antes de dar la migración integrada por completa. No conceder al runtime UPDATE/DELETE sobre evidencia ni un bypass de recuperación.

## Registro de ejecución G1 · componentes aún sin wiring

- Filas/fragmentos fuente: rojo observado,19 pruebas PG17.11 verdes. Repositorio:7 verdes con runtime restringido y evidencia SELECT/INSERT, incluida fila9MiB+UTF8. La primera ejecución tuvo un defecto SQL de espacios; la segunda tenía dos fixtures owner conectados por error como runtime. Se corrigieron sin ampliar grants; los intentos quedan privados y no cuentan como verdes.
- Grafo:24 métodos, rojo50 aserciones/0errores, verde24/24. Pertenencias, dos extremos, anclas exactas, delta retenido y recibos multiconjunto; UUID con mismos bits en tipos distintos es válido. Física/autoridad no se deducen del grafo.
- Aplicador exacto de grupos: stub anterior da8 fallos por NotImplemented; primera implementación8/8 PG verdes, incluidos mixto/retype/metadatos O→U→R→U, reservas exactas y rollback del validador objetivo. Un fixture de retype se corrigió antes del verde: desconectar un puerto retenido no es un efecto válido del editor; el escenario comienza desconectado. Son transiciones internas, no API/consentimiento/Rehacer integrado.
- Integración de grafo al lector: negativo nuevo con captura/fragmentos válidos pero label retenida alterada pasa incorrectamente antes de añadir la guarda; resultado observado7/8. El verde está en ejecución. No se concede crédito.

Decisión de permisos G2: SELECT FOR UPDATE requiere UPDATE de alguna columna. Para conservar preview/consentimiento append-only, el bloqueo se hará mediante una función SECURITY DEFINER cerrada que sólo bloquea una fila del contexto propio y devuelve booleano. Tablas cualificadas, search_path pg_catalog, sin SQL dinámico ni escritura, EXECUTE retirado a PUBLIC y concedido explícitamente a runtime. No confiere autoridad ni sustituye sesión/capacidades. Requiere revisión y negativos de privilegios/concurrencia.

El test runner privado tiene que fijar encoding UTF8 en Python: el primer generador de pruebas falló al leer Unicode como cp1252 y no creó la clase. La compilación de ese intento no se considera evidencia de las pruebas aún inexistentes.

## Continuación integrada de componentes · sin cierre del punto55

- **Revisión G1 distinta:** seis deltas imposibles pasaban graph/storage. Se reprodujeron en SQL propio del revisor; se corrigió la firma after del editor (órdenes,1–96puertos, alias retenidos, iniciales/gn/tipo común de altas). Antes conserva huecos/alias/valores literales. Negativos propios adicionales de Text/generic-device tuvieron rojo8+1; grafo final29/29PG. Los fixtures de orden7/9, prefix con espacio final y altas personalizadas eran imposibles y se corrigieron explícitamente; la prueba de conservación literal se trasladó a before válido histórico.
- **V1:** adaptador y publicación del suplemento14/14PG, O y U históricos puros, sin reescribir auditoría/recibo. El primer verde parcial7/14 encontró una ambigüedad de parámetro SQL y la repetición corregida14/14 pasó. Suplemento rotulado con digest del bundle, recibo causal inmediato y revisión de elegibilidad; no equivale por sí solo a autorización o Match actual.
- **G2:** consentimiento21/21PG; metadata55/55PG. V1 preserva literalmente hashes hex en mayúsculas; sólo el perfil v2 nuevo usa minúsculas. Se reprodujeron dos incompatibilidades antes de corregirlas. La primera DDL de metadata tuvo nombres CHECK autogenerados en colisión; se fijaron nombres cortos sin relajar condiciones. Los helpers no almacenan aún procedencia compacta de plantillas/catálogo: sigue siendo dependencia antes de autorizar replay/inversas.
- **Autoridad:**16/16PG en la primera implementación (compuerta→request→house SHARE→customer→sesión→read, capacidad por efecto/replay). Se detectó que un caller RepeatableRead no debe admitirse; tres nuevos negativos están en ejecución antes de añadir la guarda explícita ReadCommitted. No se conecta a endpoints hasta estabilizarla.
- **Journal híbrido:**21/21PG del owner y13focos del mismo archivo repetidos con runtime SELECT/INSERT+USAGE de su secuencia, sin owner/superuser/CREATE de schema ni TEMP. Los primeros intentos del fixture tenían concatenaciones JSONB mal tipadas y un SELECT dentro de DO; no se cuentan como rojo de producto. Captura exacta de nueve tablas y cascadas; todavía falta semántica/scopes por comando y aplicador general.
- **Transporte nativo:** perfil explícito `inventory48-journal-v2` con36secciones cerradas y RowCount Int64 sin asignación por conteo declarado. Los14campos del contexto se conservan: las menciones anteriores a15eran un error de conteo, no un campo omitido. Grupos mantienen sus cotas. Regresión pura474/474, que incluye403anteriores y71nuevos (protocolo21, transporte43 y raíz documental7), sin PostgreSQL en esa cifra. El vector independiente Python de la raíz documental se guarda con la ejecución privada.

Estado: G1/G2/G3/G4 en ejecución; G5/G6 pendientes. No hay migración49 registrada, nueva API/GUI habilitada, instalación, commits o cambios de D/VM. Ni componentes verdes ni aserciones nuevas acreditan el alcance33/8. Ledger/QA/distribuciones congeladas y métrica34,45/100 del cierre restante sin variación.

## Decisión G4 de captura de contexto · pendiente de revisión arquitectónica

Se propone reconstruir el estado virtual before **dentro de la misma transacción original**, después del forward: para cada tabla tipada, liveAfter sin las claves del delta, unido a first_old existentes del journal validado. After es el estado vivo de esa transacción. El lock exclusivo de cliente precede al forward; OLD/NEW de las nueve tablas y cascadas están recogidos por triggers AFTER. Así, una fila no escrita por O conserva su valor before; una escrita está en el payload. No se deriva historia de una consulta realizada tras el commit.

La unión conserva claves tipadas (endpoint incluye ordinal), NULL/ausencia y columnas nativas/derivadas. Deben comprobarse continuidad, ámbito y source context antes de usarla. Captura/publicación originales requieren el mismo capture_xid que el journal; los lectores históricos comparan los dos xid guardados, nunca contra la transacción de lectura. Restaurar conserva ambos y revalida como owner con triggers de carga controlados. Un suplemento v1 actual es otro formato rotulado, no una excepción clandestina a esta regla.

Los selectores futuros deben derivarse del comando, resourceId fiable y mapas delta completos, no de listas heterogéneas createdIds/removedIds:

- Dispositivos raíz de las filas payload device/group/port y pertenencias de ambos endpoints de conexiones; C19 usa los devices retirados, no su resourceId de lote.
- Cable completo y ambos endpoints aunque reconnect sólo haya escrito uno; unión de los puertos antiguos/nuevos y ocupación actual.
- Ambos racks/salas y sus ancestros, soportes/montajes, hermanos necesarios para capacidad y slots; dispositivo/group/port remoto pertinente. No expandir todos los clientes ni traducir datos.
- Create/delete de jerarquía: hijos completos, incluidos conjuntos vacíos, antes de eliminar/restaurar. Update conserva su raíz y padres; rack resize añade ocupantes/capacidad. No inventar cascade en site/building/room.
- Reorder: conjunto completo del rack y valores sort_order; un rack vacío todavía tiene raíz en resourceId.
- Duplicado: únicamente subgrafo nuevo demostrado y su ubicación; la fuente no se vuelve objetivo DML. Catálogo/plantillas/hardware conservan procedencia compacta propia además de filas.

Anclas son las filas seleccionadas por estado virtual excluyendo claves payload. En una inversa se repiten las consultas cerradas sobre estado actual, comparando la unión exacta payload+anclas esperadas, con anti-faltantes y anti-extras; las raíces vacías deben seguir derivándose del manifiesto/comando. El SQL opera por filas/IDs y el transporte por fragmentos; no se captura un JSON global del cliente.

Decisión de acceso a fuentes según efecto: replay confirmado sólo exige autoridad y visibilidad actuales, no que una versión histórica siga siendo la actual. Undo de una creación elimina el subgrafo probado y no recrea desde la fuente; no añade inventory.edit cuando el efecto exige delete. Primera ejecución de Redo que restaura una creación sí revalida fuente activa/pin/definición exacta. Nunca sustituirla por latest. Fuentes privadas siguen ligadas al propietario; compartidas al cliente, sin exigir templates.publish para crear. Falta implementar/probar este helper antes del wiring.

El epoch de consentimiento debe derivarse de un emisor de proceso y rotarse explícitamente tras Restore dentro del mismo PID; no deducirlo de toda revisión de casa y así invalidar clientes ajenos por cualquier edición. El binding de sesión nuevo se deriva con dominio `I02/consent/session/v2` y SHA256 sobre identidad/sesión literal, con representación lower propia; no copiar SessionTokenHash real uppercase a un campo que espera lower, ni guardar cookie/CSRF en journal.


## Captura original y preservación de la transacción · 18.11

Repositorio nuevo: Begin mantiene savepoint desde antes del forward; Complete liga cabecera a recibo propio, compara last_new/ausencia con SQL vivo, transmite36frames y publica documento al final. Callback de anclas es obligatorio; este componente no selecciona todavía semántica. Mantener SET LOCAL tras sellar hace que un DML de inventario posterior falle hasta commit/rollback. Abort o fallo de Complete revierte desde Begin, incluso cancelación, dejando utilizable la transacción del caller.

Rojo13/13 sobre stub; primera ejecución12/13: un fallo real del repositorio al comparar created_at, pues usó Z mientras el journal canónico fija +00:00 con seis decimales. Se corrige para usar el mismo perfil literal, sin normalizar un historial a posteriori. La ejecución previa con un arnés que apuntó a una carpeta de esquema incompleta falló antes de pruebas y no cuenta como rojo. Un primer build tuvo CS8602 en el callback; se añadió DoesNotReturnIf a la guarda y se recompiló sin errores.


## Conciliación de transporte de reservas fuera de grupos · decisión55

Revisión arquitectónica distinta de contratos52–54: G10 conserva lista exacta para todas las familias.9216IDs/524288bytes son el perfil de grupos, no un límite legítimo para un rack o lote válido cuyo subgrafo derivado no tiene esa cota. No se dará cobertura al devolver409 por superar una cota inventada. Se mantiene intacto el perfil de grupos; se añadirá un perfil cerrado/versionado para otras familias, con N calculado por SQL desde el candidato completo, lectura incremental del ACK y tamaño permitido derivado de N confiable. Ninguna reserva se reemplaza por un simple digest o «aceptar todo». No se promete memoria fija materializando una lista/HashSet global; conjuntos grandes se conservan y comparan en filas SQL. Este ajuste de transporte es una extensión explícita de55 y no añade pesos ni alcance nuevos. Pendiente de implementación/integración/pruebas.


Emisor de consentimiento en proceso: referencia inmutable publicada con Volatile para evitar Guid rasgado durante rotación; cambia sólo por nuevo emisor o llamada explícita tras Restore confirmado. Binding de sesión usa dominio v2 e identidades canónicas + hash de sesión literal, sin recodificar la identidad v1.10pruebas fallaron sobre stub antes de implementar. Wiring con host/Restore y verificación precommit siguen pendientes; no se presenta esta clase aislada como invalidación operativa.


## Firmas nativas de efecto y fuentes · avance comprobado

Procedencia compacta:22/22PG sobre código definitivo; separa visibilidad de Undo/replay de pin activo de primera recreación. Captura original C#:13/13PG tras corregir formatoUTC literal, incluyendo9MiB, contexto ajeno, fallo de callback, cancelación, cambio sin log y fence hasta commit. Emisor de proceso:10/10puras tras rojo10stubs; aún sin wiring Restore.

Nuevo validador SQL de firma del delta nativo:16métodos finales, con controles sintéticos por perfiles (no son32flujos reales de comandos). Rojo inicial14métodos tenía1error de fixture: faltaba retirar grupos/puertos antes del device, pues esa FK no hace cascade; corregido el fixture, rojo14/11aserciones/0errores. Primera DDL verde tuvo sintaxis CASE sin paréntesis, corregida sin contar pruebas.14/14verdes iniciales; luego2negativos revelaron que se admitían un cable ajeno al device eliminado y un enlace externo creado por rack.duplicate. Ambos fallaron antes y ahora16/16pasan. Parent/child se compara como conjuntos con una reducción materializada, no repitiendo el journal por cada puerto.

Límites explícitos: este validador de firma no reemplaza scope completo, datos originales producidos por API, fuente/capacidad vigente, constraints físicas ni controlador. editPortGroups usa su grafo dedicado; C20 resuelve su O tipado. La cobertura real de originales por InventoryStore.Execute se prepara aparte, antes de editar ese punto de entrada.

En curso: scope/virtual target18métodos rojos (22aserciones,0errores), transición nativa22rojos válidos, físico8rojos válidos ampliadoa17para siguiente ejecución, consentimiento nativo23rojos. Los tres últimos siguen pendientes de verde/integración, no disponibilidad. Todas las ejecuciones PG son laboratorios nuevos detenidos, sin tocar D oVM.


## Conciliación de nombres de fase y reglas por efecto

ScopeCurrent recibe before_original; Transition callback recibe afterOriginal. El controlador debe pasar la negación: Undo exige currentAfterO (before_original=false) y termina en beforeO; Redo exige beforeO y termina afterO. Physical/Target reciben targetAfterOriginal=redo. Son contratos internos distintos; no derivar dirección de un booleano del navegador.

C20 se resuelve con metadatos tipados, no inversión genérica recursiva: operations.compensate invierte O/R admitidos y operations.redo rehace U admitido, conservando sourceCommand original y raíz de O. El recibo R registra inventory.operations.redo y U inventory.operations.compensate. Las secuencias O→U→R→U2 conservan los fences causales y consentimiento nuevo; no se promete compensate(compensate(x)) ni una pila ilimitada.

Reglas físicas por efecto: reusar Pair estricto para crear/restaurar/reconectar cable/extremo y retype efectivo; PowerPair para todos los enlaces eléctricos afectados. Restaurar el status disabled de un puerto sobre un cable intacto, permitido por UpdatePorts/V01, no debe convertirse silenciosamente en una prohibición nueva por una edición de metadatos. Las ocupaciones y reservas nuevas conservan G09/G10. Se preparan negativos/positivos antes de cambiar este matiz en el nuevo helper.

Precisión documental: el esquema48 real define17columnas en inventory_port (incluidos power_role/properties/connector_family), no18. El perfil se cierra por nombres y tipos reales, no inventa una columna para satisfacer ese conteo erróneo de la matriz. Las14claves de contexto también están contrastadas. Mantener contratos/fuentes históricas fijadas; esta adenda explica la conciliación sin recortar campos ni alcance.

Firma nativa final18/18PG: se añadió rojo de normalización RJ45 por cambio dePoE (1fallo de2controles); ahora permite sólo la forma canónica cuando type/poe cambian y preserva alias literales si no cambian. No es todavía prueba de32originales reales ni U/R.


## Integración del original comprobada ·18.11

Se modifica sólo R: InventoryStore.Execute usa admisión mantenimiento/request/casa/cliente/sesión; los replays nuevos resuelven metadatos propios/capacidad/fuente antes de leer el recibo, sin exigir revisión nueva. Originales capturan grupo12 o journal36 y publican metadatos/fuente en la mismaTX.32comandos originales y8variantes ejecutados de verdad por API de almacén: rojo40tras commit original por falta de metadatos; verde40/40 con raíz y replay sin recaptura. No es Undo/Redo ni HTTP.

Componentes adicionales comprobados: físico18/18 tras rojo específico17/18(port_blocked al restaurar disabled sobrecableintacto); consentimiento nativo25/25 tras rojo24/25(nombreJSONconescapesUnicode equivalentes) y grupos21/21base-only; transición nativa22/22 después de corregir INSERT de columna generada hardware_profile_revision(15fallos previos de la misma causa). Declarar columnas generadas como anclas no las hace escribibles.

Revisión independiente del tramo original en curso:9negativos/controles propios ejecutados por coordinador,8PASS/1FAIL confirmó downgrade a v1 cuando faltaba metadata de una captura v2. El selector consultaba sólo metadata; se amplió a marcadores propios raw/group document para conservar rechazo sin consentimiento. Aún pendiente repetir esos9 tras fix. El revisor también prepara4casos propios de firma de ports.update; no se atribuyen ejecuciones propias al revisor.

Legacy V01:27casos rojos válidos sobre stubs, preparando suplemento rotulado, nojournaloriginalinventado. Admission:19métodos iniciales tenían23aserciones fallidas y1error de fixture(cable sin ambos extremos en la mismaTX); se corrige fixture y repite. El caso de volumen se cambió antes de ejecutar a9217reservas repartidas en96dispositivos/grupos96 dentro de rack1000U, simulado rack.delete, sin reclamar ejecución forward real por ese selector.


## 18.11.2026 · Paso55 / I-02.04 completado

Integrado backend33/8 sin recorte: productores/evidencia/raíces, adaptaciónv1, metadatos/autoridad, preview/ACK/consentimiento, inversas/Redo/replay/cancelación, impacto/elegibilidad y API/OpenAPI; migración49 aditiva y backup/Restore coherente. R966/966, ROOT155/155, migración26/26, frontera ROOT49 7/7; roundtrips reales y revisión independiente. D/VM/QA y paquetes48 conservados; sin commits/push.

Sólo55 in_progress→done: +5/12,1447/42→2929/84=34,87/100 del cierre restante;78done/201pending/1in_progress. No porcentaje global nuevo, no cierre56/57 ni adopción. Continuar56 con GUI/manual EN/DE/ES y ampliación de recorridos por familia, reutilizando estos verdes. [Cierre55](PASO-055-IMPLEMENTACION-REHACER.md).
