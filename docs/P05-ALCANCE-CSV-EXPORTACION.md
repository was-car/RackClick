# P05 · alcance pendiente de exportación CSV integrada

Lectura de fuentes del 01.12.2026. Propuesta para decisión del coordinador, sin nuevas rutas implementadas ni acreditación de cierre. No autoriza aplazar o retirar las acciones pendientes.

## Resultado observado

| Acción RC10 | Estado comprobado por lectura | Diferencia pendiente |
|---|---|---|
| O-243 · CSV integrado del cliente | Parcial. El informe CSV nativo ya exporta todas las conexiones de un cliente con `rackId:null`, búsqueda vacía y `inventory.read`+`reports.export` vigentes. | Perfil nativo de 61/63 columnas, tipos/patch internos y sin `Created`; faltan las 11 columnas integradas y la decisión explícita de compatibilidad. |
| O-244 · CSV de todos los clientes | Ausente. CSV, XLSX y XLS HTML operan siempre en un único UUID de cliente. | Unión de ámbitos autorizados, selección/filtro y artefacto recuperable con autorización actual de todos sus clientes. |

Fuentes: `TRAZABILIDAD-RC10-MAESTRA.csv`, filas O-243/O-244; `InventoryReports.cs`, `InventorySpreadsheetReports.cs`, `InventoryReadViews.cs`, `InventoryRc9ExcelReports.cs`; rutas de informes en `Program.cs`; `inventory-reports.ts` e `InventoryReportExport.jsx`. No se ejecutaron pruebas nuevas para este mapa.

La referencia adoptada `development/frontend/rc9-reference/RackClick-v0.9.0-rc9-Adoptada-2026-09-28/evidence/integrated-source.jsx:254–279` fija estas columnas:

```text
Rack,From Device,From Port#,From Type,To Device,To Port#,To Type,Cable/Note,Cross-Rack,Patch Status,Created
```

La unión añade al principio `Client`, `Kunde` o `Cliente`. Cada conexión local y cada conexión entre racks aparece una vez. RC9 usa etiquetas PT, patch traducido EN/DE/ES, BOM UTF-8, coma, campos entre comillas dobles con escape doble y CRLF. Los nombres/notas del usuario conservan su idioma. Esta descripción de fuente no acredita una ejecución nueva del offline.

## Reutilización mínima propuesta

1. Añadir un perfil integrado separado, conservando el informe nativo existente. Reutilizar snapshot, bloqueo SHARE, autorización, límites, recibos exactos y auditoría de `GenerateReport`; adaptar sólo columnas, etiquetas PT y patch traducido. Recuperar `Created` del snapshot siguiendo la regla ya usada por XLS HTML para fecha legacy o timestamp SQL. `InventoryConnectionView` actualmente no transporta esa fecha.
2. Para la unión, seleccionar UUID/revisión explícitos y comprobar `inventory.read` **y** `reports.export` en cada cliente. No exigir capacidades globales de administración. Una selección explícita sin permiso se rechaza completa; una opción «todos autorizados» se limita a la intersección permitida sin divulgar clientes inaccesibles. Bloquear clientes por orden de UUID y revalidar sesión/permisos después de las esperas y antes del retorno.
3. Guardar un manifiesto con todos los UUID/revisiones y un recibo propio de unión. Recuperar bytes históricos exige nuevamente ambos permisos sobre **todos** sus clientes. No basta autorizar el primero. No modificar revisiones de inventario ni seguridad.
4. No omitir Dosen/dispositivos finales por carecer de rack ni inventarles uno. El informe XLS HTML ya contiene una adaptación útil para describir la ubicación de sala real y diferenciar extremos no locales.

## Codificación y límites que deben quedar explícitos

Mantener la protección reversible existente `spreadsheet-safe-apostrophe-v1`: un apóstrofo protector para valores que empiezan por apóstrofo/TAB/CR/LF o cuyo primer carácter no blanco es `=`, `+`, `-` o `@`. RC9 no distingue siempre un apóstrofo literal del añadido por protección; no copiar esa ambigüedad ni quitar protección para aparentar igualdad de formato. Si se promete reimportar celdas protegidas, debe existir un perfil explícito reconocido; nunca retirar apóstrofos indiscriminadamente.

Los informes actuales permiten hasta 10.000 filas y 4 MiB; el importador CSV admite 1–128 pares locales al rack, 4 MiB, 64 columnas y 8192 unidades UTF-16 por celda. La exportación de cliente/unión puede contener varios racks, cross y más de 128 filas: no prometer que sea importable completa ni partirla automáticamente en mutaciones parciales. El CSV nativo actual tampoco es entrada compatible del parser RC9: sus cabeceras de contexto son ambiguas y su booleano `cross_rack=false` es una celda no vacía para ese dialecto. Ningún CSV aquí constituye backup ni roundtrip completo del inventario.

## Pendiente antes de acreditar

Decidir y documentar el perfil integrado, implementar ambas operaciones y su GUI/EN-DE-ES, verificar cabeceras/celdas/PT/patch/Created, fórmulas/apóstrofos, caracteres internacionales, límites completos, ámbitos mezclados y revocación en generación/recuperación. Conservar recibos y revisión independiente. O-243/O-244 permanecen abiertos; este mapa no cambia métricas ni sustituye P-07.
