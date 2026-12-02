# Dictamen independiente · A-04 · pasos 96–100

01.12.2026. Revisor: agente `a04_scope_review`, distinto del coordinador y del autor del exportador y de los ensayos PostgreSQL. Revisión acotada de arquitectura, contrato, implementación operativa y evidencia. El revisor no ha cambiado producto, SQL, pruebas, ledger, VM ni instalaciones; su único archivo de entrega es este dictamen.

**Dictamen favorable al cierre técnico de A-04.01–A-04.05 dentro del alcance documentado. Sin hallazgos bloqueantes.** Se admite concretar la conservación actual sin purga automática y acreditar los pasos 96–100. La aceptación operativa final por Wascar sigue pendiente; este dictamen no acredita instalación, adopción, operación de D, paso 90 ni los generadores y el sellado que el coordinador ejecutará después del gate.

## Contrato y alcance

El contrato §6 exige retención inicial de 30 días y recuperación idempotente; no ordena borrar al día 30. La política conservadora de retener recibos, fences, auditoría y evidencia sin caducidad temporal concreta el comportamiento existente sin reducir conservación ni cambiar replay. No requiere otra decisión de arranque de Wascar. El manual deja explícitos el mínimo de 30 días, las dependencias de compensación, el control de espacio y que una futura reducción requiere protocolo antireplay y revisión de conservación. No convierte los TTL de previews/consentimientos en caducidad del resultado confirmado.

La herramienta nueva es un procedimiento técnico complementario, disponible en fuentes y ejecutado offline sobre cuerpos guardados. La política de conservación ya corresponde al binario reutilizado; no se presenta el exportador como componente instalado dentro de esa candidata. La retención de backups y de claves permanece en C5/F-06.

| Criterio | Resultado contrastado |
|---|---|
| A-04.01 / 96 | Política explícita por registro; recibos/fences/evidencia conservados, sin nueva purga. Consulta y replay siguen sujetos a identidad y autorización actuales. |
| A-04.02 / 97 | API existente y proyección finita reutilizadas; consulta/exportación mínima reproducibles y canales de logs separados. No hace falta Serilog ni otro endpoint para este uso. |
| A-04.03 / 98 | Evidencia nueva de siete focos PG distintos sobre la candidata fijada: frontera temporal, cancelaciones, incertidumbre, compensación íntegra/ausente, auditoría/ámbitos y rollback/trace. Atribución entre ejecuciones conservada. |
| A-04.04 / 99 | Manual fiel sobre conservación, consulta, destino privado, exportación, correlación observada y pérdida de historia; no ofrece purga o reconstrucción desde el navegador. |
| A-04.05 / 100 | Revisión distinta de fuentes, pruebas y límites registrada aquí; aceptación final de Wascar separada. |

## Archivos y símbolos consultados

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, continuidad, progreso y equipo; `docs/PLAN-CIERRE-RACKCLICK.json`, A-04/checkpoints y contrato §6; `docs/OPERACIONES-PENDIENTES.md`, `docs/IMPLEMENTACION-REV4.md` C.14 y criterios S-27/S-28/S-42.
- Contratos de consulta/detalle/contexto de auditoría, matriz y cierre A03; `docs/PLAN-A04-PASOS-096-100.md`, `docs/POLITICA-A04-RETENCION-Y-CORRELACION.md` y `docs/PASOS-096-100-RETENCION-OPERATIVA.md`.
- SQL001: `operation`/`audit_event`; SQL003: `operation_cancellation`/`operation_terminal_state_guard`. Se contrastó la ausencia de filtro de edad en consulta/replay y la conservación explícita de fences.
- `InventoryStore.Execute`/`Operation`, `OperationCancellation.Cancel`/`EnsureNotCanceled`, `ForwardReplayMetadata`, `ReadInverseEvidence`, `ReadCompensationEligibilityV2`, `CompensationEvidenceStore.VerifyAsync`; `PostgresStore.ReadAudit`/`ReadAuditContext`/`ReadAuditDetail`; middleware de errores de `Program.cs` y `OperationDialog.queryPending`.
- `RackClick.Process.ps1`, diagnóstico/status de servicio y sus límites de lectura; no se ejecutaron esos componentes.
- `tools/export_audit_metadata.py`: `read_page`, `sanitize_pages`, validadores y `main`; sus nueve pruebas; `test_a04_operation_retention.py`: siete métodos, helpers `age`, `durable`, `measured` y runner; `candidate_inputs` y comprobación de rol restringido de `TopologyApi.setUp`.
- Evidencias A04 `POSTGRES-FINAL`, `RUN-02`, `RUN-03`, `EXPORTACION-HTTP`, `FUENTES`, `EXPORTADOR`, `INVESTIGACION-Y-DECISION` y `RESULTADOS`; manifiesto/recibos A03. Se contrastaron registros privados de resultados y snapshots de fuentes sin publicar cuerpos, credenciales o logs completos.
- Se leyó el finalizador propuesto: exige gate ligado al hash de este dictamen, conserva las otras 52 tareas por igualdad, el fingerprint y `target_acceptance` pendiente. No se ejecutó ni se modificó por el revisor.

## Identidad de fuentes y candidata

Candidata completa reutilizada **51-A03-01**, esquema 51, **79 archivos**. El revisor recalculó el manifiesto, el conjunto exacto de archivos y todos sus hashes actuales:

- Manifiesto: `c878d27c0e5f1814e1ea5c67615b34fa17431c85d1deab86767cc74292c7cf00`.
- Servidor: `1b00ac5f887cad91e63a2dbe62e713814d186f6227e819b9178046f696b159f9`.
- Frontend: `92c305bed921b749a3183391bd5c8471cb51c9fd0dad02e59e7ca72939a1333a`.
- Exportador: `3ce287fd36037cf94b20edd38a0a770bf01770906103a6f21dfc6ee07b720cef`.
- Pruebas del exportador: `5f7b65c6c0eb645d58d7606a25fe0d6caf2dfdd3c3dd316c16512a8dd6d41bc8`.
- Prueba PG final: `3bed099e322ebdd20cdf5308d72098dbdafcd8c9505978f6770716cf7d2735fa`.

Los tres archivos propios de soporte y los tres documentos A04 coinciden entre ROOT y el worktree completo R. Se verificaron también los pins anteriores de producto/toolchain: **491 en ROOT y 495 en R, sin cambios**. Las diferencias preexistentes entre ambos árboles continúan; no se afirma equivalencia completa ni una compilación del árbol exterior.

## Lo ejecutado por el revisor

En la revisión previa de esta misma tanda se ejecutó:

```text
C:/Python312/python.exe -B -m unittest tools.tests.test_audit_metadata_export -v
```

Resultado propio: **9/9 correctas**, cero fallos/omisiones, 0,362 s, Python 3.12.3, desde R. Los hashes actuales de herramienta/pruebas siguen idénticos a los de esa ejecución. No se repitió esta suite al cierre.

En la revisión final se ejecutaron comprobaciones propias de SHA256/conjunto de archivos, espejos, igualdad entre recibos públicos y registros privados, pins de fuentes archivadas y comparación AST. Se confirmó que los cinco métodos PG no repetidos y todos los helpers de clase permanecen iguales entre run-02 y el archivo final. Las uniones de resultados contienen siete métodos distintos verificados. Se comprobaron los hashes de ambos cuerpos GET reales y de la salida privada, la igualdad exacta de sus dos eventos proyectados y la whitelist de salida, sin imprimir los datos originales.

Estas comprobaciones son lecturas y cálculos; **el revisor no ejecutó PostgreSQL, HTTP, navegador, compilaciones, instalación, VM, D ni el finalizador**. La exportación CLI operacional y las pruebas PG siguientes pertenecen a sus ejecutores registrados.

## Evidencia de ejecución contrastada

Run-01 tiene el error de fixture `SET` anterior al JSON, conservado como tal. Run-02 ejecutó siete métodos: seis correctos y uno fallido. Ese foco usaba un consentimiento aleatorio y obtenía 404 antes de comprobar evidencia; no demostraba la propiedad pretendida. El test final obtiene preview/impacto/reservas/ACK y consentimiento real antes de retirar evidencia. Run-03 repitió ese foco corregido y auditoría: **2/2 correctos**. Se observan 409 `compensation_evidence_missing`, ausencia de fallback, recibo confirmado aún consultable y snapshots completos ordenados iguales.

Por tanto son **siete focos distintos verificados entre run-02 y run-03**, no una corrida conjunta final 7/7. Los recibos públicos coinciden con los resultados privados contrastados; las fuentes de cada ejecución están fijadas. El runtime restringido se comprueba en `setUp`: identidades distintas, sin superusuario/CREATE DB/CREATE ROLE/replicación/bypassRLS, sin CREATE del esquema ni propiedad de tablas.

La frontera exacta de 30 días corresponde al ancla UTC de PostgreSQL del fixture, con tiempo posterior hasta HTTP medido; no al instante exacto de recepción HTTP ni al reloj de Windows. La comparación separa JSON lógico inicial de la serialización jsonb del replay y demuestra bytes estables al envejecer. No se atribuye a este ensayo un temporizador de purga que no existe.

El exportador cerrado omite nombres y acciones libres, payload/raw/trace; acota páginas/eventos/tamaño y usa creación exclusiva `xb`. El defecto propio de cursor no objeto quedó corregido; la mutación que filtraba texto fue detectada según el recibo del implementador, no repetida por el revisor. La prueba inicial de componente ausente no se presenta como regresión de producto. El matiz menor comunicado sobre mensajes de `argparse` quedó recogido en el manual.

## Hallazgos y límites

No quedan hallazgos P1/P2 bloqueantes dentro de este alcance. Permanecen límites explícitos, no funciones nuevas acreditadas:

- El antireplay histórico depende de conservar testigos. Pérdida total o restauración anterior al commit no permite distinguir universalmente un UUID histórico de uno nuevo; `notRecorded` conserva incertidumbre y journal, sin confirmación fabricada.
- No existe correlación universal persistida request/event/trace. El foco verifica el `traceId` concreto de un 503 en su log privado y canarios/credenciales sintéticos de esa solicitud; no certifica todos los logs o secretos posibles.
- El exportador no aplica ACL, autentica páginas, verifica filtros/cursores iguales o crea snapshot multipágina. El operador prepara destino privado y conserva la selección. Los hashes comprueban bytes, no procedencia. No exporta raw logs ni constituye backup/restauración.
- No se acredita capacidad ilimitada, purga, retención de backups/claves, recuperación por pérdida total, apagado abrupto, instalación limpia, servicio/TLS/DPAPI o aceptación de Wascar. MFA está explícitamente desactivado sólo en el laboratorio de fuentes descrito.
- D, demás VM, instalación/QA previa, resultados personales y paso 90 aplazado quedan fuera del encargo. El cierre técnico A04 no crea un porcentaje global nuevo ni autoriza alterar esas decisiones.

El coordinador puede aplicar la acreditación técnica 96–100 tras este dictamen y completar preservación, generadores, escaneo seleccionado y manifiesto final con sus resultados reales. La aprobación final del producto y de su operación corresponde a Wascar.
