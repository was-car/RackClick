# Dictamen independiente · paso33/F-09.05

12.11.2026. Revisor distinto del autor de esta conciliación. Base `25c6226e0c82696e496e483e506035cd7cade4fa`, branch `review/f09-05-20261112`, worktree separado. Único archivo escrito por este revisor: el presente dictamen. No se alteraron producto, evidencia original, ledger, pesos, instalaciones o resultados de Wascar.

## Dictamen

**Favorable al cierre técnico de F-09.05 y a la conciliación explícita de los cuatro hitos técnicos de F-09.** No se encontraron hallazgos nuevos P1/P2 que impidan ese crédito dentro del criterio congelado. `integrated_current_candidate` y `target_acceptance` deben permanecer **pending**, con los límites indicados debajo. El módulo no se convierte en entrega operativa aceptada por esta revisión.

El crédito propuesto es exclusivamente el **1/2 existente de F-09.05**: `2237/84 + 1/2 = 2279/84`, de26,63 a27,13/100 del cierre restante. Las cuatro actualizaciones de hitos no aportan puntos adicionales, no cambian el denominador ni crean un porcentaje global del producto. El ledger continuaba intacto al terminar el contraste; su conciliación corresponde al coordinador.

## Criterio literal y suficiencia de evidencia

Se leyó F-09 del ledger: «Administrador recupera acceso mediante enrolamiento nuevo después de pérdida total simulada; no se borra inventario ni se reactivan sesiones; ninguna ruta remota permite eludir factor». F-09.05 exige comprobar ese criterio y registrar revisión/evidencia; no exige por sí solo repetir el ensayo ni cerrar Restore/instalación/custodia efectiva.

| Condición | Contraste efectuado y conclusión |
| --- | --- |
| Pérdida total simulada | Baseline y loss-trigger originales coinciden con sus pines. Se retiró sin copiar la única clavev1 del anillo ensayado; ring/catálogo/identidad fiables se conservaron. El recibo de fallo acredita servicio detenido y ausencia de listener. Es pérdida de todo el material de claves de ese fixture, no de todos los metadatos. |
| Recuperación local explícita | Cinco recibos CLI originales coinciden por SHA/contenido; fases Prepare/Export/Apply/Publish/Complete bajo SYSTEM. Todas declaran `sessionGranted=false` y `serviceVerified=false`. No se deduce usuario o servicio recuperado de la salida CLI. |
| Revocación y preservación | El recibo Recovered contrasta `inventoryPreserved`, `oldSessionRejected`, `oldRecoveryRequestRejected` y `oldSecurityRevoked`; las pruebas históricas F0903 cubren rollback, testigo y preservación del único global. La muestra nativa es el sentinel sintético de E; no D ni Demo50. |
| Acceso sólo mediante factor nuevo | Baseline deniega API antes del TOTP. Recovered acredita `restrictedUntilNewTotp`, factorv2, `newSessionAndCsrf`, TLS/proveedor y servicio funcionando. El desafío antiguo se ensayó con TOTP inválido; el código antiguo de recuperación sí era real. Esa distinción se conserva y no se exagera el negativo de desafío. |
| Ningún bypass remoto introducido | La entrada CLI prehost es idéntica al sellado; los componentes de MFA/autoridad conservan sus fuentes. Se leyeron los negativos HTTP de `MfaEmergencyHttpTests` y el recorrido de revocación del único global. Los deltas posteriores de host son de inventory-data y no abren una emergencia HTTP ni suprimen sesión/CSRF/MFA. No se afirma pentest universal ni ejecución HTTP nueva en esta revisión. |

El caso completo de E, junto con las pruebas/revisiones previas del componente, cubre ese criterio técnico. No se necesita convertir el cliente HTTP Administrador en un operador de mantenimiento Administrador para sostener el positivo SYSTEM realmente observado.

## Hitos: decisión individual

| Hito | Dictamen de conciliación |
| --- | --- |
| `definition_confirmed` | **done técnico:** decisiones confirmadas de custodia y política45/exención global, D2 §2.2/§4 y contratos F0901–04 fijan autoridad, pérdida explícita, publicación, revocación y enrolamiento. No se pide otra decisión de custodia ni se inventa una nueva. |
| `implementation_complete` | **done técnico:** protocolo local loss-reset, cinco fases CLI, archivo/retiro/pending/revocación, proyección/guarda y finalización implementados y revisados. La razón del hito debe delimitar ese resultado técnico; no afirmar operador/instalador/manual operativo aceptado. |
| `technical_tests_same_scope` | **done técnico por evidencia reutilizada:**378/378 y40/40 históricos, más el ensayo nativo final del componente sellado, con invariancia/deltas contrastados. No se presentan como pruebas sobre la DLL actual distinta ni como nuevos ensayos de20. |
| `independent_review_same_scope` | **done técnico:** revisiones distintas F0901–04 y este dictamen conjunto que contrasta el criterio y el crédito. El revisor de componentes, el revisor nativo y el autor del ensayo mantienen su atribución. |
| `integrated_current_candidate` | **pending:** que el código exista en20 no acredita el recorrido operativo de emergencia de esa candidata. Mantener operador/manual/entrega e integración instalada pendientes. |
| `target_acceptance` | **pending:** custodia externa efectiva, recorrido instalado y QA/adopción de Wascar no se deducen del laboratorio ni de esta conciliación. |

## Comprobaciones nuevas realmente ejecutadas

Sólo lectura/hashes/asserts en Windows con `C:\Python312\python.exe -X utf8 -B -`, código enviado por stdin. Se revisaron los dos auxiliares privados del coordinador y se ejecutaron sus verificaciones suprimiendo por AST únicamente las expresiones de creación/escritura de salida (`mkdir`/`write_text`). Se conservaron todos los hashes, lecturas y aserciones. No se ejecutaron sus escrituras sobre los JSON revisados.

Resultado actual, exit0:

- **514/514 fuentes y577/577 binarios sellados** coinciden con `PINS.json`, cuyo hash se comprobó antes de leer sus entradas.
- Los reportes históricos conservan **378/378 y40/40**, sin fallos/omitidas y clústeres propios detenidos. Se verificó su contenido y atribución; **0 pruebas funcionales nuevas**.
- **20/21 clases** son idénticas al sellado; la única diferencia cambia la contraseña constante sintética del fixture por RNG24, sin alterar el resto de sus bytes/aserciones. Comprobación adicional propia: **21/21 clases actuales idénticas a `65156d4`** mediante `git show` y SHA256.
- **97/98 fuentes seleccionadas de protocolo/SQL/locks** idénticas; el csproj sólo añade recursos sintéticos. De15entradas de cambios de F0904,14exactas; Program cambia después de la CLI por tres hunks de inventory-data: concurrencia, límite de cuerpo y mapa de rutas. Se comparó el prefijo prehost completo: idéntico.
- Contraste adicional de frontera: `RecoveryAdministrator.cs` y `OperationCancellation.cs` idénticos al sellado; `PostgresStore.cs` sólo añade `inventoryData` al rechazo de recuperación genérica. Sesión y guardas MFA no cambian por ese delta.
- **Cinco recibos sanitizados y cinco CLI** coinciden con los originales por hash/contenido. **16fases** cotejadas:14SYSTEM con registro/inicio/finalización/retirada de tarea, `timedOut=false` y parent/child/`taskResult`0; dos HTTPAdmin con `baseline_verified`/`recovered_verified`. Se cotejaron wrapper, resultado y stdout de metadatos.
- Los16resultados padre son exactamente `{exitCode:0}` y comparten legítimamente hash. No identifican de manera única la fase ni autentican al emisor. La atribución observada usa también wrapper, stdout/nombre y metadatos; **ningún SHA es una firma**.
- Se comprobó el vínculo de `EVIDENCIA-CONTRASTADA.historicalEvidenceSha256` con NATIVO original, los flags sanitizados de cada parte del criterio, el snapshot actual768 y la aritmética racional del crédito. `git diff --exit-code HEAD -- docs/PLAN-CIERRE-RACKCLICK.json` confirmó ledger sin cambios.

No se repitieron378/40, pérdida, enrolamiento, HTTP, SQL, build o pruebas PG. Sin acceso D/E, VM, servicios, cuentas, tareas, claves, solicitudes, credenciales ni sobres. Sólo se leyeron snapshots de fuentes, reportes sanitizados, recibos CLI de metadatos y hashes de wrappers. El estado final histórico de dos servicios previos con iguales PID y propios detenidos/tareas/puertos0 no se convierte en salud actual de E.

## Atribución, gravedad y límites

**Sin nuevos hallazgos bloqueantes.** Los fallos iniciales de expectativas de los auxiliares —README de freeze frente a sellado, fixture, marcador del builder y nombres de campos/estados— están explicados y no se cuentan como fallos funcionales del producto. El README de la copia sellada coincide; el cambio histórico pertenecía al freeze de implementación. No hay motivo para repetir pérdida sobre D u otro entorno sólo para renovar una fecha de evidencia.

Se mantienen expresamente pendientes: mantenimiento positivo Administrador **sin SYSTEM**; segunda pérdida independiente; retirada después de loss sin nueva rotación; pérdida de todos los metadatos/namespace nuevo; durabilidad ante corte/reinicio; reposición operativa del fence después de un fallo posterior a Complete; operador/manual de entrega; integración/Restore48/instalación20 de ese recorrido; custodia externa efectiva y QA/adopción. El sobre sintético quedó en carpeta privada fuera de las raíces exigidas, lo cual no demuestra custodia física fuera del servidor.

Las pruebas nativas corresponden a DLL **`d9366dbe9be377d4147417fd8c51e40aaa302b82c8d3bd9b830c67d68980b909`**. La DLL actual **`768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`** es distinta; no recibe por esta revisión los resultados378/40 como ejecución propia. El sello de514/577 y los deltas explicados permiten reutilizar el componente, conservando ese límite.

Fuentes/documentos consultados: ledger F09/checkpoints/hitos; plan y cuatro artefactos de esta tanda; D2-condiciones §2.2/§4 y decisión de custodia confirmada; RESULTADOS/NATIVO/FUENTES/revisión F0904 y dictamen F0903; PINS/reportes sellados originales; auxiliares `audit_existing.py`/`audit_native_receipts.py`; `Program`, csproj, `PostgresStore`, `RecoveryAdministrator`, `OperationCancellation`; nombres/aserciones pertinentes de `MfaEmergencyHttpTests`, `MfaLossRevocationTests` y `MfaLossStartupTests`. Símbolos contrastados: entrada CLI prehost, `RejectReportOperation`, `RequireCurrentSession`, `MfaSessionAllowedSql`, guards/revocación y fases descritas en los manifiestos.

## Identidad de la documentación revisada

| Entrada | SHA256 |
| --- | --- |
| `docs/PLAN-F0905-CIERRE-EMERGENCIA.md` | `e21a52388a393ecad121ea5f130166838336acbf3ae6c50312a35258b000791c` |
| `REUTILIZACION.json` | `7f82223b29ac9d93345a68068aacb0027c34d138b522509074a70a873bebb5fd` |
| `EVIDENCIA-CONTRASTADA.json` | `a05fa15f697a79894dd9867bdf0fb48bd873df0c98e609c5ca7cb4fb10ad53fe` |
| `MATRIZ-CIERRE.md` | `70482b3edc32cc2aa12fa45f36be9c5df5feb5ca7d64c52f115af66ae21a44fe` |
| `RESULTADOS.md` | `e5655b808a04688bcacfd0f4770e30d0761347cf4b1da9933efc60ed0e59de59` |

Este dictamen habilita la conciliación técnica descrita; no la ejecuta ni modifica su contabilidad. El siguiente trabajo sigue siendo integración/aceptación operativa y los límites específicos pendientes, sin reabrir la custodia ya decidida.
