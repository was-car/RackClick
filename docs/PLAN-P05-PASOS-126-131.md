# P05 · herramientas RC9 y equivalentes colaborativos · pasos126–131

01.12.2026. Ejecución solicitada por Wascar. Se conserva D, todas las VM y el laboratorio manual P01/Demo50. Worktree completo existente y copias privadas; sin commits, push, instalación, cambios de dependencias o SQL. Aplicar planificación, TDD, ejecución por archivos asignados y revisión independiente antes de acreditar.

## Objetivo y contrato

Cerrar la lista finita de herramientas, implementando huecos reales sin reconstruir P01–P04. Stack existente: React, ASP.NET Core/.NET10, Npgsql directo y PostgreSQL17. Primera entrega S1–S4; retorno de campo S-50 continúa en S5 por decisión contractual previa. Ningún aplazamiento nuevo queda aprobado por este plan.

La referencia adoptada y su dist tienen SHA25663a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96; fuente transformada integrated-source.jsx, SHA256dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad. Inspección, no ejecución nueva del offline.

| Familia finita | Comportamiento real RC9 | Equivalente servidor y trabajo |
|---|---|---|
| loadJSON completo | Reemplaza toda la infraestructura | Copia global nativa/restore vacío y normalimport a clientes nuevos P01–P04. Sobre instalaciones con datos, restauración delimitada por cliente con plan/revisión; no reemplazar silenciosamente toda la organización |
| loadJSON en cliente | Reemplaza TODOS los racks del cliente activo | Nuevo preview/commit de reemplazo de inventario del UUID elegido, impacto completo y rescate previo, permisos/revisiones y confirmación; conserva otros clientes y seguridad |
| importRackJSON / mergeProject | Son dos botones del MISMO append; no fusión por nombre/ID | Nuevo append explícito al cliente existente, UUID nuevos por plan, fuente original archivada. No actualizar objetos homónimos ni inferir destinatarios de nombres |
| irAppendProject | Helper de remapeo de racks/equipos/puertos/cables | Reutilizar proyección y mapa P01/P04, no contarlo como otra función de producto |
| importCSV | Sólo conexiones locales al rack; nombres exactos+gn/tipo; todos o ninguno | Parser servidor de CSV RC9 y preview UUID desde snapshot; crear mediante reglas atómicas existentes de connections.createBatch, con revisión, ocupación, conectores/energía y reservados |
| saveSnapshot / restoreSnapshot |20copias de toda infraestructura en localStorage; restore global ciego | Instantáneas SQL por cliente, artefactos inmutables P03 y listado propio de20recibos recientes. Restore por nuevo plan de cliente con impacto/revisión; copia global vacía sigue su propia ruta |
| irDownloadCurrentRescue y rescates de cuarentena/ErrorBoundary | Bundle de strings rawStorage; no es backup directamente importable | Rescate de estado confirmado/export autorizado y referencias públicas de operación acotadas al actor/cliente; nunca volcar todo localStorage/IndexedDB, credenciales o cuerpos arbitrarios. Explicar estado confirmado frente a borradores/referencias |

La adaptación por ámbito viene del contrato servidor §135 y S-30: no reponer snapshots sobre otro técnico. No es autorización para retirar CSV, append, reemplazo de cliente, snapshots o rescate. Buscar/exportar CSV existentes y sus referencias cruzadas RC10 se concilian sin atribuirlos al importador o sumar peso nuevo. Backup PostgreSQL, recuperación Windows y S5 son familias distintas.

## Diseño de la integración

**JSON hacia cliente existente.** Reutilizar staging exacto/original y proyección tipada. Autoridad global de importación vigente y actor propietario; destino siempre UUID explícito. Preview conserva revisión House y del cliente, hash de origen/plan, mapa, conteos de entrada e impacto de salida. Append no toca objetos previos ni seguridad. Replace sólo borra inventario del cliente y conserva su fila/historia; ofrece archivo de rescate anterior y confirmación específica. La revisión destino siempre es currentLocked+1, nunca la histórica del archivo: invalida Undo/Redo/consents preparados antes, aun con UUID/valores ABA. Si un snapshot nativo del mismo cliente permite conservar UUID, comprobar colisiones y declararlo en el plan; las otras entradas usan mapa explícito. Consultar/replay de recibos comprometidos no repite efectos. Respuesta perdida se consulta; cancelación necesita fence persistente, sin POST automático.

**CSV local.** Reutilizar parser de formato con coma, UTF8/BOM, CR/LF/CRLF, comillas y escape doble; columnas RC9 From Device/From Port#/To Device/To Port# y Type/Note/Cross opcionales. No es CSV de equipos ni informes ports/CSV nativos arbitrarios. Resolver nombres exactos dentro del rack y gn/tipo sólo cuando identifican un puerto único; preview muestra UUID/grupo/tipo. Rechazar ambiguos, filas truncadas/malformadas, cross-rack, ocupación, repetidos, disabled/faulty y energía incompatible. Límite explícito1–128pares, acorde al batch existente; no truncar. La fuente se archiva por staging exacto antes de usarla; no se pretende que el diagnóstico JSON de esa etapa valide un CSV. Commit sólo lleva referencia/hash/rack/reservados y revalida dentro de la transacción de inventario; nunca fiarse de IDs sugeridos por el navegador. Recibo/auditoría/consulta existentes, sin originales en rutas genéricas.

**Instantáneas y rescate.** Reutilizar export cliente/rack y backup global, no otro maestro local. Lista propia por actor/cliente,20recibos inmutables con revisión/hash/UUID, permisos actuales. Recuperar la descarga y preparar un replace; no ejecutar al seleccionar. Contexto completo sigue P04: JSON actual + N originales pertinentes, sin copiar raíz global a clientes. Un bundle de referencias no es inventario ni entrada de restore; los borradores no se anuncian como datos SQL confirmados. Ante error de UI se exportan sólo referencias acotadas y un código constante, no pila, cookies, CSRF, contraseñas, claves, archivos o almacenamiento arbitrario.

## Archivos y verificación

- Backend JSON: nuevos módulos/endpoint/OpenAPI para preview/commit/consulta/cancelación hacia cliente y lista de instantáneas; cambio mínimo del insertador cerrado para permitir filas de inventario sin crear otra fila customer. Mantener todos los llamadores anteriores.
- Backend CSV: nuevos parser/preview y comando acotado que delega en Connections(createBatch); un caso de dispatch, OpenAPI y registro. No duplicar reglas físicas.
- Frontend: paneles plegables propios, adaptadores/EN-DE-ES/diario opaco; integración puntual en InventoryPanel y administración existentes, sin rediseño. Snapshots/rescate reutilizan exports confirmados y recuperación de operaciones.
- Coordinador: pruebas HTTP nuevas, integración/build privado, GUI en laboratorio independiente, regresión pertinente, documentación/QA/ledger. Revisor distinto del autor contrasta cada operación y ejecuta sus focos propios.

## Secuencia de los seis checkpoints

- [x]126/P-05.01: tabla finita de entradas/botones/algoritmos, pertenencia S1–S4 y referencias RC10; fuente fijada por hash.
- [x]127/P-05.02: importar nuevo/append/replace/CSV diferenciados; reuse P01–P04 y límites por operación, sin rótulos engañosos.
- [x]128/P-05.03: snapshots/rescate por ámbito, separados de backupPG; planes/revisión/permisos y barrera causal monótona.
- [ ]129/P-05.04: negativos previos, implementar huecos, PG17/GUI/recarga/recibo/revisión/conflictos/rollback por operación.
- [ ]130/P-05.05: registrar decisiones de adaptación y ausencia de aplazamientos nuevos; S-50 sólo S5. Si un faltante real no se completa, mantenerlo abierto, no declararlo excluido.
- [ ]131/P-05.06: revisión distinta, manual/QA/continuidad/changelog, candidata completa y métricas sólo con evidencia. Aceptación final de Wascar separada.

## Investigación antes de implementar

Mapas de sólo lectura p05_legacy_map y p04_gap_map: referencia RC9, InventoryImportSource/Import/P01–P04, InventoryStore/Connections, AdminInventoryData, compensación I02 y trazabilidad RC10. Ya hay nueve perfiles, originales exactos, roundtrip, createBatch1–128 e inversión causal. No hay append/reemplazo de cliente existente ni importador CSV completos. La barrera I02 existente exige AfterRevision==actual; no inventar marcadores ni tocar A03 para invalidar Undo antiguo.

Fuentes primarias consultadas01.12.2026: [RFC4180](https://www.rfc-editor.org/rfc/rfc4180), [bloqueos PostgreSQL17](https://www.postgresql.org/docs/17/explicit-locking.html), [respuestas ASP.NET Core10](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses?view=aspnetcore-10.0). Se adapta código propio y formato adoptado con BCL/React existentes; ninguna biblioteca/dependencia nueva, sin copiar proyectos externos. La RFC informa el dialecto, no convierte CSV en backup ni una celda en un ID inequívoco.

Baseline privado .local/p05-126131-20261201/baseline.private.json,1108pinesROOT/1118R. Candidata completa anterior51-P04-01,79archivos/manifiesto5a88ef6ecec8692d97177e0c271291bd2a98165aa8b50243a16bbb61bf1ff82f contrastado. Índice inicial2363/44≈53,70/100 del cierre restante; no porcentaje global nuevo.

## Conciliación de la tanda · 02.12.2026

La tabla inicial agrupa algoritmos; la lista finita completa tiene33acciones responsables deP-05 y está en [P05-HERRAMIENTAS-RC9-126-131.md](P05-HERRAMIENTAS-RC9-126-131.md), con el formato integrado de exportación CSV cliente/unión y la recuperación raíz de render añadidos al diseño inicial. El listado de snapshots es de20por página y retiene todos los artefactos; no es una poda automática ni sólo los20más recientes. El permiso de exportación CSV es lectura+exportación vigente por destino, sin exigir importación global.

El [resultado y dictamen](../evidence/s1-20261201/p05-126-131/RESULTADOS.md) acreditan la tanda técnica. Se cierran las definiciones126–128;129/131continúan en progreso y130pendiente de decisión expresa sobre la restauración global de una instalación poblada. No se aprueba un aplazamiento por silencio ni se considera que reemplazar un cliente equivalga a reemplazar toda la organización. S-50mantieneS5. Misma candidata completa51-P05-05, no instalada; D y los entornos manuales conservados.
