# Dictamen independiente · F-12.04 / paso 47

17.11.2026. Revisor: agente `rackclick_security`, distinto del autor de la evidencia/producto. Encargo del coordinador: sólo revisión y estos archivos; sin cambios de producto, SQL, ledger, paquetes, VM, servicios o credenciales. Se consultaron AGENTS.md, BRIEFING-MAESTRO, el perfil security detectado, EQUIPO-Y-SKILLS y los documentos/evidencias asignados. Se aplicó verificación antes del cierre.

**Dictamen favorable acotado: F-12.04 cumple su criterio literal para la candidata fijada.** No se observó un defecto de producto bloqueante en el subconjunto revisado. Es una revisión por familias y auxiliares compartidos con negativos archivados e integridad contrastada; no certifica todas las rutas o permisos. El coordinador decide el cambio de estado; esta revisión no edita la contabilidad, no acredita F-12.05, adopción ni porcentaje global.

## Identidad y comprobaciones propias

Worktree `review/f09-05-20261112`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, árbol previamente sucio. Se compararon hashes, sin revertir trabajo ajeno:

- Servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`; frontend `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`; manifiesto `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`.
- Las 76 entradas del manifiesto y las 48 migraciones coinciden; las migraciones también coinciden con las fuentes del worktree.
- 644 fuentes raíz, 656 worktree y 76 evidencias previas mantienen sus hashes. Se repitió la comprobación después de Node. Catálogo y guía QA de ambos árboles coinciden con sus copias previas.
- Los 18 archivos/53 sitios del inventario SQL y las 323 entradas seleccionadas del escaneo coinciden con sus hashes. Se contrastaron los 297 contextos sanitizados: 286 identificadores públicos del catálogo, una comparación de perfil y diez asignaciones dinámicas de CSRF. Se conserva **exit10**, no se declara scanner0. Cero secretos confirmados/pendientes dentro de esa selección clasificada; no ausencia universal de secretos.

## Archivos y símbolos consultados

Rutas relativas al worktree; `VERIFICACION.json` registra hashes y símbolos individuales. Lectura de fuentes parcial y dirigida:

| Fuentes | Símbolos y conclusión trazada |
|---|---|
| `Program.cs`, `PostgresStore.cs`, `PostgresStore.Authentication.cs`, `AdminUsers.cs` | Middleware Host/HTTPS/Origin/sesión/CSRF; `Command`, `Can`, `RequireCurrentSession`, `Session`, `AuthenticateCore`, `LoginOutcome`, `RequireSecurity`, `RejectReportOperation`. Parámetros SQL, desafío separado de sesión, concesiones por house/usuario/cliente, revalidación y errores sin body/SQL/token. |
| `InventoryStore.cs` | `Cmd`, `Row`, `Snapshot`, `ReadAuthorizedSnapshot`, `Execute`, `Apply`, `Hierarchy`. `Apply` admite tipos literales; tablas/columnas de jerarquía proceden de ese dispatch y switches internos. IDs/nombres/JSON son parámetros. Lectura revalida sesión/ámbito; escritura comprueba autorización antes del replay. |
| `InventoryDataAdministration.cs`, `Archive.cs`, `Cancellation.cs`, `Endpoints.cs` de esa familia | `DataAuthority`, `DataKeys`, `ParseInventoryData`, `InsertInventoryData`, `ExecuteInventoryData`, `InventoryDataOperation`, `CancelInventoryData`, `Actor`. Mapping cerrado de ocho colecciones; filas como `@rows` jsonb; actor/sesión y capacidades globales en lectura/escritura/recibo/cancelación. El archivo de inventario excluye tablas de seguridad. |
| `InventoryPrintableReports.cs`, `InventoryRackSvgReports.cs`, `InventoryReports.cs`, `InventorySpreadsheetReports.cs`, `InventoryRc9ExcelReports.cs` | `PrintableWriter.Text` usa HtmlEncoder; SVG usa XmlWriter para texto/atributos; CSV protege celdas y fórmulas; XLSX escribe inlineStr; HTML.xls escapa texto y atributo `x:str`. CSP complementa el escape. |
| `InventoryRackSvgExport.jsx`, `inventory-rack-svg.ts` | JSX presenta nombres como texto; contrato SVG con tags/atributos pasivos cerrados, validación de metadatos/bytes/hash y descarga Blob tras confirmación actual. |
| `tools/windows/RackClick.Instance.ps1`, `RackClick.Stage.ps1` | `Get-InstanceCatalogTables`, `Get-InstanceRuntimeGrantsSql`, `Get-InstanceMissingTableRightsSql`, `Get-StageServerFileCount`: roles internos validados por regex, esquema cerrado; runtime recibe DML y SELECT exclusivo para catálogo/witness; recuperación privada revocada. Se leyó el generador productivo, no se sustituyó por el helper histórico. |
| Tests Node de SVG/auth-scope y `InventoryDataAdministrationTests.cs` | Se leyeron la selección Node y aserciones representativas de permisos/CSRF/contrato cerrado/revocación/esperas. Quality sólo se contrastó como evidencia archivada. |

## Pruebas ejecutadas realmente por este revisor

Se ejecutó Python 3.12 con `-B` por stdin para comparar hashes, contabilidad, contextos del escáner, resultados y privilegios. Las 29 comprobaciones registradas pasaron. Sobre `RUNTIME-PRIVILEGIOS.json` se recomputaron **371 celdas (53 relaciones × 7 privilegios)**: nueve protegidas sólo SELECT y las demás con SELECT/INSERT/UPDATE/DELETE; ningún TRUNCATE/TRIGGER/REFERENCES. Los diez controles del perfil y once rechazos42501 de la ejecución archivada son coherentes con el generador y el arnés leído. Esto es contraste estructural propio, no una nueva conexión PostgreSQL.

Comando propio, en `development/frontend`:

```
C:\RackClick_SVR\.local\node-v24.21.0-win-x64\node.exe --test --test-reporter=tap tests/inventory-rack-svg.test.mjs tests/foundation-auth-scope.test.mjs
```

**29/29 PASS, exit0, cero fallos/omitidas.** Son pruebas Node de contratos SVG, metadatos, contenido activo rechazado y contextos de actor/respuestas tardías; no prueban DOM real o HTTP. La verificación guarda comando, resumen y hash de stdout.

## Evidencia del autor contrastada, sin atribuirme su ejecución

Se leyeron MATRIZ/RESULTADOS, INTEGRIDAD-PREVIA, SQL-INVENTARIO, BUSQUEDAS, los tres arneses y los cinco resultados. Se compararon copias sanitizadas con sus registros privados y hashes TRX/browser/fixture:

- 26 Python API/PG; 28 Quality (10 puros y 18 TestServer/PG); 64 Node; un escenario Edge, dos bloques y tres SVG; rol runtime con 53 relaciones, nueve protegidas y once rechazos por42501.
- Reutilización45: 55 casos, 52 HTTP + tres auxiliares; reutilización46: tres recorridos y 16 bloques. Sus verificaciones selladas coinciden. Se conservan exit1/estadofailed del arnés46, flags de raícesfalse y raíz adicional de causa no medida;47 no los resuelve.
- Los intentos fallidos de preparación se conservan en RESULTADOS. En particular, el rechazo estructural de DELETE sobre una vista no se cuenta como42501; el negativo final usa la tabla `app_mfa_rotation_witness`. El test antiguo de lista de privilegios no demuestra todos: el contraste actual es individual por privilegio.

## Hallazgos y límites

**REV-47-01 · Baja · evidencia/reproducción, documentada.** `REPRODUCIR-run_checks.py` y `REPRODUCIR-runtime_profile.py` dependen de su ubicación y no se ejecutan desde la carpeta archivada. El coordinador aclaró en RESULTADOS las rutas originales `.local/f1204-20261117/` y la dependencia del toolchain privado. No se cambiaron los arneses ni sus resultados; esta observación no bloquea el criterio acotado.

No ejecuté PostgreSQL, HTTP/API, Quality/vstest, Edge, proveedor Windows, TLS, escáner Gitleaks, builds ni instalaciones. No accedí a VM/D, servicios, cuentas o credenciales ni modifiqué producto. El escaneo es de archivos seleccionados (incluye exclusiones y no todas las extensiones, como `.ts`), no historial Git ni SAST completo/taint. No se acredita pentest externo, toda combinación de roles, compatibilidad Office nueva, rotación de secretos, restauración de certificados ni QA personal de Wascar. Las trazas de plantillas y otras familias se apoyan en la matriz y sus pruebas; no se afirma haber releído cada endpoint.

Sólo se escriben `DICTAMEN.md`, `VERIFICACION.json` y `SHA256SUMS` en esta carpeta. Próximo responsable: coordinador para el cierre documental de F-12.04 y el alcance pendiente de F-12.05.
