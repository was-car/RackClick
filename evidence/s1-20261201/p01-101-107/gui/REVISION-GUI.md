# P01 · revisión independiente GUI / PostgreSQL

01.12.2026. Ejecución nueva `gui-final06`, inicio UTC `2026-12-01T15:20:25.143873+00:00`. **PASS**, código de salida 0. Windows 11 / Edge `158.0.4370.45` / PostgreSQL `17.11`. No se modificó producto, SQL, dependencias, candidata ni archivos ajenos. Sólo se añadieron los dos guiones de prueba asignados y esta evidencia.

Candidata completa externa `candidate51-p01-02`, esquema 51. SHA256 del manifiesto `2b9c00ebd4068e9e3ee0a52d78666f95ea4839966c6798f01fa884041eeea5cf`; DLL `e2ac336b9a02b4b2b01d7b58c586ef6b4b6ed8f8e0bb14906d006f9faed528c2`; app `b02b312b47b936131dbe451ef7880117b4031676c9d88779426d55f0efb9253d`. Conjunto completo verificado antes/después, sin build.

## Qué se ejecutó

- Laboratorio PostgreSQL nuevo, base y cuentas sintéticas propias. Identidad runtime diferente de owner, sin superusuario, CREATE, CREATEDB, CREATEROLE, replicación, bypass RLS ni tablas propias. MFA del laboratorio explícitamente desactivado; no es una prueba del proveedor nativo.
- Archivo RC9 0.8 generado por el guion: 10 racks, cada uno asignado a su propio cliente, dos equipos por rack, dos puertos por equipo y un cable por rack. Incluye BOM UTF8, nombres y campos con literales `<&>`, metadatos desconocidos y nombre de cliente con `<svg onload="globalThis.__p01Xss=1">`. Ningún backup real se leyó.
- Selección por `DOM.setFileInputFiles`; staging real, propuestas de 10 claves `group-1`…`group-10`, edición explícita de los 10 nombres/asignaciones y sus sitios/edificios/salas/racks, preview y confirmación por checkbox antes de commit.
- Intercepción CDP de staging en fase **Request**, antes del servidor. `notRecorded` mantuvo intención y bloqueo; checkbox de cancelación + POST real devolvieron `cancelled`, retiraron el diario y habilitaron administración. El reenvío tardío del cuerpo/cabeceras originales obtuvo HTTP409 `operation_cancelled`; inventario seguía vacío.
- Descarga real del original mediante botón de la GUI y autoridad vigente. Los 31 033 bytes, incluido BOM, son idénticos al archivo generado y al original guardado en `operation`; SHA256 `8fae4e4c99e97f670ab889d3e56e8fff00a7f6ea128b23f9e61ea4e497247e26`.
- Intercepción CDP del commit en fase **Response**, después de observar HTTP200 del servidor. Tras abortar esa respuesta, la GUI conservó pendiente y no mostró recibo. Recarga real esperó `Page.loadEventFired`; la misma cuenta recuperó el recibo por GET con el mismo UUID. `Network.requestWillBeSent` contó exactamente un POST de commit en total y ninguno nuevo por recarga.
- Los 10 clientes y cada jerarquía sitio → edificio → sala → rack se renderizaron; se abrió el rack físico de cada cliente. Otra sesión autenticada leyó los mismos 10 nombres. Una cuenta propia con `security.manage` y lectura de House, sin capacidad de transferencia, no mostró importación y obtuvo HTTP403 al consultar la operación.
- Títulos/textos de importación comprobados en EN/DE/ES. Literales SVG visibles como texto; marcador de ejecución igual a 0 y ningún `svg[onload]`/`img[onerror]` creado. Cuatro capturas reales finales inspeccionadas: archivo EN, asignaciones EN, plan DE, clientes ES.

## Comprobación durable

| Colección | Filas |
|---|---:|
| Clientes | 10 |
| Sitios | 10 |
| Edificios | 10 |
| Salas | 10 |
| Racks | 10 |
| Equipos | 20 |
| Grupos de puertos | 20 |
| Puertos | 40 |
| Conexiones | 10 |

Las **140 identidades** del mapeo del plan coinciden exactamente con las filas SQL, sin duplicados. Los **20 extremos** SQL conservan ordinal y pertenencia. Todos los campos nativos del archivo preparado se compararon con SQL y API; sólo se normalizan representaciones equivalentes de UTC y la omisión de `hardwareProfileKey:null` en racks de la proyección API. Se comprobaron además expectativas propias de metadatos, nombres destino, estados, tipos, PoE, 6,5 W, caras front/rear, colores, notas, patch, longitud y puertos de cada cable. La configuración de cuentas, grupos, membresías, permisos y tablas MFA coincide antes/después; el nombre de House tampoco cambia. Los logins y preferencias de idioma del propio ensayo tienen escrituras esperadas y no se presentan como invariantes de sesión/preferencias.

## Hallazgos y atribución

No se reprodujo un hallazgo P0/P1/P2 de producto en este alcance. Observación visual **P3**, no bloqueante: el nombre sintético largo con SVG literal produce desplazamiento horizontal dentro de la navegación izquierda; el texto permanece escapado. No se atribuye como regresión nueva de P01 porque no se ensayó la misma entrada contra la candidata anterior. No se modificó la GUI para ocultarlo.

Se preservan seis salidas privadas separadas, sin sobrescribir: `gui-final01`–`gui-final04` fallaron por sincronización o expectativas del nuevo harness; `gui-final05` tuvo GUI completa PASS y falló su comparador SQL; `gui-final06` pasó ambas partes. `attempts-sanitized.json` conserva inicio, resultado, cierre e identidad de cada ejecución. Los fallos no se borran ni se convierten en pases nuevos. Las correcciones pertenecen sólo a estos guiones de prueba.

## Archivos y símbolos consultados

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/PLAN-P01-PASOS-101-107.md`; cabeceras de continuidad, inicio S1, contrato, mapa RC9/R3, aceptación, README servidor, equipo y progreso global para autoridad/límites.
- `InventoryImportFlowTests.cs`: `Project`, `Mapping`, `Prepare`, `TenCustomerRc9PlanCommitsEveryHierarchyIdentityPortAndCableWithoutChangingSecurity`, cancelaciones de stage/preview; patrón sintético, sin reutilizar una salida anterior como ejecución.
- `InventoryImport.cs`: `StageInventoryImport`, `PreviewInventoryImport`, `CommitInventoryImport`, `InventoryImportOperation`, `CancelInventoryImport`, proyección segura/hash.
- `InventoryImportSource.cs`: `ImportObject`, `InspectImportSource`, `ImportMapping`, `ImportBuild.Identity`, `ImportRc9Rows`, `ImportNativeRows`; `InventoryImportEndpoints.MapInventoryImports`.
- `AdminInventoryImport.jsx`: selección, `run`, `accept`, `check`, `cancel`, `download`, `edit`; `admin-inventory-import.ts`: diario, preparación/validación/confirmación de intenciones, cancelación y descarga; textos EN/DE/ES. `AdminInventoryData`, `AdminUsers`, `ServerApp` e `InventoryPanel` para bloqueo, navegación y selectores reales.
- `test_a03_audit_gui.py`, `test_i03_faces_gui.configure`, `test_i03_group_role_matrix.MatrixLab`, `test_i07_topology_api.ApiLab/candidate_inputs`, `pg_support`, `windows_job.run_isolated`, `test_admin_audit_gui.fixture`, `test_admin_effective_permissions_gui.durable`, `test_inventory_movement_gui.project_by_id`, `browser-admin-inventory-data.mjs`, `browser-quince-support.mjs` y `browser-client-changes-support.mjs` para patrón de laboratorio/CDP.
- SQL001/002/016/017 para columnas, claves y extremos; no se modificaron.

Guiones nuevos en el worktree R: `development/server/tests/test_p01_import_gui.py` (`project`, `fixture`, `security`, `verify`, `main`) y `development/frontend/tests/browser-p01-inventory-import.mjs` (`panel`, `select`, `journal`, `locale`, `escaped`, escenario CDP). Sus hashes y los auxiliares reutilizados constan en `result.json`.

## Reproducir

Con R = `C:/RackClick_SVR/.local/github-installable-20261112/worktree`, desde R, usando otro directorio de salida **nuevo**:

```powershell
& C:/Python312/python.exe -B development/server/tests/test_p01_import_gui.py --workspace C:/RackClick_SVR --candidate C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/p01-101107-20261201/candidate51-p01-02 --output C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/p01-101107-20261201/gui-final07 --expected-manifest-sha256 2b9c00ebd4068e9e3ee0a52d78666f95ea4839966c6798f01fa884041eeea5cf
```

Node oficial `24.21.0` ya existente; sin npm install ni dependencia añadida. También se ejecutaron `node --check` y parseo AST Python. Los originales, credenciales, cabeceras y logs permanecen privados en R/.local. Esta carpeta contiene sólo resultados saneados, pines y capturas sintéticas.

No ejecutado en este encargo: builds, instalaciones, servicios existentes, VM, D, QA de Wascar, reinicio de Windows/servidor, formatos nativos/rack por GUI, archivo real aportado, matriz completa de revocación/concurrencia/fallos a mitad o aceptación final. Esos focos no se acreditan por este PASS. Laboratorio/servidores cerrados; el Job Object de `run_isolated` cerró únicamente Edge y descendientes propios. Candidata y fuentes fijadas permanecen intactas.

No se recalcula porcentaje global ni se cambia el ledger por esta revisión. La métrica vigente leída antes del cierre es 48,25/100 del cierre restante; cualquier conciliación de 101–107 corresponde al coordinador con sus demás evidencias y no equivale a aceptación de Wascar.
