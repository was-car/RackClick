# I02 · Evidencia y consentimiento nuevos de grupos · v2 de diseño

17.11.2026. **Definición revisada independientemente; no implementación ni formato de producto disponible.** Paso53/I02.02. Complementa [el contrato de Rehacer](CONTRATO-REHACER-COLABORATIVO-I02.md) y [el catálogo finito](CATALOGO-COMPENSACIONES-I02.json), sin cambiar sus33comandos o acreditar otras inversas.

[Perfil legible por herramientas](PERFIL-EVIDENCIA-GRUPOS-V2-I02.json). Es una especificación de diseño, no un JSONSchema/OpenAPI instalado. La elección técnica amplía los manejadores propios y Npgsql/PostgreSQL existentes; no añade bibliotecas, claves MFA, una nueva capacidad o infraestructura externa.

## Alcance y punto de partida

Se definen las variantes V05–V08: mezclar altas/bajas; cambiar nombre/prefijo/orden de grupos o puertos retenidos; retype permitido por las reglas del equipo genérico; restaurar enlaces sobre extremos reservados. Pueden combinarse, pero siguen siendo una sola operación atómica. No se vuelve editable el hardware de perfil fijo ni se inventa un circuito interno.

Hoy la captura v1 contiene filas completas de grupos/puertos/cables y ambos endpoints, formatVersion1/complete e identidad de cliente/equipo. Su límite de captura es8MiB; las inversas puras comparan supervivientes exactos y mantienen sus cotas, incluidos256IDs afectados. La restauración de cables llama a `ConfirmReserved` con un objeto vacío: un extremo reservado se rechaza, no se libera. El preview actual calcula un digest determinista; **no** es un HMAC, un recibo aleatorio de un solo uso ni acredita caducidad. Nada de esto se modifica en53.

Alternativas consideradas: ampliar v1 agregándole campos opcionales que sus lectores estrictos no conocen; aceptar un before/after del navegador; o **un nuevo formato explícito más consentimiento registrado por el servidor**. Se fija la tercera. V1 continúa con lectores/semántica actuales; v2 requiere un manejador distinto y versionado. No hay fallback que acepte una v2 incompleta como v1.

## 1. Evidencia necesaria

La evidencia nace en el servidor durante la misma transacción de la mutación original, con revisión bloqueada y permisos vigentes. Vincula actor/Systemhaus/cliente/equipo, action y operationId/requestId originales, resultado y revisiones adyacentes. El navegador nunca propone los valores a restaurar.

| Sección | Contenido y finalidad |
|---|---|
| Identidad/manifiesto | Versiones de formato y esquema de filas, UUID de evidencia/origen/actor/ámbito, beforeRevision/afterRevision, digest del resultado y del conjunto. Evita mezclar evidencias, revisiones o familias de comando. |
| Before/after locales | Filas completas de grupos y puertos, nombres/prefijos/tipos/roles/propiedades, `gn` y `sort_order` literales. Se guardan valores individuales; no se recrean desde plantilla ni se homogeneizan atributos. |
| Before/after de cables | UUID, nota/color/patch/propiedades/fecha y dos filas de endpoint ordenadas por ordinal0/1. Incluye cables incidentes cuyo otro extremo esté fuera del equipo. |
| Ancla del equipo | Fila/identidad/ubicación/perfil y restricciones del equipo que no cambian por editar grupos. Se usa para validar el contexto, no para restaurar metadatos ajenos. |
| Anclas externas | Puertos remotos y sus pertenencias/grupo/equipo/perfil, estado, cara/conector/roles/propiedades pertinentes. Se capturan para los IDs remotos de la unión de enlaces before/after, incluso si después el cable ya no existe. Son precondiciones: la inversa **no** restaura esas filas externas. |
| Delta derivado | Conjuntos UUID separados de añadidos, eliminados y supervivientes actualizados; orden antes/después; enlaces retirados/restaurables; reservas relevantes. Se deriva de los mapas completos y se contrasta con el recibo original. No se toma de índices visuales o `gn`. |

Un grupo mixto puede requerir eliminar lo añadido, restaurar lo retirado y revertir cambios de supervivientes. Se comparan las filas completas after con el estado actual antes de aplicar todo. Para reordenar se restauran los `sort_order` demostrados, no se renumeran puertos por su etiqueta o `gn`. Retype exige revalidar enlaces/conectores/energía/roles; si no cabe, conflicto íntegro, no desconectar automáticamente.

`device.editPortGroups` no crea cables nuevos: su after no puede introducir conexiones ajenas al before. La evidencia de sus compensaciones/Redo mantiene el vínculo al mismo original y tipa la dirección; no admite un conjunto arbitrario de cables por ser «otra inversa». Toda conexión debe tener exactamente dos endpoints válidos y al menos uno local en el original. Desconectar/restaurar afecta únicamente a los IDs demostrados.

### Completitud, tamaño y compatibilidad

- Cada estado admite las cotas del forward:0..32grupos,0..3072puertos,0..3072cables y0..6144endpoints. La unión before/after puede llegar a64grupos y6144puertos por reemplazo; los cables de este original son como máximo3072. No se confunde el límite256del lector puro existente con una exclusión de un reordenamiento válido mayor.
- V2 conserva un manifiesto inmutable y partes binarias ordenadas de como máximo65536bytes, con índices/conteos/longitudes/digests y digest raíz. Las partes pueden cortar un registro o carácter UTF8: el lector debe recomponer el flujo con decodificador incremental; nunca analizar un fragmento como JSON completo. No se fija8MiB como nuevo techo de la evidencia total.
- El tamaño total deriva de las cotas válidas de filas/campos del forward; se exige lectura/escritura en flujo y recursos acotados por parte, no materializar todo en memoria. Las cuotas, DDL y pruebas de memoria/tiempo se concretan en I02.03–.05. Un límite técnico no puede convertirse silenciosamente en recorte funcional: si la implementación no soporta el volumen permitido, esa cobertura sigue pendiente.
- Los límites ordinarios actuales de HTTP (16384 bytes) y del lector `Ids` (256 elementos) no transportan todos los ACK reservados o reordenamientos aquí definidos. I02.03–.05 deben especificar y probar DTO/lectores y cuotas propios para estos volúmenes, sin relajar globalmente los comandos existentes ni recortar la lista exacta. Estos límites actuales no acreditan el flujo nuevo.
- El manifiesto y todas las partes before/after se confirman en la transacción original. `complete=true` sólo cuando todo existe y se ha verificado; duplicados, partes ausentes/extra/desordenadas/alteradas, campos desconocidos, pertenencia inválida o cuentas/longitudes distintas hacen la evidencia no utilizable. Nunca restauración parcial.
- Hash/versionado usan codificación canónica del servidor, UUID y conjuntos ordenados, columnas tipadas y precisión decimal/fechas exactas. No traducir o normalizar nombres del usuario; null no es0. Un hash comprueba integridad/coherencia, no protege contra un propietario de DB malicioso que reescriba todo el historial.
- Las filas originales/partes son append-only tras commit, protegidas por permisos de ejecución separados del owner/migrador. No se reescribe auditoría vieja ni se convierte una captura incompleta en completa. Migración/privilegios/consumidores nuevos requieren implementación y revisión; no se ejecutan aquí.

V1 completa y válida puede aportar los before/after locales, cables y endpoints que ya demuestre. Para un caso reservado, un **suplemento append-only de elegibilidad** puede capturar las anclas remotas actuales bajo locks y el fence causal de52: revisión vigente del cliente = revisión esperada = revisión after del recibo causal inmediato elegible. En el primer Undo es after(O); en Rehacer es after(U). En una cadena tipada posterior se usa el nuevo recibo admitido, nunca se retrocede automáticamente al primer O ni se renueva la revisión para forzar elegibilidad. El suplemento enlaza el digest exacto v1 y se rotula como observación actual, no como fila remota histórica que v1 nunca guardó. No se cambia el original ni se inventan datos faltantes; v1 inválida/incompleta no se reconstruye desde la GUI. El adaptador y su prueba son pendientes I02.03–.05, no disponibilidad automática de los recibos viejos.

## 2. Reserva y alcance de la confirmación

Se permite proponer la restauración sobre un puerto reservado sólo si la evidencia y las precondiciones actuales lo demuestran, permanece libre de otro cable y sigue vigente la revisión exigida. Se distinguen el puerto existente cuyo estado reservado coincide con el after registrado y el puerto local ausente que se restaurará con estado reservado demostrado en su fila original: en este segundo caso se exige ausencia actual/UUID no reutilizado, no un estado de reserva en una fila que todavía no existe. Una reserva cambiada por otro commit invalida el candidato; el consentimiento **no** levanta ese conflicto. `reserved` se conserva: no se cambia a libre ni se atribuye un propietario de reserva, dato que el modelo no demuestra.

Se muestran por separado grupos/puertos a eliminar, restaurar y actualizar, orden/tipo antes/después, cables/endpoints y la lista exacta de puertos reservados afectados, locales o remotos, existentes o a restaurar. Una fila a restaurar se rotula como tal, no como puerto vivo. Nombres son ayuda de presentación; la identidad sigue siendo UUID. La lista de reservados es un conjunto exacto, sin duplicados, faltantes ni IDs sobrantes, contenido en la unión local/externa derivada; la cota conservadora es6144+3072=9216IDs. Conjunto vacío se representa vacío, no «consentí todos». Ocupado/defectuoso/deshabilitado/incompatible sigue bloqueado aunque se marque una casilla.

La confirmación exige reconocer el impacto/diferencias exactos y, cuando aplica, el uso de los extremos reservados enumerados sin cancelar su reserva. `acknowledgedImpact` debe sertrue. Si la lista reservada no está vacía, `acknowledgedReserved` debe sertrue y los IDs coincidir exactamente; si está vacía, el valor esfalse/no requerido y la lista vacía. No se admite un «todos» genérico. El nuevo recibo no concede lectura/edición, no es un segundo factor ni una firma de no repudio, y no demuestra que una persona haya leído la pantalla: registra el reconocimiento enviado por el actor autenticado sobre datos concretos.

## 3. Recibo nuevo y protocolo de tres fases

1. **Preview servidor.** Revalida sesión/read+edit, revisión, original propio y evidencia; calcula candidato/impacto/reservas y sus digests bajo locks. Emite `previewId` y expiración de300segundos, medidos por el reloj de PostgreSQL tras completar la captura y las esperas. No cambia inventario/revisión; puede registrar metadatos transitorios de preview.
2. **Reconocimiento explícito.** Con sesión/CSRF vigentes, el usuario confirma ese preview y sus listas exactas. El servidor vuelve a contrastar el contexto y crea un registro `consentId` de estado issued. No puede extender la expiración del preview. Sus referencias son UUID generados por servidor: identificadores de consulta, **no credenciales bearer**; poseerlos no autoriza ninguna operación.
3. **Mutación.** Usa el payload de diseño de52 `{operationId}` sin snapshots ni campos extra; una cabecera nueva de diseño `X-RackClick-Consent-Id` transporta la referencia pública al consentimiento. El perfil de digest v2 debe incluir esa referencia junto con cuerpo/actor/cliente/ETag/acción, y quedar identificado en el recibo. Se revalida el registro y se consume en la misma transacción que cambios/revisión/auditoría/operación. Sin nuevo endpoint/DTO/cabecera aceptada o migración por este documento.

El registro vincula `consentId`, `previewId`, epoch del emisor, actor y digest de sesión actual, Systemhaus/cliente/equipo, original y U si esRedo, dirección, digest raíz de evidencia/candidato/impacto, revisión esperada, UUIDs/digest de estado de reservas, reconocimientos y fechas UTC. Direcciones undoGroupV2/redoGroupV2 son distintas. No se reutiliza confirmación de O, U, otra dirección, otra revisión o sesión.

La referencia pública, el cuerpo y el resto de metadatos idempotentes pueden conservarse en el journal para reintento exacto; cookies, token de sesión, CSRF o credenciales no se guardan ahí. El servidor exige su propio registro y todas las autorizaciones, no un booleano/digest que el cliente pueda inventar. No hay MAC secreto nuevo ni clave MFA que distribuir. Los formatos de digest v1 y v2 se discriminan por recibos/perfil del servidor: no probar algoritmos alternativos hasta encontrar uno que pase.

El lector v1 y el cuerpo público actual de `operations.compensate` permanecen intactos. Una fuente v2 se despacha por su formato y dirección explícitos al nuevo camino; faltar el consentimiento no permite caer al camino v1. Para una v1 con suplemento, el registro verificado de suplemento/consentimiento selecciona el adaptador v2: no basta un flag del navegador. Una referencia presente pero inválida no se ignora para probar otro camino. Para puros v1 ya soportados continúa su contrato existente. La propuesta `operations.redo` de52 sigue sin implementar; su payload permanece cerrado a operationId y el consentimiento se liga fuera de él, sin romper la idempotencia.

## 4. Caducidad, concurrencia y recuperación

La validez es `clock_timestamp() < expiresAtUtc` después de todos los locks/esperas y de nuevo antes del commit. No usar hora del navegador, `now()` o inicio de transacción como reloj de caducidad. Las revalidaciones de sesión/permisos siguen su orden global existente; I02.03 concretará el orden de locks compatible, sin introducir una segunda jerarquía que pueda hacer deadlock.

| Caso | Decisión requerida |
|---|---|
| Misma referencia con otra operación/dirección/actor/cliente/revisión/lista | Rechazar sin cambio. No revelar datos de otro ámbito. |
| Cambio tras preview o espera de lock | Revalidar todo; conflicto o expiración, sin aplicar parcialmente ni consumir por un commit fallido. |
| Dos solicitudes distintas con el mismo consentimiento | Como máximo una confirma. La otra no ejecuta; consumo ligado al requestId/digest de la ganadora. |
| Misma solicitud/clave/cuerpo ya confirmada | Devolver recibo original con autorización vigente antes de tratar consumo/caducidad. No exigir consentimiento nuevo para repetir una respuesta ya guardada; no repetir efectos. |
| Evidencia/ack/hash incompleto o corrupto | Rechazar; no volver a crear intención o modificar cuerpo/clave/revisión automáticamente. |
| Error de auditoría, SQL o persistencia de partes/consumo | Rollback de la transacción completa. Sólo éxito tras commit. Un fallo de primera ejecución no quema el consentimiento sin commit. |
| Sesión o permiso revocado | Sin efectos. Con lectura conservada puede consultarse el recibo original si corresponde; eso no concede replay/cancelación con escritura. |
| Consentimiento expirado sin resultado confirmado | Consultar el original y resolver/cancelar su intención de forma explícita. Preview/consentimiento nuevos implican nueva intención/clave; no sustituir una parte del cuerpo incierto. No inferir «nunca se guardó» de ausencia de recibo. |
| Reinicio/restore/cambio de emisor | Nuevo epoch invalida consentimientos no consumidos; exige nuevo preview. Replay de un commit ya confirmado conserva sus reglas, incluso tras reinicio. La integración de Restore debe invalidar el epoch también si conserva PID. |
| Cambio de cuenta/cliente o A→B→A | Borrador inválido. El journal incierto conserva su actor/origen; callbacks viejos no confirman la nueva vista. |

Los estados son issued, consumed, expired o revoked. El estado/fecha de consumo se persiste con el requestId/recibo confirmado, sin secretos. La emisión/limpieza/rate limit de metadatos temporales y límites de retención se implementan y prueban en los siguientes pasos; no se promete conservación ilimitada o supervivencia de un consentimiento a un reinicio.

## 5. Compatibilidad, alcance y continuación

Esta definición no cambia la autorización read+edit de grupos ni da permiso global para borrar entidades; otras inversas de I02 conservan sus capacidades por efecto real. Tampoco modifica gracia45/exención global o autenticación MFA. Las identidades/cables/propiedades originales siguen siendo datos, no HTML/SVG ejecutable.

En I02.03 se concretan comparación completa, locks, migración/almacenamiento/perfiles de digest y adaptadores. I02.04 implementa sin recorte implícito; I02.05 prueba casos mezclados/orden/reserva, compatibilidad v1/v2, los volúmenes completos del forward y GUI/manual con estados honestos. I02.06 revisa el resultado conjunto. Un422o un rechazo seguro por falta de evidencia no acredita las inversas prometidas.

53no altera aplicación, SQL, endpoints, claves, catálogoQA/guías o instalaciones, ni convierte las variantes en disponibles. D y las observaciones de Wascar se conservan.

[Revisión independiente](../evidence/s1-20261117/i02-02-evidencia/review/DICTAMEN.md). Sólo definición I-02.02; no implementación, disponibilidad o aceptación de I02 completo.
