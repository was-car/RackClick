# Paso 40 · reautenticación por familias · plan de implementación

16.11.2026 · F-11.02. **Objetivo:** las operaciones inciertas, usuarios/contraseña/estado/sesiones, favoritos, plantillas, preferencias y paletas completan el coordinador MFA y sólo continúan como el actor original. Se conserva D. Es continuación autorizada, no otro piloto ni una decisión nueva de política.

**Arquitectura/decisión:** reutilizar las12 entradas de reauth y el `api.login(): Promise<Session>` aprobado en39. No crear otra abstracción ni sustituir guardias por una biblioteca. Añadir únicamente la entrada local que falta en alta de usuarios, usando clases y mensajes EN/DE/ES existentes. La reauth recupera autorización/lista/intención; nunca reenvía automáticamente la escritura. Los recorridos completos de borradores/journal/segunda sesión y el cierre visual integral corresponden a41–43.

**Tecnologías:** React RC9 y TypeScript existentes, Node24.21.0/esbuild0.25.10, Edge, ASP.NET Core10 y PG17.11 de laboratorio nuevo. Sin versiones/dependencias/SQL nuevos.

## Investigación previa y alcance

Mapa de lectura distinto:13 `api.login` en fuentes,1login inicial y12reauth. Todas esperan el mismo coordinador; no hay bypass demostrado por familia. Falta entrada local en `AdminUsers`: sólo texto de volver a entrar. Los negativos anteriores de APIs/actor y navegadores por contraseña se reutilizan con su alcance; no prueban callbacks con202 pendiente. El `userStatus` sin guardia posterior y las diferencias de lifecycle se registran para41 salvo fallo inseparable reproducido.

Fuentes: código actual y [F11.01](PASO-039-COORDINADOR-AUTENTICACION.md); [primer flujo MFA y13consumidores históricos](MFA-GUI-PRIMER-FLUJO-27-10-2026.md); [OWASP Authentication: reauth y sesiones](https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html). La nota de OWASP orienta reauth, no cambia gracia45/exención confirmadas ni obliga a instalar una dependencia.

## Archivos, tareas y comprobación

- [x] Capturar fuentes/ledger/QA y estado Git en el worktree existente. Conservar33–39 y paquetes20; no commits/push/VM/SCM.
- [x] Crear `development/frontend/tests/reauthentication-families.test.mjs`: invocar los manejadores reales extraídos con RackClickApi real,202/verify/me; comprobar pausa, mismo actor, cancelación y otro actor para12familias existentes y alta. No confundir este arnés de callbacks con montaje React/navegador. Ejecutar primero sobre referencia; el alta ausente debe fallar, no inventar defectos en las otras familias.
- [x] Modificar sólo `development/frontend/src/AdminUsers.jsx` para reauth local tras401/actor_changed: contraseña separada y efímera, mismo actor y scope, lectura actual de permisos/lista/journal, conservación de intención y ninguna alta automática. Añadir textos EN/DE/ES y selectors accesibles; no rediseñar panel ni cambiar los12callers si sus negativos pasan.
- [x] Añadir `development/frontend/tests/browser-mfa-reauthentication.mjs` y un Fact en `MfaBrowserGuiTests.cs` reutilizando su laboratorio/host runtime restringido. Edge real: alta pendiente con sesión expirada→reauthMFA→consulta explícita original; preferencias expiradas→reauthMFA→intención recuperada sin escritura automática. BuildQuality con servidor intacto y binlog privado; frontend privado nuevo sin tocar20. Guardar hashfrontend antes del navegador esta vez.
- [x] Una regresión Node final y pruebas afectadas/Edge en PG nuevo. Revisión independiente distinta de implementación; corregir bloqueantes antes de acreditar sólo F11.02 con1/2existente.
- [x] Actualizar evidencia, QA planned/guía, CONTINUIDAD/CHANGELOG y metadatos/plan generado, pesos/v4 intactos. Próximo41/F11.03; no declarar todoF11 ni instalar/publicar la variante privada.

## Focos de revisión

Desafío pendiente/cancelado o de otra cuenta no habilita continuación. El alta conserva el identificador original y no guarda contraseñas en diario; completar MFA sólo permite consultar/reintentar por acción explícita. Actor/generación de una vista anterior no actúa sobre otra; si el callback salió de contexto, no recarga ni aplica datos. Contraseña del operador separada de la del usuario nuevo; permisos nuevamente leídos del servidor. Pruebas extraídas declaran sus seams, pruebas Edge y PG declaran DI/HTTP y no afirman token Windows/TLS. D, estado nativo y QA personal preservados.
