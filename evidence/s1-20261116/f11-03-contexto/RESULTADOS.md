# Paso41 · F-11.03 · borradores y sesiones

16.11.2026. **Cerrado técnicamente con revisión independiente favorable.** Worktree25c6226 con33–40 conservados. D/VM/SCM/instalaciones/cuentas sin acceso. Sin commits, publicación, empaquetado ni despliegue.

## Resultado y reutilización

Se conservan los diarios y contratos existentes. No hay reenvío automático: actor, UUID, revisión y body originales permanecen; notRecorded no significa cancelación. Se repararon fronteras reproducidas de respuestas antiguas, journal durable antes del POST y callbacks/limpieza de vistas anteriores. La sesión se distingue por generación, actor y CSRF; el mismo actor con cookie renovada tampoco puede recibir una respuesta anterior como vigente. Alta inicial espera lista/diario antes de admitir un borrador. La consulta de inventario conserva la incertidumbre del intento original.

Cambian12archivos de frontend: API y adaptadores admin-users/inventory-api, ServerApp/NameDialog, alta y tres controles administrativos, cuatro hooks de catálogo. Backend/SQL/dependencias permanecen intactos. Nuevo Fact sólo de pruebas. Véanse [matriz](MATRIZ-REUTILIZACION.md), [diff41](CAMBIOS.diff), [worker administrativo](admin/RESULTADO.md) y [worker catálogo](catalog/RESULTADOS.md).

## Pruebas realmente ejecutadas

- Regresión frontend final: **1364/1364PASS**,98archivos,0omitidas. Incluye los235casos añadidos respecto40; no se suman ejecuciones focales superpuestas. Node24.21.0, Windows. Advertencia MODULE_TYPELESS_PACKAGE_JSON previa conservada.
- Negativos previos: transporte17fallos/19; fundamento y logout20fallos/40conjunto; administrativos47/50; catálogo64/88expandido; el revisor reprodujo2/3para renovación del mismo actor. Cada suite y sus ampliaciones conservan el resultado real, sin sumarlas como distintas.
- La primera regresión global fue1363PASS/1FAIL: readPendingCommand debía mantener uncertain=true tras la nueva frontera. Se corrigió el adaptador, sin relajar el negativo existente. Segunda regresión1364PASS.
- Edge/CDP +Kestrel +PostgreSQL17.11 nuevo: **3/3Facts,14comprobacionesPASS en una misma ejecución final**, sin omitidas. Login/enrolamiento6, reauth de alta/preferencias3 y nuevo contexto5. RuntimeSQL sin DDL, proveedor DI sintético. Clúster propio detenido en finally.
- Nuevo recorrido: carga inicial retenida y entradas bloqueadas; respuesta perdida después de HTTP200/commit; recarga real e IndexedDB; sesión A2 aislada que lee y avanza revisión; otra cuenta B en el mismo almacenamiento no muestra ni elimina el intento A; regreso A con MFA, consulta notRecorded que conserva el intento y reintento explícito exacto. A2 lee el valor persistido. El negativo manual de header ajeno es409actor_changed, según contrato del servidor.
- Build de Quality con referencias de proyecto desactivadas:0errores/0advertencias, binlog privado; servidor768df75e… intacto, tests0172d4bc…. Frontend privado071daede…:18archivos, sóloapp.js distinto respecto40. No sustituye los ZIP20.

## Intentos y límites

El rojo Edge real de readiness falló porque los dos inputs estaban habilitados antes de terminar el GET retenido, con el fieldset independiente ya habilitado. Tras la corrección se conserva el borrador escrito después de carga.

Tres intentos corregidos del arnés se conservan: esperar Settings habilitado cuando un pending lo deshabilita intencionalmente, esperar403 en vez del409actor_changed documentado, y la misma espera de habilitación al regresar A con diario pendiente. No se atribuyen esos fallos al producto ni se ocultan las ejecuciones parciales.

Los callbacks de13familias usan setters/efectos/journal como seams; no son13navegadores. Edge nuevo usa preferencias como intención pública representativa y readiness de alta; no certifica todos los diarios por GUI. Caducidad se reutiliza de40 con logout real/401, sin inventar un reloj vencido en esta tanda. No se ejecuta WindowsService, DPAPI, token real, TLS, VM, aceptación instalada ni QA de Wascar.

El JSON del navegador conserva sólo metadatos de ruta/método/estado y, exclusivamente en POST de preferencias sintéticas, actor/requestId/If-Match/body de language/theme para comparar el reintento. No conserva cuerpos de autenticación, cookies, contraseñas, secretos o códigos TOTP, QR, DOM ni capturas. La frase inicial del arnés sobre omitir requests se refiere a solicitudes sensibles/raw; esta lista concreta fija el alcance real. El stdout de JS/C# sólo lleva etiquetas fijas y cantidades.

inventory-api previo se reconstruyó deshaciendo exactamente el nuevo catch y se verificó contra HEAD normalizado y raíz invariante; no se presenta como snapshot capturado antes. Resto de snapshots/hashes, entradas de frontend y ZIPs previos comprobados en INTEGRIDAD/EJECUCIONES. Raíz conserva una composición antigua distinta de Data20: sólo deltas propios en dos archivos, revisión separada, sin atribuir GUI completa raíz.

Tras revisión favorable se acredita sólo el1/2existente de F11.03:2573/84→2615/84, **30,63→31,13/100 del cierre restante**. F11.04/.05, hitos de F11 completo y candidata instalada mantienen su evaluación. No es un porcentaje global nuevo del producto.
