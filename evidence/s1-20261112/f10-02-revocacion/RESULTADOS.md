# F-10.02 · revocación, concesiones y concurrencia

12.11.2026 · **Cerrado técnicamente con revisión independiente favorable.** No se modificó producto, GUI, SQL, locks ni instaladores. D y las demás instalaciones no se consultaron.

## Resultado

-7/7 focos nuevos PASS, incluidos en **33/33 de regresión afectada**,0omitidos:14administración+2cierre34+7gracia+3HTTP+7nuevos. No son40casos distintos.
-Dos rutas reales de concesión: permisos sobre grupo existente y afiliación a grupo ya autorizado. Ambas capacidades globales se hacen efectivas, pero no rellenan `mfa_verified_at`. El intento de administrar MFA ajeno sigue403sinmutaciones; una sesión de fixture nueva verificada sí permite la operación.
-Dos intenciones diferentes con misma revisión y solapamiento observado: un commit y un412; dos sesiones y dos desafíos del destino revocados, códigos retirados, una revisión/recibo/auditoría.
-Misma operación concurrente: respuestas idénticas, una revisión/recibo/auditoría. No se repiten revocaciones.
-Autoridad o sesión retiradas durante espera por Systemhaus:403o401al obtener el bloqueo, sin cambios del destino/recibo/auditoría/revisión. La retirada es SQL controlado del fixture dentro de la transacción que retiene la fila; no se atribuye a una llamada API concurrente.
-Fallo forzado al insertar el recibo, después de insertar auditoría: snapshot de las diez tablas de seguridad/contexto idéntico al anterior. Al retirar el trigger, misma petición puede confirmar una sola vez. Complementa el rollback de auditoría ya probado.

## Método y límites

Cada foco usa base nueva y runtime sin DDL. La espera se comprueba con `pg_blocking_pids` y etiqueta de conexión, no con una pausa que presuponga solapamiento. Se reutilizan las transacciones y el contrato actual; no se añade biblioteca ni se relaja un rechazo.

Los factores y las sesiones verificadas son fixtures sintéticos; no es TOTP/DPAPI ni identidad SCM. Los3HTTP sí usan el host de pruebas con DI sintética. No se vuelve a ejecutar Edge: fuente/frontend invariables y su recorrido34 permanece documentado en REUTILIZACION.json. No se presenta una mejora de cobertura como corrección de producto. Primer build falló por xUnit2031 en dos aserciones nuevas; se corrigieron a la sobrecarga con predicado y se conservaron binlogs privados. Build final0errores/advertencias.

No se exige MFA a todas las funciones administrativas existentes: el criterio es que una concesión no acredita un segundo factor para las operaciones que lo exigen. Se conserva45días/exención global confirmados. Transición, enforcement completo y cierre conjunto36–38 mantienen su evaluación propia.

## Conciliación final

Tras dictamen favorable se acredita sólo F10.02 pending→done con1/2existente:2321/84→2363/84,27,63→28,13/100 del cierre restante. No es porcentaje global del producto; sin crédito por número de tests ni cambio del fingerprintv4. Sin commits/push/adopción.

[Plan](../../../docs/PLAN-F1002-REVOCACION-CONCURRENCIA.md) · [casos y hashes](PRUEBAS.json) · [fuentes](FUENTES.json) · [matriz](MATRIZ-CRITERIO.md) · [reutilización](REUTILIZACION.json).
