# Dictamen independiente P05 · pasos126–131

02.12.2026. Revisor: agente independiente `p04_gap_map`, distinto de los autores del producto y de las pruebas de integración. No implementé cambios del producto ni modifiqué sus pruebas, ledger, QA, VM, D o el laboratorio manual55018. Preparé únicamente sondas de revisión en un directorio privado; la sonda de navegador fue ejecutada por el coordinador.

## Dictamen

**Favorable para la tanda técnica de la candidata51-P05-05 y para cerrar las definiciones126–128. No es un cierre completo de P05.** Los pasos129 y131 siguen en progreso;130 sigue pendiente de la decisión de Wascar sobre restaurar globalmente una organización poblada o aceptar expresamente la adaptación delimitada. No se presume respuesta, aplazamiento ni aceptación final.

La restauración global implementada requiere inventario vacío. Append y reemplazo de un cliente existente no equivalen a reemplazar simultáneamente toda una organización poblada. El manual y los resultados lo distinguen expresamente. S-50 permanece en S5 conforme al contrato anterior, sin otra exclusión nueva.

## Objeto y fuentes contrastados

La revisión alcanza los37archivos de producto de la tanda, sus contratos y las19fuentes de prueba, con integración en el worktree completo aislado. Incluye JSON hacia cliente existente, CSV de conexiones, CSV integrado de cliente/unión, snapshots, búsqueda/navegación y recuperación de render sobre `ServerApp`. Se contrastaron los patrones reutilizados P01–P04, I02, Npgsql directo, permisos y revisiones. Se aplicaron los criterios de verificación antes de declarar resultados y las pautas React pertinentes; no se introdujo una dependencia por esta revisión.

Identidad comprobada directamente al finalizar:

| Pieza | SHA256 |
|---|---|
|Manifiesto51-P05-05|`f89cc4872a2a080aa6926133ee799bc834998a9be85023a679704a6dc0a6b463`|
|RackClick.Server.dll|`04f3347e0c2ff265c77364e5679a40ac2d6042b2bfdf0cddf6b56330318f34fb`|
|app.js|`8eed1ef5bcf2b85ad29e12e19a0d0b0069b613c33a80f5293bc4bc3744d7f16e`|
|Conjunto de pines de fuentes05|`aaa30d7793403d191f456ff94e92599ce2563cf124b8837015c67f23e517b7c3`|

Comprobé los79archivos de la candidata contra tamaño/hash del manifiesto y los537pines de fuentes antes/después de mis verificaciones. Coinciden. Esta comprobación corresponde al worktree/candidata revisados; no demuestra una compilación completa de ROOT ni elimina sus diferencias previas conservadas por el coordinador.

## Contrato y seguridad del efecto

- Las fuentes JSON pertenecen al actor y conservan sus bytes originales. Destino por UUID explícito; nombres y mappings no unen objetos existentes por suposición. Cada etapa tiene espacio de identidades independiente. La raíz global RC9 no se copia indiscriminadamente en propiedades de clientes; se conserva el protocolo P04 de JSON actual y originales pertinentes separados.
- Append/reemplazo comprueban las cinco capacidades globales de importación y permisos de destino. Reemplazo exige además borrado, plan/hash/impacto, revisión House y del cliente, rescate anterior y confirmación específica. Sólo sustituye inventario del destino; no borra cliente, seguridad, otros clientes ni historia. La revisión actual bloqueada+1 invalida Undo/Redo/consents anteriores, incluso con UUID/valores ABA.
- CSV se resuelve en servidor por nombre exacto, rack y puerto inequívoco; muestra grupo/tipo/UUID. No se elige la primera coincidencia ni se truncan filas. Su efecto se normaliza al batch nativo antes de capturar evidencia/auditoría, manteniendo el digest de la intención CSV. Así reutiliza Undo/Redo sin reimportar el archivo al invertir.
- El CSV integrado exige lectura y exportación vigentes sobre **todos** los clientes seleccionados, sin imponer autoridad global de importación. La recuperación autoriza primero el manifiesto y después materializa los bytes. Selección/revisiones/digest, límites500clientes/10000filas/4MiB, fence y perfil CSV se declaran expresamente. No se anuncia como backup ni entrada CSV general reversible.
- Snapshots propios, por actor/cliente, son artefactos SQL inmutables:20por página, sin límite silencioso de20conservados. Retirar sólo añade metadatos. Conteo, página y estado de retirada proceden de una sola instantánea SQL; la respuesta se valida. Los nuevos kinds privados están protegidos frente a recuperación genérica.
- La recuperación raíz crea una API nueva y vuelve a comprobar identidad/permisos/SQL. No retiene ni publica el Error, mensaje, pila o storage arbitrario. El diagnóstico es constante; las referencias son acotadas y explícitamente no restaurables. Retry remonta, sin reenviar comandos. La copia global sigue requiriendo su autoridad administrativa existente.

Los hallazgos contrastados durante la revisión quedaron corregidos en esta candidata: nombres CSV con espacios dirigidos al UUID equivocado; metadatos/count/página de snapshots incoherentes; ausencia de inversión CSV canónica; límite seguro máximo del adaptador; cuota HTTP del preview; digest de fuentes frontend distinto del canónico servidor; y descripciones OpenAPI de presupuestos contradictorias. La recuperación global de render y la unión/perfil CSV dejaron de ser huecos de código. No queda un bloqueante técnico nuevo demostrado en el alcance revisado.

## Qué ejecuté personalmente

En Windows y Node24.21.0, sin DB/HTTP/navegador/VM propios:

-32controles independientes de referencias cerradas, aislamiento origen/House/actor/cliente, autoridad vigente, sensibilidad de hashes, entradas sin mutación, DTO de snapshots y ausencia de volcado raw en los paneles.
- Un oráculo independiente de canonicalización de las fuentes JSON: rojo sobre `171c5df1…1aa728` y verde sobre `fd30d616…8e282e`, conservando ambos registros. Detectó la diferencia real entre orden de inserción JS y orden ordinal del servidor; no sólo comprobó sensibilidad al cambio.
-10controles independientes del export CSV: digest canónico, orden, revisión máxima segura, permisos por destino sin administración global,500referencias entre16–64KiB, rechazo501, rotaciónCSRF y referencia cerrada/contexto.
-4aserciones de fuente sobre cuotas/guard: preview64MiB, CSV generate/cancel64KiB, resto16KiB y kinds privados. Son revisión estática, no ejecución propia del OpenAPI generado.
- Contraste programático del manual con el CSV canónico:33IDs únicos, acciones y disposiciones exactos; todos conservan Añade peso=No y O-245 queda fuera. El manual revisado tenía SHA256 `4cdf3219ce981d05c55bd92f2f81a48c39b543fd104bfa7c04be7061242d79fd`.

Todas estas verificaciones finales terminaron en PASS/exit0; recibos privados `own-final05.json` y `matrix33-review.json`. También ejecuté previamente las16pruebas Node de herramientas sobre las fuentes core03. No sumo estas repeticiones ni sondas a funcionalidades, pesos o al total de pruebas del coordinador.

Preparé `browser-navigation-matrix.mjs`; **Root la ejecutó**. La primera versión intentaba `.click()` HTML sobre un `<g>` SVG y falló antes de completar la selección. Se conservó su hash anterior; corregí sólo la sonda para emitir el MouseEvent burbujeante ya usado por los fixtures existentes, sin relajar las aserciones. La versión ejecutada tiene SHA256 `07ddba8a24078181d16b9d72e56ecbaa863b48f4df22681a98e1d5b83e6c563e`. Su preparación y la corrección no son una ejecución de navegador mía.

## Resultados del coordinador que contrasté

Leí [QUALITY-FOCAL.json](../QUALITY-FOCAL.json), [REGRESION.json](../REGRESION.json), [NODE-FINAL05.json](../NODE-FINAL05.json), [GUI.json](../GUI.json), [SECUENCIA-GUI.json](../SECUENCIA-GUI.json) y [RESULTADOS.md](../RESULTADOS.md):96/96focos nuevos,177/177regresión y142/142Node, sin omitidas. Las dos suites .NET usan la DLLtest `e1bc4527105d676e0286fc49a5c3727a66381792d35ee9ffa814db5c1dfef0b8` y la candidata final indicada. No los atribuyo a ejecuciones propias.

Acepto la evidencia GUI **por subfases**, en tres clústeres nuevos con la misma candidata:

1. GUI04: core, CSV administrador EN/DE/ES con6descargas verificadas, exportador delimitado EN con2descargas y lector rechazado. Incluye pérdida200/GET-only, snapshot/rescate, CSV literal e inversión, y lectura persistente tras reinicio de ASP.NET. La cuenta delimitada ensayada recibió además `systemhaus.read`; no se convierte ese grant del fixture en requisito universal del shell.
2. GUI05-tail: sonda O202, Inicio/A/B/A, ambos filtros, selección de un puerto NAS trasero libre, reconexión sólo preparada de un cable existente y referencia de stage realmente interceptado. Otro cliente y otro actor en el **mismo** perfil IndexedDB no la heredan; el actor original recupera por GET y cancela el fence. Los dos proyectos/revisiones quedan iguales. El cable fue preparado como fixture; no se atribuye a este clúster una nueva importación CSV completa.
3. GUI06: composición del boundary real congelado con un hijo de fallo sintético, identidad fresca, idiomas, export nativo perdido/GET/descargaSHA, remount sin descarga tardía, conservación de IDB, copia global autorizada y controles del lector. No fue un fallo espontáneo del servidor instalado.

GUI04 y GUI05 terminaron globalmente en FAIL por errores posteriores de sus guiones, preservados. Sólo sus subfases terminadas en PASS se combinan con GUI06. **No hubo una corrida predeterminada completa verde ni continuidad de datos entre los tres clústeres.** Este límite está descrito, sin ocultar fallos ni repetir fases válidas como avance nuevo.

## Checkpoints y límites del cierre

| Paso | Dictamen |
|---|---|
|126 / P-05.01|Definición cerrable: lista finita de familias más matriz canónica33/33 y límites explícitos.|
|127 / P-05.02|Definición cerrable: nuevo/cliente/rack/append/merge/CSV e informes están diferenciados; reuse P01–P04 y consecuencias por operación.|
|128 / P-05.03|Definición cerrable: snapshots/rescate por ámbito, confirmación SQL, identidad y causalidad; sin restauración ciega ni maestro local paralelo.|
|129 / P-05.04|Tanda técnica revisada favorablemente; checkpoint completo en progreso por el alcance global pendiente.|
|130 / P-05.05|Pendiente de Wascar. El silencio no autoriza sustituir o aplazar restauración global poblada.|
|131 / P-05.06|Esta revisión técnica parcial queda registrada; cierre conjunto en progreso, condicionado a130 y su conciliación.|

La matriz agrupa O-199–203, O-240–244, O-275/276/278–280, O-285–297 y O-298–302:33acciones sin peso adicional. No se afirma paridad visual total, ejecución nueva del offline, instalación WindowsServer, servicio/TLS/DPAPI/MFA nativo, restauración global poblada, todos los errores asíncronos ni QA personal de Wascar. D y los entornos manuales siguen fuera de esta revisión. La contabilidad corresponde al coordinador; no calculo un porcentaje global nuevo ni adopto/publico la candidata.

## Adenda de contraste documental final · 02.12.2026

Se revisaron las adendas finales del manual y del plan sin repetir pruebas ni modificar producto. El texto original del manual permanece como prefijo byteidéntico al ejemplar contrastado; su matriz conserva las33acciones, títulos y disposiciones canónicas. La adenda sólo concilia la evidencia ya descrita, la referencia completa y el mismo estado126–128done/129–131sin cierre conjunto. En el plan únicamente126–128están marcados;129/131siguen en progreso y130pendiente. No cambia este dictamen ni se amplían contratos, límites o aceptación.

- Manual final: SHA256 `3b1eabeacc0d027bf50800cf5ae027c25f37aac1218092dbe7b89684a7bcebde`.
- Plan conciliado: SHA256 `ddc7c75e2694a5321b085866ea18e64f582e9b9f86295d623dbc4b93713db72a`.

Se conserva íntegro el dictamen anterior, SHA256 `1c9d36c758e6b50dc759ac4fcc28eb50d4b6fded91a4f658adbc76b09384da1e`, seguido de esta adenda.
