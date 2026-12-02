# P01 · investigación y decisión reutilizada

01.12.2026. Encargo documental del coordinador para pasos101–107. Esta nota contrasta la investigación fijada antes de implementar en [PLAN-P01-PASOS-101-107.md](../../../docs/PLAN-P01-PASOS-101-107.md) con código y recibos actuales. No presenta esta lectura posterior como una investigación previa nueva ni como ejecución de producto.

## Problema y decisión

El restore RC9 de laboratorio conserva/mapea inventario, pero requiere herramientas de operador; la administración nativa dispone de backup/restore global sobre destino vacío. Ninguno equivale a upload autenticado de usuario con original durable, destinos explícitos, preview inmutable y commit aditivo. Se reutilizan validador cerrado de inventario, inserciones Npgsql parametrizadas, autorización vigente, locks/revisión/idempotencia/auditoría, componentes RC9 y patrón de diario/consulta/cancelación. Se adaptan las comprobaciones RC9 de campos/grupos/extremos a C# y al espacio UUID propio del plan. No se acepta SQL generado por `rc9_restore.py` como entrada de producto.

La decisión de producto fijada es crear clientes nuevos. ProyectoRC9 y exportación de cliente0.8 no tienen discriminador de alcance: se informa esa ambigüedad y se exige asignación por índice de rack a claves de destino confirmadas. Nombres iguales no autorizan fusión. Nativos conservan cada cliente separado y la jerarquía tipada. No se implementa ni anuncia merge/reemplazo.

## Fuentes, compatibilidad y dependencias

La investigación previa del plan ya consultó estas fuentes primarias; se reutilizan sin nueva descarga, navegación, instalación o cambio de versión en el encargo documental:

| Fuente | Versión/contexto | Decisión aplicada |
|---|---|---|
| [Transacciones PostgreSQL](https://www.postgresql.org/docs/17/tutorial-transactions.html) | PostgreSQL17; recibos actuales17.11 | Una transacción para inventario/auditoría/recibo; original/plan confirmados en pasos separados. |
| [DOM JSON .NET](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/use-dom) | `System.Text.Json`, aplicación.NET10/SDK10.0.401 | Análisis de JSON y proyecciones tipadas; bytes originales fuera de la reconstrucción JSON. |
| [Antiforgery ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0) | ASP.NET Core10 y patrón CSRF existente | Conservar sesión/Origin/CSRF/actor del servidor; no inferir autorización por la GUI. |
| [Restauración QA RC9](../../../docs/RESTAURACION-QA-RC9.md) y `tools/windows/rc9_restore.py` | Restauraciones históricas04.10/20.10, alcance laboratorio | Reutilizar conocimiento y validaciones; los recuentos históricos de68racks/5408puertos no son ejecuciones nuevas de P01. |
| `InventoryDataAdministration*.cs`, `admin-inventory-data.ts` | Fuentes vigentes del worktree aislado, esquema51 | Reutilizar límites, validación e inserción; mantener restore vacío separado de importación aditiva. |

Se conserva Npgsql directo y SQL001–051; no se incorpora EF Core, una biblioteca de migración, un parser externo ni versiones nuevas. No hay código de terceros nuevo copiado que licenciar en esta tanda; licencias/dependencias existentes siguen bajo sus manifiestos anteriores. El recibo BUILD declara `dependenciesChanged:false` y `sql001to051Unchanged:true`; esto no sustituye una auditoría general de licencias o mantenimiento. Node24.21.0/React y recursos existentes soportan el adaptador y los textos EN/DE/ES. La selección de fuentes oficiales no implica haber probado el producto por leerlas.

## Material y símbolos consultados

Raíz de código R: `C:/RackClick_SVR/.local/github-installable-20261112/worktree`. Los archivos siguientes se leyeron; no se alteraron por el agente documental:

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, cabeceras pertinentes de `CONTINUIDAD-CODEX`, `INICIO-IMPLEMENTACION-S1`, contrato/aceptación/mapaRC9, README servidor; `docs/EQUIPO-Y-SKILLS.md`, `docs/INVESTIGAR-ANTES-DE-IMPLEMENTAR.md`, planP01 y entradaP-01 del ledger; cabecera actual de `PROGRESO-GLOBAL`.
- `InventoryImportSource.cs`: `ImportObject`, `ImportFormat`, `InspectImportSource`, `PrepareImportSource`, `ImportMapping`, `PrepareImportDocument`, `ImportBuild.Identity/AddIdentity`, `ImportNativeRows`, `ImportRc9Rows`, `ImportOccupancyFindings`, conservación de propiedades y tipos admitidos.
- `InventoryImport.cs`: `ImportHash`, `ImportBytesHash`, `ImportSafeDiagnostic`, `ImportAuthority`, `ImportDigest`, `ReadImport`, `ImportReceipt`, `SaveImport`, `StageInventoryImport`, `PreviewInventoryImport`, `ImportCommitIntent`, `CommitInventoryImport`, `InventoryImportOperation`, `CancelInventoryImport`, `ReadInventoryImportOriginal`.
- `InventoryImportEndpoints.cs`: `IsLargeImportRequest`, `MapInventoryImports`, validación de revisión/UUID/actor; `OpenApiInventoryImport.cs`: `AddInventoryImports`, esquemas cerrados, capacidades y tipos de cancelación.
- `PostgresStore.cs`: `Can`, `LockOperation`, `RejectReportOperation`, `RequireCurrentSession`; `InventoryDataAdministration.cs`: `DataAuthority`, `DataHouseRevision`; `InventoryDataAdministrationArchive.cs`: constantes de bytes/filas/revisión. Se comprobaron los límites por búsqueda dirigida; no se reaudita aquí todo el parser existente.
- `AdminInventoryImport.jsx`: `run`, `accept`, `check`, `cancel`, `reset`, `download`, `edit`, guardas de ámbito y representación del plan; `admin-inventory-import.ts`: `inventoryImportAllowed`, sugerencia/validación/preparación del mapeo, `confirmedInventoryImport`, intenciones, diario, consulta/cancelación/descarga. `admin-inventory-import-words.ts`: controles EN/DE/ES; `admin-inventory-data.ts`: `readInventoryDataFile`.
- `InventoryImportFlowTests.cs`: nombres/patrones de los focos de stage/plan/diezclientes/guardas/cancelación; los resultados ejecutados se atribuyen al recibo, no a la lectura de pruebas.
- `BUILD.json`, `CANDIDATE.json`, `QUALITY-FOCAL.json`, `NODE.json`, `REGRESION.json`, `FUENTES.json`, `review/DICTAMEN.md`, `gui/result.json`, `gui/browser-sanitized.json`, `gui/attempts-sanitized.json`, `gui/REVISION-GUI.md` y las cuatro capturas PNG reales de esta carpeta.

## Decisiones técnicas comprobadas y límites

El SHA del original cubre BOM/espacios/bytes exactos. El hash de cancelación de preview cubre el fragmento JSON `mapping` exacto en UTF-8, sin canonicalizar orden; el hash del documento de plan usa por separado la función canónica interna. La proyección diagnóstica puede reemplazar NUL para persistir su recibo JSONB sin tocar el original. El espacio de identidades incluye plan/tipo/origen y no usa sólo nombres; los100000elementos del mapeo incluyen alias nativos/nodos internos.

Los kinds privados de importación se añadieron a la guarda genérica de operaciones. El recibo específico no expone envelopes/base64; auditoría sólo guarda metadatos. Descarga y consulta revalidan las cinco capacidades globales del actor/House. Las tres fases admiten consulta y fence de cancelación de su intención original, sin undo ni reenvío automático del navegador.

Las cuatro acciones `inventory.import.stage/preview/commit/cancel` no incorporan nuevas formas al perfil público A03: su contexto sigue `notRecorded`. Se distinguen sus metadatos internos del contexto de auditoría publicado, sin alterar el censo histórico A03.

La revisión GUI independiente cubre proyecto0.8 sintético y detecta P3 de scroll horizontal con nombre largo escapado. No prueba archivos reales, instalación, proveedor MFA, todos los formatos por GUI, WCAG universal, reboot o QA de Wascar. El [dictamen independiente final](review/DICTAMEN.md) resulta favorable al alcance técnicoP01, sin bloqueantes abiertos; atribuye sus ejecuciones/lecturas y no certifica este manual redactado después. El crédito del ledger corresponde al coordinador. A04 conserva su contrato mínimo30d sin purga automática; paso90 y aceptación final A04/manual siguen pendientes.

El recibo `FUENTES.json` distingue las16fuentes propias seleccionadas del árbol concurrente: `PostgresStore.cs` conserva una diferencia previa de guarda `inventoryData` en raíz, junto con los cuatro kinds P01 añadidos. La candidata/build y estos contratos corresponden al worktree aislado. No se infiere que el árbol completo de raíz se haya compilado o iguale su baseline.
