# Revisión independiente de la superficie documental Windows

Fecha: 02.12.2026. Revisor: agente `/root/p05_global_review`, distinto del autor del extractor y de la referencia. Coordinador: `/root`.

## Dictamen de esta primera revisión

**Referencia útil, pero todavía no aceptada como cobertura total.** El comprobador vigente pasa y las huellas son coherentes. Los hallazgos W-DOC-01 a W-DOC-04 impiden inferir de ese verde que se hayan cubierto todos los controles, parámetros y resultados Windows. Son defectos de cobertura documental, no fallos operativos demostrados de RackClick. No se ha modificado producto ni autoría revisada.

Se revisó el plan `docs/MANUAL-COBERTURA-TOTAL-PLAN-02-12-2026.md`, especialmente su exigencia de universo sin exclusiones silenciosas y contratos concretos por campo/acción/estado. La referencia fija correctamente que las fuentes actuales no equivalen a los bytes del ZIP Online20/esquema48. Los protocolos CLI internos no se presentan como recetas aprobadas para un operador.

## Hallazgos

### W-DOC-01 · P2 · El gate puede aceptar ampliaciones de la superficie sin documentarlas

`tools/docs/extract_windows_manual.py:392–405` anuncia comprobar todos los botones, pero en la línea403 elimina del conjunto descubierto cualquier botón del instalador cuyo nombre no sea `install`, `open`, `access`, `verify` o `existing`. En `:521–525`, los campos CLI se validan buscando que los nombres de una lista manual aparezcan en algún lugar del archivo, no contrastando el conjunto obligatorio real del parser.

Dos negativos propios, ejecutados **sólo en memoria**, con `unittest.mock.patch.object(Path, 'read_text', ...)` y `build(P)`:

1. Añadir a la fuente leída del formulario una declaración válida `$reviewExtra=New-Object Windows.Forms.Button;$reviewExtra.Text='Review extra'`. Resultado: el extractor la acepta y `Review extra` no aparece en ninguna acción.
2. Añadir `reviewExtraRequired` al array `SnapshotFields` de `MfaBackupInventoryCommand.cs:16`. Resultado: el extractor la acepta y el campo obligatorio nuevo no aparece en la operación `snapshot` documentada.

Ambas sondas imprimieron `extractorAccepted=true`, `newControlDocumented=false`, `sourceModifiedOnDisk=false`. No se guardó ni ejecutó una versión modificada del producto. Son sondas de la detección del universo; no se atribuyen al `--check` sin cambios, que sí detecta que un JSON generado anterior difiere.

Resolución propuesta al autor: contrastar el conjunto real de controles/campos, sin descartar los desconocidos; una exclusión debe ser explícita y motivada. Mantener negativos que obliguen al extractor a rechazar una superficie ampliada sin contrato. No basta actualizar las huellas y regenerar las mismas listas manuales.

### W-DOC-02 · P2 · Falta una ventana de acceso privado ya citada por el manual

`docs/manual/content/install-operations.json:903–904` referencia `tools/windows/server-install/Show-RackClickDatabaseAccess.ps1` como origen de los campos web/SQL locales separados. Sin embargo, ese archivo no aparece en los27 `sourcePins` de `windows-surface.json`, ni sus controles están inventariados.

Superficie concreta omitida en `Show-RcDatabasePrivateAccessWindow`:

- Selector de instalación, con opciones `Original (RackClick)` y `Restaurada (RC9)` (`:183`).
- Ocho campos de sólo lectura: URL/usuario/contraseña web y host/puerto/base/usuario/contraseña PostgreSQL (`:184`). No se han leído valores reales.
- `Mostrar contrasenas`, que modifica el enmascarado y los atajos de los dos campos sensibles (`:186`).
- `Guardar ficha sin contrasenas` y `Cerrar` (`:188,193–194`); guardar no exporta las contraseñas.
- Requisitos de Windows PowerShell5.1 Desktop x64, STA y administrador (`:200`), y advertencia de que SQL permite lectura/escritura sin ámbitos web (`:182`).

El inventario debe documentar esta superficie con disponibilidad especializada/histórica explícita o justificar expresamente su exclusión. No convertirla en recomendación general para clientes/técnicos, ni publicar sus valores. **No se ha afirmado que el botón actual `Acceso privado` abra esta ventana:** el panel real `Show-RackClickInstalledServer.ps1:116–121` valida `admin-login.json` y lo abre en Notepad; la referencia existente describe correctamente ese comportamiento.

### W-DOC-03 · P2 · Los parámetros de mantenimiento están nombrados, pero no tienen su contrato

En `assemble():410–427` se añaden únicamente cadenas `parameterNames` a las ocho acciones `operator.*`. En las15 suboperaciones CLI se guardan nombres de campos, etiqueta, transporte y disponibilidad (`append_cli():521–526`). Faltan tipos, rangos, valores, dependencia entre campos y rechazos/resultados específicos exigidos por el plan.

Ejemplos comprobables en el código actual:

- `Invoke-RackClickMfaKeyMaintenance.ps1:4–11` fija `Action`, sus cinco valores, `PostgresPort`1024–65535 y default55441, `Candidate`0–1000000 y `OwnerPassword` como `SecureString`. La ficha sólo muestra los nombres.
- Para `retire`, `MfaMaintenanceCommand.cs:98–105` exige candidato entero1–1000000, GUID de operación y confirmación ligada a instalación y versión. Para `resume`, exige una confirmación diferente ligada a la operación. El JSON sólo nombra `candidate`, `operationId`, `confirmation`, sin explicar esas condiciones.
- En emergencia, `MfaLossRecoveryCommand.cs:102–129` exige `lostVersions` no vacío, sin duplicados, con1–64 versiones1–1000000; el SID del custodio no puede ser el del lector; el nombre del sobre tiene perfil restringido `.rckey`. No hay contratos de esos campos en la referencia.
- `MfaBackupInventoryCommand.cs:69–79` tiene una conversación de dos mensajes: primero `snapshot_ready`, luego mensaje con los hashes finales, y sólo después del commit `inventory_ready`. `secondMessageFields` preserva los nombres, pero no el estado, el orden ni el criterio de resultado confirmado.

No se pide publicar ejemplos con conexiones, contraseñas, SID o sobres reales, ni instrucciones operativas no aprobadas. Sí se pide describir el contrato de cada campo/suboperación y dejar enlazado el procedimiento que da autoridad. Si se conserva sólo un índice técnico de nombres, debe quedar marcado como índice incompleto y fuera del porcentaje de contrato cubierto.

### W-DOC-04 · P2 · No está cerrado el catálogo de errores visibles Windows

El plan pide significado y resolución por error visible. La referencia de Windows contiene estados del instalador y algunos errores de formulario, pero no cataloga los errores del flujo Online20. La sonda literal encontró37 códigos constantes `Stop-Online '...'` en `Install-RackClickOnline.ps1`; sólo uno de esos37 nombres (`downloads_not_accepted`) figura en el JSON revisado.

Ejemplos ausentes, emitidos a la salida por el catch final `:554–558`:

- `host_not_supported` (`:31,35,40`): entorno no admitido.
- `download_origin_invalid` (`:196,253`): origen de descarga rechazado.
- `download_hash_mismatch` (`:191,293`) y `core_hash_mismatch` (`:116,526`): identidad de bytes no confirmada.
- `download_http_failed` (`:222,240,314,333`): fallo de transporte.

La frase común «conservar resultado y archivos; no repetir automáticamente» es prudente, pero no explica esas causas ni sus acciones admisibles. Resolver en esta referencia o mediante un catálogo de errores enlazado y contrastado con el conjunto real. No doy por revisado un catálogo futuro ni concluyo que no exista alguna explicación parcial en los tutoriales.

### W-DOC-05 · P3 · La disponibilidad del campo `mode` bloquea también `New`

La ficha `fields[id=mode]` explica correctamente que `New` está documentado para Online20/48 y que lo bloqueado es Restore48 completo. Sin embargo, toda la ficha lleva `availability.scope='blocked48'`. Si el renderizador filtra por disponibilidad del control, puede ocultar o rotular incorrectamente la opción New. Separar disponibilidad por variante o marcar el campo disponible y la variante Restore48 bloqueada. La disponibilidad no debe depender únicamente del texto narrativo.

## Comprobaciones ejecutadas por el revisor

Directorio: `C:/RackClick_SVR/.local/github-update-20261202/repository`.

1. `git status --short -- tools/docs/extract_windows_manual.py docs/manual/reference/windows-surface.json`: ambos eran archivos nuevos no versionados en la rama documental concurrente. Sin operación Git de escritura.
2. `C:/Python312/python.exe -X utf8 -B tools/docs/extract_windows_manual.py --check`: exit0, PASS;19campos,36acciones,25estados,9interfacesCLI,15suboperaciones,27fuentes.
3. Sonda Python pura de integridad:27/27 `sourcePins` coinciden con los bytes actuales; IDs de campos/acciones/estados únicos; todas las disponibilidades revisadas declaran `native20ByteMatch=false`.
4. Dos sondas negativas propias de W-DOC-01, con modificación de la lectura **en memoria**: ambas muestran la omisión aceptada. El producto en disco no cambia.
5. Inspección estática de los15 campos del plan contra `Read-SetupPlan`, botones reales del formulario/panel, fases de instalación, restricciones de la exportación y parsers CLI. Sonda de códigos Online literal para W-DOC-04.

No se ejecutaron instalador, CLI del servidor, build, base de datos, servicios, VM, mantenimiento de claves, lectura de credenciales, descarga de ZIP20 ni comparación de sus binarios. No se acredita custodia Windows, adopción o pruebas de ejecución con esta revisión.

## Archivos y símbolos contrastados

- `tools/docs/extract_windows_manual.py`: `build`, `assemble`, `append_cli`, `append_operators`, `append_states`, `main`.
- `docs/manual/reference/windows-surface.json`: campos, acciones, estados, interfaces y huellas.
- `Show-RackClickInstaller.ps1`: construcción de campos, `New/Restore`, botones y eventos; `RackClick.Setup.ps1`: `Read-SetupPlan`.
- `Show-RackClickInstalledServer.ps1`: `Read-InstalledServerReceipt`, eventos de abrir/acceso/exportar/verificar y distinción entre verificación registrada/actual.
- `Show-RackClickDatabaseAccess.ps1`: `Show-RcDatabasePrivateAccessWindow`, comprobación del entorno previa; se leyó código, no datos privados.
- `Export-RackClickServerBackup.ps1`: selector, cancelación, NTFS, copia nueva y verificación; `Start-RackClickCleanInstall.ps1`: resumen, continuar/cancelar.
- `Install-RackClickOnline.ps1`: parámetros, validación del host, consentimiento, `Invoke-OnlineInstall`, modos y salida de errores.
- `Program.cs`, `MfaWindowsHostComposition.cs`: modos/ramas y configuración explícita del proveedor, sin ejecutar.
- `MfaBackupInventoryCommand.cs`: arrays cerrados, snapshot y commit; `MfaMaintenanceCommand.cs`: `Parse`, confirmaciones y rechazos; `MfaLossRecoveryCommand.cs`: `Parse` y fases; `CompensationSchemaCommand.cs`: `RunAsync`, operaciones y salida incierta tras commit.
- `Invoke-RackClickMfaKeyMaintenance.ps1`, `New-RackClickMfaDatabaseBackup.ps1`: parámetros y precondiciones iniciales; `docs/manual/content/install-operations.json`: vínculo al auxiliar privado.

Las descripciones ES de los campos/acciones seleccionados se contrastaron con el código. EN/DE preservan los mismos límites de edición en los registros revisados. No se afirma una revisión lingüística completa ni una prueba de interfaz traducida Windows: los controles nativos tienen etiquetas españolas.

## Huellas de la referencia revisada

| Archivo | SHA256 |
|---|---|
| `tools/docs/extract_windows_manual.py` | `844998f5687df07924b889ae1c70a24ef50223d4acf72a5a9e1f0883202e6afd` |
| `docs/manual/reference/windows-surface.json` | `5da0b3cfea1e62058e405b452130829fc92caf8d38ebb7fc5f296803437b13ee` |
| `docs/MANUAL-COBERTURA-TOTAL-PLAN-02-12-2026.md` | `958c792e9081d8198ee8a6ac2e454385dac2d20ee02c8824b1900371a4d0b20b` |
| `tools/windows/server-install/Show-RackClickDatabaseAccess.ps1` | `85609cacfa76af09b6285252059f23ffb35ab11fd15bc821a080a73a2b42e4b4` |
| `tools/windows/Invoke-RackClickMfaKeyMaintenance.ps1` | `208e09d9d25b88a67cdb9e7f900d8e1b7e281915df613c0a067decf0b9941aeb` |
| `development/server/src/RackClick.Server/MfaBackupInventoryCommand.cs` | `0ddeca20d00e97e7d51f1e4ea1460a281e79be8c1c21b9e270ee607a8ab6876c` |

No hay crédito nuevo en el ledger ni porcentaje global recalculado. La revisión de AST, bindings, HTML y paquete final es trabajo posterior separado. Una corrección del autor requiere repetir los focos afectados sobre sus nuevas huellas; este informe conserva el contraste inicial.
