# Paso 56 · I-02.05 · GUI, guardas y manual

18.11.2026. Criterio técnico implementado y verificado en fuentes49/laboratorios; revisión final del conjunto registrada aparte. D, las demás VM, la QA instalada y los paquetes48 no se modifican. Sin commits, push, instalación ni adopción.

## Resultado concreto

- Control compacto Deshacer/Rehacer reconstruido desde elegibilidad del servidor, incluso después de recarga/otra sesión. No se fabrica un historial del navegador.
- Preview íntegro de dirección, revisión, vencimiento, registros y reservas; presentación paginada, confirmaciones separadas e inicialmente desmarcadas. ACK sólo tras consentimiento explícito; el servidor mantiene autoridad.
- Intención inmutable: cuerpo, actor, cliente, revisión, requestId y consentimiento se conservan juntos en IndexedDB. Ejecución, consulta, cancelación y replay validan el recibo49; no se confunde respuesta incompleta con éxito.
- Capacidades por efecto, respuestas tardías, ámbitos y cambios ajenos protegidos. Se conservan OperationDialog, API/GUI v1 y el aspecto del rack; no se introduce una dependencia.
- Manual EN/DE/ES, QA187–189 planned, 186 casos anteriores conservados y guías regeneradas sin acceder a resultados personales.

## Ejecución observada

| Nivel | Resultado | Qué acredita |
|---|---|---|
| Regresión frontend R | 1.461/1.461 PASS, 102 archivos; 0 omitidas | Una corrida completa final sobre producto estable; warning histórico MODULE_TYPELESS_PACKAGE_JSON conservado |
| Regresión reusable ACK tardío | 10/10 PASS (incluida en1461) | Prueba del revisor ampliada tras la primera corrida1451; la corrección final motivó una nueva regresión1461 |
| Guardas PostgreSQL17.11 | 40/40 PASS, ocho representantes | Cambio ajeno, sustitución UUID con otro valor, contexto corrupto, fallo de auditoría/rollback y dos llamadas concurrentes del mismo intento/replay; runtime restringido |
| Edge49 principal | PASS, 31 bloques | 28 originales más tres ciclos de idioma, Undo→recarga→Redo→Undo, proyecto exacto/identidades/conexiones; foco/Tab y ancho390 enDE |
| Edge49 variantes | PASS, 15 bloques | Tres creaciones catálogo/privada/compartida, ocho variantes y cancelación/reapertura, respuesta perdida, segunda sesión/lector/otro actor, conflicto de revisión |
| Edge49 grande | PASS, dos bloques | 98 cambios paginados50/98 y96 reservas50/96; confirmar impacto sin confirmar reservas no escribe |
| Compatibilidad48 | PASS, cuatro bloques previos | Misma GUI nueva frente al DLL48 congelado: nueve tablas SQL exactamente restauradas y persistencia; no se reemplaza el paquete48 |
| Revisor | 111/111 PASS independientes, con solapamientos | 77cliente+3UI+4cancel+10ACK tardío+17contexto. Mutación privada sin guarda ACK:8FAIL/1PASS |

Los tres laboratorios Edge49 verifican persistencia después de reiniciar su servidor, entradas inmutables y cierre de sus propios procesos/clústeres. SDK10.0.401 y PostgreSQL17.11 fijados. Build .NET de pruebas0errores/avisos; DLLproductoR sigue idéntica a55. Buildfrontend R y ROOT0; diferencias previas de entrada DataAdministration conservadas. Los binlogs, credenciales aleatorias y logs completos permanecen privados.

Cobertura consolidada de **33 comandos/8 variantes sin recorte** en [GUI.json](GUI.json): los32 originales se generan mediante HTTP real sobre fixtures SQL; las inversas son acciones reales en Edge. C20 es el control tipado Undo/Redo/Undo, no otro original inventado. Las cuarenta guardas de ocho representantes complementan la cobertura33/8 y los negativos de55; no son una promesa de40nuevas funciones ni una corrida nueva de966casos.

## Reproducciones, correcciones y límites

La referencia no tenía control49 (rojo observado). Se reprodujeron y corrigieron cancelaciones incoherentes que podían retirar un journal incierto; ocho wrappers antiguos de tests se completaron con los campos reales conservando sus aserciones. El cliente rechazaba ordinal0 ficticio/nativo-1: se contrastó con SQL, se corrigió el contrato/fixture y se añadieron negativos por tabla. No son defectos del backend55.

Los fallos de preparación se conservan en [INTENTOS-Y-LIMITES.json](INTENTOS-Y-LIMITES.json): selector de idioma sólo en home, EXECUTE omitido por Lab.grant_runtime anterior a49, confirmación de reserva de duplicación, If-Match del catálogo, botón de refresco de otra sección y dispatch del auxiliar que ejecutaba grande bajo nombres principal/variantes. Este último produjo verdes del escenario grande, **no** cobertura de los selectores principales: se corrigió el dispatch y se exige el conteo exacto31/15/2. Sólo main-verified y variants-verified acreditan esos escenarios. Los fallos de observador SQL/comparación textual de los tests40 se registran aparte y no se atribuyen al producto.

El selector grande final había ejecutado ya los dos bloques correctos y se reutiliza por identidad de fuentes/artefactos. Los snapshots del navegador comparan el proyecto; los oráculos SQL40 y55 comparan las nueve tablas nativas. La sustituciónUUID ensayada contiene un cambio real, no una sustitución idéntica invisible. 9.216UUID es un foco del cliente, no un tamaño ejecutado en Edge. No hay prueba nueva de instalador/servicio Windows49, reinicio Windows, proveedor MFA productivo, D o aceptación deWascar.

## Registros

- [Fuentes y builds](FUENTES.json), [regresión](REGRESION.json), [guardas](GUARDAS-FAMILIAS.json), [compatibilidad48](COMPATIBILIDAD48.json).
- [Manual](../../../docs/MANUAL-DESHACER-REHACER-49.md), [plan](../../../docs/PLAN-I0205-GUI-49.md).
- Revisión inicial, corrección y dictamen final en `review/`; los comandos realmente ejecutados por el revisor se distinguen de los observados del coordinador.
- No incrementar el ledger hasta contrastar el dictamen final completo. El cierre global I02 y aceptación corresponden al paso57; publicar/instalar49 es trabajo de entrega posterior.

## Delta final de preparación

La matriz33/8 se ejecutó sobre app `2e79b5e5…`; después se detectó un mensaje incorrecto si el ACK falla antes de existir intención: afirmaba journal guardado. El negativo del revisor dio9PASS/1FAIL. Sólo cambió el catch anterior al journal en OperationDialog y el mapeo del mensaje; no la rama de éxito de las inversas. Se conserva [diff exacto](DELTA-PREPARACION.diff) e identidad anterior/final en [el foco final](FOCO-FINAL-PREPARACION.json). Sobre app final `5294fd87…`: regresión1461/1461 y Edge realACK503→ningún journal/comando/cambio→reintento explícito→una inversa/persistencia PASS. No se presenta la matriz anterior como si hubiera corrido sobre ese otro binario. Revisor111/111 y contraste de ramas/hashes; compatibilidad48 y matriz normal se reutilizan con ese límite explícito.
