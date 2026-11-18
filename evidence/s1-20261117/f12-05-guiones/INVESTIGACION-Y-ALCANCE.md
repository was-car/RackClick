# Investigación y alcance · F12.05

17.11.2026. Se leyeron el criterio congelado, continuidad47, registros de candidata44, matrices45/46, revisión47 y los casos QA181–186. Se comprobó el worktree existente antes de editar. La rama no identifica por sí sola el árbol: se conservan los hashes previos y los de los artefactos.

Se reutiliza la investigación oficial vigente de46/47: [Npgsql y parámetros](https://www.npgsql.org/doc/basic-usage.html), [XSS ASP.NET Core10](https://learn.microsoft.com/en-us/aspnet/core/security/cross-site-scripting?view=aspnetcore-10.0), [privilegios PostgreSQL17](https://www.postgresql.org/docs/17/ddl-priv.html), [texto/HTML React](https://react.dev/reference/react-dom/components/common#dangerously-setting-the-inner-html) y [semántica de comprobación de privilegios](https://www.postgresql.org/docs/17/functions-info.html). No se abre otra investigación de implementación: el trabajo actual es conciliar evidencia y guiones de bytes ya revisados. No se incorpora código externo, versión, biblioteca o dependencia; por ello no hay una nueva decisión de licencia o mantenimiento de módulos.

Las decisiones de Wascar sobre custodia y gracia45/exención global siguen vigentes. Las etiquetas visibles se contrastan con `ServerApp.jsx`, `MfaChallengeForm.jsx`, `MfaAccountPanel.jsx`, `mfa-words.ts`, `mfa-account-words.ts` y los guiones de reautenticación existentes. No se inventa un menú estilo Entra ni se modifica RC9.

**Decisión de alcance:** cumplir F12.05 mediante un guion y registro complementarios actuales, el contraste fresco de sellos/identidades y una revisión independiente del conjunto44–48. No reescribir evidencia antigua, modificar el ZIP congelado, crear un instalador o activar MFA en QA para satisfacer un control que exige revisión *antes* de habilitarlo. Los casos planned siguen así. La instalación/integración y la aceptación de Wascar no se dan por hechas.

Reutilizar55casos de45,3recorridos de46 y las pruebas de47 por sus identidades no suma ejecuciones nuevas. La observación de raíces/exit1 de46 y la limitación menor de reproducción de47 permanecen explícitas. No es necesario repetir suites, acceder aVM o leer credenciales para este cierre documental.

Las primeras lecturas buscaron dos nombres de archivo supuestos (`mfa-challenge-words.ts` y `REGISTRO-MAESTRO.json`); no existen. Se localizaron `mfa-words.ts` y los registros generados mediante el índice/archivos reales. No se crearon sustitutos ni hubo efecto de producto o prueba fallida por esas lecturas.
