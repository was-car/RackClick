# Dictamen independiente de seguridad · I‑02.02 / paso53

17.11.2026. **Favorable exclusivamente a la definición.** `criterionMet=true`, `definitionOnly=true`, `implementationClaimed=false`. Revisor separado del autor; el revisor sólo escribió esta carpeta `review/`, sus controles y este dictamen. No modificó la definición evaluada ni producto, SQL, ledger, QA o instalaciones.

El criterio exacto «Definir evidencia/consentimiento nuevo para grupos mixtos/reordenados y extremos reservados hoy rechazados» queda definido de forma coherente para V05–V08. No quedan hallazgos bloqueantes abiertos en esta definición acotada. Este dictamen **no acredita funcionalidad**, seguridad de una implementación v2, cumplimiento completo de I02, pruebas de producto, disponibilidad de Rehacer o aceptación de Wascar.

## Entradas fijadas y decisión

Se verificaron por SHA256 las9entradas de `ALCANCE-REVISION.json` y las13 de `FUENTES.json` contra archivos de R;22entradas coinciden. Manifiesto de alcance revisado: `73581d87e7a5acd7b900d0a4e32a276be153334e6b19b41143140e9185353916`.

| Documento revisado | SHA256 final revisado |
|---|---|
| `docs/CONTRATO-EVIDENCIA-Y-CONSENTIMIENTO-GRUPOS-I02.md` | `eaca13580f60123b93b6491cf499d4db3100709e0a9cbfa68c0f2e792f57f85b` |
| `docs/PERFIL-EVIDENCIA-GRUPOS-V2-I02.json` | `b36dbad319ddedd7a20c043fc4d9429fbc92806c2fbb287a454d73685d4a6abf` |
| `docs/PLAN-I0202-EVIDENCIA-CONSENTIMIENTO.md` | `b78788fa9bed03e0c467c9200a53434b7d840b7bf79dce680237b0e13adad4c1` |
| `docs/PASO-053-EVIDENCIA-Y-CONSENTIMIENTO-GRUPOS.md` | `759b78cd1085ad10bb6a358b3af95d0aecc40aef3d60e05aaa370644b9dbc70d` |

La evidencia propuesta contiene filas locales completas, cables y ambos endpoints, anclas de equipo/remotas y deltas derivados por UUID. El editor original no crea cables: su conjunto raíz conserva cota3072cables/6144endpoints; los64grupos/6144puertos son una cota conservadora de unión before/after. Las partes de65536bytes no reducen el alcance3072puertos por estado ni heredan el techo8MiB/256IDs del camino v1. El requisito de recomposición incremental contempla registros o UTF8 divididos; esto se definió, no se ensayó en producto.

El diseño conserva el lector v1 estricto, sus inversas acotadas y el payload cerrado `{operationId}`. Una evidencia v2 incompleta o referencia inválida no puede caer al camino v1. El suplemento v1 sólo observa elegibilidad presente bajo locks y revisión vigente=esperada=after del recibo causal inmediato elegible; no crea historia remota ni reescribe auditoría. Distingue el puerto reservado vivo del local ausente que será restaurado como reservado; no libera reservas, reutiliza UUID ocupados, restaura filas externas o desplaza cables ajenos.

El consentimiento servidor exige preview→ACK→mutación, vincula21campos de identidad/contexto/impacto/estado y separa Undo de Redo. La referencia UUID es pública y no concede autorización: sesión, Origin/CSRF, read+edit y ámbito siguen siendo obligatorios y revalidados. Se exige caducidad300s por `clock_timestamp()` tras esperas y antes del commit, consumo unido a inventario/revisión/auditoría/recibo, rollback íntegro y una sola primera ejecución por consentimiento. El replay ya confirmado se resuelve con autorización vigente antes de exigir consentimiento no consumido/no caducado; no repite efectos. Reinicio/Restore invalida emitidos pendientes por epoch, incluso si se conserva PID. Journal no almacena cookie, token de sesión, CSRF ni credenciales. El diseño no cambia MFA/gracia45.

## Hallazgos y resolución anterior al dictamen

| ID | Gravedad | Observación verificable y resolución |
|---|---|---|
| H01 | Media, resuelta en definición | «Misma revisión original» podía confundirse con historia remota o con volver al primerO en una cadena. El autor aclaró el fence del recibo causal inmediato: primerUndo after(O), Redo after(U), y recibo nuevo admitido en cadenas posteriores, sin renovación automática. Se verificó la aclaración tanto en contrato§1 como en `legacyV1ReservedSupplement.currentEligibilityFence`. |
| H02 | Baja, aclarada; implementación pendiente | `Program.cs` conserva16384bytes HTTP e `InventoryJson.Array/Ids` aplica256 por defecto. No transportan el ACK de hasta9216IDs o toda reordenación grande. El autor añadió en Completitud la obligación de DTO/lectores/cuotas propios, sin relajación global ni recorte. La restricción actual del producto continúa y debe resolverse/probarse en I‑02.03–.05; este dictamen no la da por implementada. |

La revisión no exige implementar54–57 ahora. DDL/privilegios append-only, orden concreto de locks, perfiles canónicos/digest, adaptador v1, cuotas/retención/rate limit y las pruebas negativas/concurrentes siguen siendo obligaciones de implementación. Su aplazamiento explícito es compatible con aceptar una definición, no con aceptar funcionalidad.

## Archivos y símbolos consultados

Todos los caminos siguientes son relativos a R, salvo indicación. Se leyó `C:/RackClick_SVR/AGENTS.md`, idéntico por hash al de R; `docs/BRIEFING-MAESTRO.md`, `docs/EQUIPO-Y-SKILLS.md` y `.codex/agents/security.toml` de la raíz para límites y separación de responsabilidades.

| Archivo | Símbolos o contenido contrastados |
|---|---|
| Los4documentos fijados arriba | Cotas, evidencia/suplemento, fases, autenticación/ámbito, replay/caducidad, pendientes y crédito limitado. |
| `docs/CONTRATO-SERVIDOR-v0.1.md` | §6, idempotencia y compensación propia condicionada a revisión, sin snapshot sobre cambios ajenos. |
| `docs/CONTRATO-REHACER-COLABORATIVO-I02.md` | O/U/R, payload cerrado, revisión exacta, capacidades por efecto, cadena causal, incertidumbre, consulta frente a replay. |
| `docs/CATALOGO-COMPENSACIONES-I02.json` |33comandos/8variantes; sóloV01/V03/V04 Undo acotado observado; todoRedo pendiente; V05–V08 pendientes. |
| `development/server/src/RackClick.Server/InventoryGroupEditEvidence.cs` | `CaptureGroupEditEvidence`, `UnavailableGroupEditEvidence`: v1, completos/incompletos,8MiB, filas/cables/endpoints. |
| `development/server/src/RackClick.Server/InventoryImpact.cs` | `EditPortGroups`, `ImpactFor`, `ImpactToken`, `PreviewImpact`:32×96, UUID/delta, restricciones del genérico, hash determinista y autorización. |
| `development/server/src/RackClick.Server/InventoryGroupGrowthCompensation.cs` | `CompensateGroupGrowth`: lector estricto v1, igualdad de supervivientes y delta256. |
| `development/server/src/RackClick.Server/InventoryGroupReductionCompensation.cs` | `CompensateGroupReduction`: v1/filas/ordinales, locks/igualdad, no reutilización, restauración literal, `ConfirmReserved(pair,new JsonObject())`. |
| `development/server/src/RackClick.Server/InventoryConnections.cs` | `Pair`, `ConfirmReserved`, `ValidateExistingPower`: ocupación, estados bloqueados, compatibilidad y conjunto exacto de reserva. |
| `development/server/src/RackClick.Server/InventoryJson.cs` | `Object`, `Validate`, `Canonical`, `Ids`, `Array`, `Properties`: datos no confiables, duplicados y límites actuales. |
| `development/server/src/RackClick.Server/InventoryCompensation.cs` | `CompensatePorts`, `RequireCompensationAuthorization`: cuerpo sólo operationId, consulta original filtrada por actor/Systemhaus/cliente y read+edit. |
| `development/server/src/RackClick.Server/InventoryStore.cs` | `Apply`, `Execute`, `Operation`, `RequestDigest`, `RequireRead`, `Revision`: catálogo, autorización antes de replay, recibo/commit y lectura separada. |
| `development/server/src/RackClick.Server/Secrets.cs` | `Digest`, `Csrf`, `Token`, `Matches`: SHA256 de preview no es HMAC ni nuevo factor; sin lectura de secretos. |
| `development/server/src/RackClick.Server/Program.cs` | Middleware Origin/sesión/CSRF, límite16384, rutas commands/preview/operations. |
| `development/server/src/RackClick.Server/PostgresStore.cs` | `Can`, `RequireCurrentSession`, `LockOperation`: capacidades por ámbito, sesión vigente tras espera y clave idempotente por actor. |
| `evidence/s1-20261117/i02-02-evidencia/` | `ALCANCE-REVISION.json`, `FUENTES.json`, `CONTROL-DEFINICION.json`, `INVESTIGACION.md`, `RESULTADOS.md`, `ESCENARIOS-DE-DISENO.json`. El resultado del autor se leyó como evidencia aportada, no como prueba propia. |

La comprobación auxiliar de cobertura del índice `rackclick-desarrollo` devolvió9/9rutas sin incidencia registrada y sin más páginas. Es señal best-effort del índice de raíz, no prueba de igualdad con R: este dictamen usa lectura directa y SHA256 de R. Un primer intento con identificador de proyecto absoluto fue rechazado; se corrigió al identificador detectado. Dos búsquedas `rg` con glob en posición de ruta fallaron en Windows; se repitieron con `-g`. Ninguno de estos intentos modifica archivos o acredita pruebas de producto.

## Comprobaciones ejecutadas realmente

Windows/PowerShell del entorno, Python3.12 existente (`C:/Python312/python.exe -B`), sin instalaciones. Comando reproducible desde R:

```text
C:/Python312/python.exe -B evidence/s1-20261117/i02-02-evidencia/review/controles_independientes.py
```

Resultado final: **6/6 controles estáticos/documentales PASS, exit0**, en `CONTROLES-RESULTADO.json`:

1. R01:22entradas fijadas coinciden por SHA256; se midió además `PostgresStore.cs`.
2. R02: conjunto exacto de33comandos de `Apply` frente al catálogo,8variantes y todos los Redo pendientes.
3. R03: cotas derivadas32×96, unión64/6144, cota conservadora9216reservados, partes64KiB y completitud; límites actuales HTTP/Ids declarados pendientes.
4. R04: v1 estricto/payload, reservas hoy rechazadas, dos casos de reserva/suplemento actual y fence causal explícito sin downgrade.
5. R05: vínculos del consentimiento, read+edit/ámbito, secretos,300s/clock, consumo, reinicio/Restore y replay definido bajo autorización vigente.
6. R06:24escenarios de diseño pendientes de producto; búsqueda en324archivos de fuente/SQL de los árboles inspeccionados sin cabecera nueva ni `operations.redo` implementados; separación de crédito/estado.

Los24escenarios se evaluaron manualmente como diseños en `ESCENARIOS-REVISADOS.json`; son decisiones especificadas, **cero pruebas nuevas de producto**. No se suma su cantidad a resultados, puntos o aceptación.

El primer pase del comprobador propio terminó exit1 (5/6): R05 esperaba literalmente «incluso si conserva PID» donde el contrato ya decía «también si conserva PID». Se verificó la causa, se corrigió sólo el literal del comprobador y se conservó el registro en `PRIMER-PASE-CONTROLES.json`. Los pases posteriores fueron exit0; no se corrigió producto para obtener PASS. Los hashes de ese primer pase son intermedios y no sustituyen las entradas finales fijadas arriba.

## No ejecutado, preservación y límites

No se ejecutaron build, HTTP real, PostgreSQL, concurrencia, revocación en vuelo, caducidad durante locks, DDL/privilegios, corrupción de partes en DB, streaming/memoria/tiempo o GUI. No se iniciaron servicios, VM, navegador, instalaciones o redes, ni commits/push. No se leyeron credenciales ni notas privadas ajenas. D y las VM no se consultaron: su conservación se respeta por ausencia de acceso, no se presenta como nueva comprobación de sus bytes.

Se reutilizó investigación documental de52/53 y las referencias primarias OWASP/PostgreSQL17 registradas por el autor. El revisor no volvió a consultar esas páginas ni afirma verificación externa nueva. Las pruebas y métricas históricas citadas en el expediente permanecen atribuidas a su autor/ejecución original; no se convierten en pruebas ejecutadas por esta revisión. El árbol Git ya tenía cambios concurrentes al comenzar; no se revirtió ni incorporó trabajo ajeno. La ausencia de cabecera/Redo en la búsqueda acotada no prueba ausencia universal de toda implementación futura.

Sólo puede acreditarse **I‑02.02 done, +5/12**:706/21→953/28=34,04/100 del índice de cierre restante;76done/204pending;12resultados técnicos completos. El dictamen no escribe el ledger ni modifica otros criterios/pesos. Los hitos globales de I02 quedan: definición done; implementación completa, pruebas del mismo alcance, revisión distinta del resultado completo, integración en candidata actual y aceptación objetivo pending. Esta revisión distinta de una definición no cierra el hito de revisión del resultado completo.

No se recalcula un porcentaje global de entrega ni se incrementa por documentos. Continúan pendientes el desarrollo I‑02.03–.06, integración/QA de producto y aceptación de Wascar. El manifiesto `SHA256SUMS` de esta carpeta sólo sella los artefactos de esta revisión; no sustituye manifiestos del autor o de paquetes.
