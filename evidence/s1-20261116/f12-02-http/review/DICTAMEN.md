# Dictamen independiente · F-12.02

16.11.2026. **Favorable para cerrar exclusivamente F-12.02.** Revisión acotada de fuente, criterio y evidencia; ninguna modificación de producto o pruebas del implementador por el revisor. No es adopción, aprobación del instalador ni cierre F12 completo.

## Hallazgos

- **P2 de cobertura, corregido durante la revisión:** el negativo inicial mezclaba cookie renombrada y OTP inválido con rutas no exactas. Podía dar401 sin probar el límite de ruta. El implementador separó `RenamedChallengeNeverGivesApiAuthority` de `ValidChallengeAndOtpCannotUseNonExactPostRoutesButStillCompleteTheExactRoute` (enroll/verify). Ahora conserva challenge/CSRF/OTP válidos, comprueba ausencia de consumo/intentos/sesión en alias y termina con200 por la ruta exacta. Fuente final y dos casos propios independientes contrastados. No fue un defecto de producto ni un rojo previo de producto.
- **Sin P1/P2 abiertos de producto dentro del alcance revisado.** La matriz enlaza los componentes del criterio con casos realmente ejecutados y declara los niveles de prueba. Los dos fallos iniciales de ejecución fueron errores del arnés (ruta de reset y ausencia de `--dbname`), conservados en `INTENTOS.json`; no se presentan como vulnerabilidades corregidas.
- **Límite declarado, no cierre añadido:** la clase histórica `MfaHttpTests` usa administrador de laboratorio. Los27casos nuevos y los4propios usan identidad de runtime distinta del propietario, con DDL rechazado42501. Esto amplía evidencia del pipeline bajo rol restringido sin afirmar validación del token de servicio Windows.

## Evidencia ejecutada y contrastada

El revisor ejecutó **4/4 casos propios PASS, cero omitidas**, en PostgreSQL17.11 nuevo: dos negativos de ruta con material válido y dos cruces de CSRF entre desafíos vivos, ambos para enrolamiento/verificación, con control exacto posterior. Reutiliza la fixture como arnés copiado; las aserciones y fuente de los cuatro casos son propias. Quality del revisor `c24d93ee3c17c48b4a713fc3f31a530a2ed0529398325043ee0c88c4eee6064b`, con restore/build privados sólo de pruebas y binlogs por invocación. No recompiló producto. Clúster detenido mediante finally y comprobación adicional `pg_ctl status`→3.

Del coordinador se inspeccionaron los recibos y se verificó el TRX final por hash/contadores/nombres, sin cuerpos de error, logsraw ni dumps: **55/55 PASS, cero omitidas**, Quality final `a5458f81e343c90efa5c47276d291974b5b1a6d536dc41a681a864af121872fc`. Son52casos con solicitudes HTTP,1de limpieza del fixture y2de almacén; los27nuevos están incluidos. Los28originales y25intermedios no se suman de nuevo. El Fact de OpenAPI está en otra clase fuera del selector y no se atribuye a esta ejecución. El revisor no volvió a ejecutar esos55casos.

Comprobaciones propias de identidad:158entradas finales rehasheadas sin diferencias;54archivos Quality originales y42evidencias selladas conservadas; dos fuentes nuevas con los hashes de `INTEGRIDAD.json`;48SQL y cuatro DLL compartidas idénticas a candidata44. Servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, manifiesto `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`, Quality original `7744039925458b2dd10ea8442d43e387c8f9fa4e0e12e6bd6a49754c1f2673a8`. El recibo de preservación2021payloads del coordinador se consultó; no se presenta como una nueva verificación propia de todos esos payloads.

Se contrastaron `MATRIZ.md`, `RESULTADOS.md`, `COMPILACION.json`, `EJECUCIONES.json`, `INTEGRIDAD.json`, `INTENTOS.json` y `REPRODUCIR.md`. Fuente/símbolos, comando propio y profundidad de consulta en [ARCHIVOS-Y-SIMBOLOS.md](ARCHIVOS-Y-SIMBOLOS.md). Resultados propios en [RESULTADOS-INDEPENDIENTES.json](RESULTADOS-INDEPENDIENTES.json), identidades y comprobaciones en [CHECKS-REVISION.json](CHECKS-REVISION.json).

## Pruebas no ejecutadas y límites

No se ejecutaron HTTPS/TCP, navegador, instalación nativa, SCM, DPAPI, token de servicio, proveedor Windows real, VM, acceso aD, recuperación de claves reales, candidata instalada ni QA/aceptación de Wascar. `https://rackclick.test` en TestServer sólo permite probar el pipeline y cabeceras, sin transporteTLS. Los48SQL/restore usan datos sintéticos y proveedorDI de laboratorio; la recuperación local no acredita portabilidad operativa de claves.

Revisión focal de autenticación, finalidad/CSRF/cookies, revocación, separación owner/runtime y ausencia de material de autenticación en esta evidencia. No es una auditoría criptográfica completa ni una repetición de toda la autorización de inventario. Las pruebas anteriores de ámbitos se contrastan por casos/resultado y no se atribuyen como ejecución propia. No se editaron ledger, producto, tests del implementador, VM, D, cuentas/servicios instalados o resultados personales; sin commits/push/publicación.

Sólo procede `F-12.02 in_progress→done`, peso0. **2699/84 = 32,13/100 del cierre restante permanece igual**, sin porcentaje global nuevo. F12.03–.05, Windows/proveedor final y aceptación conservan su estado pendiente.
