# Dictamen independiente · paso35/F-10.02

12.11.2026. Revisor distinto del autor. Worktree aislado `C:\RackClick_SVR\.local\github-installable-20261112\worktree`, HEAD25c6226 con metadatos33/34 conservados. Propiedad de este revisor: este dictamen y copia/resultado privados en `C:\RackClick_SVR\.local\f1002-review`. Sin modificar producto, pruebas ajenas, ledger o QA personal; sin build propio, VM/D, SCM, cuentas Windows, instalación, commits o publicación.

## Dictamen

**Favorable al cierre técnico exclusivo de F-10.02.** No se encontraron hallazgos nuevos P1/P2 bloqueantes dentro del criterio. Los siete casos son sensibles a la elevación indebida del marcador MFA, commits/revocaciones duplicados, autoridad/sesión obsoletas y aplicación parcial del cambio. Pasaron también en laboratorio PostgreSQL nuevo del revisor sobre los binarios fijados.

Sólo F-10.02 puede acreditar su **1/2 existente**: `2321/84 → 2363/84 = 28,130952…`,27,63→28,13/100 del cierre restante. Fingerprintv4,53resultados/280checkpoints/100puntos y pesos permanecen intactos. F-10.03–.05 e hitos completos conservan su evaluación pendiente. No es porcentaje global del producto ni aceptación instalada. El ledger continuaba idéntico al snapshot de entrada del coordinador; este revisor no aplica la conciliación.

## Criterio y lectura de producto

F-10.02 exige: «Cambios revocan sesiones/desafíos y no permiten elevar una sesión password-only tras nueva concesión; probar cambios concurrentes y rollback».

Se contrastaron `MfaAccountManagement.ChangeMfaAccount`, `RequireMfaManagementActor`, `MfaSessionVerified`, `PostgresStore.LockOperation/RequireCurrentSession/Can`, `AdminUsers.RequireSecurity`, `AdminGrantWrites.SetOrCancelGrant`, `AdminGroupMembers.SetOrCancelGroupMember` y el fixture `MfaAccountManagementTests.Laboratory`.

La operación MFA toma el advisory de la intención y Systemhaus antes de revalidar sesión/capacidad global; bloquea el destino y vuelve a comprobar autoridad. El replay exacto precede al rechazo de revisión. Política/factor/códigos/sesiones/desafíos, revisión, auditoría y recibo comparten la transacción. Las concesiones y membresías no escriben `mfa_verified_at`; los métodos MFA sensibles exigen el marcador de la sesión actual. Ello no redefine toda función administrativa como operación que necesite MFA ni contradice la exención global confirmada.

No hubo cambios funcionales. La GUI/Node/Edge del paso34 se reutilizan por invariancia y no se vuelven a presentar como ejecuciones de35. La clase nueva de pruebas aporta cobertura, no un arreglo de producto previamente fallido.

## Sensibilidad y alcance de los siete casos

| Caso nuevo | Qué demuestra y por qué la aserción discrimina |
| --- | --- |
| Nuevas concesiones,2variantes (`:18`) | Usa comandos reales de grants/membership: grupo previamente asociado que recibe capacidades y usuario que se incorpora a grupo ya autorizado. Comprueba exención global efectiva pero sesión no verificada, marcador SQL nulo,403`mfa_verification_required` y snapshot intacto. Una sesión nueva verificada de fixture permite la misma operación como control positivo. No es una prueba HTTP de esas concesiones ni un TOTP real. |
| Dos cambios diferentes,misma revisión (`:54`) | Dos solicitudes etiquetadas son observadas bloqueadas antes de soltar Systemhaus. Exige un único éxito y un412, una revisión/operación/auditoría, factor deshabilitado, estado pending acorde al ganador y revocación de las dos sesiones/dos desafíos/códigos del destino. No presume qué acción gana. |
| Misma intención duplicada (`:86`) | Observa ambas solicitudes en espera, exige respuestas idénticas y una sola revisión de Systemhaus/usuario, operación y auditoría. Los conteos de revisión detectan un segundo cambio aunque el estado final pudiera parecer igual. |
| Autoridad o sesión revocada,2variantes (`:114`) | Espera bloqueo real, retira por SQL del fixture una concesión o la sesión del actor en la transacción retenida y luego libera. Exige403/401 y snapshot del objetivo/contexto intacto, conservando su sesión. El snapshot excluye deliberadamente el objeto del actor retirado; no oculta una mutación del destino. |
| Fallo tardío de recibo (`:146`) | Trigger BEFORE INSERT de `operation` provocaP0001 después de la auditoría en el orden real del producto. SnapshotAll permanece exactamente igual. Retirado el trigger, la misma petición puede confirmar una vez y revocar, con una operación/auditoría/revisión. No basta un conteo final vacío para pasar este control. |

Referencias de líneas: `development/server/tests/RackClick.Quality.Tests/MfaAdministrationConcurrencyTests.cs`. `WaitForBlocked` (`:178`) filtra DB y ApplicationName único, exige `pg_blocking_pids` antes de liberar el lock y falla si no se observa; los25ms son intervalo de muestreo, no prueba temporal de concurrencia. Cada `Lab.Count` abre una conexión/consulta nueva. Los límites de espera impiden dar por concurrentes tareas que sólo hubiesen comenzado después de liberar el bloqueo.

La retirada de autoridad/sesión durante espera es una intervención SQL controlada, no una llamada administrativa HTTP que posea el mismo lock. Los comandos de concesión/membresía se ejecutan por la API C# de servidor existente. Las sesiones verificadas y ciphertext de factor son fixtures: no se acredita autenticación TOTP/DPAPI ni identidad de servicio con estos siete casos.

## Ejecuciones y atribución

**Coordinador, resultados actuales leídos y verificados:**

- Build final sólo de pruebas:0errores/advertencias, `BuildProjectReferences=false`, servidor768 sin recompilar. El fallo previo xUnit2031 de dos `Assert.Single(Where)` se corrigió a la sobrecarga con predicado antes del build final; no se cuenta como rojo funcional ni arreglo del producto.
- Focos nuevos **7/7PASS,0omitidos**. TRX `23d8c206168495b0190d1d3bc8f4a19b347ffc1ca7cae31b9f50de1568a42533`.
- Regresión afectada **33/33PASS,0omitidos**:14administración +2cierre34 +7gracia +3HTTP +7nuevos. Los siete ya están incluidos: no son40casos distintos. TRX `257fcd181687add3757044a06ad3f120a5e13795d0d024dbb0537e021138f0f3`.
- Ambos clústeres propios detenidos según resultados. Se contrastaron hashes de TRX, casos/clases y los pines del servidor/pruebas; no se repitió esa regresión por el revisor.

**Revisor, ejecución propia:** **7/7PASS,0omitidos**, exit0. Se copió el runner a `C:\RackClick_SVR\.local\f1002-review\run.py` y se invocó exclusivamente `new`:

```powershell
C:\Python312\python.exe -X utf8 -B C:\RackClick_SVR\.local\f1002-review\run.py new
```

VSTest directo, sin MSBuild ni tocar binarios, en un clúster NUEVO PostgreSQL17.11; cada caso crea su propia base/owner/runtime. Resultados bajo el destino UUID propio indicado por `f1002-review/new-latest.json`, sin compartir latest ni logs con el autor. Clúster propio **detenido**. TRX propio SHA256 **`85f0bbefffb3a213dd693121835f9f2120dd01e5ebeb34f309315816d860fe5a`**. Las conexiones/contraseñas sólo se pasaron por entorno y archivos privados protegidos; no se incluyen aquí.

No se ejecutaron Node/Browser, regresión33, instalación, servicios o pruebas MFA criptográficas por este revisor. Los3HTTP de la regresión son del coordinador y usan DI sintética. El resultado propio no se suma a33 como funciones o casos distintos del producto.

## Integridad, contabilidad y límites

Comprobaciones propias adicionales por Python de sólo lectura, exit0:

- **12/12 entradas de FUENTES** coinciden con los archivos actuales; **4/4 referencias de reutilización** mantienen sus hashes, incluido el dictamen de34.
- `git diff --name-only HEAD` sobre servidor/frontend de producto y SQL: vacío. Cambios anteriores33/34 preservados; de este paso sólo se añade la clase de pruebas.
- Ledger actual idéntico a `.local/f1002-20261112/ledger-before.json`; `progress_report.validate/scope_fingerprint` confirma v4 **`e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`**,53/280/100, crédito previo2321/84 y .02–.05 aún pending antes del dictamen. Aritmética de propuesta2363/84 comprobada.

Identidades ensayadas:

| Artefacto | SHA256 |
| --- | --- |
| Servidor | `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf` |
| DLL de pruebas | `e1960017363d8e3588fcca7b0a9fe6c19a5ebba274148a57c4a303675dd77000` |
| Nueva clase de pruebas | `a202195a1d70e7602f96cfd67876ad06e438e840cc02b5178071c0ef86cd15f2` |

Documentos leídos: planF1002, RESULTADOS, MATRIZ-CRITERIO, FUENTES, PRUEBAS/últimos sanitizados, REUTILIZACION y paso35; checkpoint/fingerprintv4 y evidencia pertinente34. Archivos/símbolos de producto y prueba se detallan arriba. No se revisaron secretos de VM ni se sustituyeron datos de QA personal.

Sin nuevos bloqueantes en F-10.02. Este dictamen no acredita transición completa de altas/existentes, enforcement instalado, cierre conjunto de F10, todas las intercalaciones posibles, API de revocación reteniendo Systemhaus, DPAPI/TOTP real, una nueva candidata/instalación20 o QA/adopción de Wascar. Se conservan45días y exención confirmados. Próximo trabajo:36/F-10.03 con evidencia y revisión propias, sin otorgar crédito a .03–.05 por haber usado sus tests como regresión.
