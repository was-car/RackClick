# Paso 56 · GUI y cierre de compensación 49

**Objetivo:** completar el criterio existente I-02.05 tras el backend 55, conservando D, los paquetes 48 y toda evidencia válida. No es una nueva elección de producto ni otro piloto.

**Arquitectura:** reutilizar la API 49, OperationDialog, journal IndexedDB y GUI RC9 aprobados. Un control compacto reconstruye elegibilidad desde el servidor, muestra el impacto exacto y las reservas, pide confirmación explícita y prepara un consentimiento persistido junto a la intención. No hay snapshot optimista ni retry automático.

**Tecnologías:** React existente, TypeScript, Node fijado, Edge/CDP y PostgreSQL 17.11 independiente; sin dependencias nuevas.

**Especificación:** PLAN-I0205-PRUEBAS.md, CONTRATO-REHACER-COLABORATIVO-I02.md y cierre55 PASO-055-IMPLEMENTACION-REHACER.md. La integración backend está completada; los párrafos de la primera tanda56 que la daban pendiente quedan históricos.

## Decisiones y reutilización

Se conserva OperationDialog para commit, consulta, cancelación y recuperación; duplicar ese protocolo en otro diálogo añadiría dos maneras de resolver una escritura incierta. No se amplía el candidato v1 efímero para simular historial: elegibilidad49 es la autoridad, incluso después de recarga/otra sesión. En servidores anteriores sólo el 404 de la ruta permite conservar la GUI v1; otros errores se muestran y cierran nuevas acciones.

Investigación proporcional: código y evidencia55/primera tanda56; [React: estado y contexto](https://react.dev/learn/preserving-and-resetting-state), [dialog](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/dialog), [AbortController](https://developer.mozilla.org/en-US/docs/Web/API/AbortController). Se reutilizan patrones propios; ninguna biblioteca, licencia, versión o cuenta nueva.

## Restricciones

- No acceder a D/VM/QA instalado; sólo nuevos laboratorios sintéticos.
- No alterar backend/migración49 por analogía ni dar por nueva la regresión966 anterior.
- Consentimiento, cuerpo, revisión, actor y requestId sobreviven juntos al journal/replay/cancelación. Nada de CSRF, contraseña o inventario completo en el journal.
- El servidor revalida sesión, ámbito, permisos por efecto, causalidad, revisión y caducidad. No conceder derechos por esconder botones.
- EN/DE/ES, escape React, teclado/foco, ámbito e identidades conservados. No rediseñar rack.
- Sin commits, push, nuevo instalador49 o adopción; crédito sólo tras revisión del criterio completo.

## Tareas y propiedad

1. [x] Cliente: pruebas primero de transportes/resultados49, consentimiento y journal; ejecutar rojo y verde. Propiedad agente frontend: api.ts, pending-journal.ts, inventory-api.ts, inventory-compensation-v2.ts y compensation-v2.test.mjs. API pública loadCompensationEligibility/loadCompensationPreview/prepareCompensationMutation.
2. [x] Coordinador: integrar control compacto y previsualización con confirmación de impacto/reservas; ampliar preparación asíncrona en OperationDialog sin cambiar su recuperación. Añadir permisos por efecto para borradores/pendientes, textos EN/DE/ES y pruebas de comportamiento.
3. [x] Edge/PostgreSQL nuevo: verificar guardado, recarga, segunda sesión, lector, cancelar/reabrir, Undo/Redo, pérdida de respuesta y consulta/replay. Ampliar cobertura por familias y reutilizar los negativos backend existentes con hashes contrastados.
4. [x] Una regresión pertinente al estabilizar, revisión independiente de código y focos ejecutables. Corregir hallazgos y conservar diffs/salidas/hash en evidencia nueva.
5. [x] Integrar selectivamente en ROOT manteniendo divergencia DataAdministration; actualizar manual/QA/continuidad/CHANGELOG. Conciliar ledger sólo si el criterio se cumple íntegro. D no cambia.

## Foco de revisión

Cambiar actor/cliente/revisión durante un await; respuesta tardía tras cerrar diálogo; recibo ajeno o falsificado; consentimiento perdido o reemplazado al recargar; permisos de sólo borrado frente a sólo edición; conjuntos reservados/impacto grande paginados sin omitir el conjunto confirmado. La confirmación inicia desmarcada, no se renueva ni se ejecuta por mostrar el resumen.

Cierre técnico contrastado: resultados y dictamen final en evidence/s1-20261118/i02-05-cierre. No cierre57 ni adopción.
