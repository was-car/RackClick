# Inventario · revisión independiente de la corrección

02.12.2026 · `/root/p05_global_review`. Continúa `inventory.md`; no se cambia producto ni autoría del JSON.

**INV-DOC-01 a INV-DOC-05 corregidos**, sobre `inventory-contracts.json` SHA256 `525ece6b456940b4618da2920e4881415f8b6d5f88c43da0866fc667ac028af0`. Dictamen favorable a esta corrección documental, con los límites de la primera ronda y sin convertirla en nuevas pruebas funcionales.

Se volvieron a contrastar los callbacks y textos EN/DE/ES de los focos afectados:

- Añadir y retirar grupos son cuatro acciones distintas entre alta manual y edición del equipo existente; preservan la diferencia de `count=1` frente a `retainedPortIds=[]/addCount=1`.
- Salir del selector cierra el desplegable; elegir una opción fija producto/revisión y reinicia montaje. No se cuenta el blur como elección.
- Expandir JSON, elegir modo de creación, usar rack abierto y seleccionar todos los clientes cargados explican ahora su alcance local. Seleccionar todos no se limita al filtro visible.
- El reintento de catálogo repite GET; consultar/reintentar una mutación mantiene su contrato de intención aparte. `showHierarchy` abre el árbol, no un editor.
- Retirar un nodo y vaciar TODOS los pasos internos están separados. Alta pasiva y alta AC tienen disponibilidad distinta y límite256; AC sigue siendo documental y no prueba suministro.
- Los tres nombres de grupo permiten vacío. El nombre del equipo en modo catálogo puede usar el preset si está vacío; manual/privado exigen nombre explícito. Capturar plantilla privada limita el texto bruto a100 puntos Unicode antes de trim, distinto de otras operaciones de nombre.
- CSV no ofrece reemplazo de cliente; conecta extremos existentes. Preserva los permisos globales y del cliente. Mantiene sus límites de bytes/pares/columnas/celdas y no interpreta gn como identidad universal.

## Focos propios realmente ejecutados

Sonda Python pura con diez comprobaciones semánticas documentales: separación add/remove en ambos editores; blur/choose; plegado JSON; catálogo GET; quitar uno/vaciar todos; tres nombres opcionales; CSV excluye reemplazo; nombre vacío de catálogo; límite bruto de captura privada. Resultado final **10/10 PASS**. Cruza cada sitio con el AST y comprueba claves/textos de contrato; no ejecuta callbacks de React ni comandos del producto.

El primer intento de esa sonda falló por una aserción del revisor demasiado amplia: buscaba ausencia de la palabra «reemplazo» y rechazó también la negación correcta «no tiene modo de reemplazo». Se corrigió la condición de la sonda, sin cambiar el JSON o el producto. No se presenta ese fallo como defecto de autoría ni como fase roja funcional.

La integración final conserva1059 sitios JSX ligados más23 clasificados de1082; los42 descriptores,54 instancias,64 llamadas de fábrica y19 definiciones de operación tienen vínculo o explicación explícita. Los seis objetos/fábricas auxiliares identificados en la primera ronda se describen como definición/proyección/default, no se añaden como seis controles visibles. Las dos fábricas de relaciones administrativas se enlazan al estado `grant-list-rendering`; las tres rutas de montaje ya están ligadas.

No encontré otro contraejemplo bloqueante concreto en esta ronda acotada de semántica/variantes. No se afirma que cada combinación de dispositivo, permiso o dato haya sido ejecutada. Sin DB, VM, build, servicio, cuentas o secretos; sin crédito en ledger. HTML y entrega final se verifican aparte.
