# Manual HTML por roles · plan y alcance · 02.12.2026

Petición de Wascar: manual detallado, preferentemente HTML, con instalación y uso por administrador, técnico y cliente, MFA e imágenes explicadas. La guía anterior de primeros pasos no cubría exhaustivamente esos recorridos. Se amplía la documentación, sin implementar funciones nuevas, tocar D/VM o atribuir permisos por un mero nombre de rol.

Se elige HTML estático local, sin dependencias externas ni servidor documental: índice, búsqueda, filtro de perfil, idiomas EN/DE/ES, impresión y ampliación de imágenes. Reutiliza el diseño documental, los manuales existentes, pruebas/código vigente y capturas reales revisadas. Las imágenes de una versión no acreditan otra; se diferencia fuentes51/demo sin MFA del instalador Online20/48 con HTTPS/MFA. No se publica QR, secreto, código de recuperación ni credencial, aunque sea de laboratorio.

## Estructura y propiedad

- Coordinador: `tools/docs/build_role_manual.py`, `docs/manual/index.html`, assets propios y contrato de contenido. Capturas nuevas sólo de laboratorio separado, si necesarias. Reutilizar las18 de guide51; revisar cualquier captura antigua antes de incorporarla. No editar aplicación.
- Writer1: sólo `docs/manual/content/admin-security.json`: usuarios, grupos/capacidades/ámbitos, auditoría, MFA y recuperación según disponibilidad comprobada. EN/DE/ES.
- Writer2: sólo `docs/manual/content/inventory-roles.json`: todos los recorridos de inventario, técnico/cliente, informes/import/export, deshacer/rehacer y restauración según versión. EN/DE/ES.
- Writer3: sólo `docs/manual/content/install-operations.json`: requisitos/descarga/instalación nativa20 y demo51, configuración, backup/operación/diagnóstico, limitaciones. EN/DE/ES.
- Revisor distinto: exactitud de roles/MFA/versiones, imágenes sin secretos, enlaces, accesibilidad y recorrido HTML real. No modificar contenido implementado por él.

Contenido por capítulo: `id`, `roles` (admin/tech/client/operator), `edition` (both/source51/native48/native/planned), `title`, `summary`, `where`, `prerequisites`, `steps` (action/expect), `results`, `limits`, `images` y `sources`. Los campos textuales son traducciones es/en/de. Imágenes sólo si verificadas, nunca inventar rutas o botones. Las fuentes permiten revisar lo descrito; las operaciones no se ensayan sobre instalaciones existentes.

## Comprobaciones y cierre

- [x] Inventariar documentación y capacidades actuales, resolver qué existe y qué sigue pendiente.
- [x] Redactar capítulos detallados por propietario y contrastar permisos reales, labels y versiones.
- [x] Generar HTML local accesible, imprimible, buscable y navegable con teclado; imágenes con leyendas e indicaciones.
- [x] Validar todos los IDs, enlaces locales, imágenes, traducciones y cobertura; revisar en navegador real a escritorio y móvil. No nuevas pruebas espejo del texto.
- [x] Revisión independiente y correcciones; actualizar CHANGELOG/CONTINUIDAD/evidencia sin cambiar puntos del ledger ni QA personal.
- [ ] Incorporar al mismo repositorio por selección explícita revisada, conservar hashes/visibilidad/releases y confirmar remoto. La autorización previa de actualizar GitHub sigue vigente.

No se declara «todo probado» por generar un manual. Se enlaza la cobertura funcional finita y se mantienen explícitos los recorridos pendientes o fuera del paquete. Sin instalaciones ni secretos. Cierre restante55,07/100, sin crédito automático por documentación.
