# Investigación y decisión de reutilización

17.11.2026. Se contrastaron el plan numerado y el criterio I01.05, la continuidad48, el contrato de inventario, los documentos C2 de candidato estructural/recuperación y sus pruebas API/GUI existentes. Las evidencias de octubre usan DLL5eb1… y frontend33cf…: sirven de referencia funcional, no se contabilizan como ejecución contra los bytes actuales.

La candidata F12-48-01 fija servidor768…, frontendf46d…,48SQL, dependencias y26operadores. F12.02–.05 ya contrastaron MFA/rutas/proveedor/TLS y revisión por identidad, con las observaciones documentadas. Se reutilizan esas pruebas sin otra ejecución MFA. La coordinación con instalación se trazará a los mismos operadores/verificador/Stage/runtime del conjunto y sus pruebas de44; una candidata interna no se convertirá por texto en un instalador ni una instalación aceptada.

Fuentes oficiales ya investigadas y vigentes: [Npgsql: parámetros y transacciones](https://www.npgsql.org/doc/basic-usage.html), [PostgreSQL17: transacciones](https://www.postgresql.org/docs/17/tutorial-transactions.html), [PostgreSQL17: aislamiento](https://www.postgresql.org/docs/17/transaction-iso.html), [React: estado como instantánea](https://react.dev/learn/state-as-a-snapshot). Se reutilizan Npgsql directo, migraciones SQL, los controles de ámbito/revisión/idempotencia y los arneses propios; no hace falta una biblioteca Undo/Redo externa ni modificar versiones/licencias. No se implementa Redo o cambios mixtos en este subpaso.

Decisión: primero ejecutar los tests ya existentes sobre copias exactas privadas de aplicación, sin rebuild. La copia dentro de `.local` del worktree satisface las guardas de ruta de los runners antiguos; sus hashes deben coincidir con la candidata. Los fixtures/credenciales/logs quedan privados. Si sólo falla un observador antiguo, se distinguirá del producto antes de modificar nada.

La autoridad del «before» inverso permanece en el servidor. La GUI describe el alcance y envía sólo `operationId`; no manda filas anteriores ni inventa changedIds para grupos/puertos retirados/restaurados. Se comprueban UUID, atributos, fechas y extremos, además del estado visible.

La numeración oficial muestra49/I01.05 y50/I01.06. El mensaje y continuidad anteriores que decían49/A01.01 fueron un error del coordinador; se documenta la corrección aquí y en el cierre nuevo, conservando los registros anteriores.
