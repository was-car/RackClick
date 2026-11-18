# Adenda de sincronización de raíz · F-11.02

16.11.2026. **Favorable para aplicar exclusivamente el delta de reautenticación al candidato identificado**, sobre la base raíz indicada. Sin hallazgos nuevos en ese delta. No reabre ni altera el dictamen40 sellado, ni acredita una nueva función, suite o porcentaje.

## Base y alcance comprobados

- Fuente raíz `C:/RackClick_SVR/development/frontend/src/AdminUsers.jsx`: SHA256 `44069b4ecc74ef188f1b002406b391cf0310e70e6169769bee85216d94db3d7a`, todavía intacta al revisar. Es anterior a la integración Data20 y difiere del before del worktree `260f522e…`; no corresponde sustituirla por el archivo completo de ese árbol.
- Candidato privado `C:/RackClick_SVR/.local/f1102-20261116/root-candidate/AdminUsers.jsx`: SHA256 `64609f586fb24c9ce3563b35f286eee01e5868da8fce95aefae87ce17a484912`.
- Consultados `root-merge.json`, fuente raíz, candidato, fuente worktree revisada `4ad30aea…`, `DELTA-RAIZ.diff` y log/copia de pruebas de sincronización. El diff tiene SHA256 `b1d3b363d01873d1ce60463cbccaa334e4431dd2ca3acbcd5271c4bf8e026a6a`.

El delta añade únicamente import de textos de autenticación, estado separado de contraseña del operador y su limpieza en el efecto por actor/API, `reauthenticate`, `loginWords`/formulario, mensajes de sesión EN/DE/ES y tratamiento de `actor_changed` en ese mensaje. El bloque desde `reauthenticate` hasta el formulario es idéntico al aprobado en el worktree; incluye la guarda de scope antes de logout y la limpieza del secreto. Se conservan las funciones previas de alta/consulta/cancelación y la composición anterior del panel.

La raíz y el candidato siguen sin `AdminInventoryData`, `inventoryDataAllowed`, `dataLock` ni `onInventoryChanged`, tal como su base original. No se incorporan o eliminan esas integraciones por arrastre. `api.ts` y `words.ts` de la raíz son idénticos por bytes a los del worktree consultado: el delta usa el coordinador39 y las mismas claves de texto.

## Verificación y límites

Ejecuté sólo lectura, hashes y comparación textual: al retirar los añadidos y revertir exclusivamente los tres textos y el mensaje de error, se recupera exactamente la fuente raíz tras normalizar CRLF/LF. La comparación del bloque de autenticación con el revisado y la igualdad de dependencias también fueron correctas. No ejecuté otra suite ni modifiqué producto, DB, VM, build o instalación.

Por lectura, la copia `root-merge.test.mjs` difiere del test revisado sólo en tres URLs de lectura: candidato para AdminUsers y resto/API39 del worktree. Su log del coordinador registra **41/41 PASS, sin omitidas/canceladas**; SHA256 del log `c221e2de2797e0c9bd1e7f4e728b2d8fba7e6456e3374cc9b345e9daa881c988`. No es ejecución propia ni montaje React, compilación o prueba de la GUI raíz completa. La aplicación efectiva del candidato corresponde al coordinador y requiere conservar la base identificada.

Se mantienen los límites F11.03 y aceptación nativa20 del dictamen principal. El dictamen40 conserva SHA256 `8221268a401f6fc2a4be5a5fdda538498da2aa1439e8b60696c4d627bba5d395`; su JSON independiente conserva `6a77507e7621f5db47e259ed0f15945d1cd074c9177150002f6feb9ccac48958`. Esta adenda no los modifica.
