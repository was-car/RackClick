# Investigación previa · 73 / I-06.03

01.12.2026. Alcance: comprobar extremos UUID y rutas actuales de Dose/final tras traslado, consultas, CSV/HTML de cliente y avisos en otra cuenta; denegación actual al revocar lectura. No modificar producto ni repetir toda la matriz de traslados.

Reutilización local: test_room_device_move_gui.fixture (semillas SQL sintéticas), test_client_changes_gui.fixture, test_i04_room_final_gui (disclosure visible actual), browser-client-changes-support.mjs (Edge/CDP sin dependencia), MatrixLab de test_i03_group_role_matrix (preparación runtime49), informes y vistas existentes. Fuentes/artefactos se fijan por SHA al ejecutar. Candidata49 completa: 77 archivos verificados; DLL92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d.

Fuentes primarias consultadas: [PostgreSQL17 Transaction Isolation](https://www.postgresql.org/docs/17/transaction-iso.html), [Microsoft Edge DevTools Protocol](https://learn.microsoft.com/en-us/microsoft-edge/devtools/protocol/), [MDN Using Fetch](https://developer.mozilla.org/en-US/docs/Web/API/Fetch_API/Using_Fetch). Contrastar respuestas HTTP status/body explícitos y datos postcommit en una base nueva; Edge permite perfil/CDP separado. La prueba reutiliza código propio existente; no copia código externo, añade paquetes, cambia licencias/versiones ni reconstruye artefactos.

Cambio de producto que haría fallar la prueba: conservar roomId/ruta A en extremos tras move a B, alterar UUID/cables/peer, emitir avisos del objeto equivocado, dejar acceso a consultas/generación/recuperación tras revocar inventory.read, o conservar datos de resultados/avisos/descarga en los controles de la GUI tras detectar denegación. Los HTML/CSV ya descargados no se revocan retroactivamente.

Decisión: dos pruebas nuevas acotadas Python+Edge sobre funcionalidad existente; pueden pasar inicialmente sin fase roja ficticia. Laboratorio PG17 nuevo con rolruntime restringido; cuentas sintéticas, MFAfalse sólo loopback; conservación de salidas privadas y copia exacta de fuentes por intento. No prueba simultaneidad del kernel, instalador ni aceptación Wascar.
