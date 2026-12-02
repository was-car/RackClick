# Revisión independiente · ejecución delegada A-02.01 / paso86

01.12.2026. Revisor: `a02_independent_review`, distinto del autor de los dos focos nuevos. **FAVORABLE_TECNICO_A02_86_DELEGADO_V5**, limitado al recibo y candidata identificados. Única escritura del revisor en esta ampliación: este archivo. El dictamen anterior permanece sellado y conserva su contexto original.

## Criterio y decisión

La petición de Wascar —«Podemos continuar sin hacer estas pruebas, o mas bien, podrías hacerlas tu mismo?»— autoriza delegar la ejecución en Codex. No constituye aceptación de resultados aún no presentados. `docs/CONCILIACION-A02-DELEGACION-V5.md` identifica la instrucción y muestra la sustitución v4→v5 exclusivamente del actor de A-02.01: «Wascar o Codex por delegación expresa de Wascar recorre…». Conserva recorrido, ambos tipos/sentidos, homónimos, varios padres explícitos, peso1/4 y revisión distinta. No cambia la aceptación final ni las reglas de otras tareas.

La ejecución dedicada y esta revisión satisfacen técnicamente86 bajo esa conciliación. **Sólo86 puede pasar de in_progress a done y sumar1/4**:91/2→183/4,45,50→45,75/100 del cierre restante;112done/168pending/0in_progress.87–89 no vuelven a sumar.90 y `target_acceptance` de A-02 siguen pendientes; no se atribuye Pass personal ni adopción a Wascar. El revisor no editó el ledger ni presupone aprobada una modificación adicional a actor/estado/evidencia de86; la conciliación final debe conservar los otros279subpasos y sus pesos.

## Evidencia contrastada

Fuentes nuevas consultadas completas:

- `development/frontend/tests/browser-a02-delegated-relations.mjs`: `pointer`, `key`, `select`, `navigation`, `relation`, `follow`, controles de membresías/efectivos y escritura de `delegated-route.json`.
- `development/server/tests/test_a02_delegated_relations_gui.py`: `restricted_runtime`, `main`, validación de candidata/salidas, fixture, comparación de ocho tablas y parada/huellas finales.

Se reutilizan los helpers previamente revisados de `test_a02_admin_gui.py`, `test_admin_group_relations_gui.py` (`fixture`, `relational`), `MatrixLab`, soporte Edge/CDP y Windows job. Verifiqué las11huellas del recibo tanto en ROOT como en el checkoutR, todas coincidentes; esta comprobación de huellas no supone una nueva auditoría completa del contenido de cada helper.

Se leyeron `browser/result.json`, `browser/browser.json`, `browser/delegated-route.json`, `DELEGACION.json`, la conciliación v5 y la copia v4 preservada. Inspeccioné las seis imágenes nuevas `01-user-memberships` a `06-customer-group-no-inheritance`.

Referencia: candidata51-A01-01/esquema51,79archivos; manifiesto `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618`, DLL `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80`, frontend `edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`. Recalculé el manifiesto y las79huellas de archivos: coinciden. Fuente de navegador `469d3c152c10a34d2b3bef10578e56781fab403677f6afd5e98c43a4b9239bed`; runner `8651cf023bee4e4f094fd5f6ac27cdf8977bc8578f141958f6ef25932c237630`.

## Resultado y atribución

El recibo ejecutado por el equipo registra Windows11, PostgreSQL17.11, Edge158.0.4370.45, salida0 y cuatro comprobaciones PASS. En sus datos comprobé:

- **17eventos de puntero**: objetivo visible, punto central no tapado y evento de navegador `isTrusted=true`; **siete selecciones** con foco en el control esperado. `Input.dispatchMouseEvent` y `Input.dispatchKeyEvent` generan la interacción del recorrido; no se sustituyen sus enlaces por `HTMLElement.click()`.
- Mismo usuario elegido por UUID→dos grupos homónimos de membresías→consulta real de efectivos: cuatro orígenes explícitos, ambos UUID de grupo de usuarios, un cliente, lectura global de Systemhaus sin administración global y ninguna procedencia de cg2.
- **Cuatro enlaces**:u1→cg1→u2→cg1→u1. Los cuatro destinos tienen tipo/UUID correctos y foco transferido a `relationGroupId`. Las capturas muestran u1 con un miembro/tres concesiones y u2 con el mismo miembro/una concesión; no se fusionan por nombre.
- Ambos grupos de clientes homónimos contienen el mismo cliente literal. cg1 muestra dos grupos de usuarios como origen; cg2 muestra «Sin relaciones», sin concesiones heredadas. Cambiar de tipo limpia la selección anterior. Nombres `<img>`, `<b>` y caracteres japoneses se ven como texto y no crean esos elementos DOM.
- Cero escrituras administrativas; comparación de las ocho tablas de relaciones igual antes/después. El recibo registra runtime sin superusuario/DDL/propiedad, denegación real de CREATE TABLE y preparación runtime. No reejecuté estas comprobaciones SQL.
- Sin excepciones JavaScript ni `failureType` en el recibo final; laboratorio y servidores detenidos, fuentes/candidata invariables. Las copias públicas ROOT/R son iguales.

En las seis capturas son legibles los datos relevantes y el foco de los selectores; los UUID de las relaciones permiten distinguir los homónimos y la información coincide con el recibo. Algunas capturas desplazan el encabezado fuera de la vista al centrar el detalle; no se convierten en evidencia de una navegación completa sólo por imagen. No se encontraron nuevos bloqueantes de producto para el alcance86.

## Hallazgo menor y límites

**P3 estático del auxiliar**, `test_a02_delegated_relations_gui.py`, bloque `except Exception` posterior a `record.update(result='PASS',…)`: si `server.close()` lanzase después de fijar PASS, el handler añade `failureType` sin restablecer inmediatamente el resultado a FAIL. Es una limitación para futuras ejecuciones; no ocurrió en este recibo, que carece de `failureType` y confirma ambas paradas. No se atribuye a un defecto del producto ni exige alterar esta candidata para acreditar el recibo observado.

El login de preparación usa settersDOM/envío de formulario del harness existente, declarado expresamente en `inputMethods.loginSetup`. Los nombres `nativePointerCount`/`trusted` del recibo significan eventos del navegador mediante CDP; **no representan una sesión Windows Computer Use ni entrada física de Wascar**. El intento previo de Computer Use figura incompleto por el guard de actividad de entrada; según el registro del coordinador, no completó login ni recorrido. No lo ejecuté ni lo rehabilité.

La nueva ruta se ejecutó en un fixture sintético independiente, no en la instancia persistente de la guía anterior. No demuestra conexión con AD, toda la autorización posible, todos los temas/tamaños/idiomas ni WCAG completa. Demuestra los ejemplos explícitos preparados, sin inferir herencia por compartir cliente. EN/DE/ES y los demás recorridos conservan la atribución de la evidencia previa; no son nuevas ejecuciones de esta ampliación. MFA permanece desactivado sólo para el proceso de laboratorio; no acredita MFA nativo, HTTPS, servicioWindows, instalación o adopción.

## Qué hizo realmente este revisor

Realicé lectura estática, inspección de las seis capturas y verificaciones Python de hashes y coherencia de los recibos. No repetí el foco, las suites anteriores, PostgreSQL, DDL, navegador, Computer Use, compilación ni instalación; no abrí credenciales/resultados personales, D o VM y no modifiqué producto/SQL/ledger/documentación ajena.

Verifiqué también el sello anterior:29archivos listados en su `SHA256SUMS`, sin discrepancias; el hash de ese manifiesto coincide con `DELEGACION.json`. La copia `baseline-v4/PLAN-CIERRE-RACKCLICK.json` coincide con la huella registrada. El dictamen anterior mantiene SHA256 `ee2a6591ebefc7bd327472c90a6dda380b55efe0793ccc5ab98c92e8971c5697`.

La delegación y la evidencia permiten cerrar la ejecución técnica86 bajo v5. La decisión final90 y la aceptación objetivo de A-02 continúan separadas y pendientes de Wascar.
