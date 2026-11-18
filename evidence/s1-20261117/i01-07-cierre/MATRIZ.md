# Matriz de cierre técnico · I-01

17.11.2026. **Cierre técnico contrastado y revisión independiente favorable.** Ninguna fila es una prueba nueva del producto en esta tanda.

| Criterio fijado | Soporte comprobable | Disposición propuesta y límite |
|---|---|---|
| I01.01: candidato propio y vistas adyacentes, sin snapshot inverso enviado | [C2 GUI](../../../docs/C2-GUI-GRUPOS-25-10-2026.md), candidato frontend y contrato `operations.compensate`. [Fuentes49](../i01-05-candidata/FUENTES.json), [GUI49](../i01-05-candidata/GUI-RESULTADO.json). | La petición inversa sólo identifica `operationId`; servidor obtiene evidencia original. Tras recargar sin vista anterior no fabrica otro candidato. Ante incertidumbre recupera intención original. |
| I01.02: alcance/confirmación y límites | `InventoryGroupCompensationScope`, pruebas de candidato/límites256/257 y32grupos; diálogo con UUID y casilla, Cancelar/reabrir. [Matriz49](../i01-05-candidata/MATRIZ.md). | Retirar/restaurar conjuntos separados; evidencia completa acotada. Mixtos, renombre/reordenamiento y evidencia incompleta no se ofrecen como inversa pura. |
| I01.03: consulta/reintento/cancelación y contexto | [Matriz recuperación](../../../docs/C2-MATRIZ-RECUPERACION-25-10-2026.md), revisiones query/context/eligibility/instant/permission; Node54 y API20 de49; revisor49 con sólo read+edit, revocación→403 y replay. | GET no reenvía escritura. Conserva actor/cliente/cuerpo/revisión/clave, invalida borrador tras otra revisión/cuenta/permiso/cliente. Pruebas históricas de carreras/contexto son de su artefacto anterior; el código y pruebas relevantes actuales se contrastan, no se finge reejecución. |
| I01.04: contexto estructural honesto | `test_pure_growth_restores_exact_rows_and_feed_has_no_fake_port_updates`; prueba de reducción con unavailable feed; `API-RESULTADO.json`49. | `notAvailable` explícito con listas de contexto vacías. Grupos/puertos/cables retirados/restaurados no se rotulan como `changedIds`. No se inventa historial estructural. |
| I01.05: candidata coordinada, API+GUI y revisor | [Candidata49](../i01-05-candidata/CANDIDATA.json), [coordinación](../i01-05-candidata/COORDINACION.json), API20/Node54/Edge1escenario4bloques; [revisión](../i01-05-candidata/review/DICTAMEN.md) con2casosPG propios. | DLL768/frontendf46d/manifiesto3ef5/SQL48,26operadores y dependencias. Stage/runtime/MFA/SCM/TLS previos coordinados por identidad. No es nueva instalación completa ni instalador Online. |
| I01.06: guiones sólo en selección real y resultados conservados | [Guion50](../../../docs/GUION-QA-I01-GRUPOS-CANDIDATA.md), [integridad50](../i01-06-guiones/VERIFICACION-CIERRE.json), Python53, Edge8bloques y [revisor50](../i01-06-guiones/review/DICTAMEN.md) con4controles propios. | QA112–117 condicionados a manifiesto/par/76payloads medidos y rolesready.180casos y JS de almacenamiento intactos. Selecciones actuales no se cambian y no habilitan esos seis. No equivale a Pass manual ni salud del host. |

## Cierre de I01: contraste transversal

| Parte del cierre literal | Resultado demostrado / evidencia |
|---|---|
| Ambas inversas puras funcionan en GUI | Edge49 ejecuta crecimiento→compensar y reducción con cable→restaurar, sobre misma candidata. No se traslada el PASS antiguo DLL5eb al binario actual. |
| UUID, atributos, fechas y extremos exactos | GUI49 y API49 comparan9tablas originales; revisor49 repite ambos casos con Unicode/fechas/extremos, replay y reinicio del proceso. La revisión y auditoría sí avanzan por commits; no se borran para fabricar igualdad. |
| Conflictos/revocación/replay/rollback sin pérdida ni éxito falso |20API49 incluyen revisión posterior, actor/ámbito/CSRF, extremos ocupados/reservados/ausentes, evidencia corrupta, concurrencia, caducidad durante espera, revocación durante bloqueo y fallo de auditoría. Datos/revisión/auditoría/operation preservados al rechazar. Journal GUI y contexto conservan sus controles propios. |
| Build/hash y pruebas identificados | Candidata F12-48-01 congelada,79archivos de aplicación (76payloads+3controles),2021payloads totales,48SQL,26operadores. Hashes completos en las referencias. Sin build nuevo. |
| Revisión distinta del resultado | Revisiones previas se conservan; esta tanda solicita una revisión del cierre conjunto y de sus límites, no sustituye los dictámenes anteriores. |
| QA registrado y aceptación | QA técnico automatizado y guiones/disponibilidad registrados. Aceptación manual de Wascar no ejecutada ni inferida; `aceptacion_objetivo` permanece pending. No se abren sus resultados personales ni se modifica D. |

S13 se enlaza al crecimiento de+2 conservando cable/watts/color/IDs en `GroupGrowthCompensation.grow`, además del diálogo. S14 se enlaza a preview/reducción/restauración y rechazo de ocupantes ajenos. S30 se enlaza a revisión posterior/conflictos y a no restaurar snapshots de navegador. CRev4C0/C10 se apoya en autorización vigente del servidor, reversión transaccional, texto como datos y GUI RC9 existente; no se presenta como una auditoría universal o paridad total offline.

## Hitos que se propone conciliar, sin adopción

Definición ya done. `implementacion_completa`, `pruebas_mismo_alcance`, `revision_distinta` e `integracion_candidata_actual` pueden pasar a done **en el alcance técnico de inversas puras** por esta matriz y el dictamen independiente. `aceptacion_objetivo` sigue pending. No cambia criterio/peso de I01 ni sus dependencias. El contador de resultados con todos los checkpoints done es técnico, no número de resultados adoptados por Wascar.

Redo/historial, cambios mixtos o arbitrarios, paquetes nuevos, disponibilidad en D, una nueva instalación Windows y aceptación final mantienen sus propios requisitos; no se acreditan al cerrar I01.

Observaciones conservadas:46mantiene exit1/hijofailed/flags globales de raícesfalse y raíz adicional sin causa medida; aquí no se comprueba estado actual de certificados.47mantiene297coincidencias clasificadas, no scanner0.50corrige lectura doble del manifiesto con prueba y revisión registradas. Los tres hechos no se ocultan ni se convierten en una nueva ejecución.

[Revisión independiente del resultado](review/DICTAMEN.md). Aceptación manual/adopción pendientes; no cambia D ni QA.
