# I07 · implementación backend para integrar y verificar

01.12.2026. Alcance1+2 confirmado por Wascar. Código exclusivamente en el worktree R; no se ha copiado al árbol raíz. Sin Git/VM/D/QA, builds, PostgreSQL, instalaciones, versiones ni dependencias por este agente. **No es un cierre funcional ni una aprobación independiente.**

## Investigación reutilizada antes de implementar

Se leyeron AGENTS, briefing, contrato I07, dictamen de persistencia del arquitecto y los patrones existentes InventoryJson/Devices/HardwareMounting/Store/ReadViews/HardwareCatalog/FamilyLMounting y OpenAPI. Reutilización conceptual de la investigación del coordinador: NetBox FrontPort/RearPort y PowerPort/PowerOutlet, consultados01.12.2026, sin código copiado ni biblioteca incorporada. Npgsql parametrizado y snapshots autorizados existentes; no servicio nuevo, EF ni autorización alternativa. Fuentes: https://netboxlabs.com/docs/netbox/models/dcim/frontport/ , https://netboxlabs.com/docs/netbox/models/dcim/poweroutlet/ , https://netboxlabs.com/docs/netbox/models/dcim/powerport/ . La decisión B conserva journalv2.

El rojo funcional previo pertenece al agente QA: candidata50 devolvía200 ignorando internalTopology y404 para trace; referencia ../api/ROJO-50.md. Este agente no convierte esa ejecución ajena en una prueba propia.

## Implementado

- Comando tipado device.update.internalTopology; documento cerrado/version1 o intención pequeña fromCatalog:true. Catálogo se materializa desde revisión compilada y sellada contrastada por ReadHardwareDefinition y claves físicas actuales de los puertos. No usa declaredPassthrough del navegador.
- Propiedad reservada inaccesible por cualquier patch genérico properties, incluido null. Propiedades ordinarias mantienen8KiB separadamente. Layout máximo256nodos,512terminales,64KiB; límites AC8inputs/256outputs. Validación nativa parametrizada rc_internal_topology_valid antes de actualizar la fila; DB051 y triggers son responsabilidad separada del agente de base de datos.
- Remoción explícita guarda el documento canónico nodes:[] como intención auditada sin relaciones. Un documento vacío permite materializar catálogo posteriormente. No reemplazo oculto de mapa no vacío por fromCatalog.
- Helper puro ValidateInternalTopologyArchive para el coordinador: schema, fuentes, matriz física y pertenencia por aparato, UUID y catálogo compilado. PostgreSQL revalida el catálogo sellado y estado final al importar.
- GET trace reutiliza ReadAuthorizedSnapshot, permisos/sesión/revisión y revalidación; ETag exacto. Saltos cable/data-step/ac-dependency con UUID y jerarquía literal. AC es dirigido, inputs alternativos, sin unión entre fuentes. Servicio siempre not_verified, AC energization:not_verified/activeFeed:not_determined. Warns de estado/PoE no ocultan conexiones.
- Trazado iterativo:256saltos/ruta,64rutas,4096expansiones; ciclos/límites/incompletitud explícitos. No bridge de equipo activo. OpenAPI explícita y ejemplo.http sin secretos.

## Ejecución y límites

Sólo inspección estática y generación de diff/hashes; **cero builds o pruebas funcionales propias** todavía. El coordinador ejecuta la compilación/candidata51 y QA. No se afirma persistencia, compensación, import/export ni privilegios nativos verificados por esta entrega. No se modificó InventoryStore.cs: las nuevas partes reutilizan su helper privado sin ampliar visibilidad. El lector/trazado no mide hardware real ni certifica rutas/circuitos. No hay revisión independiente aún.

Alertas comunicadas: presupuesto nativo jsonb::text con espacios no debe reducir el presupuesto ordinario anterior; la comprobación de catálogo lee hardwareGroupKey de p.properties (la tabla grupo no tiene properties). Corregido antes de ejecutar. El ejemplo HTTP usa el endpoint real /customers/{id}/commands. Un test de cable externo RJ45-IDC esperaba422 y el autor lo corrigió a409/connection_incompatible existente, sin cambiar producto.

Índice43,50/100 sin crédito nuevo; I07peso0. Compilación y pruebas de la candidata, comparación/restore y revisión independientes siguen al integrar.
