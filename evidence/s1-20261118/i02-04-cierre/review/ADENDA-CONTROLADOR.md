# Adenda independiente · tres correcciones del controlador

18.11.2026. **Los tres P2 del dictamen inicial quedan resueltos respecto de sus seis negativos reproducidos. Dictamen favorable limitado a esas tres correcciones y sus hashes indicados.** No aprueba globalmente el controlador, compatibilidad completa v1, esquema49, paso55 o adopción. El revisor no implementó ni modificó producto y no ejecutó MSBuild, PostgreSQL, VM/D o QA.

## Contraste de correcciones

1. **Consulta propia con lectura.** `InventoryStore.Operation:178` conserva la admisión/session/read del cliente, valida metadata/marcadores modernos antes de cargar el recibo y elimina la exigencia de capacidad de replay/fuente viva para una consulta. Mantiene el filtro house/actor/request y la comprobación de cliente, con sesión/read antes del retorno. Resuelve los casos original con edit revocado, U con delete revocado y recibo propio tras retirar plantilla. Los mismos controles verifican que replay/cancel siguen denegados tras revocar escritura y que replay del original de plantilla retirada conserva404. No se habilita consultar recibos ajenos.

2. **Metadata ausente en U/R no selecciona legado.** `InventoryForwardCompensationEvidence.ForwardReplayMetadata:16` añade un marcador SQL de audit/operation para acciones inventory.operations.compensate/redo, ligado a house/actor/request/customer. Redo es siempre moderno; Undo moderno se reconoce mediante formatVersion2 en result del recibo o en data del audit. La comprobación devuelve sólo EXISTS, no carga grandes cuerpos en C#. Si falta metadata y queda el marcador, falla409. `RequireLegacyControlSelection:38` comparte esa distinción por operationId, además de metadata y documentos raw/grupo. Los dos negativos U/R ausentes ya fallan cerrado. No se intenta otro perfil de digest ni se usa un hash como MAC.

3. **Entrada de cancelación legado sin descenso de perfil.** `OperationCancellation.Cancel:54` reutiliza AcquireAsync (mantenimiento/request/house SHARE/customer/session/read), el selector de control legado y la resolución de metadata propia. Para recibo confirmado deriva autoridad del efecto y visibilidad actuales; para intención v1 genuina conserva la capacidad ordinaria de su comando. Revalida antes del retorno/commit. El caso de source moderno device.create, sin consentimiento y con edit pero sin delete, ya se rechaza sin tombstone. El código fuente mantiene la cancelación v2 en su vía explícita; no borra ni compensa un commit.

## Hashes y pruebas contrastadas

| Fuente | Inicial | Corregida revisada |
|---|---|---|
| InventoryStore.cs | 0833da1ea710cc8f94240c46253802f1999179d55b19d9415b638fc0abd0bd69 | 0c492463912c16cf78c88ba50d9740c213a3225e8f8c60b9e3a694bbcaea31b5 |
| InventoryForwardCompensationEvidence.cs | 0d44fc41b809ac30bb174fdafc8d836615872d3c7793ef2e8374341deb9aee59 | e0f940b2e22f6d0a98ee43d377fb864e1ae11e033791cc3ea9fb80e9f9c66e32 |
| OperationCancellation.cs | 8c114488fa5a30eaea8800dc3245fa6ce46980a2e248bfb2c1839b6aab2660bb | 3d63af8534a1e1b4ef265733f705a7e1584d5d5a47a1b8f3b2954676f43a8afa |

Las dos fuentes de pruebas propias permanecen intactas: InverseControllerReviewTests.cs55ba594ce26250b10ffc67cca9c5ac29a55a37ae5e1f2c62cb163008b8fcf9ea; LegacyCancellationReviewTests.cs5ca07776c65a809a44294b0adb17d3d9476bc989f374a11591d46c8f0f790654. InventoryInverseAuthority no presenta diff frente a la copia inicial. La copia InventoryStore.cs del source-reference de la ejecución verde coincide con el hash actual revisado.

**Ejecución del coordinador, leída por el revisor:**

- RED: `../inverse_review-red-75ef0c0c404d475cbbd12064f355bdc8/`, resumen `../inverse_review-red-latest.json`:11ejecutadas,5PASS/6FAIL,0errores/0omitidas. Los seis fallos fueron precisamente3status,2metadataU/R y1cancelv1. PG17.11/runtime restringido, componentes explícitos sobre48.
- GREEN: `../review49-green-fixes-3cccb33d2f0344b99237692af0d72a75/`, resumen `../review49-green-fixes-latest.json`:11ejecutadas/11PASS,0fallos/errores/omitidas. PG17.11/runtime restringido y SELECT/INSERT de evidencia, bootstrap49 registrado. Las15huellas SQL de componentes declaradas coinciden entre los resúmenes rojo y verde. Esto no sustituye la revisión del migrador/grants/Restore49.
- El revisor parseó el tests.trx verde con namespace XML y confirmó11resultados,11passed y ninguna fila noPassed. Los resúmenes registran clúster propio detenido y D/VM sin acceso. No se leyó fixture privado con credenciales ni binlog; sólo resúmenes, fuente y hash.

Binarios declarados en GREEN: servidor495aef6833dd4679319ac9541824d1dfc73c14bf6bd1e47464ffaff0519b7e69; tests a5cafaab34ed21519cd1b0a61828c5f7d5bbba7adf3a266fd3277775506aa06e. Se atribuyen al runner del coordinador; no constituyen build o ejecución del revisor.

## Control de compatibilidad separado, aún pendiente

En el nuevo diff de cancelación el selector de causal se ejecuta antes de devolver un request ya confirmado. Un U v1 histórico importado tiene metadata v1-legacy-undo propia, pero su O queda marcado por el suplemento. Ese orden puede rechazar su recuperación/cancelación del mismo request con consent_required, aunque deba devolver committed. Se señaló al coordinador y éste autorizó preparar únicamente ese control adicional, por separado de los once y de esta adenda.

`LegacyCommittedCancellationRegressionTests.cs` reutiliza la semilla **explícitamente sintética** O/U del fixture legacy existente. Sustituye su hash placeholder de U por RequestDigest v1 exacto antes del import; después importa mediante Resolve real y pide Cancel del mismo request. Espera committed U, revisión3 y0tombstones sin consentimiento nuevo. No afirma un original público real, no reescribe historia real ni metadata ya publicada. No fue compilado o ejecutado por el revisor; reproducción pendiente del coordinador. No se declara fallo dinámico ni corrección de ese posible efecto secundario todavía.

Esta cuestión de compatibilidad sigue abierta independientemente del cierre de los tres P2 anteriores. Por eso el dictamen no aprueba todo el controlador ni toda la cancelación v1.

## Actividad y límites

El revisor ejecutó lecturas, git diff --no-index contra copias iniciales, hashes y parseo de XML/JSON de resultados ajenos; escribió sólo evidencia y el control adicional en esta carpeta privada. Consultó además la semilla/Resolve de CompensationLegacyInverseIntegrationTests para delimitar esa regresión. No modificó ni aprobó su propia implementación del producto.

Se conservan los límites del dictamen inicial: no BridgeCLI49/Windows, migración/grants/backup/Restore integral, API global, GUI/manual/QA, ledger o adopción. Los once casos no acreditan toda concurrencia o las33familias/8variantes. Paso55 sigue en progreso; sin cambio de métricas por esta revisión.
