# Dictamen independiente · manual HTML por perfiles · 02.12.2026

**Favorable técnico para el manual y su ZIP documental congelados.** Publicación sujeta al escaneo y la selección final del coordinador. No concede permisos, aceptación de Wascar ni aprobación de una instalación o actualización de RackClick.

El revisor es distinto de los autores de los tres contenidos y del renderer. Sólo escribió informes/focos de revisión; no modificó contenido aprobado por él, aplicación, cuentas, DB, VM, D, instalaciones, commits o push.

## Identidad de la entrega

- HTML: `0002d774b42f6182c1ca735959aec430c233e7adcf56bdb31278d6ecce3c7f28`.
- COVERAGE: `dd35a33ed81b7f1bc272d0ea529e35847fb1e870866a9520edda2c5731545e6a`.
- ZIP documental: `95a859e0a377ba16dee5b3d793ca4fb7cace5dcc6b453d119cf27d99acb65480`, 6.581.833 bytes, 42 miembros, 36 PNG. No es instalador.
- Contenidos finales: administración `3248480e6bf0c221c81c13e05ce990808776c0a41cea2d4e839accabd7e8bd0b`; inventario `9ed0481c26ad69632b7c8b2b65ce2352d5a7848a580e4bcc410b9d768e79b6d9`; instalación `45d4cda195032d02821e19a085dfd26e752c429b6f099b54271842f35c307393`.

`HTML-ESTATICO-FINAL.json` y `ZIP-REVISADO.json` conservan la identidad y resultados de las comprobaciones propias. La precisión final del resumen de restauración distingue el **panel web** del paquete48 del modo Restore del instalador; se ha contrastado en ES/EN/DE.

## Archivos, símbolos y contenido consultados

Se leyeron los 62 capítulos y sus 215 pasos en español, precondiciones y límites; se contrastaron EN/DE en los bloques sensibles de permisos, MFA, recuperación, custodia, rotación e importaciones. Se comprobó estructura trilingüe y concordancia de capacidades, plazos y ediciones. No se presenta como certificación lingüística profesional de toda frase.

Referencias críticas: `Infrastructure.Capabilities/Permissions.Allows`, `AdminUsers.RequireSecurity`, `ReadUserEffectivePermissions`, `MfaAccountManagement`, `MfaAccountRecoveryCodes.GenerateOwnRecoveryCodes`, `MfaAccountEndpoints`, `MfaRecoveryCodesEndpoints`, `MfaChallengeForm`, `MfaAccountPanel`, `InventoryDataAdministration.DataAuthority`, `InventoryGlobalRestore.GlobalRestoreCapabilities`, decisión de gracia45 y guiones con sus límites históricos. Renderer leído: `build_role_manual.py`, `role_manual.js`, `role_manual.css` y cámaras/checks documentales.

No se han identificado bloqueantes semánticos: «cliente» es un recorrido interno con concesiones, sin portal externo nuevo; las capacidades y ámbitos no nacen de nombres de roles. Administración e importaciones mantienen su autoridad global específica. MFA conserva gracia de 45 días, exención propia con ambas capacidades globales, verificación de factores activos, lectura ajena separada de mutaciones y revocación. Los 10 códigos se generan expresamente y sólo se entregan en la primera respuesta; el canje exige un factor nuevo. Emergencia, claves portables y rotación no se convierten en asistentes públicos universales.

La guía distingue fuentes51/demo HTTP sin MFA de Online20/48, restauración inicial vacía de reemplazo global poblado y JSON de inventario de backup PostgreSQL/Windows. El anexo de 302 referencias está identificado como índice histórico, sin prometer todas las funciones instaladas o ensayadas ni crear puntos.

## Observaciones corregidas

- **NAV01:** el mismo enlace del índice no reabría un capítulo plegado cuando el fragmento ya coincidía. El autor añadió apertura expresa; foco propio simulado pasa. No hubo rojo propio: su primera ejecución válida ya vio la corrección.
- **Estado del filtro:** cambiar idioma no debe reabrir el fragmento anterior oculto y borrar el perfil elegido. Foco propio simulado pasa con el JS corregido; el navegador final del coordinador cubre expresamente ese caso.
- **IMG01 · P3:** dimensiones de PNG ausentes con carga diferida. Ahora las 102 ocurrencias estáticas tienen `alt`, `width` y `height` correctos respecto de su IHDR.
- **ANN01 · P3 visual:** la flecha de Volver en enrolamiento apuntaba debajo del botón. Se corrigió el overlay documental; los PNG originales siguen intactos. Se vio la composición corregida en el zoom registrado por el coordinador.

Los intentos de preparar Node sin PATH y las expectativas iniciales de inspección no se cuentan como fallos del producto. No se editó la implementación desde la revisión.

## Comprobaciones y autor real

**Ejecutado por el revisor:** dos focos Node puros con DOM simulado; inspección estática del HTML final; contraste de IDs y enlaces, controles etiquetados, hashes CSP de script/estilo, ausencia de handlers inline/iframes/formularios y `connect-src`/`form-action` cerrados. No se ejecutan comandos de instalación desde el manual.

Se verificaron los 36 PNG únicos y sus 102 usos; todos los fragmentos/enlaces locales resuelven. El revisor vio individualmente las 9 capturas MFA históricas después de leer su guardia/procedencia y las 9 nuevas de perfiles después de leer la cámara. Las 18 guide51 ya revisadas conservan sus bytes por hash. No muestran claves, QR, contraseña, TOTP ni códigos. Las capturas MFA declaran proveedor sintético/16.11 y verificación anidada; las de roles declaran datos fabricados mediante fixture SQL, sin afirmar alta de cuentas por GUI ni MFA nativo.

Se leyó el ZIP sin extraer: 41 miembros de contenido coinciden con el manifiesto y con los bytes revisados, más el manifiesto; sin nombres duplicados, traversal, enlaces simbólicos, ejecutables o runtime de aplicación. El inicio sólo enlaza el HTML local y la documentación pide extraer toda la carpeta.

**Ejecutado por el coordinador, contrastado por el revisor:** Edge158 sobre el archivo local final y sobre una extracción nueva del ZIP. Ambos recibos PASS ligan el mismo HTML, los tres idiomas, 62 capítulos y 36 imágenes, sin errores. Cubren fragmento repetido, filtro ocultando el fragmento anterior, búsqueda literal, 390px sin desbordamiento de página, zoom/Escape/IDs únicos y expansión/restauración para impresión. Se revisaron visualmente capturas de portada ES, móvil DE y zoom MFA. No se atribuye al revisor una nueva ejecución del navegador o de la aplicación.

## Límites conservados

La revisión de accesibilidad es estática y acotada al recorrido documentado; no acredita WCAG global, lectores de pantalla, todos los navegadores o impresora/PDF físico. Los eventos de preparación de impresión no certifican un archivo PDF guardado. Ninguna captura sustituye pruebas de autorización del servidor, custodia DPAPI efectiva o instalación Windows.

No se ejecutaron build de producto, PostgreSQL, MFA real, restauraciones, servicio, VM ni operaciones en D. El manual describe resultados esperados y precondiciones; no afirma que todos sus procedimientos se hayan vuelto a ejecutar en esta tanda. La métrica de cierre permanece sin incremento por documentación.
