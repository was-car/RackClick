# F-11 · matriz del cierre conjunto

16.11.2026. Criteriov4 conservado: «Login y cada familia de reauth completan factor para mismo actor, conservan borrador y recuperan respuesta sin duplicar; navegador/ENDEES revisados antes de habilitar QA».

## Fronteras comunes

| Condición | Fuentes y evidencia reutilizada | Contraste conjunto43 y límite |
| --- | --- | --- |
| No entregar sesión al recibir un desafío | `api.ts`, `completeAuthentication`, coordinador39 y sus negativos | Login/enroll/verify en Edge, TOTP inválido, recarga de desafío y API sin sesión. Sesión final y `/me` con CSRF ligados. |
| Recuperación no abre API antes de nuevo factor | `MfaRecoveryHttpTests`, `browser-mfa-recovery.mjs`, coordinador39 | Fact final43 sobre appf46d: generar códigos, canjear uno y completar otro autenticador. No prueba pérdida/restore de claves Windows ni acepta por sí solo todaF08. |
| Actor/generación/CSRF y respuestas tardías | `api.ts`, `authentication-request-scope`, `foundation-auth-scope`, revisiones39/41 y correcciónR01 | Regresión final1395tras el negativo específico43: limpieza manual de logout obsoleto no borra una nueva sesión, ni siquiera del mismo actor con CSRF distinto. Conserva rechazo sin reemplazo. |
| Borrador e intención compacta | Diarios y callbacks de13entradas, matriz41 | Identidad/UUID/revisión/contenido permitido persisten; contraseñas/TOTP/blueprints no se almacenan. Borrador sin enviar se conserva mientras la vista sigue abierta; cancelar/cerrar explícitamente puede descartarlo. |
| Pérdida de respuesta y segunda sesión | `browser-auth-recovery-context.mjs`, pruebas41 | Fact nuevo43: pérdida después del commit, recarga real IndexedDB, A2 con MFA ve dato/revisión, consulta recibo sin POST; B no ve/borra/envía intención deA, actorforjado409; regresoA+MFA conserva notRecorded y sólo reintenta explícitamente el mismoUUID/cuerpo/revisión una vez. |
| Aspecto, idiomas y teclado | Diccionarios/CSS/RC9 invariantes,42/capturas y dictamenUX | Fact nuevo43 EN/DE/ES, nombres literales,1280/390/360/320, modal anidado, Escape repetido y retorno de foco. No toda paridadRC9, revisión lingüística integral, WCAG global u otros motores. |
| Guía con disponibilidad real | Catálogo13entradas, QA181–186 y guía42 | Fact nuevo43 con perfil sintético: planned no disponible, exportar/importar conserva notas/versiones/casos retirados, rechazo de importación inválida. No se lee almacenamiento deWascar. Guía/catálogo sin cambios43. |

## Las13entradas, sin multiplicar pruebas de navegador

Todas usan `api.login` y el coordinador común, con comprobación posterior del actor antes de recuperar su contexto. La cobertura específica de cada callback se conserva por hash y por la regresión final1395. Las cinco pruebas Edge son escenarios transversales; **no se presentan como13recorridos montados**.

| Entrada | Fuente y comprobaciones específicas | Alcance de navegador43 |
| --- | --- | --- |
| Systemhaus/cliente | `ServerApp/NameDialog`; diario durable, espera, A→B→A, ref propio y cancelación capturada | Nombre/modal anidado y MFA en tresidiomas; sin escritura automática. |
| Operación incierta de inventario | `OperationDialog`, `inventory-api`; contexto/recurso/actor, estado incierto conservado y limpieza de logout ligada a actor+CSRF | Seis negativos/controles nuevos sobre callback literal+APIreal; coordinador común en navegador, no recorrido montado específico de esta carrera. |
| Alta de cuenta | `AdminUsers`, `admin-users`; scope, readiness, contraseña efímera separada, consulta original | MFAreal, borradorUnicode preservado, sin creación automática; carga inicial y sesión distinta. |
| Contraseña de cuenta | `AdminUserPassword`; scope actor/API, lock propio y barreras tras journal/login/recibo | Coordinador común; callbacks y contratos, no navegador específico43. |
| Estado de cuenta | `AdminUserState`; mismas barreras y no cambio bajo scope sustituido | Igual alcance acotado. |
| Sesiones de cuenta | `AdminUserSessions`; sesión seleccionada/diario/consulta tardía aislados | Igual alcance acotado. |
| Favoritos | `InventoryCatalogFavorites`; journal/actor/cliente, barreras prePOST/finish | Contratos actuales y antecedentes por contraseña, sin nuevo navegador de esta familia. |
| Plantillas privadas | `InventoryPrivateTemplates`; journal, rename y API/actor vigentes | Igual alcance; conservar negativos históricos de rename. |
| Configuración privada | `InventoryPrivateTemplateEditor`; payload efímero, scope y consulta | Tras recarga sin `state.memory` no se reconstruye contenido ni se habilita reintento; consultar/cancelar original. |
| Plantillas compartidas | `InventorySharedTemplates`; scope actor/API y reauth dentro de vista | Callbacks/contratos; no montado específico43. |
| Preferencias | `UserPreferences`; diario propio y solicitud inmutable | ReauthMFA, pérdida postcommit, recarga real, A2/B/regresoA y reintento explícito único. |
| Colores de puertos | `UserPortColors`; journal y scope propios | Contratos de paletas y coordinador común; no navegador específico43. |
| Colores de categorías | `UserCategoryColors`; journal y scope propios | Igual alcance acotado. |

## Hitos y dependencias

La definición sigue confirmada. Se propone cerrar implementación, pruebas técnicas y revisión independiente del **alcance técnico F11**, con cincoFacts sobre los bytes finales y reutilización de regresión/callbacks. F07/F08/F10 conservan sus propios estados e integración/aceptación: este cierre no los amplía por analogía.

`integrated_current_candidate` y `target_acceptance` permanecen **pending**: el frontendf46des privado y la edición20 contiene app035. No se habilitan QA181–186 ni se declara aceptación deWascar por un laboratorio. El siguiente44/F12.01 fija el conjunto completo aplicación/SQL/frontend/dependencias/operadores y separa explícitamente proveedor sintético de custodia productiva. No requiere intervenir enD.

La copia de raíz conserva su composición anterior aData20; sólo recibe la línea corregida deOperationDialog y eltest nuevo, sin atribuirle la compilación/interfaz completa del árbol aislado. Se registran los hashes por árbol sin sustituir código ajeno.
