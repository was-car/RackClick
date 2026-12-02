# Focos independientes de la revisión global

Estos archivos no son código del producto. No se ejecutan contra D ni una instalación existente.

- `revision-boundary-review.mjs`: prueba pura de tres DTO/control de revisiones. Node24.21.0 carga el adaptador TS señalado mediante `RACKCLICK_REVIEW_ADAPTER`. Ejemplo: fijar esa variable a la ruta absoluta de `development/frontend/src/admin-inventory-global-restore.ts` y ejecutar `node --test --test-reporter=tap <ruta-del-foco.mjs>`. No usa red, base de datos ni navegador. En la referencia1ef5… reproduce dos rechazos incorrectos y un control válido; con6dce… pasan los tres.
- `InventoryGlobalRestoreReviewTests.cs`: once casos de revisión para PostgreSQL17. Copiar solamente a un **snapshot de pruebas nuevo**, con el proyecto de calidad existente y la DLL de candidata fijada por el recibo. Se usa el Harness HTTP del repositorio. Requiere `RACKCLICK_TEST_PG_ADMIN` hacia un cluster desechable nuevo con capacidad de crear sus roles/bases de laboratorio. No apuntar esa variable a D, QA o una base con datos de usuario. Ejecutar el filtro `FullyQualifiedName~InventoryGlobalRestoreReviewTests` y guardar TRX/binlogs privados.

Los siete primeros casos y la ampliación válida mantienen su código; la preparación original de dos House fue un error del revisor, corregido manteniendo el índice `one_systemhaus_per_installation` y las FKs. El dictamen y sus recibos separan ese intento de los resultados finales. Los focos prueban autoridad tras espera, Undo/Redo/consentimiento real, límite501, identidades y el contrato de una House por instalación; no crean dos House quitando controles.

El Harness heredado usa un rol de ejecución sin DDL y con DML de laboratorio más amplio que producción. La matriz estricta de compensación (21tablas SELECT/INSERT, sin DDL/TEMP) se comprueba por separado en GUI05. No confundir esas dos coberturas ni atribuir al revisor los comandos de PostgreSQL/navegador ejecutados por el coordinador.
