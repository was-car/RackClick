# I07 · frontend · investigación y decisión

01.12.2026. Reutilizados antes del cambio: InventoryPanel.open, OperationDialog.submit/refreshRevision, prepareCommand/pendingJournal, InventoryReadViews y loadInventoryRead, inventoryPath, componentes/código RC9 existente, contrato I07 y decisión1+2. No se crea otro coordinador de escrituras ni inventario maestro local.

Skill leída: react-best-practices, con reglas de dependencias de efectos e índices de búsqueda. Patrón adoptado: campos controlados, referencias de generación/contexto y AbortController para lectura; resultado ligado a actor, cliente, revisión, origen y modo. Panel cerrado inicialmente, sin alterar los gestos Click-Click. El guardado delega en el diálogo existente con revisión, journal e incertidumbre; no realiza POST propio.

Investigación física anterior del coordinador: NetBox Front/Rear y Power Ports/Outlets orienta separar paso pasivo y dependencia AC. La implementación conserva el contrato RackClick, sin copiar código ni adoptar Django/dependencias. No se elige una fuente activa ni se une entrada con entrada.

Confirmaciones oficiales consultadas en esta tanda (las consultas adicionales de React y Power Outlets se hicieron después del primer helper, no se presentan como investigación previa de ese helper):

- [React useEffect](https://react.dev/reference/react/useEffect): limpieza del efecto y dependencias; documentación actual19.3 consultada como patrón, **sin actualizar** el runtime React fijado de RackClick.
- [React select](https://react.dev/reference/react-dom/components/select): value/onChange controlados, etiqueta accesible y required.
- [NetBox Power Outlets](https://netboxlabs.com/docs/netbox/models/dcim/poweroutlet/): asociación de salida con entrada. No se adoptan fases, potencia ni simulación.

Decisión: reutilizar infraestructura existente y elementos HTML/React; cero bibliotecas, cambios de versión, locks o permisos nuevos. Validación del frontend ayuda a evitar intenciones inválidas; el servidor y PostgreSQL conservan la autoridad.
