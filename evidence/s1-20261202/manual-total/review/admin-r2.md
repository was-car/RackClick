# Administración · revisión de la corrección

02.12.2026 · `/root/p05_global_review`. Continúa `admin.md`; el autor de las fichas es otra persona/agente.

**ADM-DOC-01 corregido.** `admin-contracts.json` SHA256 `b053ddf0a797e479778ac6ea2e02a6b5223810e912cb8c061db70cb63404c87a` explica en EN/DE/ES que `importDestination` selecciona una `customer.key` local de `mapping.customers` para clientes nuevos. Distingue grupos de borrador de clientes preexistentes y grupos de seguridad, exige cada origen una vez y todas las agrupaciones usadas, y limita la edición a formatos RC9 antes de confirmar plan. Se contrasta otra vez `AdminInventoryImport.jsx:94–97` y `admin-inventory-import.ts:34–50`.

Se revisaron también los ajustes de los selectores de sesión pública, concesión existente, permisos efectivos y relaciones: distinguen nombres de usuarios, IDs de sesión sin token, capacidad/ámbito/objetivo/ID de concesión y navegación/lectura sin Guardar. Son coherentes con las fuentes consultadas y evitan propagar el anterior texto genérico a datos distintos.

Acepto esta corrección documental. No equivale a una nueva ejecución de autenticación/autorización/revocación ni a cobertura total; las otras áreas y el HTML final conservan sus propios gates. Sin cambios de producto, DB, VM, credenciales, build o ledger.
