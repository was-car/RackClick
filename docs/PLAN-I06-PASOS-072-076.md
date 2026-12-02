# I-06 · pasos72–76 · Dosen y dispositivos finales de sala

Plan01.12.2026. Ejecución por tandas con verificación y revisión independiente, dentro del alcance ya autorizado. Se reutiliza el worktree existente y la candidata técnica49 completa77archivos de I03/I04/I05, sin otro piloto o rediseño.

**Especificación:** I-06 congelado en PLAN-CIERRE-RACKCLICK.json; S-07/S-21/S-23/S-24 y CONTRATO-INVENTARIO-S1.md§Dosen. Cierre: operaciones externas de Dose/final probadas como objetos de sala con topología/ámbitos exactos y QA; cualquier aplazamiento tiene decisión expresa. I-06.02 ya cerrado se conserva, no se acredita de nuevo.

## Restricciones

D, las VM, QA anterior, resultados de Wascar, referencias adoptadas y entregas previas se conservan. Laboratorios PostgreSQL17.11 nuevos, runtime separado sinDDL, Edge/CDP real y herramientas fijadas; sin instalación, cuentas reales, secretos versionados, commits o publicación. Fuentes/SQL/dependencias/builds no cambian salvo defecto de producto reproducido con negativo previo. Tests nuevos de funciones existentes pueden pasar inicialmente; no inventar fase roja. No deducir terminal, paso interno o circuito por face o gn.

## Tareas

- [x] **72/I-06.01 · soporte.** Relacionar alta genérica, BASE, captura/configuración privada, compartición e instanciación con kind dose/endDevice/AP real; conservación de grupos/puertos/metadatos y reglas de ubicación. Separar perfil físico/modelo de plantilla editable y listar límites ofrecidos, sin afirmar todo modelo comercial. Reutilizar evidencia válida de creación/edición/borrado/traslado y comprobar sólo el hueco actual pertinente. Salida docs/SOPORTE-OBJETOS-SALA-I06.json/.md.
- [x] **73/I-06.03 · rutas/ámbitos.** Nuevo test_i06_room_routes_gui.py/browser-i06-room-routes.mjs: Dose/final se mueven porGUI, UUID/cables/atributos se conservan, consultas/informes/avisos muestran rutas actuales. Otra cuenta autorizada; revocación impide lecturas y generación/consulta de resultados protegidos y no filtra por avisos. Un archivo ya descargado no se puede revocar retrospectivamente. Recarga/reinicio propios y negativos atómicos según alcance real.
- [x] **74/I-06.04 · ocupación.** Documentar y probar una ocupación por UUID lógico, dos cables externos sólo si usan puertos explícitos distintos; cambio de cara conserva ID/ocupación. Reusar carrera/constraints existentes y añadir foco Dose si falta. Separar expresamente I-07, sin simular continuidad entre dos puertos de un mismo objeto o radios Wi-Fi como bocas.
- [x] **75/I-06.05 · alcance sin aplazamiento inventado.** Contrastar PLAN contradictorio con contrato y decisiones vigentes. No se propone aplazar CRUD/conexiones externas de Dose/final. I-07 conserva decisión de terminales/pasos internos pendiente y sus pesos0. Si aparece una necesidad real de retirar alcance autorizado, pedir decisión expresa a Wascar; no asumirla del texto histórico.
- [x] **76/I-06.06 · criterio y cierre.** Revisor distinto contrasta cada checkpoint/criterio, pruebas nuevas y reutilizadas y guiones visibles. Sólo tras dictamen suficiente aplicar cinco créditos originales5/12, conservar .02/otras52tareas/criterios/pesos e integracióninstalada/aceptación. Actualizar continuidad/changelog, guías, ledger/configuración/generadores, comprobar conservación, secretos y manifiesto final.

## Archivos e interfaces

Coordinación: nuevos tests de soporte/ocupación en development/server/tests/test_i06_room_support.py; documentos/matriz/guía y evidencia evidence/s1-20261201/i06-072-076/. Paso73 independiente: sólo los dos archivos de test asignados y su subcarpeta routes73/. Revisor dueño sólo de review/. Los módulos comparten candidata/contrato por hashes, no una base o estado mutable. La entrada QA I04 persistente verificada puede reutilizarse sin iniciarla ni resetearla para sumar pruebas; su estado y claves siguen privados.

## Investigación antes de implementar

Lectura de contratos, fuente49, catálogos y evidencia C2room/62/I03/I04/I05 antes de escribir tests. PostgreSQL17 Constraints (https://www.postgresql.org/docs/17/ddl-constraints.html) sustenta inspección de UNIQUE/FK/checks; MDN403 (https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Status/403) distingue rechazo autorizado de falta de sesión y permite404 para ocultar recursos. Consultadas01.12.2026; no acreditan el producto por sí solas. Se reutilizan validadores/arneses y bibliotecas estándar existentes, sin nuevas dependencias/licencias o cambios de versiones. Ruling: la cláusula condicional75 no exige inventar un aplazamiento si se mantiene todo el alcance externo; ese dictamen se registra y se revisa. I-07 permanece abierto, no equivale a retirarlo de la primera entrega ni a declararlo resuelto.

Foco: AP BASE sólo endDevice en sala; plantillas no convierten tipo/ubicación silenciosamente; puerto UUID único en ambas caras; rutas actuales trasmove y revocación; datos propios literales e idiomas; ningún falso Pass manual o actualización deD.

## Excepción reproducida: traslado de AP físico

El foco nuevo sobre la candidata49 original falla con422/hardware_operation_unsupported al mover un U7 Outdoor independiente de sala. La corrección C# estrecha permite sólo id/roomId y conserva el perfil; seis de siete focos pasan, pero el traslado se revierte con422/compensation_journal_evidence_invalid. La regla049 rechaza todos los traslados con hardware_profile_key. Ambos intentos se conservan; ninguno cierra el caso.

Se amplía justificadamente esta tanda: migración **aditiva050**, sin editar049 ni sus componentes históricos, registro de esquema50 y publicación completa nueva. La guardia49 se conserva; la excepción sólo permite el efecto original de un endDevice físico independiente de sala con una fila modificada y sólo room_id/sort_order. No se desactiva el journal, no se permiten equipos de rack o montados ni cambios de perfil. Se añade foco de compensación y se repiten soporte, rutas/ámbitos y edición afectados sobre la candidata final fijada. La entrada QA local nueva debe usar esa candidata. Ningún instalador o VM se actualiza por este cambio.

Cierre técnico01.12.2026: cinco checkpoints acreditados tras revisión distinta; I-06.02 e I-07 conservados. Candidata50 local, sin instalación ni aceptación atribuida.
