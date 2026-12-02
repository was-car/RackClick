# Revisión independiente del contenido y renderer · 02.12.2026

**Estado: contenido semántico revisado; pendiente de HTML/artefactos finales y recorrido de navegador del coordinador.** Revisor distinto de autores de los tres JSON y del renderer. No modifica sus archivos; sin producto, build, DB, cuentas, VM o D.

## Alcance leído

- Lectura completa en español de62capítulos/215pasos y sus precondiciones/límites: instalación/operación16, administración/MFA22 e inventario/perfiles24.
- Contraste EN/DE de las secciones críticas de política, gestión propia/ajena, códigos y canje, emergencia, custodia, rotación, importación de clientes y reemplazo global. Comprobación estructural de los62capítulos: mismos pasos por idioma, claves ES/EN/DE y presencia coherente de capacidades,45días y ediciones48/51. No es una certificación lingüística profesional de toda frase de los tres idiomas.
- `build_role_manual.py`, `role_manual.js`, `role_manual.css` por lectura: escape de contenido/comandos, enlaces, CSP sin conexiones, filtros/idioma, navegación/plegado, zoom y preparación de impresión. Guía de revisión: [Web Interface Guidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md), consultada mediante la skill local el02.12.2026. Se priorizan semántica HTML, teclado/foco, nombres accesibles, dimensiones de imágenes y estados anunciados; no se declara WCAG global.

## Exactitud y alcance

Sin hallazgos semánticos bloqueantes en las fuentes congeladas entregadas. Se conservan: perfiles de lectura que no conceden roles; ausencia de portal externo de clientes; grupos y ámbitos positivos; capacidades separadas; autoridad global en administración/importación;45días/exención exclusivamente propia y con ambas capacidades globales; MFA activo también para el global; entrega única posterior de10códigos y recuperación hacia un factor nuevo; emergencia/rotación/portable como procedimientos condicionados, no botones universales.

Se distinguen correctamente Demo51 HTTP sin MFA de Online20/48 y de sus pruebas históricas. El reemplazo poblado51 exige7globales, rescate y confirmación; la restauración inicial48 del panel usa inventario vacío. JSON de inventario no restaura autenticación ni Windows. Se ha recomendado precisar «panel web del paquete48» donde el resumen de `inv-global-restoration` decía «instalador nativo48»; el propio capítulo ya excluía FullRestore48, por lo que no se ha tratado como permiso de instalación ni defecto funcional.

El comprobador de traducciones señaló tres diferencias de tokens: alemán `mfa-own` usa «Frist» en vez de repetir45 y los textos EN/DE usan palabras compuestas `demo51`. Lectura de los párrafos confirma mismo significado y plazo en sus secciones. No se presentan esas diferencias como fallos del producto o traducciones contradictorias.

## Observaciones del renderer comunicadas al autor

1. **NAV01 · usabilidad · corregido en fuente.** Con el fragmento ya activo, Plegar y volver al mismo enlace no emite `hashchange`; la versión inicial sólo abría desde ese evento. El autor añadió apertura expresa para el mismo enlace. El foco propio simulado `probe_same_hash_navigation.cjs` comprueba fragmento inicial→Plegar→mismo enlace y pasa. La primera ejecución real del foco ya vio la corrección: **no hay rojo propio**. Un intento anterior no ejecutó Node porque no estaba en PATH; después se usó el Node24.21.0 privado ya disponible. No se cuenta ese fallo de preparación como defecto.
2. **IMG01 · P3 · corregido en fuente.** Los PNG con carga diferida carecían de width/height, pudiendo desplazar el contenido. El autor obtiene dimensiones IHDR al generar el HTML y declara ambos atributos. Falta contraste final de todas las imágenes/HTML y navegador.
3. **ANN01 · P3 visual · corregido en fuente.** En enrolamiento, la flecha2 apuntaba a551, por debajo del botón Volver de las tres PNG; el autor usa520 y ajusta la tercera al texto. Los PNG originales se conservan; sólo cambia la superposición documental. Falta observar la composición final en navegador.

El estado actual también evita IDs SVG duplicados al clonar el overlay al zoom. No se atribuye esa corrección a una prueba propia nueva.

## Límites

Las nueve capturas MFA históricas ya fueron vistas individualmente tras revisar la guardia/procedencia; son seguras con su leyenda sintética/16.11 y verify anidado. No se aprueban por adelantado las nuevas capturas de roles ni se afirma que cada capítulo tenga una prueba GUI completa. El coordinador ejecuta la cámara y las comprobaciones reales; el revisor todavía no ha ejecutado un navegador en esta tanda ni instalación, DB o aplicación.

Los datos de recepción están ligados a admin-security `3248480e6bf0c221c81c13e05ce990808776c0a41cea2d4e839accabd7e8bd0b`, inventory-roles `1a29c44a11333def4cc62de72ea5b09db406cbd7b0cc59696eed54ee85247cd1`, install-operations `45d4cda195032d02821e19a085dfd26e752c429b6f099b54271842f35c307393`. Un cambio posterior requiere contrastar su delta. El manual no acredita puntos de producto ni aceptación personal de Wascar.
