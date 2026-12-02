# Plan de ejecución · I04 / pasos 64–65

30.11.2026. Ejecución mediante `executing-plans`, con revisión independiente del bloque completo. Spec: I-04 y sus textos/pesos congelados en `PLAN-CIERRE-RACKCLICK.json`, `CONTRATO-INVENTARIO-S1.md` y criterios S-08–12, S-24–25 y S-27–29 de `ACEPTACION.md`.

**Objetivo:** repetir sólo los focos afectados sobre la candidata final y cerrar su trazabilidad técnica, conservando D y la evidencia ya acreditada. No rehacer CRUD ni añadir funciones inexistentes.

**Arquitectura y herramientas:** worktree aislado existente `.local/github-installable-20261112/worktree` (R), servidor/frontend/SQL/dependencias completos49 ya pinados; Node24.21, Edge/CDP, PostgreSQL17.11, Npgsql y Python3.12.3 existentes. Laboratorios nuevos con propietario/runtime separados y permisos49 preparados por CLI aprobada. Sin nuevas dependencias, instalación, VM, D, cuentas personales, commits o publicación.

## Preflight y decisiones

- [x] Estado Git y baseline propios: conservar archivos previos ROOT/R, ambos HEAD, binarios, RC9, candidata48 y los77 archivos de la candidata49. El árbol concurrente no se limpia ni revierte.
- [x] Investigación proporcional: documentos C2 y sus cinco expedientes revisados, contrato, arneses actuales y mapa de un explorador sólo lectura. Reutilizar la investigación oficial previa y las herramientas existentes; no incorporar bibliotecas.
- Ruling: la candidata completa49 ya verificada por I03 se copia con bytes idénticos bajo `R/.local/i04-6465-20261130/`, porque los arneses exigen entradas privadas del worktree. No es un build nuevo ni un instalador Windows.
- Ruling: las rutas GUI actuales incluyen «Gestionar infraestructura» y un bloque desplegable. Las copias nuevas de los escenarios jerarquía/rack deben abrirlo y comprobar su visibilidad antes de editar; un clickJS sobre un control oculto no acredita navegación visible.
- Ruling: `new_sql_rows` del observador C2 puede omitir columnas hardware añadidas después. Primero conservar su resultado sin adaptar; si falla por esa deriva, ampliar sólo el esperado del nuevo runner con columnas actuales explícitas, conservando igualdad completa de las9 tablas. No cambiar el producto ni leer la fila posterior como esperado.
- Interfaz64→65: cada foco produce recibo, pins, límites y estado de persistencia sobre la misma pareja49. El65 consume esos recibos y los antecedentes originales, no otra versión ni una cuenta QA de Wascar.

## Tareas del coordinador

- [x] **64.1 · candidata y reutilización.** Fijar hashes y comprobar integridad de las referencias C2. Conciliar las19 familias/23comandos históricos con las rutas actuales, sin convertir ampliaciones posteriores en puntos nuevos.
- [x] **64.2 · focos GUI/PG.** Nuevo `development/server/tests/test_i04_final_candidate_gui.py`, sin editar los arneses anteriores. Ejecutar por separado jerarquía, variantes de rack/equipo, duplicado, orden/drag/táctil, borrado con impacto y permiso de borrado sin edición. Añadir la regresión de lote si la cobertura del mecanismo actual la requiere. Cada laboratorio se detiene al terminar; conservar fallos y salidas privadas.
- [x] **64.3 · completar S-08/S-09/S-25.** Reutilizar evidencia válida si existe; de lo contrario, foco nuevo mínimo de dos clientes homónimos, renombrado conservando IDs/inventario/ámbitos y cambio de cliente con selección activa sin fuga de selección/datos. No confundir homónimos de salas con clientes. Archivo browser nuevo sólo si ese hueco se confirma.
- [x] **64.4 · guiones y revisión.** Actualizar rutas e impacto de los casos QA pertinentes, conservar los demás casos/resultados y disponibilidad real. Regenerar la guía si cambia su catálogo. Manual visible para Wascar con ubicación/campo/botón/esperado y límites. No habilitar QA49 por una prueba de fuentes.
- [x] **65 · cierre independiente.** Revisor distinto del autor contrasta criterio completo, versiones, positivos/negativos, persistencia, guiones y límites. Sólo acreditar64/65 con evidencia suficiente; aceptación manual/adopción e instalación conservan su propio estado. Actualizar continuidad/changelog, ledger/configuración y sus tres generadores; comprobar conservación, secretos y manifiestos.

## Foco de revisión

1. UUID frente a nombres iguales, caracteres HTML/Unicode como datos y separación de clientes/ámbitos.
2. Cancelación de toque/drag/borrado sin comandos ni cambios; selección obsoleta no envía un subconjunto silencioso.
3. Reservas confirmadas por IDs originales, cables externos/vecinos conservados y un commit por operación.
4. Columnas añadidas y compensación49 no deben debilitar comparadores, permisos, auditoría o replay.
5. Misma candidata en todos los focos, otra cuenta/recarga/reinicio propios, navegación realmente desplegada y guiones con disponibilidad honesta.

Los documentos y expedientes nuevos se guardan en `docs/PASOS-064-065-CIERRE-VARIANTES-INVENTARIO.md` y `evidence/s1-20261130/i04-064-065/`. El revisor sólo escribe bajo su subcarpeta `review/`. La planificación y las pruebas no atribuyen aceptación manual a Wascar ni crean pesos nuevos.

Cierre01.12.2026:64/65 técnicos completos con dictamen distinto. La QA local reabrible satisface disponibilidad del recorrido sin atribuir aceptación manual o actualización de D. Evidencia y límites en PASOS-064-065-CIERRE-VARIANTES-INVENTARIO.md.
