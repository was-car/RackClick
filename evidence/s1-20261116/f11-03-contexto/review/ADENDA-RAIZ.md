# Adenda acotada de raíz · paso 41

16.11.2026. **Favorable para los deltas identificados de AdminUsers y ServerApp**, conservando su composición anterior a Data20. Esta revisión de sincronización no acredita F11.03 por sí sola, no prueba la GUI raíz y no altera dictámenes anteriores. El cierre técnico conjunto depende de la revisión principal y sus evidencias finales.

Leídos `root-merges.json`, snapshots `root-before-close`, candidatos privados, fuentes/snapshots del worktree y hashes actuales de estos dos archivos raíz. No se escribió producto ni se ejecutaron otra suite, build, navegador, DB o VM.

| Fuente relativa | Base raíz conservada SHA256 | Candidato SHA256 |
|---|---|---|
| `development/frontend/src/AdminUsers.jsx` | `64609f586fb24c9ce3563b35f286eee01e5868da8fce95aefae87ce17a484912` | `32c0730c1c89cf7e60aafdea7acaa850501f0b6e38d5555a2c4bedef926a3312` |
| `development/frontend/src/ServerApp.jsx` | `4f3314633284677532ddcbe829a6daa1e0cb68a4477481c8bcb661cc49712620` | `a6c15d20d3d8c00ec520ec9c47a5dea66c143018358d4de92b289c7fe8965136` |

Candidatos bajo `C:/RackClick_SVR/.local/f1103-20261116/root-candidate/`. Las bases raíz seguían intactas al comprobarlas.

**Comprobación independiente por lectura/texto:** invertir exclusivamente el delta41 del worktree sobre cada candidato recupera su snapshot raíz exacto tras normalizar CRLF/LF. No queda diferencia residual. En AdminUsers son únicamente las dos expresiones `!ready` de los inputs y el control actor/CSRF después del logout rechazado. En ServerApp se trasladan las guardas de NameDialog y de coordinación de autenticación/diario/lectura; el bloque NameDialog completo coincide con el worktree revisado.

Se conservan los imports, firma y composición previos de raíz, incluida su ausencia de `AdminInventoryData`, `onInventoryChanged` y `inventoryChanged`. No se copia por arrastre el archivo completo de la candidata Data20 ni se atribuye esa integración a la raíz.

No se detectaron hallazgos nuevos en estos deltas. El contraste acredita conservación y traslado textual acotado; no demuestra equivalencia funcional de toda la raíz. La sincronización del resto de fuentes autorizadas y su comprobación de hashes corresponde al coordinador. No se ejecutó un harness adicional ni se afirma prueba React/GUI raíz completa o aceptación nativa20.
