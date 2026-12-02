# P02 · visor íntegro de fuentes incompatibles · pasos108–113

01.12.2026. Ejecución del plan numerado solicitado por Wascar. Especificación: P-02/S32–S33 del ledger y contrato servidor. Reutilizar P01; preservar D, VM y laboratorio manualP01/Demo50 activo, incluidas sus cuentas/resultados. Sin commits/push/instalación o cambio de dependencias/SQL. Se trabaja en el worktree completo aislado existente y copias privadas de build; no se cambia la candidata que usa Wascar.

## Decisión y reutilización

El original exacto, límites32MiB, clasificación, bloqueo, mapeo, commit atómico, consulta/cancelación y cinco capacidades globales ya son P01. Sus pruebas/evidencia se referencian como históricas, no se vuelven a acreditar como nuevas. Falta ver todos los registros/enlaces y extremos aunque la normalización falle; se detectó además una lectura de filasnull que podría escapar antes de conservar el original y un plan visualmente confirmable cuando cambia revisión.

Se elige una **inspección de sólo lectura por aparición** más vista paginada del texto/bytes originales. Un editor que quite/reconecte cables en el staging no es necesario:110permite expresamente dejar pendiente. Los archivos incompatibles siguen pendientes; la corrección se hace explícitamente en el origen y se sube como un nuevo stage, conservando el anterior. No hay merge, elección arbitraria de cable o commit parcial. No se convierte la proyección diagnóstica en inventario.

## Contrato de lectura

Nuevo GET `/api/v1/imports/{stageId}/inspection?view=records|connections|occupations&offset=0&limit=25&reference=<sha256 opcional>`. Sólo query cerrada;offset entero>=0,limit1..50,referencevacío/64hex minúsculas. Usa la lectura original autorizada del actor/House/cinco capacidades; no modifica tablas, revisión o auditoría. `reference` sólo filtra records(con coincidencias de puerto) yconnections(con usos), nunca elige un propietario; conoccupations yreference no vacía se rechaza422envezdeignorarla. `occupations` muestra todos los grupos de referencia, incluidos usos1, propietarios0 y propietarios múltiples.

Respuesta: `kind:"inventoryImportInspection",inspectionVersion:1,stageId,originalSha256,byteLength,normalization:"notApplied",view,offset,limit,total,nextOffset,parse:{validJson,code,lineNumber,bytePositionInLine},recordsComplete,rawTextLimit:8192,counts:{records,connections,occupations},items`. El hash es el del original exacto. Los números/huellas se validan en cliente antes de mostrar. La sintaxis válida no afirma normalización válida.

Registro: `index` de aparición estable,`sourceKey`,`path` con ordinal de propiedad/array (también duplicadas),`collection`,`valueKind`minúsculas,`rawJson`,`rawLength`,`rawTruncated`,`ids:[{field,ordinal,rawJson,rawLength,rawTruncated}]` (literales JSON). Cada elemento, incluidos null/escalar, se conserva como aparición en las colecciones reconocidas. Nativecustomers/inventory9colecciones y RC9racks/devs/ports/conns/crossConns se recorren sin detenerse ante filas inválidas. Los campos duplicados se enumeran con JsonDocument; no se colapsan porID. Propiedades desconocidas completas quedan accesibles en el original.

Conexión: mismo registro más`endpoints:[{field,ordinal,referenceKey,rawReference,referenceTruncated,uses,owners}]`, todos los campos de extremos presentes incluidos repetidos; RC9fp/tp, nativofromPortId/toPortId. Referencias y propietarios agrupan por ámbito de fuente+identidad opaca (GUID canónico sólo nativo), conservando todas las apariciones; nuncaTryAdd propietario único. RC9 tiene ámbito de referencias de proyecto y registro de ubicación por rack; nativo usa la aparición del cliente, sin reunir clientes con UUID duplicado. Ocupación:`referenceKey,sourceKey,rawReference,referenceTruncated,uses,owners`. Claves son hash del ámbito/referencia, no datos SQL. El usuario puede listar todos los enlaces y todos los registros de puerto por esa clave, paginados. Texto de registro/referencia se acota con señal explícita, no se presenta recorte como íntegro. Todo el original permanece visible/descargable mediante el visor de texto/hex.

La proyección estructurada tiene presupuesto100000registros; si se supera,`recordsComplete:false`y diagnóstico explícito, sin autorizar commit ni ocultar la disponibilidad del original completo. No se materializan productos cartesianos de dueños/usos. Paginación sobre el original inmutable, no cache compartida entre actores. JSON sintácticamente inválido devuelve posición/código finitos, sin inventar objetos. TextoUTF8 confatal; bytesnoUTF8 se muestran en hex. El visor no usaJSON.parsepara reconstruir el original,HTMLsinescape,nuevoIDBni logs de contenido.

## Archivos y reparto

- Backend: nuevo `InventoryImportInspection.cs`; cambio focal a `InventoryImportSource.cs` para validar filasnull como error de dominio; endpoints/OpenAPIexistentes sólo paraGET. `InventoryImport.cs` admite además una proyección compatible de recibosstageantiguos: clavesdiagnósticasduplicadas de clientesnativos se desambiguan por aparición y quedan bloqueadas, sin reescribir DB/envelope/bytes/requestHash. Las fuentes válidas no cambian claves ni significado. Ningún esquema/migración/dependencia.
- Frontend: nuevo `AdminInventoryImportInspection.jsx`, `admin-inventory-import-inspection.ts` y palabras propiasEN/DE/ES; integraciónenAdminInventoryImport y pruebaNode. MantenerGUI/estilosaprobados. Revisiónactual!==plan.systemhausRevision desactiva checkbox/commit,retira confirmación y exige otro plan,sin borrar intención pendiente.
- QA: nueva claseQualityHTTP/reflexión sobre DLL congelada; sintéticos con errores simultáneos, duplicados, null, dangling, grupos ambiguos y ocupaciones. ReusarHarnessP01 sin modificarlo. Nuevo focoGUI aparte. Coordinador construye/publica candidatanueva completa y ejecuta la matriz pertinente una vez estabilizada; binlogs privados. Revisordistinto al final.

## Ejecución verificable

- [x] 108: reproducirnullantesstage y comprobar después original/hash exactos aun conJSON inválido/no normalizable; límites tipo/tamaño.
- [x] 109: probar proyección por aparición/todas páginas y GUI de ambos enlaces/extremos/propietarios múltiples+original completo,sinHTML/XSS.
- [x] 110: incompatibilidadpendiente claramente visible,previewbloqueado,ningún falso recibo de inventario confirmado. Originalanteriorconservado al subir correcciónnueva.
- [x] 111: revisión/actor/permisos invalida confirmación visible y servidor revalida; reusar locks/revocación P01 sin alterar políticaMFA.
- [x] 112: negativos nuevos simultáneos y determinismo/paginación; rollbackmitad/auditoría reutilizado y regresión pertinente vinculada a la candidata.
- [x] 113: dictamen independiente, manual/QA/continuidad/changelog, sólo seis checkpointsP02 acreditados tras evidencia. Aceptaciónmanual deWascar pendiente.

## Investigación antes de implementar

Reutilizados módulos y evidencia P01, el convertidor RC9 y la inspección dirigida de los huecos por agenteexplorer. Consultadas fuentes primarias [EnumerateObject](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonelement.enumerateobject?view=net-10.0), [GetRawText](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonelement.getrawtext?view=net-10.0), [TextDecoderfatal](https://developer.mozilla.org/en-US/docs/Web/API/TextDecoder/fatal). Se usa el runtime.NET10/Node24.21 ya fijado, no el prereleaseque pueda mostrar la portada de Learn. Sin biblioteca externa nueva,copia de tercero o investigación infinita. Decisiones de implementación rutinarias del coordinador dentro de S32/S33, no nuevas decisiones atribuidas aWascar.

## Resultado técnico final

Candidata completa 51-P02-02: 38/38 pruebas nuevas, 59/59 de regresión pertinente, 54/54 Node y recorrido GUI Edge/PG17 PASS. [Resultados](../evidence/s1-20261201/p02-108-113/RESULTADOS.md) y [revisión independiente favorable](../evidence/s1-20261201/p02-108-113/review/DICTAMEN.md). Las pruebas históricas repetidas conservan su atribución y no suman nuevo crédito. La candidata no está instalada en D ni en el laboratorio manual P01/Demo50. Aceptación final de Wascar y paso90 aplazado pendientes; observación P3 visual diferida.
