# I-02.01 · Catálogo y reglas de Rehacer · 17.11.2026

**Definición revisada favorablemente por revisor independiente.** Criterio literal: «Fijar catálogo finito y semántica de Rehacer; no copiar historial offline30niveles ni suponer cualquier inversa de cualquier comando.»

## Entrega

- `docs/CATALOGO-COMPENSACIONES-I02.json`:33tipos reales y únicos, ocho variantes, estados/motivos/evidencia/capacidades y pasos pendientes. Rehacer actual siempre no implementado; tres variantes de inversa acotada se conservan. No se suma peso por comando/variante.
- `docs/CONTRATO-REHACER-COLABORATIVO-I02.md`: decisiones técnicas, estado causal O→U→R, revisión cliente vigente, nueva identidad/auditoría, server-owned evidence, slots/endpoints/UUID, autorización real, reservas/consentimiento nuevo, incertidumbre/replay/cancelación, recarga y secuencias confirmadas sin pila global. No inventa API/implementación o aceptación de Wascar.
- Plan y acta52; fuentes, investigación y contraste de sólo lectura. Sin nuevos archivos de aplicación o tests de producto.

## Comprobaciones de autor

El colector privado lee la fuente concreta/pinada de `InventoryStore.Apply` y exige igualdad exacta del conjunto con el catálogo:33/33, sin ausentes, extra o IDs duplicados. Comprueba estados/variantes, referencias existentes, plannedRedo fuera del despachador, no recorte, otros checkpoints pendientes y reglas actuales de la allowlist de compensación. También contrasta176evidencias en ambos árboles,644fuentes raíz/656R y2021payloads de candidata, además del catálogo/guías/herramientaQA intactos. [CONTROL-CATALOGO.json](CONTROL-CATALOGO.json), [FUENTES.json](FUENTES.json).

Son controles documentales/estáticos e integridad, **no33pruebas HTTP ni una prueba funcional de Rehacer**. El extractor se limita al switch literal de la fuente fijada; no pretende analizar cualquier C# o inferir rutas desde texto libre. La lectura de código no sustituye las pruebas pendientes.

El primer contraste detectó una referencia histórica a `c2-inventario-codex/CIERRE.md` no presente en este worktree. Se sustituyó sólo la referencia del nuevo catálogo por fuentes/contrato/definición de tests existentes y se repitió el contraste completo. No se copió evidencia privada, no se fabricó un PASS ni se alteró el documento histórico. Se dejaron explícitas las diferencias entre compensación demostrada y fuente inspeccionada.

## Reutilización e investigación

Se reutilizan I01 cerrado técnicamente y su candidata, sin repetir sus20API/54Node/Edge;50y51 conservan revisiones/guiones y límites. La antigua conciliaciónC2 es histórica y no se usa para negar las inversas puras ya implementadas. El catálogo de atributos se apoya en la allowlist de `InventoryCompensation` y su documentación; no se afirma reejecución de aquellas pruebas.

Fuentes oficiales consultadas antes de redactar: Microsoft CompensatingTransaction y RFC9110/If-Match. Se adapta el concepto a transacciones locales PostgreSQL/Npgsql existentes, sin adoptar infraestructura distribuida, paquetes, cambios de licencia o versiones. [Investigación y decisión](INVESTIGACION.md).

La raíz y R conservan composiciones diferentes previas; catálogo/fuentes se refieren a R. Ambos snapshots se contrastan por separado, sin forzar igualdad o publicar una compilación de raíz.

## Límites y salida

No se implementa `operations.redo`, otra inversa, nuevo consentimiento, esquema de evidencia, DTO/OpenAPI, almacenamiento o botón. I02.02–.06 siguen pendientes y deberán probar cada inversa prometida, no marcar un rechazo como función cumplida. Las operaciones no inventariadas en este despachador mantienen sus obligaciones propias; no se acepta por esta definición ningún recorte de alcance.

Sin PostgreSQL/HTTP/Node/Edge nuevos, build, D/VM, autenticaciones o cambios de cuentas/servicios/certificados. Código/SQL/locks/dependencias/paquetes y QA/selecciones/notas de Wascar intactos. Las observaciones46exit1/raícesfalse y47scanner297clasificadas se conservan en sus expedientes; no se reensayan ni se convierten en un estado actual del sistema.

Con revisión favorable de la definición, sólo I02.01 pasa pending→done,5/12puntos fijos:2789/84→2824/84=33,20→33,62/100.75done/205pending,12resultados técnicos completos sin incremento; únicamente `I02.milestones.definicion` pasa a done. No cierra I02, aceptación, instalación o disponibilidad. Siguiente53/I02.02.

[Revisión independiente](review/DICTAMEN.md). Sólo definición I02.01; I02.02–.06, implementación y aceptación pendientes.
