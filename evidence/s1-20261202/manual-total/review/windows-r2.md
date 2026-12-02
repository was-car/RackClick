# Windows · revisión independiente de la corrección

02.12.2026 · `/root/p05_global_review`. Continúa `windows.md`, conservado como evidencia de la primera ronda. No se editó autoría revisada ni producto.

## Dictamen de ronda2

**W-DOC-01 a W-DOC-05 corregidos en la referencia congelada revisada.** Se acepta esta corrección documental de Windows. No acredita ejecución nativa, identidad de los bytes Online20, instalación/recuperación o custodia real; tampoco cierra por sí sola el manual completo.

| Archivo revisado | SHA256 |
|---|---|
| `tools/docs/extract_windows_manual.py` | `608e6e68147f19ca26830a22476072005edfeef4535976352b622dccc2ebf008` |
| `docs/manual/reference/windows-surface.json` | `68ae1f312ae47d29c9eb37d05805edb06ed8e9242a5aa6063628585c3c0e9893` |

## Repetición y contraste propios

1. **Los mismos dos negativos de la primera revisión**, con `Path.read_text` sustituido sólo en memoria, ahora se rechazan por la causa correcta. Añadir `$reviewExtra` como botón produce `Windows controls lack exact coverage ... / ['reviewExtra']`; añadir `reviewExtraRequired` a `SnapshotFields` produce `CLI parser fields/operations lack matching documentation: --mfa-backup-inventory`. Se compararon SHA256 antes/después de ambas fuentes y no cambiaron en disco.
2. `C:/Python312/python.exe -X utf8 -B tools/docs/extract_windows_manual.py --check`: exit0, PASS;35campos,44acciones,27estados,9interfacesCLI,15suboperaciones,31pins y37códigos Online.
3. `C:/Python312/python.exe -X utf8 -B tools/docs/extract_windows_manual.py --selftest`: exit0. Los ocho negativos del autor se ejecutaron por el revisor: botón, checkbox, campo editable, campo obligatorio snapshot, campo/acción del visor privado, error Online nuevo y cambio de tipo de parámetro sensible. Todos rechazan la ampliación/cambio no documentados, sin mutaciones en disco ni ejecución operativa.
4. Recalculo propio:31/31 huellas de fuente coinciden. El conjunto de37 códigos `Stop-Online` reales está íntegramente cubierto; el único adicional es el fallback `unexpected_error`, que realmente existe en la salida de diagnóstico. Se preserva la diferencia entre código JSON y prefijo de excepción.

## Cierre por hallazgo

- **W-DOC-01:** se compara el universo de controles de seis formularios por tipos/variables, los campos editables del formulario y los conjuntos cerrados de parsers CLI. Los desconocidos ya no se filtran silenciosamente. El inventario sigue siendo proporcional a esas fuentes/constructores admitidos; no se anuncia un parser universal de PowerShell.
- **W-DOC-02:** el visor privado tiene diez campos/controles documentados, sus cuatro acciones y pin de fuente. Se explican ocho valores web/SQL, selector histórico y revelación de contraseñas; SQL directo no aplica ámbitos web y no se ofrece a técnicos/clientes. `specializedHistorical` distingue su selector Original/RC9 del panel actual que abre Notepad. También se rotulan los auxiliares históricos de acceso/restablecimiento de red; `here.connect` no se describe como simple navegación sin efectos.
- **W-DOC-03:** los operadores incorporan tipo, default, restricciones, significado y resultados; los campos CLI tienen contratos cerrados. Se contrastaron candidato, confirmaciones, versiones perdidas, custodio distinto del servicio, contraseña del parser frente al perfil efectivo del codec, base64, hashes y la secuencia de dos mensajes de snapshot. `snapshot_ready` no se presenta como backup completo: la confirmación es `inventory_ready` tras commit y exit esperado. Permanecen como protocolos internos/operativos, sin publicar valores sensibles ni recetas nuevas no aprobadas.
- **W-DOC-04:** once grupos explican los37 códigos más el fallback, con causas, resolución prudente, referencias y condiciones previas a repetir. El nuevo código no documentado del selftest falla cerrado en la extracción. Se contrastaron específicamente host/elevación, origen/hash/transporte, archivos e identidad de artefactos; no se recomienda debilitar TLS, hashes o permisos para seguir.
- **W-DOC-05:** `mode` vuelve a estar disponible como control y lleva variantes explícitas: New `native20Documented`, Restore `blocked48`. Las dos rutas no se presentan como una instalación actual51. La referencia de Release conserva `binaryDownloadedOrCompared=false`.

Se revisó también que el renderer actualizado incluya `windows.errors` y muestre el árbol de `availability.variants`; antes se habían comunicado esas dos omisiones al coordinador. La aceptación del HTML completo se registra aparte.

## Entorno y límites

Comandos ejecutados en `C:/RackClick_SVR/.local/github-update-20261202/repository`, Python3.12, modo documental. Sólo lecturas y sondas en memoria. No build ni importación de aplicación, CLI del servidor, DB, instalador, servicios, VM o credenciales. No se descargó ni ejecutó ZIP20. Las confirmaciones de custodia y la gracia45/exención global siguen siendo las decisiones vigentes; las fuentes históricas no las sustituyen.

Sin commits/push propios, sin ledger ni porcentaje nuevo. El gate global del manual sigue reservado a la revisión conjunta de contenido, AST/bindings, renderer y entrega.
