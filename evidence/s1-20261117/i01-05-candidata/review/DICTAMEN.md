# Revisión independiente · 49 / I-01.05

17.11.2026. **Favorable en el alcance literal de I-01.05; `criterionMet=true`.** Revisor distinto del coordinador y sin participación en el producto evaluado. No se modifica el ledger ni se asigna crédito.

El criterio es «Congelar candidata coordinada con MFA/instalación y probar API+GUI sobre sus bytes; revisión distinta». El plan numerado asigna 49 a I-01.05. La referencia histórica 49/A-01.01 está corregida expresamente por esta tanda.

## Decisión sobre la coordinación

Se comprobó la selección F12-48-01: descriptor y lista de archivos congelados, 2021 payloads y dos archivos de control, sin archivos adicionales ni ausentes; 79 archivos de aplicación en original y copia privada, 26 operadores idénticos a fuentes y 48 SQL. Servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, frontend `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`, manifiesto `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`.

La coordinación tiene soporte identificable: recibos de integridad/Stage/runtime44 y sus operadores, disposición vigente48 y ensayo46 de cuenta estándar, cadena SCM, proveedor Windows normal y Kestrel TLS, ligados a esta misma aplicación. Se contrastaron por hash nueve referencias de COORDINACION y los vínculos adicionales de CANDIDATA. Es una combinación congelada que ya tiene evidencia MFA y de la cadena operativa; permite evaluar la compatibilidad de grupos sobre esos mismos bytes. Por ello satisface la coordinación pedida en este subpaso, sin atribuirle una nueva instalación completa.

Los resultados API/GUI actuales se refieren a esa DLL/frontend. Se correlacionaron los tres resúmenes públicos con sus originales privados y logs: 20 API, 54 Node y un escenario Edge de cuatro bloques, 22,92 s. La inspección del runner y escenario verifica el frontend suministrado explícitamente, las dos inversas, casilla, UUID, cancelación, respuesta comprometida perdida, recarga/replay, otra sesión, Lector y comparación SQL/persistencia. Son ejecuciones del coordinador, no pruebas nuevas del revisor. Los ensayos antiguos con DLL5eb1/frontend33cf sólo sirven de referencia funcional.

## Pruebas propias ejecutadas

Comando: `C:/Python312/python.exe -X utf8 -B .local/i0105-20261117/review-private/review_controls.py`, desde la raíz. **2/2 PASS**, cero errores, fallos u omisiones; 21,646 s de unittest y 32,562 s del control completo. Nuevo clúster PostgreSQL17.11, una base y bootstrap propios por caso, misma DLL congelada, Kestrel HTTP Development; proveedor MFA explícitamente desactivado.

| Caso propio | Resultado comprobado |
|---|---|
| `test_independent_growth_read_edit_no_delete` · 10,219 s | Actor con sólo `inventory.read` y `inventory.edit`, sin `inventory.delete`; ampliación y compensación propias. Revocar EDIT causa403 y preserva filas/revisión/auditoría/operation. Tras restituir EDIT, nueve tablas exactamente iguales al estado anterior, UUID/atributos/cable/ambos extremos incluidos; replay exacto y persistencia tras reiniciar el proceso. |
| `test_independent_reduction_read_edit_no_delete` · 11,422 s | Mismos permisos y control403, con reducción de grupo/puerto y dos cables afectados. Restauración exacta de nueve tablas, incluidos propiedades Unicode, fechas originales y ambos extremos; replay exacto y persistencia tras reiniciar el proceso. |

En cada base se midieron `schema_migration`: 48 filas y máximo48; rol de ejecución no superusuario, sin creación de roles/bases y distinto del propietario. `grant_runtime` es el helper genérico del fixture: este control no sustituye las denegaciones SQL del generador productivo ensayadas en47.

Se compararon antes/después 2174 entradas de archivos revisados: payloads, copia de aplicación, fuentes seleccionadas y evidencia. Todas permanecen idénticas; 28 fuentes contrastadas por hash y nueve referencias históricas. Las cifras644/656 fuentes y122 evidencias de INTEGRIDAD pertenecen al contraste del coordinador, no se convierten en un segundo barrido completo del revisor. Clúster y todos los procesos propios detenidos. El control adicional `provenance_checks.py` sólo correlacionó archivos existentes; no ejecutó otra suite del producto.

## Hallazgos y límites

- **Sin hallazgos bloqueantes ni defecto de producto reproducido** en los dos focos propios y la revisión acotada.
- **Gravedad media, observación operativa heredada de46:** se conservan exit1, hijo failed y flags de restauración global de raíces false; una raíz adicional tiene causa no medida. Los tres recorridos/16 bloques funcionales PASS no anulan esa observación. No se inspeccionó ni se declara el estado actual de certificados. No bloquea la identidad/coordinación técnica de49; sigue limitando cualquier afirmación más amplia de instalación/adopción.
- **Informativa, alcance de ensayo:** API/GUI de grupos y ambos casos propios usan HTTP Development con proveedor MFA desactivado. No prueban un nuevo login MFA, TLS o token de servicio. Las comprobaciones nativas46 se reutilizan por identidad, con su entorno y observaciones.
- **Informativa, evidencia47:** se mantienen297 coincidencias clasificadas del escáner, sin llamarlas scanner0. No se reejecutó ese escáner ni se verificó una seguridad universal.

No se ejecutaron nuevos Edge/Node/MFA/TLS, builds, instalaciones New/Restore, servicio/SCM, reinicio Windows, backup/restore ni ensayos en D/VM. No se tocaron cuentas, credenciales, servicios o certificados existentes; QA112–117, disponibilidad y resultados personales se mantienen fuera de la revisión. El conjunto interno no es un nuevo OfflineBundle/Online instalable ni una entrega adoptada. I-01.06, I-01.07 y aceptación de Wascar siguen pendientes. No se calcula un porcentaje global ni crédito en esta revisión.

## Archivos y símbolos consultados

Lectura focal de AGENTS y BRIEFING; continuidad, inicioS1, contrato, mapaRC9/R3, aceptación, README de servidor y equipo. Plan/PASO49, plan numerado y criterio del ledger; documentos C2 de evidencia y GUI; MATRIZ, RESULTADOS, INVESTIGACION, CANDIDATA, COORDINACION, FUENTES, INTEGRIDAD y resultadosAPI/GUI/Node de esta tanda. También registro candidatoF12, recibos44/Stage, ejecución nativa46 y cierre48 referenciados.

Código leído: `InventoryStore.Execute`; `InventoryCompensation.RequireCompensationAuthorization` y `CompensatePorts`; `CompensateGroupGrowth` y restauración/validaciones de `CompensateGroupReduction`; modo/composición de `MfaWindowsHostComposition`; `InventoryPanel.undoPorts` y construcción de `operations.compensate`; `InventoryGroupCompensationScope`; símbolos de candidato de `inventory-compensation.ts`. No se modificó ninguno.

Arneses leídos/reutilizados: `pg_support.Lab/Server/Client`, `InventoryPostgres.setUp/add_user/command/snapshot/preview`, `GroupEditEvidence.raw_state`, `GroupGrowthCompensation.grow/undo`, `GroupReductionCompensation.reduce`; `test_group_compensation_gui.main`, escenario `browser-group-compensation.mjs`, inventario durable del runner y wrapper privado `run_checks.py`. La lista completa de28 fuentes contrastadas está en FUENTES; un hash contrastado no se presenta como revisión línea por línea.

Artefactos propios privados: `review-private/review_controls.py`, `RESULTADO-PROPIO.json`, `execution.private.log`, `provenance_checks.py`, `PROVENIENCIA.json` y snapshot de hashes; fixture/secretos bajo `.local` protegido del helper. Sus resúmenes y SHA están en VERIFICACION.json. Este directorio público contiene únicamente dictamen, verificación sanitizada y sello.
