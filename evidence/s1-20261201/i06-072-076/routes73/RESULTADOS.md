# Paso73 / I-06.03 · rutas, extremos, informes y avisos

**PASS técnico focal**, 01.12.2026. Ejecución nueva routes73-01 sobre candidata49 completa de77 archivos; sin build ni cambios de producto, SQL o dependencias. Windows11, PostgreSQL17.11, Edge158.0.4370.45,46,531s. DLL92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d; app5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e. Artefactos y fuentes exactos antes/después.

- Dos traslados por controles GUI visibles: Dose y final genéricos, salaA→salaB en sedes/edificios distintos y salas homónimas. Snapshot íntegro: sólo roomId y orden4/5; cables/extremos UUID, grupos, puertos y atributos se conservan. El tercer puertoDose queda libre; no se inventa circuito interno.
- Consultas search/ports/connections por HTTP y filas GUI: ruta actualB y UUID de sede/edificio/sala; extremo de rack permaneceA, ambos cables y sus peers exactos. Comprobación otra cuenta, recarga y reinicio propioASP.NET con los mismos datos.
- Tres descargas reales en lector scoped con reports.export: CSVpuertos, CSVconexiones y HTMLcliente/es completos. Bytes, longitud y SHA exactos. UUIDs/extremos/rutas actuales; HTML abierto en Edge con DOM pasivo y sin peticiones remotas. No se acredita todos los formatos por todos los idiomas.
- Avisos postcommit de ambos movimientos en segunda cuenta: padres inmediatos registrados antesA/despuésB. Tras actualizar explícitamente, una edición realHTTP de nota de cable produce aviso con los dos puertos originales y etiquetas de rutaB de la vista cargada; no se interpreta como ruta histórica.
- Retirar inventory.read actual mediante comando administrativoHTTP detiene próximo polling, suprime filas de consulta, avisos, paneles de informe y acciones de descarga.15 negativosHTTP: lector revocado proyecto/search/ports/connections/changes/detalles, generaciónCSV/HTML, recuperación de sus recibos anteriores y movimiento; ajeno4lecturas. Todos404. Recarga del lector excluye cliente. Los archivos ya descargados conservan su existencia local; no se promete revocación retroactiva.
- Checkpoint SQL antes/después de negativos:14tablas exactas, incluidos customer,9inventario, operation, audit_event y contextos; hashes iguales.9tablas finales sólo reflejan movimientos y nota de cable explícita. Runtime sin superusuario/CREATE/propiedad, preparación49 oficial; procesos laboratorio y servidor detenidos.

Hay tres contextos Edge: administrador, lector scoped/exportador y cuenta ajena. La frase “Two browser contexts” del límite en resultado privado era imprecisa; se aclara en el resultado saneado sin alterar la salida original ni repetir la prueba por formato. El orden de actores es controlado; no es una carrera simultánea del kernel. Se prueba supresión de resultados/avisos/informes, no borrado de todo dato de inventario ya renderizado ni de archivos descargados. AP/hardware comercial no forma parte de este fixture genérico.

Fuentes nuevas congeladas y replicadas byte a byte aROOT: development/server/tests/test_i06_room_routes_gui.py y development/frontend/tests/browser-i06-room-routes.mjs. Todos los auxiliares importados coinciden ROOT/R según rootSourceParity. Salida privada nueva bajoR/.local/i06-7276-20261201/routes73-01; incluye logs, descargas y copia exacta de fuentes. Esta evidencia sólo incluye resultado saneado, recibos sintéticos seleccionados y hashes. Ningún fallo de producto en este foco, ningún intento fallido ni repetición; revisión independiente corresponde al coordinador.

Comando ejecutado (cwdR):

```text
C:/Python312/python.exe -B development/server/tests/test_i06_room_routes_gui.py --workspace C:/RackClick_SVR --dll C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i06-7276-20261201/candidate49/server/RackClick.Server.dll --frontend C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i06-7276-20261201/candidate49/frontend --output C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i06-7276-20261201/routes73-01
```

No instalador/VM/D, QAprevio, cuentas reales, MFA/HTTPS instalado, aceptaciónWascar ni aumento de métrica por esta prueba. Coordinación acredita el grupo completo tras revisión.
