# F-10.04 · exigibilidad MFA y fronteras de acceso

12.11.2026 · **Cerrado técnicamente con revisión independiente favorable.** Se conserva producto, GUI, SQL e instalador20. D y las instalaciones no se consultaron.

## Resultado actual

**6/6 casos nuevos y44/44 de regresión afectada PASS**, sin omitidos. Los seis están incluidos en los44, no son50distintos. Desglose:14administración+2cierre34+5transición36+7gracia+3dashboardHTTP+2recuperación restringida+5último administrador+6nuevos.

- **Tres perfiles por HTTP:** lector, técnico y administrador de cliente con grupos/capacidades reales de cliente. El grupo de este último tiene incluso nombre «Systemhaus Administrators», pero no capacidades globales. Cookie emitida por login durante gracia: `/me` y proyecto200. Al vencer el calendario del fixture, esas lecturas, estado MFA, desactivaciones propias/ajenas y subrutas parecidas de login/MFA devuelven401sin cambios.
- **Revocación lógica inmediata:** la fila de la cookie todavía existe durante esos rechazos; no permite acceso. No se afirma borrado físico instantáneo. Tras contraseña válida, el enforcement que materializa el nuevo requisito elimina sesiones, consume desafíos anteriores de ambas finalidades y audita una vez.
- **Enrolamiento exigible:** login devuelve202enroll y sólo cookie de desafío. El desafío, también renombrado a cookie de sesión, no abre API. Start tampoco abre API; verify con finalidad incorrecta se rechaza. Sólo confirmar un TOTP válido crea sesión MFA nueva, con CSRF distinto, y vuelve a permitir el proyecto. La cookie antigua sigue401.
- **Factor activo:** fixture con factor cifrado válido y requisito explícito aúnfalse; al vencer la gracia se deriva verify. `Authenticate` devuelve desafío sin sesión y el wrapper histórico `Login` lo rechaza. Código vacío no abre sesión; TOTP válido por HTTP sí la crea. El estado inicial de factor/requisito es preparación SQL controlada, no una afirmación sobre el editor de factores.
- **Proveedor ausente (dos casos):** con/sin factor activo. Contraseña errónea no materializa el requisito ni limpia sesiones, pero la cookie vieja ya está bloqueada. Contraseña válida por los contratos históricos y HTTP da409enrolamiento requerido o503MFA no disponible; ninguna ruta crea sesión o desafío utilizable.
- **Recuperación y exención:** se repiten dos casos actuales de recuperación restringida (ordinary/global), sin API hasta confirmar factor nuevo, y cinco de último administrador. La regresión de administración/transición mantiene el derecho del global por ambas capacidades a desactivar sólo su factor, sin desactivar la política para clientes ni cancelar pending. No se exige MFA universal inmediato para cerrar este paso.

## Investigación y límites

Se reutilizan las guardias y las cinco excepciones exactas del middleware. Los rechazos de subrutas comprueban que el prefijo entero no queda público. No se añade biblioteca ni se modifica el producto. [Fuentes y hashes](FUENTES.json), [trazabilidad reutilizada](REUTILIZACION.json).

El primer intento dio3PASS/3FAIL: los tres roles consultaban estado con el Actor de una sesión sintética que el propio fixture había borrado para obtener una cookie HTTP real. `/me` y proyecto ya respondían200; se corrigió únicamente la consulta del guion para usar la identidad de la sesión HTTP. No es fase roja ni defecto de producto. Se conservan intento, TRX privado y hashes. Los dos builds terminaron con0errores/advertencias y binlogs privados; final6y44usan el mismo binario definitivo.

HTTP usa TestServer con esquema HTTPS y proveedor DI sintético; no se hizo conexión TLS nativa, listener, SCM, DPAPI ni ensayo de VM. Los TOTP/cifrados se verifican de verdad con material sintético. El vencimiento se prepara por SQL del fixture; no se espera45días ni se modifica el reloj de Windows. Las cookies se envían manualmente para comprobar rechazo incluso fuera de su path normal de navegador. No se atribuye Edge como ejecución nueva; sus fuentes permanecen invariantes.

## Conciliación final

Tras revisión favorable se acredita sólo F10.04 pending→done con1/2existente:2405/84→2447/84, **28,63→29,13/100 del cierre restante**. V4/pesos/53resultados/280checkpoints/100puntos conservados. No es porcentaje global del producto ni crédito por cantidad de tests. F10.05, hitos completos, integración/aceptación y adopción final mantienen su evaluación propia. Sin commits/push.

[Plan](../../../docs/PLAN-F1004-EXIGIBILIDAD-MFA.md) · [matriz](MATRIZ-CRITERIO.md) · [pruebas](PRUEBAS.json).
