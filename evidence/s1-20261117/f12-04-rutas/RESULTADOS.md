# Paso47 / F-12.04 · resultados para revisión

17.11.2026. **F-12.04 completado técnicamente con revisión independiente favorable.** Criterio: revisión final acotada de SQL, texto hostil DOM/SVG/reportes, autorización de lectura y escritura, secretos y rol runtime sin DDL. Sin cambios de producto ni acceso a VM/D.

## Ejecuciones nuevas

| Ejecución | Resultado medido | Entorno y alcance |
|---|---|---|
| Python seleccionado | **26/26 PASS**, cero fallos/errores/omitidas | Kestrel HTTP Development + PostgreSQL17.11, fixture nuevo; autorización/CSRF/actor, clientes, jerarquía, conexiones, plantillas, CSV/print/SVG/HTML `.xls`, auditoría sin contraseña. |
| Quality seleccionado | **28/28 PASS**, cero omitidas | Diez casos puros de cabeceras y18 de InventoryDataAdministration con TestServer/PostgreSQL17.11 nuevo. DLL Qualitya545…, Server768…; no rebuild. |
| Node seleccionado | **64/64 PASS**, cero omitidas | Seis módulos de frontend/escape/reportes/auth-scope. No cuenta como navegador ni HTTP. |
| Edge/CDP | **Un escenario PASS, dos bloques, tres descargas SVG** | Navegador real con nombres hostiles/Unicode, XML pasivo y archivos exactos; rechazo de roles, reload/reinicio y cero alteración de nueve tablas/revisiones. HTTP local, no nuevo ensayo TLS. |
| Runtime productivo | **PASS:53 relaciones,9 protegidas,11 negativos SQLSTATE42501** | Generación SQL por Windows PowerShell5.1 desde el operador nativo exacto; DB48 nueva con owner/runtime distintos, login directo runtime. Siete privilegios comprobados individualmente por relación, diez controles de perfil, identificador inválido rechazado y missingRights=0. |
| Búsquedas complementarias | 53 sitios SQL revisados;297 coincidencias del escáner clasificadas | gitleaks8.30.1 en323 fuentes/artefactos seleccionados; exit10 conservado, cero secretos confirmados y cero pendientes. No prueba ausencia universal de secretos. |

Clústeres y procesos propios detenidos por los arneses. No se tocaron servicios, cuentas, almacenes de certificados ni snapshots de VM. Los archivos sanitizados contienen nombres de casos y resultados; respuestas con cookies/semillas/contraseñas, dumps, screenshots completos y logs quedan privados en `.local/f1204-20261117`.

## Identidad y reutilización

- Worktree existente `review/f09-05-20261112`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`. El árbol tiene cambios previos; HEAD por sí solo no identifica todos los bytes. Se contrastan las instantáneas644fuentes raíz/656worktree y76 evidencias selladas previas.
- Manifiesto de aplicación `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`.
- Servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`; frontend `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`;48migraciones.
- Quality privada a5458f81e343c90efa5c47276d291974b5b1a6d536dc41a681a864af121872fc, construida en45. No se modifica Quality original774… ni producto.
- Evidencia45 reutilizada: verificación `7346be80f2779bf60b88f6fd29a2ec7f7b6a78e8084c787b159f3a9b180b9951`:55casos,52conHTTP+3auxiliares. Evidencia46 `14c28fdd601a9db72e23f2243b14e6df51c5048abcf38b8d86a25974c5a61304`:3recorridos/16bloques TLS/Windows reales, con observación del arnés conservada. No sumarlos como ejecución nueva.

## Incidencias de los arneses, sin esconder intentos

1. El import inicial de `pg_support` falló antes del laboratorio; se usó el import normal. No fue defecto del producto.
2. El envoltorio nuevo buscaba `result.json`, pero el arnés GUI existente escribe `fixture.json`. Su ejecución ya había terminadoPASS/exit0. Se leyó y contrastó ese archivo y el `browser.json` existente; no se repitió el escenario ni se convirtió un reporte ausente en evidencia.
3. Primera sonda SQL: `hardware_definition` no tiene columna `id`; dio42703. Segunda: el DELETE sobre la vista agregada witness dio un rechazo estructural, no42501. Se conservaron ambos intentos sin contarlos. La sonda final usa `profile_key` real y la tabla `app_mfa_rotation_witness`; los permisos de la vista se comprueban individualmente. Los once negativos finales rechazan por42501.
4. Se detectó un límite de un test antiguo: `has_table_privilege(...,'SELECT,INSERT,UPDATE,DELETE')` sólo comprueba alguno, no todos. El test histórico no cambió; la sonda nueva usa el generador productivo y un privilegio por consulta. No se declara un defecto de privilegios del producto.

## Reproducción y alcance

Los tres `REPRODUCIR-*.py` son copias archivadas del arnés final para revisar la selección y los comandos. **No se ejecutan directamente desde evidence**: derivan ROOT de su ubicación. Los originales ejecutados se encuentran en `C:\RackClick_SVR\.local\f1204-20261117\run_checks.py`, `runtime_profile.py` y `static_review.py`. Requieren esa estructura privada, la candidata y el toolchain local ya fijados; no se promete ejecución desde un clon limpio. Cada modo de pruebas crea laboratorio propio. La revisión usa `MATRIZ.md`, `SQL-INVENTARIO.json`, resultados JSON por modo y `RUNTIME-PRIVILEGIOS.json`. No copiar/ejecutar estos scripts para operar sobre una instalación existente.

No se encontró un defecto de producto reproducido dentro del alcance revisado. No se instala un SAST nuevo, ni se anuncia auditoría universal, cobertura exhaustiva de todas las rutas/roles, pentest o adopción de Wascar. TLS/Windows nativo se acredita por46, con su exit1 y flagsfalse preservados; no mediante los arneses de Development o DI de47.

El control F12.04 pesa0. Si la revisión es favorable, sólo ese checkpoint podrá pasar a done: índice del cierre restante **2699/84 =32,13/100 sin incremento**; no es un porcentaje global nuevo de producto. F12.05 y aceptación final siguen pendientes.

[Dictamen independiente](review/DICTAMEN.md). Cierre técnico de47; F12.05 y adopción siguen pendientes.
