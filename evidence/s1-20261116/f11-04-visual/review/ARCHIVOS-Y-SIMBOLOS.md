# Archivos y símbolos consultados · revisión independiente F-11.04

16.11.2026. Base operativa: worktree `25c6226e0c82696e496e483e506035cd7cade4fa`, cambios33–41 preservados. Revisor distinto del implementador. Lectura de producto; escritura sólo en esta carpeta y `.local/f1104-review/`. No constituye trece recorridos montados en navegador.

## Contexto y límites

- `C:/RackClick_SVR/AGENTS.md`, AGENTS del worktree, perfil detectado `C:/RackClick_SVR/.codex/agents/ux.toml`.
- `docs/EQUIPO-Y-SKILLS.md`, `BRIEFING-MAESTRO.md`, cabecera vigente de `CONTINUIDAD-CODEX.md`, criterios visuales de `ACEPTACION.md`, planes F1101/F1102/F1103.
- `docs/PLAN-CIERRE-RACKCLICK.json`: criterio literal F-11.04 y separación de F-11.05. La revisión no modifica estados/pesos ni asigna porcentaje global.
- Evidencias39–41: resultados, matrices, dictámenes, manifiesto frontend41 e integridad41. Se sellan52archivos existentes con SHA256 para comprobar que esta revisión no los altera.

## Fuentes de interfaz

| Archivo en development/frontend/src | Símbolos/zonas contrastadas |
| --- | --- |
| `ServerApp.jsx` | `MfaDialog`, `Language`, `Settings`, `IRClientNavigation`, `IRClientsHome`, `errorText`, `NameDialog`, `login`, `completeMfa`, `cancelMfa`; títulos, labels, clases y apertura de paneles. |
| `MfaChallengeForm.jsx` | `AuthenticatorQr`, `MfaChallengeForm`, `fail`, `beginEnrollment`, `submit`, `cancel`; nombres accesibles, ayudas, errores, foco, recuperación y reemplazo del desafío. |
| `AdminUsers.jsx` | `adminWords`, `reauthenticate`, `authenticationForm`; alta y espera de readiness, contraseña separada del operador. |
| `AdminUserPassword.jsx` | `passwordWords`, `AdminUserPassword`, `login`; reauth, labels y estados. |
| `AdminUserState.jsx` | `stateWords`, `AdminUserState`, `login`; reauth, labels y estados. |
| `AdminUserSessions.jsx` | `sessionWords`, `AdminUserSessions`, `login`; reauth, labels y estados. |
| `AdminSectionNavigation.jsx` | `adminNavigationWords`, `adminNavigationSections`, `AdminSectionNavigation`; ruta real e IDs de paneles. |
| `OperationDialog.jsx` | `inventoryError`, `Fields`, `OperationDialog`, `authenticate`; modal, recuperación, labels y errores. |
| `InventoryPanel.jsx` | toolbar de apertura (226), avisos pendientes, composición de diálogos (237). |
| `InventoryCatalogDialog.jsx`, `InventoryCatalogBrowser.jsx` | `InventoryCatalogDialog`, `InventoryCatalogBrowser`; ruta hasta favoritos y composición original. |
| `InventoryCatalogFavorites.jsx` | `useCatalogFavorites`, `authenticate`, `InventoryCatalogFavorites`; sección y controles. |
| `InventoryPrivateTemplates.jsx` | `usePrivateTemplates`, `authenticate`, `PrivateTemplateRecovery`, `InventoryPrivateTemplates`; diálogo, recuperación y entrada al editor. |
| `InventoryPrivateTemplateEditor.jsx` | `useConfigurationRequests`, `authenticate`, `ConfigurationRecovery`, `InventoryPrivateTemplateEditor`; apertura y formulario de reauth. |
| `InventorySharedTemplates.jsx` | `useSharedTemplates`, `authenticate`, `InventorySharedTemplates`; apertura y formulario de reauth. |
| `UserPreferences.jsx` | `useUserPreferences`, `authenticate`, `UserPreferenceStatus`; cabecera, pendientes y recuperación explícita. |
| `UserPortColors.jsx` | `useUserPortColors`, `authenticate`, `UserPortColors`; diálogo/paleta, labels de color y reauth. |
| `UserCategoryColors.jsx` | `useUserCategoryColors`, `authenticate`, `PersonalPalette`, `UserCategoryColors`; pestañas, nombres de parejas, botones y reauth. |
| `api.ts` | tipos `Session`/`MfaChallenge`, `completeAuthentication`, `recoverMfa`; generación y propósito de reemplazo para interpretar los títulos, sin nueva revisión de seguridad. |
| `inventory-choice-labels.ts` | `inventoryEntityOption`, `inventoryOptionLabel`; nombres de usuario/inventario se marcan literales y no se traducen por coincidencia de claves. |

Diccionarios leídos/sondeados: `words`, `mfaWords`, `mfaRecoveryWords`, `mfaAccountWords`, `inventoryWords`, `favoriteWords`, `privateTemplateWords`, `configurationWords`, `sharedTemplateWords`, `userPreferenceWords`, `userPortColorsWords`, `userCategoryColorsWords`, `operationStatusWords`, `adminWords`, `passwordWords`, `stateWords`, `sessionWords`. Paridad de claves/no vacíos es una comprobación estructural; no acredita por sí sola toda corrección lingüística ni toda la aplicación.

## Invariancia y QA

`development/frontend/build.mjs` (`adopted` y composición CSS/vendor), `generated/rc9.jsx`, `src/server.css`, `src/mfa-login.css`, cuatro archivos de `src/vendor/`. Referencia adoptada: `evidence/integrated-source.jsx`, `src/integrated.css`, React y ReactDOM, verificados contra su manifiesto local. No se ejecuta build ni se extrae/adapta otro RC9.

`docs/QA-CASOS-WASCAR.json`: QA181–183 y futuras entradas42. `GUIA-QA-WASCAR.html`; `tools/windows/qa_guide.py`: `render`, `generate`, `guide_path`, código `paint`/`persist`, export/import y clave estable de observaciones. La lectura comprueba que cambiar la huella de un caso indica repetirlo y conserva sus notas; no se abren datos personales de Wascar.

Referencia auxiliar: [Web Interface Guidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md), consultada16.11.2026 mediante skill `web-design-guidelines`. Se aplica proporcionalmente a labels, semántica, foco, mensajes y contenido visible del encargo; no autoriza rediseñar RC9 ni añade dependencias. Skill de verificación final leído antes del dictamen.
