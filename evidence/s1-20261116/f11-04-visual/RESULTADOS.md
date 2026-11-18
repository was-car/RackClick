# F-11.04 · aspecto, idiomas y guía

16.11.2026. **Cerrado técnicamente con revisión independiente favorable.** D/VM/SCM/instalaciones/cuentas sin acceso; sin commits, publicación, empaquetado o despliegue.

## Resultado

RC9, CSS, fuentes, vendor y diccionarios existentes se reutilizan por hash. No se rediseña la GUI. Se publica un catálogo de13entradas con rutas visibles y etiquetas EN/DE/ES, siempre planned hasta candidata instalada. QA181–183 corrigen instrucciones antiguas;184–186 se añaden sin borrar otros casos ni leer resultados personales. En configuración sin blueprint en memoria sólo se puede consultar/cancelar: no se promete un reintento tras recarga. En alta se distingue contraseña del operador de contraseña nueva.

Dos fallos reproducidos corregidos en un solo archivo de producto, ServerApp.jsx:

- Escape repetido produce un cierre nativo no cancelable en el Edge medido. Antes dejaba el desafío invisible y el login bloqueado. El close/cancel ahora corresponde al objeto pending capturado; un cierre tardío o duplicado no cancela otra solicitud ni una sesión completada.
- El cleanup de NameDialog leía un ref ya separado. Captura su elemento y el abridor al abrir, cierra sólo ese elemento y devuelve foco sólo a un abridor conectado. No cierra un diálogo sustituto.

## Evidencia ejecutada

- **1389/1389Node**,100archivos,0omitidas; incluye25casos nuevos respecto41 (19de catálogo/idiomas y6de cierre/foco). No se suman ejecuciones focales superpuestas. **6/6PythonQA**, etiquetas/disponibilidad y contrato de notas; rojo previo4/6fallaban por instrucciones incorrectas.
- Cierre MFA: rojo1PASS/2FAIL→3PASS; foco NameDialog:3fallos nuevos→6/6conjunto;26/26con fundamento. Son callbacks reales con seams de refs/efectos, no montaje React.
- **1FactEdge/Kestrel/PostgreSQL17.11 nuevo,6bloquesPASS**: login y MFA EN/DE/ES; geometría1280/390/360/320; nombres literales; foco y diálogo de nombre; verify/recuperación anidados; reauth alemana del alta conservando borrador y sin crear usuario; exportación/importación de observaciones en perfil nuevo.37muestras de geometría y11capturas públicas sintéticas. La clave/QR/contraseñas/TOTP nunca se fotografían; el guard de captura lo comprueba antes de cada PNG.
- Un nuevo Fact usa el laboratorio existente con rol SQL sin DDL y proveedor DI sintético, loopbackHTTP. Clúster propio detenido en finally. BuildQuality0errores/advertencias con binlog privado; servidor768 intacto, pruebas77440399. Frontend953a0e42 privado,18archivos, sóloapp.js distinto respecto41; cincoZIP20 intactos.
- El coordinador inspeccionó las imágenes de enrolamiento alemán320px, reauth alemana390px y verify alemán1280px. La apariencia/clases se mantienen; textos/control/foco comprobados son legibles. No son capturas de racks ni comparación pixel-perfect de todo RC9.

## Investigación, intentos y límites

Fuentes primarias y decisión de reutilización en INVESTIGACION.json. Canary nativa sin producto separa el sentinel BODY de Tab de una fuga real a controles de fondo. Otro canario mide Escape cancelabletrue→false/close. No se impone un trap JavaScript ni se deduce acceso API por cerrar la ventana.

Se conservan todos los intentos: primer arnés exigía que cada Tab quedase dentro del elemento, aunque Edge usa el sentinel de viewport; un diagnóstico confirmó ese comportamiento sin producto. Luego Escape repetido y retorno de foco sí reprodujeron defectos del producto. Antes de medir retorno hubo una suposición errónea de clickJS que no enfocaba el abridor; se corrigió la preparación y volvió a fallar de forma válida. El primer export no autorizaba la descarga en el contexto incognito usado; se fijan contexto y gesto de usuario del arnés. Los fallos iniciales de extracción de diccionarios (spread importado/objeto anidado) y de la fila de sesiones se documentan como errores del arnés, no de producto.

El canje real de recuperación y la concurrencia de diarios se reutilizan de39–41 por invariancia de sus fuentes; no son ejecuciones nuevas. Este ensayo sólo muestra el modo de recuperación, no vuelve a canjear códigos. No se montan las13familias en cada idioma; catálogo estático,19casos y revisión propia identifican esa cobertura. No se ejecutan otros motores, WCAG global, lectores de pantalla, servicioWindows,DPAPI,TLS,VM ni QA de Wascar. Search de inventario sigue como observación previa fuera del delta, sin declarar toda internacionalización del producto cerrada.

Raíz mantiene su composición anterior a Data20. Recibe sólo el delta42 de ServerApp con adenda distinta; no se atribuye la GUI completa del worktree a esa composición.

Tras revisión favorable se acredita sólo el1/2existente de F11.04:2615/84→2657/84, **31,13→31,63/100 del cierre restante**. F11.05/hitos completos/aceptación instalada conservan sus criterios. No es un porcentaje global nuevo del producto.
