# P04 · resultados de pasos120–125

01.12.2026 · Windows11, SDK10.0.401 y PostgreSQL17.11 de laboratorio. D, las VM, cuentas/resultados de Wascar y el laboratorio manual P01/Demo50 conservados. No commits, publicación, instalación, dependencias nuevas ni SQL nuevo.

## Resultado contrastado

**48/48 nuevas PASS, cero fallos/omitidas** sobre la DLL de pruebas final `f5864ac00693531d201a8d6d821b4d3584afe3e939308041938714aad0ed1576`. Son21HTTP/PostgreSQL y27puras, no48pruebas PostgreSQL. [Resultado y casos ejecutados](QUALITY-FOCAL.json). Build final sin errores/advertencias: [recibo](QUALITY-BUILD.json).

| Recorrido real HTTP | Casos | Comprobación |
|---|---:|---|
| Cliente/rack/backup × formato1/2 |6| Exportar → otra base nueva → importación normal → exportar; campos completos y mapa persistido de UUID/relaciones/nodos |
| Restoreglobal en destino vacío × formato1/2 |2| UUID, nombres, revisiones y todos los campos conservados; seguridad del destino intacta |
| ProyectoRC9/rack0.8-rack/legacy × cliente/rack/backup |9| IDs legacy, colisiones y extensiones conservados en nativo; original exacto archivado/descargado en ambas bases, sin segundo commit |
| Edición conocida y propiedades anidadas |1| Sitio, equipo, puerto y cable; permanecen hermanos/extensiones/identidades/topología no editadas; nuevo roundtrip tras guardar |
| Cuenta restringida a un cliente |1| Snapshot/exportcliente/rack sin raíz global de otros clientes; original administrativo inaccesible |
| Límite final de properties |1| Patch pequeño de HTTP cuya mezcla excede8KiB:422 específico, filas/revisión/auditoría/recibo intactos |
| Fallo forzado de auditoría de importación |1| Ningún cliente/fila/revisión/recibo parcial; el original autorizado sigue recuperable |

Las dos bases de cada ciclo son independientes dentro del mismo clúster sintético nuevo; no son dos servidores/hosts. Se usa HTTP de WebApplicationFactory y cuentaSQL restringida. Se compara seguridad del destino al importar/restaurar. No se deduce reinicioWindows, TLS, token del servicio o instalación nativa de estos resultados.

Los27casos puros son16de conservación metadata y11del comparador/protocolo: seis pérdidas deliberadas (extensión, FK, fusión de homónimos, UUIDliteral, grupo con gnrepetido, orden de array desconocido), diferencia entre fecha de generación y fecha de cable, companion ausente/alterado/intercambiado y falta de uno entre dos originales. Los datos no se comparan mediante el convertidor de producción. Sólo se ordenan filas/colecciones de inventario por identidad; no se ordenan arrays arbitrarios ni se descartan campos id/números/fechas desconocidas.

## Metadatos globales: conservación con ámbito

El JSON actual sólo contiene inventario. Rootglobal RC9 —Systemhaus, logos, técnicos, historial, ubicaciones/metadatos de todos los clientes y desconocidos— permanece en el original archivado. No se copia a cada rack: daría a un lector de A datos de B. El diseño preliminar fue descartado antes del cambio de producto; se conserva su investigación con adenda explícita.

El protocolo de contexto completo exige **JSONactual + todos los originales pertinentes**. El fixture de cada conversión RC9 tiene un origen; una copia de varias importaciones puede necesitar N. Los ensayos ligan hashes de actual/original, longitud, UUID de etapas origen/destino, planes y sus mapas. Tras importar una vez el actual, se hace sólo staging del original en destino y se vuelve a descargar byte a byte; revisión y número de clientes no cambian por ese staging. El vínculo es este protocolo contrastado y sus recibos, no una asociaciónSQL automática nueva. Un original faltante/alterado/de otra pareja hace fallar el comparador. El original no incorpora cambios posteriores del inventario y no se anuncia una cápsula P06 o un exportador RC9 actual.

## Cambio focal y referencia anterior

Sólo cambia `InventoryImportSource.cs` en producto: conserva una copia completa de desconocidos antes de escribir el alias rc9OriginalId si colisiona, y conserva el hintlocal rackclickLocation como dato. Un backup previo con ese nombre sigue dentro de la copia finita; null se conserva como null. Preserva el límite8KiB final y nunca cambia el JSON de entrada. La jerarquía se obtiene del mapeo explícito, no del hint. [Diff exacto](DIFF-PRODUCTO.diff), [cuatro archivos propios](FUENTES.json), [investigación y decisión](INVESTIGACION.md).

La referencia P03 se comprobó antes de tocar código: [rojo inicial](RED-METADATA-INICIAL.json),15casos/6PASS9FAIL. Después hubo un error en un fixture de tamaño: suponía que el texto de un backup previo se duplicaba, pero al reemplazar esa clave se conserva una sola vez. Se añadió el campo local que sí se duplica y un control positivo para el caso admitido. [Rojo corregido](RED-METADATA-CORREGIDO.json):16casos/6PASS10FAIL sobre la DLL P03, con los mismos tests corregidos utilizados en verde. No se modificó el producto para rechazar un archivo válido.

## Intentos fallidos conservados

- Primer build de pruebas: faltaba un alias de fixture AccountLab. No produjo una ejecución válida; binlog/log privados conservados.
- Primer pase: [44/47, tres fallos](INTENTO-INICIAL-47.json). Además del fixture de tamaño, una edición de cable usaba id en vez del campo contractual connectionId; y un payload de5000Ω alcanzaba413 de tamaño HTTP antes de validar properties. Se corrigieron los tests: connectionId correcto y estado previo con hermano6000ASCII más patch2500ASCII, que alcanza el límite combinado y verifica422/properties_too_large. La candidata de producto no cambió.
- Sólo la batería final48/48 se atribuye al código de pruebas definitivo. El pase inicial no se presenta como fallo del servidor ni como fase roja de esas dos correcciones de fixture.

## Candidata completa e investigación reutilizada

`candidate51-p04-01`,79archivos (61servidor/18frontend): manifiesto `5a88ef6ecec8692d97177e0c271291bd2a98165aa8b50243a16bbb61bf1ff82f`; DLL `9df91cb5b4bc7273046604cb53b199468565324cfe61cf62d530b19057c3d7cd`. [Recibo de construcción](BUILD.json), [manifiesto](CANDIDATE.json). Frontend reutilizado byte a byte de P03: app `a15db10b797f5fd3a00dfe511a3c32c458859431ad3b4cfb9d23162999e0e47a`; CSS `e6a3c8747c5ed9f3928a46cfa36c6c421b6676a8a1f963a4088ab316515bbbd4`. SQL001–051, dependencias, perfiles y herramientas fijadas conservados. Binlogs sólo privados.

Se reutilizan evidencia sellada y contratos P01/P02/P03; no se rehacen staging, exportadores, GUI o autorización. La candidata se guarda sólo en carpetas privadas locales de trabajo, no en GitHub ni en instalaciones. ROOT conserva diferencias previas y tres fuentes históricas ausentes; sólo se reflejan los cuatro archivos propios, sin afirmar equivalencia total ni compilación de ROOT.

## Revisión y cierre

**118/118 de regresión pertinente PASS**, cero fallos/omitidas, sobre la misma DLLtestfinal:30P01 (16fuente/14HTTP),38P02 (22inspección/16HTTP),32P03 (17puras/15HTTP),18Datos. [Casos y resultado](REGRESION.json). El [dictamen independiente](review/DICTAMEN.md) especifica sus propias ejecuciones y límites; el cierre del ledger depende de ese dictamen, no sólo del48/48. [Plan](../../../docs/PLAN-P04-PASOS-120-125.md), [matriz y procedimiento](../../../docs/P04-ROUNDTRIP-JSON-120-125.md).

Aceptación final de Wascar, paso90 aplazado, instalación Windows y futuros traslados en cápsula siguen separados. No se actualiza automáticamente su laboratorio de50clientes para demostrar el código nuevo.
