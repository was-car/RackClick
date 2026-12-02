# Dictamen independiente de la ampliación documental R3

02.12.2026 · Revisor del dictamen inicial y la adenda. Directorio de publicación `C:/RackClick_SVR/.local/github-update-20261202/repository`, rama `documentation/manual-r3-20261202`. Se revisó la fotografía documental en preparación sobre `48a7b97eff4ec817f930d4498312899e739bdd63`.

**Favorable a integrar la ampliación R3 revisada y pasar a la comprobación del ZIP03.** Quedaron resueltas las tres precisiones de la adenda, la presentación de procedencia por archivo y el código que comparten los canales de mantenimiento y pérdida MFA. La referencia mantiene `totalCoverageClaimed=false`. La revisión alcanza las fichas y los HTML de esta fotografía. El ensayo del paquete distribuible, el escaneo de la selección y la aceptación personal conservan sus propios requisitos de evidencia.

## Resultados de mis comprobaciones

1. Repetí `C:/Python312/python.exe -X utf8 -B tools/docs/test_reference_semantics_r3.py` y `C:/Python312/python.exe -X utf8 -B tools/docs/test_windows_results_r3.py`. Pasaron **15 y 6 pruebas**. En el HTML y en el catálogo contrasté el destino sugerido al alta de equipo, la elección de grupo y puerto por extremo en el lote y la distinción entre cancelación, fallo y éxito documentado al exportar. El recorrido `tech-batches` explica que la opción de grupo identifica al equipo. La cancelación del selector termina con salida 0, sin copia ni recibo administrativo. El éxito requiere comprobar archivos, huella y recibo. La posible contradicción tras un fallo tardío está identificada como inferencia de código.
2. Ejecuté `C:/Python312/python.exe -X utf8 -B tools/docs/build_total_reference.py --check --require-bound` sobre el HTML final. Devolvió `valid=true`, sin diferencias ni sitios pendientes en el conjunto definido. El resultado contiene 87 fichas de aplicación, 255 descripciones de campos, 441 acciones, 248 estados y 1.059 sitios vinculados. Estos recuentos son documentales.
3. Mediante sondas Python independientes leí los objetos JSON incrustados en el HTML y los comparé con las fuentes editoriales. Recalculé **19 hashes de fuentes** del catálogo operativo y verifiqué **265 citas** con archivos, líneas existentes y notas en los tres idiomas. El catálogo comprende 68 fichas en ocho dominios y **147 asociaciones de códigos o estados, con 146 literales distintos**. Los diez testigos ausentes del manual02 figuran en las fichas.
4. Seguí en las fuentes los emisores y sus límites de canal. Un rechazo concreto del CLI de inventario de backup se convierte en `mfa_backup_protocol_rejected` al atravesar los wrappers comprobados. El wrapper de mantenimiento transmite el resultado válido del proceso. `mfa_backup_catalog_rejected` también lo emite el CLI de pérdida desde `development/server/src/RackClick.Server/MfaLossRecoveryCommand.cs:61`. Las fichas `maintenance-material` y `loss-rejected` lo sitúan en ambos contextos. Es la única asociación doble de este catálogo.
5. Contrasté los resultados de preparar, exportar, aplicar, publicar y completar por pérdida MFA con `MfaLossRecoveryCommand.cs:35–73,134–137` y `MfaLossResetCoordinator.cs:147,154,175,197,199`. El texto conserva la barrera cuando corresponde, el estado del servicio y la ausencia de sesión concedida. Los rechazos previos distinguen cero operaciones aplicadas del contador desconocido tras un intento. También comprobé que la restauración a base nueva conserva `applicationStartAllowed=false`, y que el éxito aislado no anuncia FullRestore48. La política de conservación de versiones y la validación del inventario de una copia mantienen alcances diferentes.
6. Ejecuté el JavaScript **realmente incrustado en el HTML final**, en Node con un DOM mínimo en memoria, sobre los tres idiomas. La sonda creó 161 tarjetas por idioma y confirmó los seis textos editoriales de las 68 fichas operativas, **408 textos por idioma**, junto con todos sus códigos como elementos visibles fuera de los detalles técnicos. Verificó en la ficha respectiva las cuatro posibilidades de procedencia: bytes idénticos de un miembro inspeccionado, lanzador instanciado mediante las cinco sustituciones, archivo fuente ausente y archivo fuera de la comparación. Los cuatro casos proceden de `installed.export`, `online.launch`, `operator.backup-new` y `restore-isolated`. La presentación distingue la identidad del archivo de la disponibilidad funcional. La comparación independiente de los bytes del ZIP20 figura en la adenda.

Las sondas propias usaron lecturas estáticas de archivos con `C:/Python312/python.exe -X utf8 -B -` y ejecución del script de documentación con el Node local de herramientas. No ejecuté navegador, aplicación, servicios, PostgreSQL, operadores administrativos ni máquinas virtuales. La ejecución Edge del coordinador y sus guardas adicionales quedan atribuidas al coordinador. ZIP03 todavía no se había creado al emitir este dictamen.

## Huellas contrastadas

| Objeto | SHA-256 |
|---|---|
| `docs/manual/index.html` | `ff92d02188808366e92ea51c2cffed78cea899ee3eee31d44f3f750daffa670e` |
| `docs/manual/reference/index.html` | `97f94ca171b8f7320bfbf36a2d6e6839b210508386eba065a00af6e40f3217be` |
| `docs/manual/reference/windows-operation-results.json` | `7f7c2ebccdf02ac2fe1d8b72970d57c6487f39ed3355c3f436006c74a9c36914` |
| `tools/docs/total_reference.js` | `619aa691b88fbbac4ca7226d8c4d17beb0ed31f5dc0872b83dc4efa18dc9700a` |
| `docs/manual/reference/COVERAGE-TOTAL.json` | `02685341ed5dec240dc8b848097f03b0026e8f950753b4e229d4bd79b32a3bf9` |
| `docs/manual/reference/inventory-contracts.json` | `1101d0bc660523d9dad933277786ca0783fd38c53a8a0f1cdc4f584347d8d73c` |
| `docs/manual/reference/windows-surface.json` | `9dc8be39ee874eb44da319220e94ad0e13fcf03d704b1ae3a6e16fdc404ecaee` |
| `docs/manual/reference/native20-comparison.json` | `db8d730c1c63fa1545e3379da386cd739574aa909c3b332d3c5c198268021f61` |
| ZIP02 histórico | `9d54ead1aa680a07e96539960102c9e866e1aa334e0fb65ea947c1a78a1ea5bb` |
