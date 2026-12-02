# Restaurar inventario global o el de un cliente

02.12.2026. Ampliación autorizada por Wascar para los pasos129–131. Esta función pertenece a la candidata técnica de desarrollo; no se ha instalado en D. El manual anterior y su evidencia conservan sus resultados históricos. La decisión pendiente del paso130 queda sustituida por la petición expresa de incluir ahora el reemplazo global con datos.

## Elegir el alcance

|Necesidad|Recorrido|Efecto|
|---|---|---|
|Un técnico modifica un rack, puerto o cable|Abrir el cliente autorizado y editar|El servidor comprueba ámbito/capacidad de ese cliente. No cambia otros clientes.|
|Recuperar únicamente el inventario de un cliente existente|Herramientas de ese cliente → importación JSON → reemplazar|Plan y rescate del cliente seleccionado; no reemplaza los demás. Requiere los permisos de importación actuales, que no se conceden automáticamente por ser técnico.|
|Cargar una copia global en una instalación vacía|Administración → datos de inventario → restauración inicial|Conserva el recorrido anterior y su condición de instalación vacía.|
|Volver a una copia global teniendo datos actuales|Administración → datos de inventario → desplegar Restauración global|Nueva vista previa del conjunto completo, copia de rescate y confirmación explícita. Afecta al inventario de todos los clientes de la instalación.|

La copia JSON es de **inventario**. No sustituye una copia PostgreSQL completa ni contiene usuarios, contraseñas, sesiones, MFA, configuración Windows, certificados, plantillas privadas o el historial de operaciones. No cargar un formato RC9 directamente en este recorrido: usar primero su importación compatible.

## Qué ocurre con cada cliente

Se comparan UUID, no nombres. La vista previa muestra los tres casos:

- **Coincide:** conserva la identidad del cliente y sus accesos; recupera el nombre y las ocho colecciones de inventario de la copia.
- **Es nuevo:** crea la ficha e inventario de la copia. No añade grupos ni concesiones de acceso específicas. Las capacidades globales vigentes siguen aplicándose.
- **Falta en la copia:** conserva la ficha, su nombre y sus accesos; vacía su inventario. Se anuncia expresamente antes de confirmar. No elimina la cuenta del cliente ni sus relaciones de seguridad.

Cada cliente existente avanza desde su revisión actual; no se recupera el contador antiguo. El nuevo empieza en1 y la revisión del Systemhaus avanza en1. La historia anterior queda consultable, pero un Undo/Redo o consentimiento anterior no puede reaplicarse como si la restauración no hubiera ocurrido.

## Pasos del administrador

1. Entrar con una cuenta que tenga las siete capacidades **globales**: `systemhaus.manage`, `security.manage`, `customer.create`, `inventory.read`, `inventory.edit`, `inventory.delete`, `reports.export`. Un permiso de edición limitado a un cliente no basta.
2. Abrir **Administración → Datos de inventario** y desplegar **Restauración global**. El resto de escrituras administrativas queda bloqueado mientras haya un plan o una operación pendiente.
3. Elegir el JSON nativo y solicitar la vista previa. Se admiten backupv1/esquema48 y backupv2/esquema51 con topología interna; máximo32MiB,100000filas y500clientes finales.
4. Revisar conteos actuales, entrantes y finales. Abrir **Impacto por cliente**: aparecen nombre anterior/nuevo, revisión y acción. La lista se pagina de20en20 para no saturar el panel.
5. Descargar el **rescate global**. El panel verifica longitud y SHA256 antes de ofrecer el archivo. Guardarlo fuera de la instalación. El servidor conserva una copia inmutable asociada al plan; verificar la descarga no demuestra por sí solo dónde la guardó el operador.
6. Marcar el reconocimiento e introducir exactamente `REPLACE GLOBAL INVENTORY`. La confirmación reemplaza todo el inventario en una sola transacción. Si otro usuario cambió cualquier cliente desde la vista previa, se rechaza el plan completo: revisar de nuevo, sin sobrescribir ese cambio.
7. Esperar el recibo confirmado. La lista de clientes se refresca tras el commit. Un fallo de auditoría o validación revierte toda la operación; no se anuncia un resultado parcial como correcto.

## Respuestas perdidas y cancelación

El navegador guarda una referencia opaca antes de enviar cada operación, sin guardar el JSON del inventario, el rescate o secretos. Tras una recarga, **Consultar** usa GET para recuperar el recibo; no vuelve a enviar la restauración automáticamente.

`notRecorded` significa que aún no hay recibo observable, no que sea seguro borrar la referencia o repetir el POST. Para abandonar una intención incierta se reconoce y solicita la cancelación persistente: si llega primero impide el envío tardío; si el commit ya ganó se devuelve su recibo. Un preview confirmado se puede cerrar localmente sin aplicar nada; el plan y su rescate históricos permanecen archivados.

Una restauración global no es un botón Undo. Para volver al inventario previo se revisa el rescate como una nueva restauración, con su propio plan, permisos, revisiones y confirmación. No confundir las referencias del navegador con una copia restaurable.

## Preservación y límites

Usuarios, MFA, sesiones, grupos, membresías, permisos, preferencias, plantillas e historia permanecen. Los originales, snapshots, planes y rescates históricos no se reescriben. El servidor comprueba autoridad actual también en consultas y descargas, incluso después de esperar bloqueos.

Se reutilizan parser, catálogo, inserción y exportación nativos. No hay migración SQL ni dependencia nueva. Se rechazan colisiones con otras instalaciones y un conjunto final imposible de exportar. El rescate debe poder capturarse completamente **antes** de cualquier reemplazo.

El laboratorio técnico, los comandos, los hashes y el dictamen independiente están en [la evidencia del lote](../evidence/s1-20261202/p05-global-129-131/RESULTADOS.md). La aceptación final de Wascar y cualquier instalación/adopción se registran aparte.
