# Paso34 · administración MFA por usuario

12.11.2026 · F-10.01. Continuación autorizada, base de aplicación25c6226 y metadatos del paso33 conservados. Workspace aislado existente; D y las instalaciones existentes se conservan. No instalar, operar VM, hacer commits ni publicar en esta tanda.

**Objetivo:** conciliar API/panel existentes de activar/desactivar/restablecer MFA con autoridad global vigente, contraseña/MFA exigidos, revisión/idempotencia, auditoría y protección del último administrador. Política vigente:45días para usuarios/técnicos/administradores de cliente; existentes desde activación persistida; global exento por ambas capacidades, sólo desactivación propia. Recuperación pending prevalece sobre exención.

## Investigación y decisión

Reutilizar `DECISION-MFA-GRACIA-45-DIAS-29-10-2026.md`, `MFA-DASHBOARD-GRACIA-45-29-10-2026.md`, resultados/revisión del dashboard29.10 y F0804/F0805, además de la implementación actual. Las fuentes oficiales ya consultadas para organizar métodos personales/administrativos se conservan en esas referencias; no se integra Entra ni una biblioteca nueva. No falta la función: sólo dos combinaciones positivas carecen de foco dedicado.

## Tareas y archivos

- [x] **1. Fijar contratos y versión explicada.** Preparar `docs/CONCILIACION-F10-GRACIA45-V4.md` y conservar el ledger v3 anterior completo. La propuesta v4 alinea título/criterio F10 y textos F10.03/.04 con la decisión confirmada; mantiene53IDs/280checkpoints/100puntos, todos los pesos y estados anteriores. No reinicia el plazo ni decide otra política.
- [x] **2. Cobertura acotada del comportamiento existente.** Crear sólo `development/server/tests/RackClick.Quality.Tests/MfaAdministrationClosureTests.cs`: reset propio con contraseña/MFA, revocación/pending y plazo preservado; disable administrativo de otra cuenta durante gracia, sin secretos/plazo nuevo y con replay/auditoría. Ejecutar con PostgreSQL17.11 nuevo, owner/runtime separados; reutilizar y repetir una sola regresión focal pertinente de administración/HTTP/último administrador, además de Node del adaptador. No afirmar fase roja de un defecto que no se ha reproducido.
- [x] **3. Contrastar panel e independencia.** Reutilizar la GUI probada y la invariancia de `MfaAccountPanel`/adaptador; revisar los cambios de encaje posteriores de `ServerApp`/`AdminUsers`. Sólo ejecutar el Browser existente si su laboratorio y artefactos actuales permiten hacerlo sin alterar controles. Dictamen distinto en `evidence/s1-20261112/f10-01-administracion/review/DICTAMEN.md`, incluyendo versión v4 y propuesta de1/2punto.
- [x] **4. Conciliar y cerrar.** Tras pruebas y revisión favorable, aplicar versión v4 explicada y únicamente F10.01 pending→done. Los pasos35–38 y hitos completos conservan su evaluación propia. Regenerar progreso→hoja maestra→plan numerado, comprobar estructura/pesos y QA personal intactos. Actualizar paso34, continuidad, CHANGELOG y evidencia; escanear selección sin secretos.

## Focos de revisión

- Administrar otra cuenta requiere `security.manage` global y sesión MFA; la exención propia exige además `systemhaus.manage`. Ámbito cliente/nombre de grupo no sustituyen ninguna condición.
- La desactivación durante gracia conserva fechas; el global puede desactivar su factor activo propio, pero nunca cancelar `enrollment_pending` por esa vía.
- Un reset propio debe revocar su propia sesión y exigir nuevo enrolamiento; el recibo no concede API ni revela QR/semilla.
- Idempotencia exacta/revisión/autoridad actual/auditoría se verifican sin enviar otra mutación tras incertidumbre.
- La modificación formal del ledger sólo corrige criterios incompatibles con una decisión ya confirmada. No retira negativos de lector/técnico/admin cliente, no mueve otros pesos/estados y no acredita F10.02–.05 por ejecutar sus pruebas como regresión.
