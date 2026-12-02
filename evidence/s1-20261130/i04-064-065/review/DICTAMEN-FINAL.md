# Dictamen independiente · pasos64/65 · I-04.06/I-04.07

01.12.2026, tanda iniciada30.11. Revisor distinto del autor de los focos y del auxiliar. **Favorable para acreditar técnicamente64 y65**, conservando la aceptación manual y la integración instalada en sus estados propios. No se modifica ni acredita el ledger desde esta revisión. Escrituras limitadas a `review/`; sin producto, pruebas del autor, DB, servicios, QA personal, VM, D, Git, instalaciones o builds.

## Dictamen por checkpoint

| Checkpoint | Dictamen y evidencia |
|---|---|
|64 / I-04.06|Favorable. Los nueve focos actuales de `ESCENARIOS.json` usan la misma pareja completa49 (DLL92b5a962…735d, frontend5294fd87…4c0e), recibos Edge/PG17.11, segunda cuenta, recarga y reinicio propio. Se cubren jerarquía, rack/equipo, duplicado, orden/touchcancel, impacto, permisos de borrado, lote/recuperación, clientes/selección y traslado Dose/final. Nueve tablas comparadas según los cambios previstos; clientes añade filas cliente y cinco tablas de autorización. Se conserva la evidencia anterior. Guiones faltantes disponibles mediante entrada propia.|
|65 / I-04.07|Favorable. Se contrastó el cierre congelado completo, sin cambiar sus textos, criterios o pesos. Las19 familias/23 comandos históricos siguen presentes entre33 entradas actuales; la ampliación hardware conserva responsables propios. Se distinguen trayectorias actuales e históricas y límites por versión. El hueco inicial de «QA visible de Wascar» queda cubierto por un laboratorio preparado y reabrible, no por guiones planned solos: entrada real start/stop/start, cuatro logins reales, permisos, escritura confirmada, persistenciaSQL y guía enlazada de ocho recorridos. La apertura nativa de ventanas se ensayó con mocks y se declara. No se atribuye aceptación manual.|

La referencia funcional es RC9 adoptada. `InventoryStore.Apply`, `InventoryPanel` y el catálogo C2 conservan la correspondencia; `rack.assignRoom` permanece sólo API y la GUI usa `rack.update`. `rack.createHardware`/`device.createHardware`, grupos, conexiones y compensación no se convierten en nuevos puntos I04. `COBERTURA.json` declara qué altas actuales son preparaciónSQL/HTTP y qué instanciaciones privadas/compartidas reutilizan evidencia; no se presenta otra ejecución GUI de esas variantes.

## Criterios y comprobación

- **S-08/S-09/S-25:** el nuevo foco usa dos clientes realmente homónimos. Renombrar A conserva UUID/inventario/ámbitos y B intacto; lector403 y cliente ajeno404 no cambian datos. Cambiar A→B→A limpia selección de equipo y Click-Click, sin enviar un cable antiguo. `ServerApp` monta el panel por usuario+UUIDcliente; `PostgresStore.Mutate` renombra por UUID/house. Recibos `customers-*`, fuente y comparaciones coinciden.
- **S-10/S-11/S-12:** límites de ocupación y409, edición de preset/metadatos, remapeos disjuntos, reserva confirmada por UUID original, cables externos protegidos, impacto por cinco conjuntos y cancelaciones observadas desdeSQL. Lectura+borrado funciona sin edición; edición no concede borrado; revocación y recuperación conservan autoridad actual.
- **S-24/S-27/S-28/S-29:** movimiento entre racks/salas conserva identidades/extremos; orden documental explícito, sin U física inventada. Lote actual verifica412 sin subconjunto silencioso, respuesta200 perdida y replay exacto sin segundo commit. Permisos, consultas y recuperación actuales están cubiertos por sus focos. Los ensayos no sustituyen instalación/reinicioWindows ni aceptación integral de estas filas fuera de I04.

## Hallazgos y resolución

**P0/P1 abiertos: ninguno identificado en el alcance revisado. P2 abiertos: ninguno.**

Se comunicaron P2 de instrucciones: «Abrir» inexistente en la tarjeta de rack y «desmarcar» un control que realmente es selectorSí/No. Se corrigieron en JSON/HTML; también se fijaron el nombre real `Switch 8P PoE` y el acceso al editor desde el nombre del equipo. No se corrigió producto para acomodar guiones.

El recibo provisional `write-sql.json` estaba vacío durante la exportación. La versión final es JSON válido y declara su regeneración UTF-8 desde el snapshot original retenido; write/resume comparten hashSQL, recuentos e identidades. Es incidencia de evidencia resuelta, no prueba de un defecto de persistencia. Los intentos fallidos del observador de rack, SVG y navegación traducida permanecen declarados en `INTENTOS.json`.

Mi primer lector del catálogo contó erróneamente `templates.publish` dentro de «no requiere»; corregí exclusivamente mi parser y conservé `CONTROL-INDEPENDIENTE-INTENTO01.json`. Una salida de consola propia falló al imprimir Unicode mediante cp1252 y se releyó con stdoutUTF-8; no cambió archivos de producto ni resultados funcionales. El cotejo previo dejó dos enlaces pendientes mientras el documento de cierre aún no existía; el cotejo final los verifica.

## Qué ejecuté personalmente

| Control propio | Resultado |
|---|---|
|`python -B review/check_review.py`|19/19PASS: congelaciónv4 calculada, criterios,23 comandos,77 archivos originales/copia, builds y RC9; derivación de borrado y cinco mutaciones de sensibilidad del comparador de orden en memoria.|
|`python -B review/check_qa_entry.py`|18/18PASS: funciones puras porAST; rechazo de QA previa, rutas/perfiles/host/DB/pines ajenos, puertos inválidos y owner en vez de runtime; verifica los77 archivos. No importa ni inicia el launcher.|
|`python -B review/check_receipts.py`|93/93PASS: nueve recibos/browser/invocaciones, bytes de fuentes, pair49/reinicio, QA/guías/enlaces, runtime, roles y correspondencia del laboratorio reanudado. Ejecuciones funcionales del autor, revisadas y no repetidas.|
|Cotejo propio de conservación|2837 archivos previosROOT y2268R: sólo cambian los dos archivos QA autorizados.185 casos originales exactos; cuatro guiones previstos modificados; QA-190 añadido planned; estados anteriores conservados.|
|Cotejo propio de cobertura|109 archivos históricos C2 y227 referencias de fuentes actuales49 exactos. Son verificaciones de integridad, no ejecuciones funcionales nuevas.|
|Cotejo propio de propuesta de ledger|Otras52 tareas y cinco checkpointsI04 previos exactos; sólo cambian06/07, delta5/7, fingerprintv4 calculado correcto. Integración instalada y aceptación manual conservadas.|
|Inspección visual|Capturas sintéticas `screens/rack-edited.png` y `screens/customer-identity.png`: textoHTML/Unicode literal, equipo y clientes coherentes. No navegador propio en vivo ni comparación píxel a píxel RC9.|

Comandos con `C:/Python312/python.exe`; arneses propios y salidas completas en esta carpeta. [Archivos y símbolos consultados](FUENTES-CONSULTADAS.md), [correspondencia](CORRESPONDENCIA-FINAL.json), [integridad](CONTROL-INDEPENDIENTE.json), [guardas](GUARDAS-ENTRADA-QA.json), [preservación propia](PRESERVACION-PROPIA.json), [cobertura propia](COBERTURA-PROPIA.json), [propuesta](PROPUESTA-LEDGER.json).

## Límites y cierre administrativo pendiente

No ejecuté PostgreSQL, GUI/Edge, launcher, compilaciones, instalación, Windows reboot, pantalla táctil física o pruebas de Wascar. Revisé sus fuentes/recibos publicados sin leer credenciales ni logs privados. El laboratorio usa HTTPloopback con proveedorMFA desactivado sólo en su proceso y termina detenido conservando datos; no acredita HTTPS/MFA instalado, disponibilidad49 enD, instalador nuevo ni adopción. Los casos generales planned se conservan; la disponibilidad verificada pertenece al laboratorio I04 independiente.

El criterio congelado exige QA visible, no un Pass manual ficticio. La entrada preparada satisface esa disponibilidad técnica con la limitación openmock declarada; la aceptación de Wascar queda pendiente. El coordinador deberá aplicar, si corresponde, la propuesta y completar continuidad/changelog, generadores, controles de secretos y manifiesto final; esos cambios administrativos todavía no existían al emitir este dictamen.

Índice antes de aplicar:3209/84=38,202381 puntos de cierre restante,86/280 checkpoints. La propuesta validada sería467/12=38,916667,88done/192pendientes y15 resultados técnicos. No es porcentaje global de producto ni avance por sumar pruebas/cuentas/guiones. **El revisor no ha aplicado ese crédito.**
