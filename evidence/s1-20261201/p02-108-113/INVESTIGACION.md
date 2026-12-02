# P02 · investigación y decisión documental · pasos 108–113

01.12.2026. Autor documental: agente `/root/p02_documentation`, por encargo del coordinador. Alcance propio: este archivo, `RESULTADOS.md` de esta carpeta y `docs/P02-PREVISUALIZACION-108-113.md`. Sin cambios de producto, SQL, dependencias, ledger, changelog, guía o resultados personales de QA. El estado Git concurrente se inspeccionó antes de crear estos archivos; se preserva el trabajo ajeno.

## Base y decisión reutilizada

Leídos `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, continuidad vigente, fundamento/inicio S1, contrato, mapa RC9/R3, aceptación, README servidor y equipo. El R0 de sólo lectura es histórico; el encargo actual es S1 autorizado, acotado a documentación. La lectura funcional se hizo en el worktree aislado existente; la escritura documental se hace en la raíz y el coordinador controla su reflejo posterior. No se afirma que toda la raíz concurrente haya sido compilada.

El [plan P02](../../../docs/PLAN-P02-PASOS-108-113.md) concreta el ledger P-02/S-32/S-33: preservar original/hash, mostrar todos los enlaces y dejar pendiente una fuente incompatible. El criterio110 admite dejar pendiente, de modo que no exige un editor que borre o reconecte cables dentro del staging. La corrección explícita del origen entra por otra etapa; el original anterior sigue conservado. La lectura por aparición se mantiene separada de la normalización y del commit de inventario.

Se reutilizan [manual y evidencia P01](../../../docs/P01-IMPORTACION-NORMAL-101-107.md): guardado exacto32MiB, clasificación RC9/nativa, mapeo completo, planes ligados a actor/House/revisión/huellas, idempotencia, fence de cancelación, autorización por cinco capacidades globales y commit atómico. No se acredita otra vez ese alcance por referenciarlo. Npgsql directo y SQL001–051 se mantienen. El nuevo GET inspecciona el original mediante el mismo lector autorizado, sin un repositorio o caché compartido entre actores.

## Fuentes primarias ya consultadas en el plan

La documentación reutiliza estas referencias primarias fijadas en el plan por los implementadores; el agente documental no abrió una nueva ronda de navegación ni las presenta como consultas web propias del día:

| Fuente | Decisión que respalda |
|---|---|
| [Microsoft: JsonElement.EnumerateObject, .NET10](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonelement.enumerateobject?view=net-10.0) | Recorrer propiedades por aparición, con ordinal propio, para conservar campos duplicados. |
| [Microsoft: JsonElement.GetRawText, .NET10](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonelement.getrawtext?view=net-10.0) | Mostrar el literal del elemento sin reconstruir objetos mediante un diccionario de IDs. No sustituye a la conservación de bytes. |
| [MDN: TextDecoder.fatal](https://developer.mozilla.org/en-US/docs/Web/API/TextDecoder/fatal) | Decodificar UTF-8 estrictamente y ofrecer hexadecimal cuando los bytes no sean UTF-8 válido. |

Se usan APIs incluidas en .NET10 y en el navegador; no se copia código de terceros ni se añade un paquete para este visor. Se conservan las dependencias/licencias del proyecto. Versiones fijadas leídas: SDK10.0.401 en `global.json`; Node24.21.0 y PostgreSQL17.11 en `development/toolchain.lock.json`; Npgsql10.0.3 en el proyecto servidor. Es una declaración de compatibilidad investigada, no una instalación nueva ni una afirmación de ejecución PostgreSQL por el documentalista.

## Archivos y símbolos contrastados

| Archivo del worktree aislado | Símbolos o contrato leído |
|---|---|
| `development/server/src/RackClick.Server/InventoryImportInspection.cs` | `ReadInventoryImportInspection`, `ValidateImportInspectionQuery`, `BuildImportInspection`, `ImportInspectionBuild`, `Reference`, `NativeKey`, `Collection`, `Properties`, `ImportInspectionRecord`, `ImportInspectionOccupation`; presupuesto100000/8192, todas las apariciones/propietarios/usos, sintaxis/UTF-8. |
| `development/server/src/RackClick.Server/InventoryImportSource.cs` | `InspectImportSource`, `ImportObject`, `ImportSourceUnit`, `ImportDistinctNativeSourceKeys`, `PrepareImportSource`, `ImportNativeRows`, `ImportRc9Racks`, `ImportMapping`; diagnóstico anterior al stage, claves de fuente únicas ante duplicados y relación con normalizaciónP01. |
| `development/server/src/RackClick.Server/InventoryImport.cs` | `StageInventoryImport`, `ImportReceipt`, `ReadInventoryImportOriginal`, `ImportAuthority`, `PreviewInventoryImport`, `CommitInventoryImport`, `InventoryImportOperation`; original exacto/recibo, actor/House, hash y autoridad vigente. |
| `development/server/src/RackClick.Server/InventoryImportEndpoints.cs` | `MapInventoryImports`, query cerrada de `inspection`, enteros/límites, original attachment, actor y cabeceras. |
| `development/server/src/RackClick.Server/OpenApiInventoryImport.cs` | `AddInventoryImports`, schemas `InventoryImportInspection*`, `readInventoryImportInspection`; tipos/required, respuestas404/409/422 y filtro. |
| `development/frontend/src/AdminInventoryImport.jsx` | `AdminInventoryImport`, `securityKey`, `current`, `stalePlan`, `run`, `accept`, montaje de `AdminInventoryImportInspection`; retirar confirmación ante revisión distinta y conservar intención incierta. |
| `development/frontend/src/AdminInventoryImportInspection.jsx` | `AdminInventoryImportInspection`, `Metadata`, `Record`, `Reference`, `resolveStage`, `load`, `showOriginal`, `originalOffset`, `fail`; páginas/filtros, escapeReact, descarte de contextos antiguos. |
| `development/frontend/src/admin-inventory-import-inspection.ts` | `confirmedInventoryImportInspection`, `readInventoryImportInspection`, `decodeInventoryImportOriginal`, `inventoryImportOriginalPage`; validacióncerrada y stage/hash/bytes, paginacióntexto/hex sin JSON.parse. |
| `development/frontend/src/admin-inventory-import-inspection-words.ts` | `inventoryImportInspectionWords.en/de/es`; avisos de pendiente, recorte, proyección incompleta, revisión e integridad y rótulos del manual. |

Lectura de apoyo: `development/frontend/src/admin-inventory-import-words.ts` para rótulosP01; `InventoryDataAdministrationArchive.DataCollections` para distinguir `customers` de sus ocho colecciones de inventario; `docs/PLAN-CIERRE-RACKCLICK.json` secciónP-02 y `docs/PLAN-PENDIENTES-NUMERADO.json`108–113; `docs/PROGRESO-GLOBAL.md` para no inventar un porcentaje. Se leyeron los recibosP01 y, enP02, `BUILD.json`, `CANDIDATE.json`, `QUALITY-FOCAL.json`, `REGRESION.json`, `NODE.json`, `SECUENCIA.json`, `FUENTES.json`, `gui/result.json`, `gui/RESULTADOS.md` y el dictamen final favorable para108–113. Los recibos de otros actores se atribuyen en `RESULTADOS.md`.

## Precisiones resueltas

- `reference` se usa para todos los propietarios en `records` y todos los enlaces en `connections`. `occupations` con una referencia no vacía devuelve422; no se interpreta silenciosamente como un filtro ignorado.
- Los tipos enviados son `valueKind` minúsculo; `ids` es una lista de campos con `field`/`ordinal` y literal, no un mapa único. Incluye `groupId` por su sufijo `Id`; una aserción que esperaba únicamente `id` se corrigió sin cambiar el producto. `endpoints` conserva todos los campos de extremo presentes. En puertos nativos la pertenencia es `groupId`.
- `rawLength` y páginas de texto miden posicionesUTF-16; `byteLength`, posiciones de error en línea y vista hexadecimal se refieren a bytes. El hash siempre usa los bytes originales completos, BOM incluido.
- `recordsComplete:false` limita la proyección estructurada, no la conservación del original. El original completo tiene visor y descarga propios; JSON válido no equivale a normalización válida.
- Se espera una nueva candidata02 porque01 permitió reproducir defectos. Ningún manifiesto de01 se hereda como sello de02. La revisión de fuentes no sustituye a los ensayos finalesPG/GUI ni a la aceptación deWascar.

Contraste posterior de la fuente02: `Reference` incorpora el dominio `decodedString`/`rawLiteral` en la huella diagnóstica. `ImportDistinctNativeSourceKeys` desambigua sólo la proyección de fuentes duplicadas y añade el bloqueo `import_original_id_duplicate`; `ImportReceipt` aplica la misma proyección a recibos históricos, manteniendo el envelope/base64/hash/request original. Se conserva el formato y mapeo de entradas válidasP01. La construcción02 está fijada en `BUILD.json`/`CANDIDATE.json`; focoQuality38, regresión59 y GUI final tienen recibosPASS ligados a02. El dictamen final es favorable al cierre técnico108–113; aceptación/adopción e instalación permanecen separadas.

## Límites de esta contribución

El agente documental no compiló ni ejecutó Node, Quality, HTTP, PostgreSQL o GUI; tampoco accedió a D, VM o laboratorio manualP01/Demo50, instaló o publicó. Los comandos propios son inspecciónGit, búsqueda/lectura local y validación documental de los tres archivos asignados. Vio las nueve capturas reales de `gui/` con `view_image`, inicialmente en el directorio privado del ensayo antes de su copia pública saneada. Verificó qué muestra cada encuadre: EN/DE/ES, filtros2/3 y plan obsoleto visibles; los PNG de texto/hex no muestran por sí solos todos los datos del original. Los pies y límites se documentan sin convertir el nombre del archivo en una afirmación visual. No generó imágenes que simulen la GUI.
