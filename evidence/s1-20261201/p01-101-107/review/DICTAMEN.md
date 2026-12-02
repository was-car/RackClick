# Dictamen independiente P-01 · pasos 101–107

01.12.2026. Revisor: agente `/root/p01_contract_review`, distinto de los implementadores. No modifiqué producto, pruebas, configuración, DB o VM. El único archivo escrito por esta revisión es este dictamen.

**Dictamen favorable para el alcance técnico P01 de la candidata congelada `candidate51-p01-02`.** No quedan hallazgos bloqueantes abiertos en el ámbito revisado. La revisión no adopta la instalación ni sustituye la aceptación de Wascar; tampoco acredita P02, P03 completos, merge o reemplazo de clientes existentes.

La referencia revisada es `C:/RackClick_SVR/.local/p01-101107-20261201/build-02/product-source` (F), con 500 archivos fijados por `product-source-pins02.json`. Verifiqué sus 500 SHA256, sin diferencias, y los 79 miembros/tamaños de la candidata. El manifiesto comprobado tiene SHA256 `2b9c00ebd4068e9e3ee0a52d78666f95ea4839966c6798f01fa884041eeea5cf`; servidor `e2ac336b9a02b4b2b01d7b58c586ef6b4b6ed8f8e0bb14906d006f9faed528c2`; frontend `b02b312b47b936131dbe451ef7880117b4031676c9d88779426d55f0efb9253d`.

Comparé los pins con el baseline R: cuatro fuentes existentes cambiadas y siete fuentes nuevas P01, sin otros cambios dentro de esos 500 archivos. Consulté `FUENTES.json` y `DIFF-EXISTENTES.diff`. El espejo ROOT de `PostgresStore.cs` conserva una diferencia previa frente al worktree; este dictamen sobre la candidata corresponde a F, no certifica que todo ROOT sea una copia exacta de ella.

**Archivos y símbolos consultados.** Leí AGENTS, briefing maestro, contrato servidor §4–§7, aceptación S07/S31–33, ledger P01/P02 y plan P01; contrasté `tools/windows/rc9_restore.py` (`analyze`, `path_entity`, `restore`) y RC9 offline (`irImportedProject`, `irClientProject`, `irImport`, `exportRack`). La decisión evita reutilizar el SQL generado para laboratorio y su agrupación por nombres.

En F revisé `InventoryImport.cs` (`ImportAuthority`, `ImportSafeDiagnostic`, `ImportDigest`, `ReadImport`, `ImportReceipt`, stage/preview/commit/status/cancel/original), `InventoryImportSource.cs` (`ImportFormat`, `InspectImportSource`, `ImportBuild.Identity`/`AddIdentity`, `ImportMapping`, conversión nativa/RC9), `InventoryImportEndpoints.cs`, `OpenApiInventoryImport.cs` y sus integraciones en Program/PostgresStore/OpenApiDocument. Contrasté los reutilizados `DataAuthority`, `ParseInventoryData`, `ValidateInventoryDataCustomer`, `ValidateDataCatalog`, `InsertInventoryData`, `LockOperation`, `RequireCurrentSession`, `RejectReportOperation`, `InventoryJson.Object` y las tablas operation/customer de SQL001.

En frontend revisé `AdminInventoryImport.jsx`, `admin-inventory-import.ts`, sus textos EN/DE/ES y la integración en `AdminInventoryData.jsx`: autoridad async, estado de archivo, asignaciones, intención durable, CAS, recuperación, cancelación, descarga y bloqueo con el flujo anterior. Leí las pruebas nuevas C#/Node y las pruebas Node del flujo anterior. El índice no tenía cobertura actual de las rutas nuevas; las conclusiones proceden de lectura directa, no de asumir completitud del grafo.

**Hallazgos del primer borrador y disposición final.**

| ID / gravedad inicial | Riesgo observado | Comprobación de cierre en F |
|---|---|---|
| R1 / Alta | U+0000 en metadatos de diagnóstico hacía fallar JSONB y revertía también el original. | `InventoryImport.cs:15` aplica reemplazo sólo a la proyección; `:77` la usa en staging. Base64/SHA originales permanecen exactos. El caso HTTP específico figura aprobado en QUALITY-FOCAL. |
| R2 / Alta | Stage/preview `notRecorded` no tenían salida del bloqueo durable. | Cancelación explícita de los tres pasos, digest de intención original y fence en operation. El SHA del fragmento mapping permite cancelar preview sin conservar nombres/mapping en IndexedDB. Node, HTTP y el escenario Edge de stage cubren la recuperación. `notRecorded` sigue sin borrar intención. |
| R3 / Alta | Dos UUID de clientes nativos podían acabar en un destino único. | `InventoryImportSource.cs:245` impone asignación nativa 1:1; la GUI impide reagruparla. Casos puro, HTTP y Node aprobados. RC9 mantiene agrupación manual por racks identificados. |
| R4 / Media | El servidor podía emitir más identidades que las aceptadas por el adaptador. | `ImportBuild.AddIdentity:197` limita a 100000 entradas antes de agregarlas, incluidos alias nativos/nodos topológicos. Es un límite explícito de compatibilidad; no se presenta como ampliación de capacidad. |
| R5 / Media | OpenAPI de cancelación anunciaba un recibo distinto de la respuesta real. | `OpenApiInventoryImport.cs:19` documenta los tres cuerpos y `:49` responde InventoryImportStatus. |

También contrasté la corrección adicional del coordinador: `ImportHash` normaliza a minúsculas, coherente con la validación de SHA del commit. No atribuyo como propia su reproducción previa del error.

**Conclusión por pasos.** 101 distingue proyecto RC9 0.8, rack explícito/legacy y nativos v1/v2; reconoce que proyecto y exportación RC9 de cliente comparten estructura. 102 usa claves de agrupación confirmadas, UUID nuevos por plan y original durable; no busca clientes existentes por nombre. 103 revalida sesión y las cinco capacidades globales, actor/House, revisión, digest y pertenencia; original/plan son privados y el recibo público es una proyección. Commit conserva inserción, revisión, auditoría y recibo en la misma transacción; su autorización final se revalida. 104 reutiliza validación/inserción parametrizada con identificadores SQL cerrados. 105 dispone de GUI, intención CAS sin archivo/tokens y recuperación/cancelación originales. 106 tiene evidencia focal y E2E del mismo artefacto. 107 dispone de esta revisión distinta y de recibos trazables; su contabilidad final corresponde al coordinador.

**Comprobaciones ejecutadas personalmente.**

- Lectura estática, búsquedas, comprobación de cobertura del índice y contraste de hashes/baseline/manifiesto descritos arriba. Repetí el control final de los 500 pins: sin diferencias.
- Desde F ejecuté `C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe --test development/frontend/tests/admin-inventory-import.test.mjs development/frontend/tests/admin-inventory-data.test.mjs`: 40/40 aprobadas, cero fallidas/omitidas; son 24 P01 y 16 existentes. La primera invocación mediante `node` del PATH no encontró el ejecutable y no ejecutó pruebas. Node emitió el aviso existente MODULE_TYPELESS_PACKAGE_JSON. Mi repetición no convierte estos 40 casos en 80 distintos.
- Leí `QUALITY-FOCAL.json`, `REGRESION.json`, `NODE.json`, `BUILD.json`, `gui/result.json`, `gui/browser-sanitized.json` y `gui/attempts-sanitized.json`. Inspeccioné las capturas `p01-plan-de.png` y `p01-ten-clients-es.png`: plan aún no importado con UUID, posterior listado de diez clientes y texto SVG mostrado literalmente.

**Ejecuciones ajenas revisadas, no ejecutadas por mí.** QUALITY-FOCAL registra 30/30 casos P01: 16 puros y 14 HTTP con PG17, mismo servidor/manifiesto y runtime restringido donde lo declara el fixture. Incluye diez clientes, homónimos, originales/BOM/NUL, formatos, ámbitos, revocación tras espera, fences, replay y rollback por fallo intermedio/auditoría.

REGRESION conserva el intento combinado 18 PASS + 11 FAIL por fixture ausente, y la repetición con 11 FAIL por falta de EXECUTE sobre la función de consentimiento. La preparación privada se corrigió sin cambiar producto, DLL de pruebas o aserciones; el último intento de esos once registra 11/11 PASS. Son 29 casos distintos finalmente aprobados, no una primera ejecución íntegramente verde. No se descubrió la familia por el nombre histórico InventoryJsonExportTests; no se acredita esa suite aparte.

GUI registra intento final06 PASS con Edge158/Windows11/PG17.11, diez jerarquías/racks renderizados, nueve colecciones comparadas, 140 identidades, EN/DE/ES, original BOM exacto, respuesta de commit perdida recuperada por GET sin segundo POST, stage cancelado/fence409 y cuenta sin transferencia403. Los cinco intentos anteriores se conservan como FAIL con disposición del arnés; no se reclasifican. Sus hashes coinciden con la candidata revisada.

**Límites.** No ejecuté C#, PostgreSQL, Edge, compilación, instalación, servicio, TLS, reinicio Windows, VM o acceso a D. La evidencia revisada usa datos sintéticos y proveedor MFA DI donde se indica; no prueba recuperación de un backup real de Wascar ni toda la paridad RC9. Se soporta creación de clientes nuevos, con límites de 32MiB, 500 clientes, 100000 filas y 100000 identidades del plan. Diagnósticos bloqueantes conservan el original y no autorizan inventario parcial; el visor/resolución completos de P02 y merge/reemplazo no quedan acreditados por este dictamen. No certifico manuales/resultados redactados después de esta revisión ni recalculo porcentajes, pesos o aceptación. Instalación y aceptación final de Wascar permanecen separadas.

**Adenda documental · 01.12.2026.** Leí posteriormente las tres versiones finales siguientes, frente a la misma fuente congelada y los recibos ya revisados. Esta adenda amplía la comprobación documental exclusivamente a esos archivos; sustituye para ellos la reserva anterior sobre documentos posteriores.

| Archivo | SHA256 leído |
|---|---|
| `docs/P01-IMPORTACION-NORMAL-101-107.md` | `cb70bcaf610b878ce2f93afdd0ca2ef0781e7433737d00c8186a469723f7ed36` |
| `evidence/s1-20261201/p01-101-107/INVESTIGACION.md` | `229f6ce8f46b0694369030460d2268f1f3bc701fcac22993eecdb9c2186f5509` |
| `evidence/s1-20261201/p01-101-107/RESULTADOS.md` | `ad433093f6424e1a2d5542bcde314e01d1170a8e2e1e878e111a7b2009aff822` |

Su descripción es fiel al alcance técnico revisado: clasificación y ambigüedad RC9, original/plan con identidades explícitas, guardas API, adaptación sin SQL externo, recorrido GUI/recuperación, pruebas acotadas y revisión de cierre. La matriz 101–107 distingue evidencia y límites; documenta nativos 1:1, cancelaciones de las tres fases, los dos hashes diferentes del protocolo, presupuesto de identidades, intentos fallidos y atribución real de las ejecuciones. No transforma los 40 Node repetidos en 80 casos ni el resultado sintético en QA de Wascar. Mantengo el dictamen técnico favorable para los siete criterios, con aceptación objetivo, instalación y adopción pendientes. No detecté un hallazgo documental bloqueante ni ejecuté nuevas pruebas en esta adenda. No modifiqué los tres documentos, producto, ledger o porcentajes.
