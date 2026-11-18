# Paso 42 · aspecto RC9, idiomas y guía QA

16.11.2026 · F-11.04. Ejecución del criterio existente, con D y las fuentes/recibos de 39–41 conservados. Sin commits, publicación, paquetes ni instalaciones.

**Objetivo:** contrastar las entradas MFA y de reautenticación en EN/DE/ES, conservar el aspecto RC9 y documentar recorridos exactos con disponibilidad real. No rediseñar la interfaz ni declarar toda la paridad RC9 o accesibilidad global.

**Arquitectura:** reutilizar el frontend privado 41 (18 archivos, app071daede…), diccionarios, clases y guías existentes. Pruebas nuevas de catálogo/guía y un recorrido Edge/Kestrel/PostgreSQL aislado; proveedor MFA sintético. No introducir bibliotecas o versiones. El frontend de laboratorio no identifica una versión instalada.

**Especificación:** checkpoint F-11.04 de PLAN-CIERRE-RACKCLICK.json; contrato visual RC9, política MFA vigente de gracia45/exención global y catálogo QA actual. Se conserva la contabilidad v4: sólo este 1/2 permitiría pasar de 2615/84 a 2657/84 = 31,63/100 del cierre restante. F11.05 y hitos del resultado completo mantienen sus criterios propios.

## Tareas y comprobaciones

- [x] **Preparación y reutilización.** Capturar Git y hashes antes de editar; comprobar CSS, RC9 generado, proveedores y entregas20 por invariancia. Reutilizar los recibos de sesión, diarios y MFA de39–41 por hash, sin repetir sus1364pruebas o3Facts como si fueran nuevas. Fuentes: contratos locales y guía oficial de interfaz Vercel, consultada16.11; sus sugerencias generales no autorizan cambiar el diseño aprobado.
- [x] **Contraste focal.** Añadir `authentication-locale-contract.test.mjs` para claves completas/no vacías y mensajes usados por13entradas, y `tools/tests/test_f1104_qa_contract.py` para planned/no disponible, preservación de casos/notas e integridad de guía. Añadir `browser-authentication-locales.mjs` y un Fact en `MfaBrowserGuiTests.cs`: idiomas en login/enroll/verify, reauth local del alta, nombres literales, foco/teclado y geometría desktop/390px. Capturas sólo de pantallas sintéticas sin contraseñas/códigos/QR/clave; inspección visual real. Si aparece un defecto, reproducir antes de corregir y limitar el cambio.
- [x] **Catálogo exacto.** Documento `QA-F11-REAUTENTICACION-EN-DE-ES.md` con13entradas, ubicación, botones, precondición y resultado; añadir QA184–186 planned. No marcar disponible por existir código local ni modificar resultados de Wascar. Regenerar y probar exportación/importación de resultados en perfil nuevo, sin leer su almacenamiento personal.
- [x] **Revisión y cierre.** Revisor UX distinto del autor, con fuentes y recibos finales; no aprobar sus propias correcciones. Actualizar paso42, evidencia, changelog/continuidad, ledger y registros generados sólo con resultado contrastado. Raíz recibe deltas propios conservando la composición anterior a Data20 y su catálogo histórico. Comprobar pins, secretos y generadores. Sin actividad sobre D, VM, SCM o cuentas instaladas.

## Focos de revisión

Un idioma distinto no cambia nombres escritos por el usuario. Un texto alemán largo no oculta los controles de recuperación. El diálogo modal retiene el foco sin dejar operar la pantalla autenticada. Los estados pendiente/caducado y sus acciones siguen localizados sin revelar errores internos. Un caso planned permanece no disponible incluso ante un contexto QA que tenga otros módulos habilitados; importar/exportar conserva observaciones existentes y avisa si cambió el caso.

Adenda de ejecución: canarios nativos distinguen el sentinel BODY al recorrer Tab y el cierre no cancelable por Escape repetido. Este último sí dejó MFA pendiente invisible en el producto41. Tras negativo Edge y2/3negativos Node, sólo ServerApp conecta onClose a la cancelación de su desafío capturado y descarta cierres de otro desafío o de una sesión ya completada. CSS/RC9/SQL/política permanecen intactos; frontend privado nuevo y regresión pertinente después del arreglo.

Segunda adenda: el retorno de foco de NameDialog fallaba porque el cleanup pasivo leía un ref ya separado. Tras3negativos Node y Edge con el abridor explícitamente enfocado, se captura elemento/abridor al abrir; cleanup cierra sólo ese elemento y devuelve foco sólo si el abridor sigue conectado. Sin cambios de diseño o mensajes. Los fallos anteriores del arnés se conservan y no se atribuyen al producto.
