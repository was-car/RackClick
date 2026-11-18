# I-01.05 · coordinación y pruebas sobre los mismos bytes

17.11.2026. Aplicación fijada: manifiesto3ef5e4e9…, servidor768df75e…, frontendf46d3b69…, SQL001–048. Identidades completas y copias exactas en `CANDIDATA.json`; fuentes/casos en `FUENTES.json`.

| Parte del criterio | Comprobación de esta tanda | Evidencia/reutilización y límite |
|---|---|---|
| Congelar candidata coordinada |2021payloads del conjunto F12 identificados; copia de79archivos de aplicación idéntica al original;26operadores iguales a las fuentes. |`CANDIDATA.json`. No recompilar ni sustituir frontend por una versión antigua de C2. No es una nueva Release o instalación. |
| Coordinación con MFA | La aplicación es exactamente la de F12.01–.05; los55casosHTTP/auxiliares y3recorridos TLS/Windows del proveedor normal ya revisados se vinculan por SHA256. |`COORDINACION.json`. Los nuevos escenarios de grupos usan proveedor desactivado explícitamente en el laboratorio de desarrollo; no se presentan como un nuevo loginMFA o TLS. |
| Coordinación con instalación/runtime | Misma selección de operadores, runtime.NET10.0.12, PG17.11 y SQL48. Se contrastan recibos44 de verificador/Stage/runtime y46 de cuenta estándar/cadenaSCM/proveedor/KestrelTLS de esos bytes. | Evidencias históricas ligadas en `COORDINACION.json`, no ejecuciones nuevas. Staging/SCM de laboratorio no equivalen a un nuevo New/Restore, instalador o reinicio Windows. La cadena final instalada y la aceptación mantienen su alcance propio. |
| API: evidencia del servidor | Cuatro casos `GroupEditEvidence`: captura completa de filas/ámbito, reducción/replay/reinicio/inversa, rollback de auditoría y evidencia excedida explícitamente no disponible. |`API-RESULTADO.json`. Fixture SQL sintético independiente; no before del navegador como autoridad. |
| API: crecimiento puro | Siete casos de `GroupGrowthCompensation`: exactitud de filas, replay/cancelación/reinicio, evidencia corrupta/mixta rechazada, revisión/estado posterior, actor/cliente/CSRF/permisos, fallo de auditoría/concurrencia y revocación de permiso durante espera. | Se elimina sólo lo añadido. Las filas preexistentes, cables y endpoints quedan intactos; rechazo no cambia datos/revisión/auditoría. |
| API: reducción pura | Nueve casos de `GroupReductionCompensation`: UUID/filas/cables/fechas/contexto, replay/cancelación/reinicio, evidencia corrupta/mixta, IDs reutilizados/estado/revisión, extremo remoto ocupado/reservado/faltante, ámbito/CSRF/revocación, rollback/concurrencia, caducidad durante espera y par eléctrico revalidado. | Se restauran datos completos originales; no se desplaza al ocupante remoto ni se acepta una instantánea ajena. |
| GUI: ambas inversas | Edge real: ampliar un grupo→confirmar Deshacer; quitar grupo/puerto/cable→confirmar restauración. Alcance con UUID exactos, casilla obligatoria, Cancelar/reabrir, respuesta200perdida, journal/recarga y replay original. |`GUI-RESULTADO.json`: un escenario, cuatro bloques,22,92s. La petición inversa lleva sólo `operationId`; un segundo navegador lee el mismo estado y Lector no tiene Deshacer. |
| Persistencia | Después de las inversas, las nueve tablas de inventario son exactamente las iniciales; también fechas de conexión y ambos extremos. Se reinicia el proceso del servidor y se comparan proyecto/tablas. | No reinicio del sistema operativo. La revisión del cliente aumenta por cuatro commits esperados; no se borra la auditoría para simular igualdad. |
| Contratos/contexto frontend |54casosNode en siete módulos de candidato, crecimiento/reducción, atributos/energía y contexto de diálogo/edición rápida. |`NODE-RESULTADO.json`. Son módulos puros, separados del escenario de navegador/API. |
| Revisión distinta | Revisión del alcance coordinado y controles independientes sobre esos bytes. | Dictamen independiente favorable enlazado al cierre; no se basa sólo en los PASS del autor. |

## Alcance conservado

La función no ofrece Redo ni inversas de cambios mixtos, renombres/reordenamientos o evidencia incompleta. Esas tareas no se dan por resueltas por este control. El contexto estructural conserva `notAvailable` cuando corresponde; puertos/grupos/cables retirados o restaurados no se hacen pasar por `changedIds`.

Los límites completos de evidencia y la autorización actual se mantienen en el servidor. El cliente sólo describe lo observado y solicita compensar una operación propia. Los scopes actor/cliente/revisión siguen vinculados en consulta, reintento y cancelación.

QA112–117 continúa `planned`; no se modifican los guiones/disponibilidad de I01.06 ni resultados personales, ni se acepta el resultado completo de I01.07. D y todas las VM están fuera de esta tanda.

[Revisión independiente](review/DICTAMEN.md). Sólo I01.05; I01.06/.07, QA disponible y aceptación del resultado siguen pendientes.
