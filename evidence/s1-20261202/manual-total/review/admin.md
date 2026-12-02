# Revisión independiente · contratos administrativos

02.12.2026 · `/root/p05_global_review` · revisión de autoría ajena, sin cambios de producto.

## Resultado acotado

Los23 módulos de `docs/manual/reference/admin-contracts.json` tienen364 referencias, correspondientes a358 sitios AST distintos. Todos esos sitios existen en `W/surface-probe.json` y las huellas de sus23 módulos coinciden con las fuentes actuales. Esto acredita integridad de referencias, **no por sí solo correspondencia semántica ni cobertura total**. Se encuentra un P2 de semántica que debe corregirse antes de aceptar el contrato afectado.

### ADM-DOC-01 · P2 · El selector de agrupación de importación se explica como lista del servidor

En el módulo `AdminInventoryImport`, el campo `'importDestination-'+assignment.sourceKey` se describe en ES como «Elige grupo destino de cada origen RC9 por nombre e ID de la lista del servidor» y exige pertenecer a la lista vigente del servidor. EN y DE conservan la misma afirmación.

La fuente actual tiene otro contrato:

- `AdminInventoryImport.jsx:94–96` genera sus opciones desde `mapping.customers` y envía `customer.key` a `changeAssignment(...,'customerKey',...)`.
- `:95` permite crear otra agrupación local, con clave `group-` más UUID y nombre todavía vacío.
- `admin-inventory-import.ts:34–42`, `suggestInventoryImportMapping`, propone claves independientes de agrupación a partir de los orígenes, sin consultar cuentas/clientes/grupos de seguridad del servidor.
- `:44–50`, `validateInventoryImportMapping`, exige claves únicas, asignación de todos los orígenes una sola vez y uso de cada agrupación; no compara con UUID de clientes preexistentes.

Por tanto, el selector agrupa orígenes para **clientes nuevos del plan de importación**. No elige un cliente existente ni un grupo que concede permisos. Confundirlo con las listas reales de `AdminGrants`/`AdminCustomerGroupMembers` puede hacer creer al usuario que está fusionando datos o asignando acceso. Las otras acciones de la misma ficha sí explican correctamente UUID nuevos y ausencia de importación de seguridad.

Resolución: describir clave local, agrupación editable, validación de correspondencia y nuevos UUID al obtener el plan, en los tres idiomas. Conservar la diferencia respecto al reemplazo/importación por cliente y respecto a grupos de autorización. No es necesario cambiar producto.

## Contrastes semánticos efectuados

Se revisaron permisos, propósito, claves de campos y acciones de los23 módulos. Se profundizó en selección de usuario, creación/cambio de estado/contraseña/sesiones, concesiones y grupos, consulta efectiva/auditoría, importación/global restore y MFA. Los contratos siguientes son coherentes en las ramas inspeccionadas:

- Administración de seguridad requiere `security.manage` global; un nombre de rol no concede autoridad. Contraste con `AdminUsers.cs:23–27`, `RequireSecurity`.
- Las concesiones distinguen grupo de usuarios, capacidad y alcance; editar no concede leer/borrar/exportar. Retirar una concesión no equivale a borrar el usuario o inventario; otras aportaciones pueden conservar acceso. `AdminGrants.jsx:detailWords`, `ownSecurity`, `run` y formularios.
- Las cuatro capacidades del flujo de importación/restauración inicial son distintas de las cuatro del backup global y de las siete del reemplazo global51. No se convierte la presencia de código51 en instalación Online20/48 actualizada.
- `AdminInventoryGlobalRestore` explica plan, rescate verificado, acuse/literal y commit por separado; UUID coincidente reemplaza inventario/nombre, ausente conserva registro/seguridad con inventario vacío y nuevo no recibe permisos por esa creación.
- `MfaAccountPanel` distingue lectura de otro usuario, cambio de otro con sesión MFA, autoservicio, contraseña propia, exención propia por ambas capacidades globales y gracia45 persistida. No publica un QR ajeno ni anuncia MFA en Demo51.
- `MfaChallengeForm` conserva la separación entre desafío y sesión API; canjear recuperación conduce a enrolar un factor nuevo. QR/clave manual quedan identificados como secretos que no deben publicarse.
- `MfaRecoveryCodesPanel` diferencia generación, consulta, primera respuesta con códigos, descarga y ocultación. Los recibos no reconstruyen códigos. Se leyó código estático; no se generaron ni abrieron códigos reales.
- Los estados inciertos, `notRecorded` y cancelación no se presentan como rollback de un commit confirmado.

Las364 referencias incluyen solapamientos deliberados: selector de usuario descrito como campo y acción, y el botón parametrizado `enable/disable/reset`. La agrupación de helpers internos de recuentos/contexto bajo su pantalla no es por sí misma un fallo. El problema ADM-DOC-01 se funda en el significado del dato, no en esos solapamientos.

## Evidencia y límites

Ejecutado por el revisor: lecturas con `rg`/PowerShell y sonda Python pura que cruza `sourceSites` con nodos AST y recalcula SHA256 de cada módulo referenciado. Sin build, interfaz real, servidor, DB, VM, credenciales ni operaciones administrativas. No se han ejecutado los callbacks ni demostrado por esta revisión persistencia, revocación o autorización en producción. La revisión de estados/mensajes y del HTML enlazado aún se concilia con el coordinador; no se acepta cobertura total por los conteos.

| Referencia | SHA256 |
|---|---|
| `docs/manual/reference/admin-contracts.json` | `b60099859f3bcaac281d343474e8ad9262097e2b4a51194c57b513db9526f5e1` |
| `W/surface-probe.json` | `cfe5bc688f7ed49c657d5b31c0d90288a0ac35a78a0805f05b4670efb223c6c4` |
| `development/frontend/src/AdminInventoryImport.jsx` | `fe911f5372586fe07f4a1055b6275510c7cea7c3e07be19b80dac2f30a2a6e54` |
| `development/frontend/src/admin-inventory-import.ts` | `d5ed00291b2ae6ef36fa60bd4b0248a70e8f1b604867daf19f64733fb1a57657` |

P = `C:/RackClick_SVR/.local/github-update-20261202/repository`; W = `C:/RackClick_SVR/.local/manual-total-20261202`. Se conserva esta primera revisión; las correcciones requieren contraste sobre nuevas huellas. Sin crédito en ledger.
