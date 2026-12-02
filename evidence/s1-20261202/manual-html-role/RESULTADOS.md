# Manual HTML por perfiles · 02.12.2026

La guía anterior era de primeros pasos. La petición nueva exige detalle de instalación/uso por administrador,técnico,cliente yMFA. Se entrega documentación adicional, sin implementar funciones de producto ni convertir «cliente» en portal o rol automático.

## Entrega

`docs/manual/index.html`, local y sin dependenciasCDN/servidor:62capítulos,215pasos action/expect por cada idiomaEN/DE/ES,36PNG únicos y un anexo302referencias históricasRC10 (no302funciones instaladas por afirmación). Índice, perfiles de lectura, búsqueda literal, enlaces relacionados, zoom conSVG, teclado/Escape, foco, dimensiones explícitas, impresión de la vista actual y CSP con hashes inline. El manual no ejecuta comandos ni llama API.

El ZIP `docs/manual/RackClick-Manual-EN-DE-ES-01.zip`,6.581.833bytes/SHA256`95a859e0a377ba16dee5b3d793ca4fb7cace5dcc6b453d119cf27d99acb65480`, tiene42entradas: HTML exacto,36PNG,COVERAGE,README,abridor trilingüe,LEEME ymanifest. Extraer completo y abrir ABRIR-MANUAL.html; leer no requiere PowerShell. Las referencias GitHub sí necesitanInternet. No es instalador.

Tres propietarios redactaron JSON separados:16capítulos de instalación/operación,22administración/MFA y24inventario/técnico/cliente. Las referencias técnicas reales se validan por capítulo. Contenido revisado por alguien distinto del autor; las traducciones críticas de permisos/MFA/48vs51 mantienen significado. Se corrigió la mención editorial al panel web48 sin alterar permisos/pasos.

InstalaciónOnline20/48, requisitos,privilegios,descarga/hash,campos,accesoprivado,confianzaHTTPS,reinicioverificación yDemo50 quedan separados de la demo de fuentes51. La demo desactivaMFA y crea base nueva por arranque. La guía cubre usuarios,grupos,membresías,ámbitos,capacidades,efectivos,auditoría,confirmaciones; MFA45días/exenciónglobal,alta/verificación propia/ajena,códigos y recuperación con sus límites. Emergencia,custodia,rotación yFullRestore no se convierten en botones aprobados. Inventario,cables,caras,montajes,informe/import/export,conflictos y reemplazo global51 vsrestauraciónvacía48 están diferenciados.

## Imágenes y pruebas reales

-18imágenesguide51 reutilizadas con sus hashes de publicación anterior, interfaz real ydatos sintéticos.
-9MFA históricas16.11.2026 tomadas antes deQR/semilla/códigos; proveedorDI sintético yPG17.11, no servicioWindows. Verify corresponde a reautenticación anidada con borrador; leyenda explícita. PNG originales intactas; flechasSVGdocumentales.
-9vistas nuevas fuente51: administrador,técnico,lector ×3idiomas. Un clústerPG17.11 nuevo, mismo build51 validado. RolesfabricadosporSQLlablado; no se atribuye altaGUI. Admin50clientes; técnico/lectorúnicamente1,sinadmin; ediciónhabilitada/deshabilitada porcapacidad. Los50proyectos permanecen idénticos;0altas/POSTcomandos; procesos propios detenidos.
-NavegadorEdge158 delHTML local ydelZIP extraído en carpetanueva:62capítulos/36imágenes,3idiomas,390pxsin desbordamiento, búsquedasconpayloadliteral, conservaciónfiltros, navegaciónmismofragmento, zoomalineado/IDsúnicos/Escape,etiquetas,impresiónexpandir/restaurar,CSPy0excepciones. Son controles documentales del coordinador, noQApersonal.

El primer foco de navegador reprodujo que un capítulo plegado no se reabría al pulsar el mismo enlace/#hash. Se corrigió el manejador y pasa. El revisor detectó dimensionesPNG ausentes y flechaenroll2debajo del botón; se añaden dimensiones y coordenadas ajustadas. Se corrigió además filtro/idioma para no reabrir un hash oculto y el contenedorzoom para queSVG siga el tamaño real de la imagen. Se conservan fallos/metadatos privadamente; no son defectos nuevos deRackClick.

## Investigación y límites

Reutilización de manualesINSTALACION20/P01–P05/I02,contratosMFA,fuentesReact/API ypruebasexistentes. Investigación proporcional sin nuevas bibliotecas: [W3Cestructura](https://www.w3.org/WAI/tutorials/page-structure/),[MDNdialog](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/dialog),[WebInterfaceGuidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md), consultadas02.12.2026. EscapeHTML, controlesnativos, foco visible, reducción movimiento ycontenido local. No se rediseña GUIaplicación.

Sin edición de543fuentesproducto,SDK/locks,DBsinstaladas,D/VM/55018 oresultados personales. No se repiten regresionesproducto por redactar un manual: se reutiliza la identidad exacta de fuentes. Manual no equivale aceptación final ni pone al día el instalador48. Cierre restante55,07/100sin crédito nuevo; paso90aplazado.

Los escaneos y la revisión final de selección se adjuntan por separado. READMEEN/DE/ES enlazan elZIP y las instrucciones. Publicación desde clon separado por lista explícita; no cambiar visibilidad,licencia,tags/releases ni publicar credenciales. Recibo real delpush se registra después, sin inventar suSHA.
