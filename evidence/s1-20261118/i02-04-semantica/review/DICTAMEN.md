# Revisión independiente acotada · I-02.04, tanda2

18.11.2026. Revisor distinto del implementador. **Dictamen favorable para este alcance tras corregir M01.** Se reprodujo un hallazgo medio, corregido por el implementador y verificado de nuevo por el revisor; no quedan hallazgos abiertos en esta revisión acotada. No se detectó un hallazgo alto o crítico en los cinco archivos fijados. Esto no aprueba integración, autorización de inversas, cierre55/56 ni adopción de Wascar.

## Hallazgo M01 · Media · nombres de dispositivo incompatibles con esquema48 aceptados

En la primera DLL, `CompensationGroupEvidenceRows.ValidateDevice`, línea92, sólo exigía que `name` fuera string. La restricción local de `inventory_device.name` en `002-inventory.sql`, línea27, exige `length(btrim(name)) BETWEEN 1 AND 100`; las migraciones posteriores consultadas no la eliminan. La sonda15 reconoció como válidas tres anclas sintéticas con nombre vacío, sólo tres espacios ASCII y101 letras ASCII. Sus demás columnas y el contexto eran válidos. El mismo método procesa `deviceAnchor` y `externalDeviceAnchors`.

Era una discrepancia del reconocedor de filas, independiente de FK, conjuntos, pertenencias o locks pendientes: podía presentar una fila imposible en esquema48 como reconocida. La severidad se limita al componente: no hay wiring ni se demostró una vía HTTP o una escritura inválida. El implementador reprodujo cuatro negativos antes de corregir y añadió `name.Trim(' ').EnumerateRunes().Take(101).Count()` con rango1..100, sin sustituir el campo original. Se inspeccionaron el cambio y sus pruebas. La repetición propia rechaza vacío/espacios/101ASCII/101emoji y acepta100emoji con espacios exteriores conservados. **M01 cerrado a nivel del componente.** Este revisor no editó producto ni pruebas del autor. Ver `../RESOLUCION-M01.md`.

## Verificación propia ejecutada

Consola privada sin paquetes nuevos, referencias directas a las DLL actuales de Server y Domain, SDK10.0.401/runtime10.0.12 de `ROOT/.local/dotnet-10.0.401`. Restore y ambos builds Release terminaron con código0; builds con0 errores/avisos y un binlog privado único por invocación. No se compiló el producto ni se reejecutó la suite del autor.

Fase inicial: **20 controles,19 PASS/1 FAIL,0 omitidos, salida1**, con M01 reproducido. Fase final: **20 controles,20 PASS/0 FAIL,0 omitidos, salida0**, después de ampliar el control15 con la frontera Unicode y recompilar la consola para copiar la DLL corregida. Son dos fases del mismo sondeo, no40 casos distintos.

Pasaron en la fase final: conservación literal de Unicode/markup y precisión de extensiones; ámbito y localidad; duplicados escapados raíz/anidados; surrogate inválido en nombre de propiedad; NULL ilegal; los dos extremos de precisión decimal; NULL/0/exponente90 sin sustitución; timestamp noUTC; familia derivada; revisión hardware derivada; auto-parent; nombre de dispositivo; sección duplicada; contexto cliente mezclado; alteración en última sección; visita de las12 secciones en orden canónico; y cancelación previa sin lector. El control19 confirma expresamente que Verify acepta UTF8 que no es JSON: es el límite documentado, no una prueba semántica exitosa. La DLL final copiada a la sonda coincide con FUENTES: `c9159fc854bc449b060e47917cfcfe27b6ab956903cd0f9b5ede5a0174813f3e`.

Resultados sanitizados en `SONDA.json`. Proyecto, código de sonda, logs, binlogs y binarios permanecen en `ROOT/.local/i0204b-20261118/review-private/`; `VERIFICACION.json` registra sus hashes y comandos. No contienen datos de usuarios reales.

## Evidencia del autor sólo leída

Se contrastaron FUENTES y los hashes actuales de los cinco archivos, Server.dll y Tests.dll. Se leyeron RESULTADOS, INVESTIGACION, ALCANCE-REVISION, RESOLUCION-M01 y el resumen/casos de EJECUCIONES: rojo233 fallos por stubs; verde inicial233PASS/2fallos de precisión; fase398unit+15PGPASS anterior aM01; rojoM01 con236PASS/4fallos de240; fase final **403unitPASS+16PG17.11PASS,0omitidos**. Las403 son240nuevas+163bases. Las16PG son3 de compatibilidad de filas/columnas/nombres,9Store y4concurrencia anteriores; el nuevo test del nombre compara siete muestras con btrim/char_length reales. EJECUCIONES declara runtime restringido y ambos clusters propios detenidos. **Estos419 casos finales y el estado de los clusters son evidencia atribuida al autor, no ejecución ni inspección de procesos/PG por el revisor.** No se reprodujo binariamente la fase roja histórica.

## Archivos y símbolos consultados

- `AGENTS.md` de ROOT y R; briefing maestro de ROOT (prioridad, arquitectura, seguridad, recepción/operación); `docs/PROGRESO-GLOBAL.md` y `docs/EQUIPO-Y-SKILLS.md` de ROOT.
- `docs/PLAN-I0204-IMPLEMENTACION.md`, `docs/PLAN-I0204-SEMANTICA-02.md` y el perfil53 `docs/PERFIL-EVIDENCIA-GRUPOS-V2-I02.json`: alcance de secciones, cotas y pendientes.
- Los cinco archivos fijados en FUENTES: `CompensationGroupEvidenceRows` (`Columns`, `Validate`, `ValidateDevice`, `Id`, `Integer`, `Number`, `Color`, `Properties`, `ValidateTree`); `CompensationGroupEvidenceDocumentManifest`; `CompensationGroupEvidenceDocument` (`Create`, `VerifyAsync`, `ValidateManifest`, framing/orden); pruebas `CompensationGroupEvidenceRowsTests`, `CompensationGroupEvidenceRowsPostgresTests` y `CompensationGroupEvidenceDocumentTests` y sus fixtures/aserciones.
- Dependencias existentes: `CompensationEvidenceTransport` (contexto, cotas, WriteAsync/VerifyAsync, UTF8, partes y framing); `InventoryRules` (Family, tipos/estados/caras/roles/Patch/Watts); `global.json`.
- SQL existente: `002-inventory.sql` (cinco tablas, CHECK/FK/derived/endpoints); `016-hardware-mounting.sql`; fragmentos pertinentes de `017-hardware-catalog.sql`, `036-physical-media.sql` y `042-hardware-family-l.sql` (revisión derivada, tipos/PoE/AC-DC y placement). Búsqueda de referencias en `src` para comprobar que Rows/Document aún no tienen consumidores de runtime.
- Evidencia de esta tanda: `FUENTES.json`, `RESULTADOS.md`, `INVESTIGACION.md`, `EJECUCIONES.json`, `ALCANCE-REVISION.json`, `RESOLUCION-M01.md`. Las skills binlog-generation y verification-before-completion se usaron sólo para la sonda y el cierre verificable. Los hashes de documentos se refieren al momento de la revisión; el coordinador registrará por separado los cambios de estado/enlaces del cierre.

## Límites y seguridad

Los perfiles tienen columnas cerradas para5tablas/12secciones; comprueban UUID/contexto, localidad de grupos/puertos/dispositivos, tipos/NULL y controles locales descritos, con M01 resuelto. No se observó sustitución del JSON capturado. Los identificadores dinámicos del testPG proceden de tuplas literales cerradas; los valores usan parámetros. Los cinco archivos revisados no incorporan credenciales reales ni secretos.

El documento exige12secciones únicas y contexto común, ancla declarada1, cotas, orden determinista y copia defensiva. Create sólo valida metadatos; Verify añade integridad de partes/UTF8 mediante transporte. No prueba JSON, conteos observados, unicidad entre filas, conjuntos, FK, subgrafo, autoridad ni MAC frente al ownerDB. Rows recibe una fila JsonElement ya materializada y no ofrece streaming semántico o cuota de memoria del conjunto. Placement/modelo/slots deben contrastarse con tablas propias bajo locks. La limitación decimal a valores forward representables está declarada; las extensiones conservan sus números.

**No ejecutado:**403unit/16PG del autor ni sus fases anteriores, nuevaPG propia, API/HTTP, GUI, productor/lector completo, conteos/relaciones/locks/consentimiento/inversas/Redo, auth/login/MFA, autorización efectiva o revocación, restore/migración/instalación, VM oD. No se modifica ni se acredita la seguridad integral de esas rutas por revisar estas clases. La ausencia de un hallazgo alto en este alcance no las certifica.

Únicas escrituras del revisor: este directorio `review/` y el privado asignado. Sin cambios funcionales, instalaciones, DB, servicios, cuentas, certificados, migraciones, QA, metadatos de progreso, commits/push o publicación. **55 y56 siguen in_progress, crédito0; índice restante34,45/100 sin aumento ni porcentaje global nuevo.** Faltan los criterios completos del plan55 y la integración/pruebas por familia del56.
