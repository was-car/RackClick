# I06-AP-MOVE-01 · traslado de AP independiente de sala

Reproducido01.12.2026 antes de cambiar producto: test_i06_room_support.py, caso hardware-move, contra candidata49 original77archivos. **1fallo,0errores**, PostgreSQL17.11,18,453s total. En la llamada device.move esperada200 se recibe422/hardware_operation_unsupported. Se había creado Ubiquiti U7 Outdoor sintético (selected-nb-bd9d2291941ee640, selected506l-20261101-v1), endDevice en sala, sin rack/U/padre/slot, un puertoRJ45 y un cable externo. Laboratorio/servidores detenidos; candidata intacta. Salida y fuente exactas privadas conservadas en hardware-red-01, sin publicar claves o transcripciones.

Causa: InventoryPanel ofrece Mover para todos los objetos de sala, incluidos hardwareProfileKey. InventoryDevices.Device delega device.update, pero toda otra operación del hardware cae en RequireLegacyMutableDevice, que rechaza sin distinguir el objeto independiente de sala de un ensamblaje de rack.

Contrato consultado: CONTRATO-INVENTARIO-S1 y GUI-TRASLADO-SALA exigen movimiento externo de finales porUUID. Montajev1 limita referencias iniciales y rechaza movimientos de ensamblajes no soportados; el grupoL posterior añade wall/pole/din/floor/tabletop como endDevice de sala y no establece una exclusión de traslado simple. La corrección mantiene el alcance externo ofrecido: no crea paso interno ni permite mover soportes/ensamblajes. No se propone aplazamiento de I06.

Diseño acotado antes de implementar:

- Rama específica para device.move de hardware; payload cerrado id+roomId. EndDevice independiente con sala, sin rack/U/padre/slot.
- Resolver perfil compilado por key/revisión ya guardadas y contrastarlo con definición sellada mediante ReadHardwareDefinition; FamilyLRules.IsRoom debe ser cierto.
- Revalidar la sala destino con el mismo Systemhaus/cliente dentro de la transacción existente. Conservar autorización, If-Match, idempotencia, auditoría y compensación existentes.
- Actualizar sólo room_id y sort_order; ningún campo técnico, identidad, catálogo, puerto, grupo, cable, propiedades o montaje físico cambia.
- Mantener rechazados equipos de rack/desktop/soportes y cualquier campo extra o intento de modificar estructura/metadatos físicos mediante move.
- Negativo previo observado y luego positivos/negativos pertinentes, conservación/persistencia y revisión distinta. Si hay build, conservar binlog privado y candidata completa NUEVA, nunca reemplazar49 original ni actualizarD.

Se reutilizan funciones y SQL parametrizado existentes. No biblioteca, dependencia, migración o consulta web adicional necesaria para este cambio de dispatch: la investigación PG17/FK/UNIQUE del plan y el código actual resuelven la decisión. La revisión de red/arquitectura queda separada del implementador.
