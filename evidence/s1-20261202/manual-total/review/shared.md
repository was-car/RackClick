# Revisión independiente · contratos compartidos

02.12.2026 · `/root/p05_global_review` · revisión de autoría ajena, sin cambios de producto.

## Resultado acotado

Los21 contratos de `docs/manual/reference/shared-contracts.json` enlazan139 sitios AST únicos, todos existentes en `W/surface-probe.json`; las huellas de sus10 archivos coinciden con los bytes actuales. El documento declara `coverageClaimed=false` y clasifica explícitamente los feedbacks todavía pendientes de enlace. Se conserva ese límite: ni139 vínculos ni0 `unboundControls` prueban cobertura total de mensajes/variantes.

### SHR-DOC-01 · P2 · El contrato de `Language` omite el callback local del diálogo MFA

La validación de `Language/language` afirma en ES que sin sesión la selección es local y «con sesión se crea una intención y se confirma la preferencia en el servidor». EN y DE afirman lo mismo.

El componente es compartido y el significado depende de su callback:

- `ServerApp.jsx:25–26`: `Language` sólo llama a `onLanguage(e.target.value)`.
- `ServerApp.jsx:19–23`, `MfaDialog`: mantiene `dialogLang` con `useState(lang)` y monta `<Language lang={dialogLang} onLanguage={setDialogLang}/>`.
- Ese cambio sólo actualiza el idioma del desafío mostrado y su `MfaChallengeForm`. No usa la intención/diario de preferencias ni guarda la preferencia de la cuenta. Es distinto de los selectores de cabecera conectados a la preferencia persistida.

La ficha debe distinguir explícitamente el contexto MFA, incluso en reautenticación de una sesión previa, y no atribuir persistencia por el mero hecho de reutilizar el mismo componente. Añadir la variante/callback concreto en los tres idiomas o separar el vínculo semántico por lugar de montaje. El problema no es de permisos del producto ni exige cambiarlos.

Observación menor relacionada: `Language.permissions` dice «propia cuenta autenticada» aunque el selector también se ofrece antes de iniciar sesión. La ficha ya reconoce la elección anónima en su validación; armonizar ambos apartados al describir los contextos.

## Contrastes realizados

Se leyeron los21 contratos, sus campos/acciones y ramas de fuentes seleccionadas:

- `ServerApp`/`IRClientNavigation`/`IRClientsHome`: navegación por ID y permisos, diálogos de nombres, login/MFA y diferencia entre cerrar vista y revocar/cancelar. No se inventa portal cliente externo ni se presenta el árbol como copia del inventario.
- `OperationDialog`/`Fields`: tres tipos de control dinámico, opciones por valor, condiciones de visibilidad y vínculos a los descriptores de operación. La referencia genérica del renderizador no sustituye el contrato de cada descriptor/productor que debe enlazarse en inventario.
- Colores personales: borrador frente a confirmación, pestañas independientes, excepciones/restablecer, consulta/reintento con intención original y cancelación explícita. No cambian los colores ni permisos de otros usuarios.
- `RecordedChange`, `ClientChangeNotice`, leyendas de carcasa y armario: detalle de lectura, nombres actuales frente a referencias históricas, revisión frente a fecha, guardas de actualización y ausencia de telemetría presumida.
- `IntegratedInspector`/`IntegratedPhysicalRack`/`IRPowerSummary`: Click-Click/teclado/táctil y puertos por ID, cara frontal/trasera, visibilidad de cables, selección/movimiento y límites de energía. La ilustración no crea terminales ni acredita suministro real.
- `ServerRecoveryPanel`: autoridad de exportación por cliente distinta de backup global; referencia incierta, consulta, descarga validada y cierre de referencia separados. Ningún texto inspeccionado promete importar usuarios/MFA con JSON de inventario.

El `failure` común sólo se interpreta como cautela transversal. No lo he contado como explicación de cada rechazo o de cada variante de resultado. Se mantiene abierta la revisión del catálogo de feedback y sus condiciones; el coordinador indicó expresamente que no está al100%.

## Pruebas ejecutadas/no ejecutadas

Ejecutado por el revisor: lecturas de fuentes y JSON, y sonda Python pura de pertenencia de los139 sitios a AST y de hashes de sus módulos. No se ejecutó React, navegador, build, callbacks, DB, servidor, VM ni servicios. No se leyeron contraseñas, QR, factores, sobres o cuentas reales. Las afirmaciones de comportamiento son contraste estático, no nuevas pruebas de producto.

| Referencia | SHA256 |
|---|---|
| `docs/manual/reference/shared-contracts.json` | `204e197076af6c9155dc2080d5533cd73facf552643444545b28b8ab8d0e00cd` |
| `W/surface-probe.json` | `cfe5bc688f7ed49c657d5b31c0d90288a0ac35a78a0805f05b4670efb223c6c4` |
| `development/frontend/src/ServerApp.jsx` | `ce484f6e508a95334a6fd5522ae9c6e0f00c1ede8dec4c9fee4e1c563b9a18ac` |

P = `C:/RackClick_SVR/.local/github-update-20261202/repository`; W = `C:/RackClick_SVR/.local/manual-total-20261202`. Dictamen provisional: no aceptar todavía total ni cerrar SHR-DOC-01 hasta que se contraste la corrección. Sin crédito en ledger.
