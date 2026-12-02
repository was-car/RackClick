# Plan de ejecución · I03 / pasos59–63

30.11.2026. Encargo autorizado de Wascar: continuar59,60,61,62y63, conservar D y reutilizar evidencia antes de implementar. El plan ejecuta los criterios congelados de `PLAN-CIERRE-RACKCLICK.json`; no crea un piloto, alcance o pesos nuevos.

## Objetivo y restricciones

Cerrar técnicamente la matriz de conector/cara/rol/PoE en fuentes integradas, con pruebas identificadas, persistencia y revisión distinta. Mantener la RC9 adoptada, la GUI aprobada, IDs/ámbitos/cables, SQL parametrizado y runtime PostgreSQL restringido. No inferir compatibilidad de medio/transceptor, circuitos internos ni suministro. Sin acceso a D/VM/QA personal, despliegue, instalación o publicación. Fuentes/artefactos anteriores se conservan por hash; diagnósticos y credenciales nuevas quedan en `.local/`.

## Orden y archivos responsables

- [x] **59/I-03.02 · soporte/rechazo/límite.** Perfil de red: `docs/I03-SOPORTE-RECHAZOS-Y-LIMITES.{md,json}` y `evidence/s1-20261130/i03-02-soporte/`. Consume matriz58 y reglas actuales. Produce tabla finita genérico/hardware/template con evidencia exacta y límites, sin una matriz física inventada. Primero21controles CLR y foco Node pertinentes, usando DLL ya pinada sin build.
- [x] **60/I-03.03 · grupos y roles.** QA: nuevo `development/server/tests/test_i03_group_role_matrix.py`, laboratorio privado y `evidence/s1-20261130/i03-03-grupos-roles/`. Consume DLL49 y fixtures existentes. Produce pruebas de `gn` repetidos/gruposUUID, conservación al editar y revalidación de roles/enlaces, con igualdad de filas/revisión/auditoría/operación ante rechazo. Preparación paralela; ejecución tras el resultado59.
- [x] **61/I-03.04 · presupuesto.** QA distinta del autor del producto: `docs/I03-PRESUPUESTO-POE-COBERTURA.md`, posible nuevo foco Node y `evidence/s1-20261130/i03-04-poe/`. Reutiliza helper y tests actuales. Contrasta null/0/igualdad/exceso, decimales, heterogéneos/desconocidos, OFF/AC, sin nueva regla de suministro. Se ejecuta tras60.
- [x] **62/I-03.05 · candidata final del bloque.** Coordinador: snapshot privado coherente49 con servidor/frontend/SQL/dependencias pinados; GUI real sobre PostgreSQL nuevo, usando arneses existentes/adaptaciones nuevas separadas. Frontal/trasera/auto, IDs y cables, recarga/segunda sesión, persistencia al reiniciar su proceso y negativos atómicos. Si falta cobertura por tipo/preset, añadir sólo ese foco. Registrar límites de laboratorio frente a instaladorWindows/adopción.
- [x] **63/I-03.06 · cierre.** Revisor independiente de los autores anteriores: `evidence/s1-20261130/i03-059-063-cierre/review/`. Contrastar cada criterio, casos y hashes. Coordinador concilia sólo los checkpoints acreditados, documentación/guías pertinentes, escaneo, métricas y manifiestos. No convertir un rechazo en un positivo ni pruebas históricas en ejecuciones nuevas.

## Foco de revisión

1. Mezclar la política legacy amplia con hardware/modelos fijos o ampliaciones recientes: clasificar por ruta, no sólo por nombre de conector.
2. Números `gn` iguales en dos grupos del mismo tipo: seleccionar IDs/grupo y conservar todas las filas no afectadas.
3. Rol nuevo incompatible en el segundo elemento de un lote: rollback íntegro, sin soltar/desplazar cables.
4. Watts desconocidos frente a cero y decimal en el límite: contraste exacto, avisos honestos y OFF/AC excluidos; documentar cualquier ruta que imponga una restricción preexistente.
5. Cara explícita frente a automática, hardware frente a genérico, recarga/otro usuario/reinicio: misma identidad/ocupación, sin terminales inventados ni éxito antes del commit.

No se amplía implementación por inercia. Ante un fallo nuevo: conservar reproducción, contrastar causa/contrato, corregir mínimamente y ejecutar el negativo y una sola regresión pertinente. Los recursos de laboratorio propios se detienen al terminar; no se borran evidencias o cachés existentes.

Cierre30.11.2026: los cinco checkpoints técnicos cumplen su criterio con dictamen distinto. Límites, pruebas y contabilidad en `PASOS-059-063-MATRIZ-CONECTORES-CARAS-POE.md`; sin adopción, instalación, D o QA personal.
