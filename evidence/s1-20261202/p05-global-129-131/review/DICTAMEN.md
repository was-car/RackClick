# Dictamen independiente · restauración global P05 · 02.12.2026

**Favorable para el cierre técnico de129/130/131 sobre la candidata51-P05-global-04 identificada abajo. Sin bloqueantes técnicos abiertos en este alcance.** Wascar decidió incluir la restauración global con datos (130). Esto no constituye adopción de Wascar, publicación, instalación ni autorización de despliegue sobre D.

El revisor no implementó ni modificó producto, dependencias, esquema, cuentas, servicios o VM. Preparó focos propios en archivos de revisión, ejecutó tres pruebas Node puras y verificó por separado fuentes, binarios, TRX y recibos estructurados del coordinador. **El coordinador ejecutó builds, PostgreSQL, HTTP y navegador**; no se atribuyen al revisor esas ejecuciones.

| Candidata definitiva | SHA256 |
|---|---|
|Manifiesto C04,79archivos|`4685a42cbd0d298d586cb3e50b015fba94cf194c8ef34030306b2e9f3f1afaf3`|
|RackClick.Server.dll|`8e85c3845d02fd470bf6bd8b711869e1627e69d14b19705f1787ffc78912824d`|
|frontend/app.js|`6222583b24f74d2f1820dff8ed5886688fd6ce11229094e3b5794cf0472095a6`|
|frontend/app.css, conservado|`e6a3c8747c5ed9f3928a46cfa36c6c421b6676a8a1f963a4088ab316515bbbd4`|
|DLL de calidad final|`067f075307f90979782c98ff685bd0aeaea553e82ceb6a853d7544b4ddcac782`|

## Qué se acepta técnicamente

- Plan previo y rescate **global** nativo completo/inmutable antes de admitir el reemplazo. Se verifican SHA, longitud, estructura, impacto y vector de revisiones. Rescate demasiado grande, unión501 e identidades incompatibles rechazan antes del efecto.
- Commit global atómico: sólo las ocho colecciones de inventario de la instalación; conserva fichas/UUID de clientes existentes, seguridad, MFA, preferencias, plantillas e historia. Coincidencias por UUID recuperan nombre/inventario; ausentes conservan ficha/nombre/seguridad con inventario vacío; nuevos se crean sin grants adicionales. Se explica en impacto y confirmación.
- Siete capacidades **globales**, sesión/actor actuales, Origin/CSRF, autoridad después de esperas y al commit. House y clientes se bloquean en orden antes de sesión. El vector completo impide aplicar un plan tras cambios técnicos en cualquier cliente aunque House siga igual.
- Revisiones actuales+1 y epoch sólo tras commit efectivo. Consentimientos Undo/Redo anteriores no pueden sobrescribir lo restaurado. La prueba de fallo de auditoría conserva un consentimiento real utilizable; la de éxito rechaza ese consentimiento usando revisión **actual**, y un nuevo preview tampoco revive la causa histórica.
- Recibo/auditoría/efecto juntos; replay histórico sin repetir escritura; cancelación persistente; artefactos privados excluidos de recuperación genérica; consultas proyectan sólo campos conocidos.
- Panel integrado EN/DE/ES y plegado, copia verificada/descarga/checkbox/literal antes de commit, intención opaca CAS en IndexedDB, respuesta perdida recuperada por GET sin reenvío automático. El producto no afirma saber que el operador guardó físicamente el archivo. Cerrar localmente un preview no lo invalida en el servidor; el texto lo explica.
- La restauración por cliente y el restore inicial vacío anteriores se conservan. Los cambios ordinarios del técnico siguen limitados a su cliente autorizado. Esta tanda no le concede por tener `inventory.edit` autoridad para una restauración global o administrativa por cliente.

## Evidencia contrastada y atribución

1. **PG17.11/.NET10.0.401/Windows:** dos ejecuciones finales del coordinador,136/136 y177/177, sin fallos ni omitidas. Este revisor leyó ambos TRX, cotejó sus313nombres únicos y sus recibos,105pines de entrada por ejecución y la DLL/candidata. Los once focos propios están incluidos en esos136, no se suman otra vez. Ver [PG-FINAL-VERIFICACION.json](PG-FINAL-VERIFICACION.json).
2. **Once focos propios:** cuatro revocación/caducidad tras espera House observada; rollback y consentimiento Undo real; éxito con Undo/Redo real y barrera causal; unión501; colisión del UUID entrante con cliente ausente; índice de una House y FK/entrada cerrada. Fuente final `ade1621bea3d7e338fdb0cd0221627d6d513739cf1867be46de43ecf75ac1ea5`, conservada en [focos](focos/LEEME.md).
3. **Node:** el coordinador registra181/181 de su selección pertinente. El revisor ejecutó además sus tres controles de límite de revisión sobre los TS reales, con referencia roja y fuente verde; se documentan aparte, sin convertir pruebas repetidas en crédito. Ver [REV01-ROJO-VERDE.json](REV01-ROJO-VERDE.json).
4. **GUI05 real, Edge158/Windows/PG17 nuevo:** seis recorridos del coordinador, EN/DE/ES, archivo nativo v2 con pasos pasivos/montajes/cables, clientes coincidente/nuevo/ausente, descarga GUID/longitud/SHA, cancelación de preview no enviado y respuesta200 de commit perdida. El revisor cotejó los recibos y79archivos; hay **un único POST de commit**, y todas las solicitudes globales posteriores son GET. Otra sesión lee el estado y, tras reiniciar sólo el ASP.NET de laboratorio, datos/recibo persisten. Ver [GUI05-VERIFICACION.json](GUI05-VERIFICACION.json).
5. **Seguridad/historia GUI:** usuarios/MFA/grupos/grants exactos; sesión preexistente exacta y sesiones nuevas de login esperadas; ocho filas históricas conservadas. En GUI05 se comprueba la matriz efectiva de21tablas de compensación SELECT/INSERT únicamente y runtime sin DDL/TEMP. El Harness PG anterior usa DML de laboratorio más amplio: se distinguen ambas coberturas. El técnico edita A dejando B idéntico y no tiene la acción global; GET directo se rechaza403.

## Hallazgos y errores conservados

- **P05-GR-REV-01, P2, cerrado.** Detectado y reproducido por el revisor: se rechazaban respuestas válidas con revisión final de cliente MAX_SAFE_INTEGER. Dos negativos fallaron y el control House/intención pasó; los mismos tres pasan tras separar respuesta≤MAX de intención<MAX. No se modificó producto por el revisor.
- **Selección File, descubierto por GUI del coordinador, corregido.** `choose` limpiaba el FileList antes de retener el File. Se releyó la corrección y GUI05 completa la selección/restauración real. No se atribuye el descubrimiento a la lectura estática preliminar.
- **OpenAPI:** se contrastó el diff que crea la lista de parámetros de rutas GET antes de añadirlos. Los nueve controles finales de OpenAPI están entre136. No cambia la autoridad del endpoint.
- **Error del fixture propio:** dos focos iniciales intentaron crear otra House y fallaron antes de HTTP por23505. Se conserva fuente700d…/intento; se corrigieron los focos manteniendo el índice y FKs. No se acreditó un rechazo HTTP entre dos House coexistentes.
- Los intentos GUI con errores de preparación/observación se conservan en la secuencia del coordinador. La aceptación se refiere a GUI05 y las ejecuciones finales; no se afirma que toda la tanda pasara a la primera.

## Límites y cierre

La defensa de colisiones entre House se revisó en código, pero no se ejecutó esa rama con dos House coexistentes: el esquema prohíbe ese estado y sus restricciones se comprobaron activas. No se prueban aquí cuenta Windows/SID real, servicio nativo, HTTPS productivo, reinicio de Windows, despliegue, instalador nuevo, restauración de PostgreSQL completo ni adopción final. MFA se conserva como datos/seguridad; no se activa ni cambia su política en D.

Ninguna VM, D o laboratorio manual55018 fue usado en esta tanda; los clusters propios quedaron detenidos. El expediente anterior P05 se conserva. El cierre técnico puede conciliarse con la decisión130 y los criterios129/131; la QA/adopción de Wascar sigue pendiente. La revisión de la expresión sintáctica preexistente del escáner se vinculará en `ESCANEO-EXPRESION.md` con sus metadatos de selección, manteniendo el número real de hallazgos del escáner y sin supresiones.
