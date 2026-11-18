# Paso 39 · coordinador de autenticación antes de entregar Session

16.11.2026 · F-11.01. Continuación autorizada, worktree existente con33–38preservados. D, VM, servicios y entregas20 se conservan. Sin commits, push ni despliegue. Implementa el coordinador, revisa una persona distinta.

**Objetivo:** login, enrolamiento, verificación y recuperación terminan antes de entregar una `Session` válida a la GUI. No ampliar a todas las familias de reauth/borradores de F11.02/.03 ni rediseñar RC9.

**Base:** el coordinador ya existe en `api.ts`, `ServerApp` y `MfaChallengeForm`; el resumen mutable de F11 está obsoleto. Reutilizar los recorridos, guardias de generación y recuperación existentes. Corregir únicamente defectos reproducidos del contrato final.

## Investigación y decisión

Se revisan los puntos3/QA11, F08 y F10, sin confundir transporte nativo de Demo50 con coordinador React. `Secrets.Csrf(token)` y los endpoints actuales devuelven el mismo CSRF ligado a la cookie tanto al finalizar autenticación como en `/me`; no hay rotación de CSRF en esa lectura. El fixture de `api.test.mjs` que usa `first/fresh` no reproduce ese contrato del servidor.

Fuentes primarias: [OWASP CSRF, vinculación del token a sesión](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html) y [MDN Fetch](https://developer.mozilla.org/en-US/docs/Web/API/Fetch_API/Using_Fetch), además del código C# vigente. No se añade dependencia ni se sustituye autenticación. Usar igualdad del CSRF final y `/me.csrf` para rechazar una cookie sustituida durante el relevo; no comparar nombres escritos que el servidor puede normalizar. Validar la estructura declarada de Session, sin imponer nuevos formatos UUID ni catálogo cerrado de capacidades.

## Tareas y propiedad

- [x] Guardar hashes/copias de `api.ts`, `api.test.mjs` y fuentes dependientes. Contrastar evidencia previa antes de modificar producto; registrar la preparación de pruebas y sus límites.
- [x] Crear `development/frontend/tests/authentication-coordinator.test.mjs`: cuatro flujos con `/me` diferido, positivos y CSRF de otra sesión; Session malformada; cancelación/login nuevo mientras espera. Ejecutar sobre referencia sin corregir y conservar negativos reales.
- [x] Corregir sólo `development/frontend/src/api.ts` en `validateSession` y `completeAuthentication`. Ajustar únicamente el fixture histórico de login de `api.test.mjs` a la forma/CSRF que devuelve el servidor, manteniendo las aserciones. Verde focal y una regresión Node pertinente sobre fuentes finales.
- [x] Construir frontend de laboratorio nuevo sin sobrescribir distribución20/dist adoptada. Primero reproducir el `app.js` de20 desde las fuentes anteriores; después compilar con la misma configuración y el cambio acotado. Ejecutar GUI real de enrolamiento/verificación y recuperación con PG nuevo/Edge, claves sólo DI. No presentar el nuevo frontend como instalador ni activar QA nativa.
- [x] Revisión independiente con negativos y cierre. Conciliar sólo F11.01 con1/2existente, actualizar estado mutable obsoleto de F11 sin nuevo baseline. Documentar fuentes, diff, pruebas, manual/QA y límites; regenerar plan/progreso y escanear selección. D y resultados personales intactos.

## Focos de revisión

No hay autoridad antes del factor y `/me`; recuperación sólo sustituye desafío. `/me` debe corresponder a la sesión que acaba de completarse. Sesiones incompletas o permisos con tipos incorrectos no se instalan. Generaciones canceladas no adoptan respuestas tardías ni borran una autenticación posterior. Errores de relevo fuerzan reinicio explícito, sin POST automático ni exposición de material. La comprobación del actor original de cada operación pertenece a40–41, no se declara terminada aquí.
