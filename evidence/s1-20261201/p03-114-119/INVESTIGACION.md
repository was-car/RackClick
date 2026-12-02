# P03 · investigación y reutilización previas

01.12.2026. Alcance: pasos114–119, P-03.01–.06. El agente de exploración contrastó contrato, código y evidencia sin cambiar producto o ejecutar pruebas; el coordinador fijó el diseño en [PLAN-P03-PASOS-114-119.md](../../../docs/PLAN-P03-PASOS-114-119.md). [REUTILIZACION.json](REUTILIZACION.json) registra ocho fuentes tal como estaban antes de implementar. Los resultados históricos se citan como antecedentes, no como ejecuciones nuevas.

## Qué ya existe

- Cliente actual: `InventoryJsonExport.cs`, endpoints, adapter y panel. Ocho colecciones desde Snapshot SQL, revisión, permisos, recibo/auditoría, recuperación por solicitud, formato nativo v1/v2,4MiB/100000 filas.
- Copia global de inventario: `InventoryDataAdministration.cs` y panel administrativo.32MiB/500clientes/100000 filas; no exporta cuentas, sesiones o factores MFA, ni sustituye un backup PostgreSQL/Windows.
- Original exacto: P01 conserva bytes/hash en la procedencia persistida y P02 añade inspección paginada. La descarga autorizada revalida actor/House/capacidades y SHA; no reconstruye el original desde el inventario actual.
- [Recibo histórico de exportación de cliente](../../s1-20261102/punto3/JSON-RESULTADOS.json): esquema43, PostgreSQL17.11, snapshot, mounts/metadatos, replay/concurrencia, reinicio, revocación, rollback de auditoría, límites y cabeceras. No prueba rack ni la candidata51 de esta tanda. Su revisión tampoco cerraba P03 entero.
- Evidencia P01/P02 sellada del01.12: originales, importación de clientes nuevos, UUID/mapeos, commit atómico, vista de incompatibles y revisión. Se conserva sin reescribirla ni sumarla otra vez como pruebas nuevas.

## Decisión

Se adapta el protocolo propio de cliente para un formato nativo explícito de rack y componente conectado. Exportar sólo conexiones internas perdería enlaces; reconstruir la forma offline desde nombres o `gn` perdería identidad/grupos. Exportar todo el cliente siempre haría irrelevante elegir un rack. La clausura explícita por cables y montajes conserva extremos y jerarquía, puede abarcar todo el cliente y se anuncia antes de generar y en el documento.

Los UUID de servidor son los IDs exportables estables. Las extensiones permanecen datos; no confieren permisos. La importación posterior usa el validador/mapeo P01 en clientes nuevos. No se afirma un merge en cliente existente ni se cierra P04 por exportar.

Se reutilizan .NET10/System.Text.Json/Npgsql y React/IndexedDB ya presentes. No se adopta una dependencia, versión, código de otro proyecto o licencia nueva. El diario de exportación contiene sólo referencias opacas, nunca inventario, bytes originales, nombres o autoridad de sesión. El control de permisos sigue en servidor.

## Fuentes primarias consultadas

- [PostgreSQL17: explicit locking](https://www.postgresql.org/docs/17/explicit-locking.html): conflicto de row locks compartidos con mutaciones. El snapshot se obtiene después del bloqueo de revisión del cliente; no basta con varias consultas independientes.
- [PostgreSQL17: data consistency checks](https://www.postgresql.org/docs/17/applevel-consistency.html): ReadCommitted y orden de bloqueo/lectura. Se conserva el patrón transaccional del producto.
- [Microsoft: SerializeToUtf8Bytes, .NET10](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonserializer.serializetoutf8bytes?view=net-10.0): bytes UTF-8 generados por el runtime ya fijado y luego medidos/hasheados, sin una serialización local alternativa para la descarga.

Entorno previsto de verificación, sin declarar todavía sus resultados: Windows11, SDK10.0.401, Node24.21.0, PostgreSQL17.11 y navegador Edge del laboratorio. No se ejecutan instalaciones, VM, D o el laboratorio manual P01/Demo50.
