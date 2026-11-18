# Paso 39 · F-11.01 · coordinador de autenticación

16.11.2026. **Cerrado técnicamente con revisión independiente favorable.** Trabajo en el worktree aislado de25c6226, conservando los pasos33–38. D, VM, cuentas, servicios e instalaciones sin acceso. Sin commits, push, release ni despliegue.

## Reutilización e investigación previa

El coordinador ya existía; no se reimplementó MFA ni se rediseñó RC9. Se reutilizaron `RackClickApi`, los callbacks de `ServerApp`, `MfaChallengeForm`, sus guardias de generación y el canje limitado de recuperación. El texto mutable de F11 que decía «no gestiona202» estaba obsoleto; su criterio y pesos se conservan.

Se contrastaron [Punto3](../../s1-20261102/punto3/RESULTADOS.md), F08 y [cierreF10](../f10-05-cierre/RESULTADOS.md), con alcance propio. El diagnóstico histórico D11 confirma backend/PowerShell con Windows/TLS, no estos nuevos controles del coordinador React. No se ejecutó ni se modificó D.

Fuentes primarias consultadas: [OWASP: vincular CSRF a la sesión](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html) y [MDN: respuesta Fetch y lectura JSON](https://developer.mozilla.org/en-US/docs/Web/API/Fetch_API/Using_Fetch). La decisión concreta se basa también en `Secrets.Csrf(token)`, login/MFA y `/me` actuales: el CSRF es determinista de la cookie de sesión y `/me` no lo rota. No se introduce biblioteca, versión ni dependencia nueva.

## Defectos reproducidos y corrección

1. **F1101-01:** finalizado login/confirm/verify, se aceptaba cualquier Session de `/me`, aunque su CSRF correspondiera a otra cookie/sesión. La simulación determinista representa un relevo entre pestañas; no se afirma un bypass del backend observado en VM. Ahora el coordinador exige el mismo CSRF de la respuesta final antes de entregar Session. No compara nombres que el servidor puede normalizar.
2. **F1101-02:** `validateSession` sólo validaba parcialmente la estructura. Ahora exige cadenas no vacías en id, houseId, userName y csrf; listas de capacidades de cadenas y clientes con customerId/capacidades válidos. No impone formato UUID nuevo ni un catálogo cerrado de capacidades.

Ambos rechazan con `response_invalid`, ya traducido y con reinicio explícito del acceso. No hay POST automático, autoridad local anticipada, cambio del backend o exposición del material. El rechazo no afirma que la cookie/sesión creada por el servidor se haya revertido; simplemente no se entrega a la GUI.

El único fixture histórico modificado (`api.test.mjs`) hacía login con CSRF `first` y `/me` con `fresh`, además de un usuario incompleto. No reproducía el servidor actual. Se ajustó al contrato real manteniendo las aserciones de rutas, logout y uso de CSRF. Los fixtures MFA/recovery no cambiaron. [Diff](CAMBIOS.diff), [integridad](INTEGRIDAD.json).

## Ejecuciones reales de esta tanda

| Foco | Resultado | Alcance |
|---|---|---|
|17casos nuevos sobre api.ts previo fbb444ee…|6PASS/11FAIL|Cuatro relevos entre sesiones y siete formas inválidas fallaban por falta de rechazo. Positivos y dos carreras de generación ya pasaban.|
|Mismos17 sobre fuente corregida|17PASS/0FAIL|Login sin desafío, enrolamiento, verificación y recuperación; `/me` diferido; cancelación y login nuevo sin autoridad tardía.|
|Regresión Node completa,91archivos|1064PASS/0FAIL/0omitidas|Incluye los17; no se suman otra vez. Pruebas de API y consumidores actuales.|
|Frontend de referencia|18/18 idénticos|Esbuild0.25.10 reprodujo `app.js`03537b7f… de20 antes de corregir.|
|Frontend corregido nuevo|Sólo app.js cambia|cf25a02a…; otros17archivos iguales. Candidata privada de laboratorio, no distribución ni instalador.|
|Edge + Kestrel + PG17.11 nuevo|2FactsPASS/0omitidos,10comprobaciones|Primero enroll/confirm y siguiente verify; después códigos de recuperación, canje sin sesión y nuevo factor antes de accesoAPI.|

Comandos: Node24.21.0 `--test development/frontend/tests/authentication-coordinator.test.mjs`, después `--test` sobre los91 `*.test.mjs`; esbuild con las opciones existentes de `build.mjs`; `dotnet vstest` con filtro exacto de `MfaBrowserGuiTests.BrowserEnrollsThenRequiresSecondFactorOnTheNextLogin` y `MfaRecoveryHttpTests.BrowserCanGenerateCodesAndRecoverOnlyThroughNewAuthenticatorEnrollment`. No se compiló C# ni se ejecutó MSBuild: se conservaron las DLL768df75e…/3ed63348… ya construidas y verificadas. Ejecutor privado con toolchain.lock, variables sensibles aisladas y clúster propio detenido al terminar. [Recibo](EJECUCIONES.json), [login](NAVEGADOR-LOGIN.json), [recuperación](NAVEGADOR-RECUPERACION.json), [frontend](FRONTEND-LABORATORIO.json).

Primer intento de construir referencia falló por cwd del arnés esbuild; se fijó `absWorkingDir`, sin producto, y el segundo reprodujo exactamente035. Intento fallido conservado. Una consulta inicial de metadatos falló por salida cp1252; se repitió enUTF8, sin alterar datos.

## Límites y continuación

- Browser usa proveedor sintético por DI, runtime restringido según el fixture y Kestrel loopbackHTTP. No acredita TLS nativo, DPAPI, SID efectivo del servicio, reinstalación, reboot o custodia externa. No se probó una carrera real entre pestañas en navegador; el relevo distinto está reproducido en Node.
- El recibo original del navegador no registra el hash del frontend al arrancar. El enlace a la variante corregida se contrasta por el ejecutor privado que fijó ambos inputs, fuentes de los fixtures, manifiesto de construcción y lectura posterior de los mismos bytes. No se presenta esa lectura posterior como una medición en el arranque ni como autenticación criptográfica del recibo.
- El nuevo PASS de recuperación no borra la intermitencia histórica de F08.05 ni prueba su causa resuelta. No se repitió automáticamente para obtener un verde.
- No se crean códigos de emergencia ni se alteran factores de usuarios reales. No se cierra toda recuperación portable ni todoF11.
- La edición20 sigue íntegra con frontend035; el nuevo frontendcf25 no se ha empaquetado, publicado o instalado. Las evidencias y dictámenes anteriores conservan sus hashes/alcance.
- F11.02 familias de reauth/mismo actor, F11.03 borradores/journal/recarga, F11.04 recorrido completo RC9/ENDEES y F11.05 cierre conjunto siguen pendientes. Se añade QA-181 planned para la futura candidata integrada; no se habilita porque exista código de desarrollo.

## Conciliación final

Después del dictamen favorable, únicamente F-11.01 pasa pending→done con el1/2existente:2489/84→2531/84, **29,63→30,13/100 del cierre restante**. No porcentaje global nuevo del producto ni puntos por pruebas. Todos los hitos completos de F11 y checkpoints40–43 mantienen estado; baselinev4, criterios, pesos,53resultados/280checkpoints/268números intactos. D y observaciones de Wascar conservados.
