# Revisión independiente · F-11.04

16.11.2026. **Favorable para el cierre técnico acotado F-11.04.** No quedan hallazgos nuevos reproducidos abiertos dentro de este delta. Revisor distinto del implementador; no implementé las correcciones que apruebo. Sólo escribí evidencia propia y probes privados. No modifiqué producto, documentación del coordinador, generadores o metadatos.

La conclusión corresponde a `ServerApp.jsx` final `05a1ff7bea7e054badb70abac8464bfe3c2f21feaebe729a1dbd95cbc3befacb` y frontend privado42 `953a0e4280341c8c1f3076f28d9f47b4ea4ca4accc2ac628b1dd3eeb5ce1ba19`. El frontend41 `071daede…` y su evidencia se conservan. No son una instalación ni un paquete20 actualizado.

## Hallazgos y resolución

| ID local | Gravedad | Ubicación y comprobación | Estado |
| --- | --- | --- | --- |
| F1104-01 | Media | `docs/QA-CASOS-WASCAR.json`, QA181–183: etiquetas MFA, ruta Usuarios y consulta de preferencias diferían de la GUI real. Se contrastaron `mfaWords`, `words`, `userPreferenceWords` y aperturas en ServerApp. | Corregido por el coordinador; textos literales verificados. Sólo cambian los pasos de esos tres casos. |
| F1104-03 | Media | `docs/QA-F11-REAUTENTICACION-EN-DE-ES.md`, configuración privada: sugería preparar de nuevo el contenido para reintentar tras recarga; `ConfigurationRecovery` deshabilita Reintentar sin `state.memory`, y el pending bloquea el editor. La recuperación está encima del editor, dentro de Mis plantillas privadas. | Corregido por el coordinador: consultar/cancelar la original, sin reconstruir el payload bajo su UUID. |
| F1104-04 | Media | Catálogo JSON, entrada `users`: usaba la etiqueta de contraseña del usuario nuevo para el operador. `AdminUsers.jsx` usa `authenticationWords` para la reauth. | Corregido por el coordinador; catálogo autenticación/acciones separados y 186 etiquetas EN/DE/ES verificadas. El original se detectó por lectura; no se inventa un rojo automático anterior a la corrección concurrente. |
| F1104-05 | Media | `ServerApp.jsx:22` y `cancelMfa`: Escape repetido podía cerrar el diálogo nativo dejando MFA invisible/login esperando; cancelaciones tardías o duplicadas podían borrar una sesión posterior. Canary nativa y negativo Edge del coordinador; probes propios de callbacks reales. | Corregido por el coordinador: `onClose` y cancelación explícita capturan su pending; el padre ignora objetos distintos o ref vacía. |
| F1104-06 | Media | `ServerApp.jsx:61`, efecto de `NameDialog`: cleanup leía una ref ya separada/reutilizada y no devolvía el foco al abridor. Negativo Edge del coordinador con abridor realmente enfocado; probes propios del efecto. | Corregido por el coordinador: captura elemento/abridor al abrir, cierra sólo el elemento propio y enfoca sólo abridor conectado. |
| F1104-02 | Baja, previa | `InventoryPanel.jsx:226`, `aria-label="Search"` continúa en inglés. Comprobado tanto en HEAD como en fuente actual. | Fuera del delta; observación conservada. No bloquea este cierre ni acredita toda internacionalización del producto. |

## Verificación propia

- Probes Node24.21.0, sin suite ni build: **17 diccionarios**,631 claves por idioma/1893 textos, no vacíos y paridad; **382 claves literales** de20 correspondencias archivo/alias; **13 entradas/186 etiquetas** del catálogo, todas coinciden con fuentes y siguen planned.
- Callbacks reales `completeMfa`/`cancelMfa`/`forget` y efecto real `NameDialog`, con setters/ref/documento como seams: **7/7 PASS sobre fuente final**. La referencia antes42 produjo0/4 y0/3 respectivamente; dos comprobaciones del primer probe detectan la ausencia de conexión `onClose`, no cuatro defectos de producto. Los recibos rojos permanecen separados. No son React montado ni Edge.
- **52 archivos de evidencia39–41 intactos**;65 fuentes frontend41 conservadas, salvo el ServerApp corregido explícitamente. Comprobé10 fuentes42 y72 invariantes contra su manifiesto;18 archivos del frontend42 exactos,17 recursos iguales a41 y sóloapp.js distinto. También11PNG y29 inputs medidos antes de Edge coinciden. El manifiesto previo medido `bd3a1bbb…` coincide con el recibo del ensayo.
- Guía: casos anteriores a181 intactos;181–183 sólo cambian pasos;181–186 siguen `planned` y `available=false`. Las186 huellas de casos coinciden con el catálogo. `qa_guide.py` y la clave de almacenamiento de notas no cambian. No abrí almacenamiento personal de Wascar.
- Inspección visual propia con `view_image`: **enroll-de-320.png** y **admin-reauth-de-390.png**. Textos largos, botones y label del operador legibles; ancho estrecho sin recorte horizontal observable; foco visible en enrolamiento. Scroll vertical del panel administrativo válido. No hay QR/clave/contraseña/TOTP en estas imágenes. No es comparación de píxeles de todo RC9.

Los tres errores de preparación de mis probes —símbolo exportado incorrecto, alias de puerto confundido con diccionario y supuesto de clave nula del catálogo— se conservaron y corrigieron sólo en el arnés privado. No se atribuyen al producto. Recibos y límites están en `SONDAS-PROPIAS.json` y `VERIFICACION-FINAL.json`; inventario de lectura en `ARCHIVOS-Y-SIMBOLOS.md`.

## Recibos del coordinador contrastados

Leí y contrasté hashes de **1389/1389 Node en100 archivos**,0omitidas; **6/6 Python QA**; y **1/1 Fact Edge/Kestrel/PostgreSQL17.11**,6bloquesPASS/37muestras de geometría. No ejecuté esas suites, build o navegador. El recibo atribuye correctamente rol SQL sin DDL, proveedor sintético DI, loopbackHTTP y cierre del clúster propio. La DLL servidor768df75e… permanece; Quality77440399… añade el escenario.

Leí los intentos conservados. BODY durante Tab se reproduce en canary nativa y no prueba por sí solo fuga a un control del fondo. Escape no cancelable y falta de retorno de foco sí tuvieron negativos de producto. La asunción inicial de clickJS como foco y la descarga sin contexto/gesto correctos pertenecen al arnés. El verde final reúne los seis bloques; no se suman verdes parciales de intentos fallidos.

## Alcance y dictamen

El criterio literal queda sustentado: aspecto/clases/recursos RC9 conservados, textos EN/DE/ES y recorridos de autenticación contrastados, catálogo con rutas reales, guía regenerada y notas preservadas sin disponibilidad inventada. La adenda raíz es **separada e inmutable**: `ADENDA-RAIZ.md` aprueba únicamente el candidato limitado04d61d3b… con inversión exacta y7/7probes; no su GUI completa.

No ejecuté ni certifico13familias montadas en cada idioma, todos los racks/reportes, lectores de pantalla, WCAG global, otros motores, servicio Windows/DPAPI/TLS, VM, D, instalación o QA personal. Recuperación real por código y diarios39–41 son evidencia reutilizada por invariancia, no canjes/recorridos nuevos de42.

Recomiendo acreditar **sólo el1/2existente de F-11.04**,31,13→31,63/100 del cierre restante, después de la conciliación del coordinador. Esta revisión no edita el ledger ni crea porcentaje global. **F-11.05, hitos completos e integración/aceptación instalada siguen pendientes.**
