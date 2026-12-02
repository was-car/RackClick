# P05 CSV integrado Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Work only in assigned files; no commits or publication.

**Goal:** Completar O-243/O-244 mediante informe CSV integrado del cliente y unión explícita de clientes autorizados, con recuperación y cancelación duraderas.

**Architecture:** Familia nueva única, perfil compartido y selección explícita de UUID/revisiones. Reutiliza snapshot SQL, permisos vigentes por cliente, locks, recibos/auditoría y diario opaco previo al envío; conserva CSV nativo existente. Los bytes se construyen completos o no se publica ningún artefacto.

**Tech Stack:** ASP.NET Core/.NET10, Npgsql directo/PostgreSQL17, BCL, React y TypeScript existentes; ninguna dependencia ni migración nueva.

**Spec:** `P05-ALCANCE-CSV-EXPORTACION.md`, `PLAN-P05-PASOS-126-131.md` y contrato A aprobado por el coordinador el01.12.2026.

## Global Constraints

- Sólo clientes explícitos con `inventory.read` y `reports.export` actuales en cada uno. Ninguna de las cinco capacidades globales de importación se exige aquí.
- ReadCommitted; admisión compartida de mantenimiento81726202; lock de operación, House SHARE, clientes SHARE en orden UUID y sesión/actor después. Comprobar capacidades sin locks de actor antes de las esperas, revalidar después y antes de commit/retorno.
- Máximo500clientes,10.000filas y4MiB; no truncar ni publicar resultados parciales. UUID/revisiones seguros, distintos y explícitos; el orden canónico afecta sólo la selección, nunca valores/nombres de celdas.
- No tocar SQL, dependencias, VM, código adoptado, ledger, wiring compartido o logs previos. Coordinador controla Program/OpenAPI/guard e integración en InventoryPanel.
- Nunca guardar CSV, nombres, CSRF, credenciales ni cuerpos arbitrarios en el diario del navegador. Persistir sólo contexto y referencias acotadas antes de POST.

## Diseño elegido y alternativas

A, aprobada: una familia `/api/v1/exports/rc9-connections-csv`, con scope `customer` o `customers` y builder común. Reduce rutas y mantiene intacto el informe nativo. B, descartada por decisión de diseño: POST por cliente más POST separado de unión, compartiendo builder; conservaría If-Match del cliente pero duplicaría validación/rutas y recuperación.

POST recibe exactamente `{formatVersion:1,scope,language,customers:[{customerId,revision}]}`. Scope customer exige un cliente; customers exige1–500 distintos. Language es en/de/es. Las revisiones de cada cliente son precondiciones explícitas del cuerpo/digest; no se usa una revisión de House ni una revisión global inventada.

La intención canónica incluye `{version:1,houseId,actorId,action:'reports.rc9Csv.export',intent:body}`, con keys ordenadas recursivamente y selección ordenada por UUID. `intentSha256` es SHA256 hexadecimal minúsculo. La referencia no es autoridad ni bearer.

GET `/operations/{requestId}?intentSha256=...` devuelve `{state,requestId,intentSha256,operation}`. Estados committed/notRecorded/cancelled. Para artefactos históricos, revalidar todos los UUID del manifiesto guardado, sin exigir que sus revisiones sigan actuales. Nunca devolver bytes por recuperación genérica con permiso insuficiente. Unknown no divulga clientes.

POST `/operations/{requestId}/cancel?intentSha256=...` recibe la misma intención, actor y clave original. Comparte lock/digest; si ya existe commit devuelve su recibo, y si no existe guarda un envelope cancelado propio e impide cualquier generación posterior de esa intención. Reutiliza el patrón P01 de fence en operation, sin tabla nueva ni uso de un permiso inventory.edit artificial.

Recibo: `{kind:'inventoryRc9CsvExport',requestId,operationId,intentSha256,scope,language,customers:[{customerId,revision}],report}`. Report contiene format,filename,contentType,encoding,csvValueEncoding,rowCount,byteLength,sha256,contentBase64. Format `rc9-integrated-connections-v1`; filename `rackclick-connections-{requestId}.csv`; text/csv;charset=utf-8; utf-8-bom; spreadsheet-safe-apostrophe-v1. Kinds privados adicionales: inventoryRc9CsvExport e inventoryRc9CsvExportCancelled.

Perfil: once columnas `Rack,From Device,From Port#,From Type,To Device,To Port#,To Type,Cable/Note,Cross-Rack,Patch Status,Created`; unión añade primera Client/Kunde/Cliente. BOM, todos los campos entre comillas, escape doble, CRLF incluido registro final; protección reversible existente. PT adoptado o tipo raw de nuevas familias; patch traducido. Nombres/notas literales. Created usa valor legacy conservado cuando existe o timestamp SQL normalizado; no inventar fecha de creación. Un cable aparece una vez. Dosen/finales muestran sala real, sin inventar rack ni circuito.

El artefacto es un informe: no backup ni entrada general de importación. Varios racks, cross, más de128pares y protección de celdas no se anuncian como importación directa. No quitar apóstrofos de CSV no marcado.

Construcción acotada: writer de4MiB y10.000filas compartido; procesar snapshots de clientes secuencialmente sin retener500snapshots. La función pura de prueba usa JsonArray con cada customerId/revision/name/snapshot y devuelve Bytes/RowCount; el servidor puede alimentar el mismo writer por cliente.

## Review Focus

- Un cliente de unión sin read/export, revocado durante una espera o al recuperar: fallo completo sin bytes ni recibo nuevo.
- Respuesta perdida, recarga, almacenamiento bloqueado o cambio de actor/CSRF: diario antes POST y recuperación sólo GET; nunca reenvío automático.
- Cancelación concurrente con generación: un único resultado duradero; cancelar nunca deshace commit.
- Fórmulas, apóstrofos literales, comas/comillas, Unicode y multilinea: bytes y codificación verificables; nombres no alterados.
- Cliente/rack/sala homónimos, conexiones incompletas, endpoints de sala y límites completos: sin joins por nombre ni omisión silenciosa.

## Task1 · servidor y pruebas

Files: nuevos InventoryRc9CsvExport.cs, InventoryRc9CsvExportEndpoints.cs, OpenApiInventoryRc9CsvExport.cs, InventoryRc9CsvExportTests.cs e InventoryRc9CsvExportFlowTests.cs.

- [ ] Guardar RED de función pura ausente y POST válidos cliente/unión contra candidata03 inmutable.
- [ ] Implementar parser cerrado, digest, writer compartido y perfil exacto.
- [ ] Implementar generación/recuperación/cancelación con autorización por manifiesto y atomicidad.
- [ ] Verificar golden bytes y negativos: ámbitos, revisión, replay, cancelación, revocación, rollback/límites.
- [ ] Congelar diff/hashes; coordinador integra wiring y ejecuta Windows/PG/HTTP.

## Task2 · frontend y pruebas

Files: nuevos InventoryRc9CsvExport.jsx, inventory-rc9-csv-export.ts, inventory-rc9-csv-export-words.ts y test Node propio. Propiedad delegada a csv_export_ui, sin archivos compartidos.

- [ ] RED por módulo ausente antes de producto.
- [ ] Adaptador cerrado y verificación de base64/SHA/perfil/celdas/contexto.
- [ ] Diario IDB propio con referencias acotadas antes POST, recuperación GET y cancelación explícita.
- [ ] Sección plegable EN/DE/ES, selección autorizada por UUID, sin rediseñar GUI.
- [ ] Node focal, parse JSX y revisión independiente; coordinador verifica GUI real.

## Investigación reutilizada

Lectura de RC9 integrado254–279, InventoryReports, SpreadsheetReports, Rc9ExcelReports, InventoryJsonExport, InventoryImport y diario P03. Se conservan BCL/React existentes; no incorporar bibliotecas ni versiones. RFC4180 y documentación PG17/ASP.NET10 ya consultadas en PLAN-P05-PASOS-126-131; esa investigación sigue vigente para este dialecto. Este plan no acredita resultados ni aumenta métricas.
