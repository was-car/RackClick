# Revisión independiente · I-02.03 / paso54

18.11.2026. Revisor: agente de arquitectura `/root/i0203_contract_review`, distinto del autor del protocolo. **Favorable exclusivamente al protocolo concretado de I-02.03.** No acredita guardas nuevas ejecutándose, nuevas inversas disponibles, Rehacer, implementación universal, integración o aceptación de Wascar.

Ámbito revisado: `R=C:\RackClick_SVR\.local\github-installable-20261112\worktree`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, con cambios concurrentes preexistentes. `ROOT=C:\RackClick_SVR` tiene otra composición; no se afirma igualdad entre ambos árboles. Sólo escribí esta carpeta de revisión y mi directorio privado asignado. No edité los documentos aprobados ni producto, ledger o QA.

## Criterio y alcance de la conclusión

Se contrasta el literal de I-02.03 («Por cada inversa incluida: comparar after completo/estado actual, identidad, revisión, autorización y locks; no UPSERT ni desplazar cables actuales») con su separación de implementación en I-02.04. Contrato52:79 y contrato53:87 sitúan en54 la concreción de comparaciones/capacidades/locks/perfiles y en55 la implementación restante. Esta conclusión acepta ese protocolo exhaustivo y su contraste con fuentes; no interpreta una matriz como ejecución de las inversas pendientes. Los hitos implementación/pruebas/revisión del resultado completo/integración/aceptación permanecen pending.

Las33 órdenes coinciden exactamente con `InventoryStore.Apply`, sin duplicados u omisiones; las8 variantes y sus identidades coinciden con el catálogo52. Las12 guardas son comunes a cada orden y los12 perfiles están usados. La clasificación independiente de efectos reproduce los permisos: Undo de creación de entidad exige read+delete y Redo read+edit; Undo de borrado exige read+edit y Redo read+delete. Grupos y cables conservan read+edit. `operations.compensate` es control causal tipado; no una autorización genérica ni una inversa recursiva de cualquier recibo.

El protocolo exige igualdad de filas completas y conjuntos, campos no editados, pertenencias, anclas externas, identidad tipada y ausencia global en su tabla para las restauraciones; no basta comprobar los IDs conocidos. Los padres, ocupaciones, perfiles y enlaces se revalidan; las anclas externas no se sobrescriben. La escritura exacta no admite UPSERT, cambio de UUID, desplazamiento de ocupantes, desconexiones ajenas, normalización de valores históricos ni cascades no enumerados. Las cotas y el adaptador v1 no excluyen silenciosamente V02/V05–V08.

## Hallazgo y resolución

**R01 · Gravedad media, resuelto antes de este dictamen.** La versión inicial del §4 paso3 exigía capacidad del efecto y resolvía replay antes de situar la lectura causal en el paso4. Para los controles causales esa capacidad depende del perfil resuelto; además, un replay confirmado no debe exigir volver a cargar evidencia histórica o consentimiento vigente. Lo comuniqué al autor, que corrigió exclusivamente su protocolo/matriz y renovó los pins. El revisor no efectuó esa corrección.

La versión final (§4:50–51; §5:69) distingue sesión/read → metadatos mínimos propios y del mismo ámbito → perfil/dirección del servidor → capacidad del efecto → replay confirmado; sólo la primera ejecución carga evidencia completa/consentimiento/estado físico. Los metadatos autorizantes nuevos se vinculan al recibo en el mismo commit y se retienen mientras éste sea repetible. Ni sufijo ni capacidad del navegador autorizan. V1 conserva su contrato y un replay v2 incoherente falla cerrado sin fallback. Comprobé texto, orden de matriz y hashes finales:

- `docs/CONTRATO-GUARDAS-INVERSAS-I02.md`: `761f82b797967dbc0a26741827014135532f98f70be9c7261673d2a90780d37e`.
- `docs/MATRIZ-GUARDAS-INVERSAS-I02.json`: `5f87eaff669cd91a5b9259649e83af24870095cadc0a26643ffd2a47cbe379a6`.

Sin otros bloqueos técnicos al alcance de protocolo revisado. Las obligaciones de implementación siguientes no se consideran resueltas por este dictamen.

## Arquitectura, locks y límites pendientes

La nueva vía propone lease/compuerta de mantenimiento → advisory de petición → casa SHARE → cliente UPDATE → identidad → resolución/autorización/replay → evidencia/consentimiento → tablas físicas en orden y UUID ordenados. `InventoryStore.Execute` actual toma petición→cliente→identidad y **no** casa SHARE. AdminGrantWrites, AdminGroupMembers y AdminCustomerGroupMembers toman casa UPDATE antes de RequireSecurity; `InventoryDataAdministration` también sitúa casa antes de autoridad y clientes. El nuevo SHARE puede ordenar revocaciones respecto a las inversas que lo adopten. No prueba ausencia universal de deadlocks ni compatibilidad ya instalada con todas las rutas. El §4 exige adaptar el punto de entrada antes de bloquear cliente y contrastar admin/import/template/security/mantenimiento en55–56. No bloquea una fila inexistente: para IDs nuevos se apoya en ausencia comprobada, INSERT y constraints con rollback. Lease/epoch/Restore y retención requieren implementación y pruebas propias.

Comparé las guardas actuales en fuente: V01 usa igualdad SQL de la fila completa de puerto; V03/V04 comparan la captura after completa, preservan supervivientes y bloquean filas/endpoints antes de escribir. V04 comprueba ausencia de IDs sin filtrar cliente y usa INSERT literal; `ConfirmReserved(pair,new JsonObject())` sigue rechazando reservas. La captura v1 carece de las nuevas anclas remotas. La evidencia49 leída acredita sus20API/54Node/Edge4bloques en la ejecución original; no son ejecuciones mías ni de54. No traslado esa ejecución a todas las variantes o a Rehacer.

Almacenamiento v2, partes bytea≤65536, UTF8 incremental, manifiesto/digests/perfiles cerrados, privilegios append-only del runtime, suplemento actual de v1 y ramas sin downgrade están concretados como obligaciones futuras. No se ejecutó DDL, streaming, corrupción de partes, consumo concurrente o cuotas reales. Mis representaciones compactas propias (texto de100 caracteres escapados por nombre/prefijo y campos de impacto adicionales) midieron **162150/160805 bytes** para32×96 y **359589 bytes** para ACK9216; caben bajo262144/524288. Son cálculos de JSON UTF8, no aceptación Kestrel, endpoints creados o cobertura de toda serialización arbitraria. Program mantiene el límite ordinario16384 y sus excepciones actuales.

## Archivos y símbolos consultados

| Archivo en R, salvo indicación | Símbolos o contenido leído |
|---|---|
| `development/server/src/RackClick.Server/InventoryStore.cs` | `Apply`:177, `Execute`:92, `Revision`:39, `ReadAuthorizedSnapshot`:49, `RequestDigest`:155, `Operation`:159; despacho/replay/commit y orden actual. |
| `development/server/src/RackClick.Server/PostgresStore.cs` | `Can`:24, `LockOperation`:43, `RequireCurrentSession`:59; locks SHARE de usuario/sesión y doble reloj. |
| `development/server/src/RackClick.Server/InventoryCompensation.cs` | `RequireCompensationAuthorization`:12, `CompensatePorts`:19; selección causal propia, igualdad fila:129 y escritura exacta:141. |
| `development/server/src/RackClick.Server/InventoryGroupEditEvidence.cs` | `CaptureGroupEditEvidence`:15; filas completas ordenadas y límite v1. |
| `development/server/src/RackClick.Server/InventoryGroupGrowthCompensation.cs` | `CompensateGroupGrowth`:11; locks:83, igualdad:99, escrituras:102 y comprobación final:113. |
| `development/server/src/RackClick.Server/InventoryGroupReductionCompensation.cs` | `CompensateGroupReduction`:12; locks:136, igualdad:158, ausencia global:160, INSERT:175 y reserva:190. |
| `development/server/src/RackClick.Server/InventoryConnections.cs` | `Pair`:38, `ConfirmReserved`:56, `ConnectionRow`:62; ocupación, identidad y reservas exactas. |
| `development/server/src/RackClick.Server/InventoryImpact.cs` | `EditPortGroups`:137; límites32×96, retained/removed IDs, campos100 y capture before/after. |
| `development/server/src/RackClick.Server/InventoryJson.cs` | `Canonical`:38, `Array`:85, `Ids`:91; orden de objetos y límite256 actual. |
| `development/server/src/RackClick.Server/InventoryDevices.cs` | `Device`:32 (reorder/move), `Capacity`:24, `NextOrder`:18; contenedores, orden y capacidad. |
| `development/server/src/RackClick.Server/InventoryHardwareMounting.cs` | `UpdateHardware`:63, `RequireLegacyMutableDevice`:78; protección del hardware fijo. |
| `development/server/src/RackClick.Server/AdminGrantWrites.cs`, `AdminGroupMembers.cs`, `AdminCustomerGroupMembers.cs` | Bloques de escritura LockOperation→systemhaus UPDATE→RequireSecurity, líneas53/33/49 respectivamente. |
| `development/server/src/RackClick.Server/InventoryDataAdministration.cs` | `DataAuthority`:11, `DataHouseRevision`:20, `DataCustomers`:25, `InventoryDataOperation`:96, `ExecuteInventoryData`:109. |
| `development/server/src/RackClick.Server/MfaMaintenanceAdmission.cs` | `SharedSql`, `ExclusiveSql`, `SharedAsync`, `ExclusiveAsync`; distinción lease/fence y locks. No se usaron contra un host. |
| `development/server/src/RackClick.Server/Program.cs` | Límite Kestrel:98, selección por ruta y ContentLength:256; rutas commands/preview:695. |
| `development/server/database/002-inventory.sql` | Tablas/PK globales por tipo, FKs, unicidad diferida y extremos ordinales. |

Documentos: los4 artefactos54, catálogo33/8, contratos52/53, perfil53; expediente54 completo y `VERIFICACION-CIERRE.json` de49. En ROOT: AGENTS, BRIEFING, EQUIPO, perfil `.codex/agents/architect.toml` y referencias del contrato servidor§6. La ruta de ese perfil no existía en R; se leyó desde ROOT, sin equiparar árboles. Los22 pins de FUENTES se midieron todos; un hash comprobado no se presenta como lectura exhaustiva del archivo. `FUENTES-CONSULTADAS.json` conserva los32 pins de alcance/fuentes.

El índice `rackclick-desarrollo` se consultó como señal auxiliar para9 rutas, sin más páginas;8 metadata_match y1 freshness=missing (InventoryDataAdministration). No se asume igualdad con R, frescura total o completitud: las citas anteriores se basan en lectura directa de R y SHA256. No se hizo nueva consulta web; se reutilizó la investigación primaria registrada por52–54, sin afirmar revalidación externa propia.

## Controles realmente ejecutados

Comando: `C:/Python312/python.exe -B evidence/s1-20261118/i02-03-guardas/review/controles_independientes.py`, en R. Salida final **exit0,6PASS/0FAIL**, cero pruebas de producto:

1. C1:10 pins del alcance y22 fuentes, más enlaces catálogo/perfil de matriz.
2. C2: comparación independiente switch/catálogo/matriz33;8variantes/12perfiles/12guardas completos.
3. C3: clasificación de efectos por semántica de cada comando, capacidades por dirección y tablas existentes.
4. C4: contraste de fuente actual y orden de metadatos/capacidad/replay corregido.
5. C5: cotas derivadas, cálculo JSON propio y obligaciones de almacenamiento/transporte; no HTTP.
6. C6: fronteras de protocolo,20escenarios runtime pendientes, ledger aún pending03–06 durante revisión y cálculo racional del crédito condicionado.

`PRIMER-PASE-CONTROLES.json` conserva4PASS/2FAIL de mi auxiliar: una búsqueda de RequireSecurity fuera del bloque de escritura y el literal inglés length frente a longitud. Corregí el auxiliar propio y repetí los controles; esos fallos no eran defectos de RackClick ni pruebas rojas de producto. La pasada final incluye la comprobación adicional de R01 corregido. Los controles estáticos no sustituyen la lectura técnica ni las pruebas55–56.

No ejecuté PostgreSQL, HTTP de aplicación, Node, Edge, concurrencia, revocación en vuelo, tiempos/TTL, restauración, streaming/memoria, DDL/privilegios, builds, servicios, instalaciones, commits o push. No accedí D, VM, cuentas o credenciales. Los210archivos/644fuentesROOT/656R/2021payloads preservados constan en la evidencia del autor: no los reconté ni los convierto en comprobaciones propias. Nada habilita QA ni altera observaciones personales.

## Crédito recomendado y continuación

**Sólo I-02.03 done,+5/12**, por el protocolo exhaustivo revisado: `953/28→1447/42=34,45/100` del índice de cierre restante,77done/203pending y12resultados técnicos completos, si el coordinador aplica la conciliación. No es porcentaje global de producto. No modifiqué ledger/criterios/pesos. Definición permanece done; los otros5hitos de I02 permanecen pending. Continuar55 con implementación,56 con pruebas/integración/GUI/manual y57 con revisión del resultado completo. La aceptación de Wascar sigue pendiente.
