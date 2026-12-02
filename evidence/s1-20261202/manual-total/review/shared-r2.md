# Contratos compartidos · revisión de la corrección

02.12.2026 · `/root/p05_global_review`. Continúa `shared.md`; no modifica la referencia revisada ni producto.

**SHR-DOC-01 corregido.** Sobre `shared-contracts.json` SHA256 `d9837cd432d561136dbf039eac2e906aeeaa806847b0d90fdb3a4c1d15f9cf94`, la ficha Language diferencia en EN/DE/ES la elección anónima, la preferencia persistida de Settings con sesión y el callback `setDialogLang` de MfaDialog, que sólo cambia el idioma local del desafío sin diario ni preferencia de cuenta. Se vuelve a contrastar `ServerApp.jsx:19–30`. La anotación menor del apartado permissions, que habla sólo de cuenta autenticada, se conserva como mejora editorial; el contrato de las variantes ya no promete persistencia en MFA.

La referencia ahora vincula160 sitios únicos conocidos por AST. Sus feedbacks incluyen respuesta incierta, conflicto, pérdida de ámbito, estados de preferencias, red/historia de avisos y recuperación de representación. Se revisó su significado contra `OperationDialog.jsx`, `UserPreferences.jsx`, paletas, `ClientChangeNotice.jsx`, `RackContainerAppearance.jsx`, `ServerRecoveryBoundary.jsx` y la representación RC9. No se encontró en ese contraste otro defecto bloqueante concreto. Los23 elementos clasificados son regiones alcanzables con teclado, opciones de select y spreads decorativos; no se tratan como comandos omitidos.

Se acepta la corrección de esta ronda y el enlace de los feedbacks inspeccionados. **No se declara cobertura total de la aplicación:** `coverageClaimed` continúa en false, inventario/Windows siguen en revisión y el HTML/catálogo completo requiere su gate final. Un failure común no sustituye los significados específicos.

Pruebas propias: Python puro,160/160 referencias presentes; lecturas de fuentes y traducciones críticas, sin ejecutar React/producto/DB/VM/build. `surface.json` de contraste SHA256 `eef8bdd55317b154e620e643bcaee881cd2ea56d4338cd38cd13530002c0d38a`. No se acredita ejecución, custodia Windows, adopción o porcentaje nuevo.
