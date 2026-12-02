# I-03.02 · soporte, rechazos y límites actuales

30.11.2026 · Paso 59. Clasificación finita sobre fuentes actuales pinadas y la matriz inmutable 58. Pendiente del dictamen independiente del bloque; este documento no acredita puntos ni aceptación de Wascar.

La política existente distingue **equipo genérico legacy** de **hardware con modelo fijo**. Entre los nueve tipos RC9 distintos de `power`, la política genérica permite las 81 parejas dirigidas de datos. Con hardware fijo exige la misma familia normalizada; basta que uno de los dos equipos tenga `hardware_profile_key`. Las 13 ampliaciones exigen coincidencia de familia también en equipos genéricos. Sólo `rj45_poe` se normaliza a `rj45`. Una pareja permitida por estos predicados no certifica cable, medio, transceptor, circuito ni suministro.

[Matriz exhaustiva JSON](I03-SOPORTE-RECHAZOS-Y-LIMITES.json) · [resultados y comandos](../evidence/s1-20261130/i03-02-soporte/RESULTADOS.md) · [fuentes pinadas](../evidence/s1-20261130/i03-02-soporte/FUENTES-PINADAS.json) · [reutilización comprobada](../evidence/s1-20261130/i03-02-soporte/REUTILIZACION.json).

## Universo finito y procedencia

| Origen | Tipos exactos | Política de conector genérico |
|---|---|---|
|10 RC9|`rj45`, `rj45_poe`, `sfp`, `sfp28`, `qsfp`, `mgmt`, `console`, `power`, `usb_a`, `usb_c`|Amplia legacy; `power` separado por la regla de alimentación|
|3 ampliaciones previas a L|`sfp56`, `qsfpdd`, `idc`|Familia exacta|
|10 ampliaciones L|`ipc`, `fiber`, `sfpdd`, `cfp2`, `sas`, `dsl`, `telephony`, `isdn`, `expansion`, `power_dc`|Familia exacta|

Los 23 tipos tienen una fila individual en el JSON, con familia, origen, caras, roles según superficie, PoE y descriptores. `console` sigue siendo serial; `idc` no es RJ45; `ipc`, `dsl`, telefonía, ISDN y expansión no se convierten en LAN por la forma de sus contactos. `fiber` es distinto de las familias de jaulas SFP/QSFP. No se inventan bocas de radio o puertos para una caja vacía.

La matriz 58 sigue con SHA256 `fb3441fa81ddb1114596f04411c771f52b64e49f93677a5c1ed4e6c0897e8ba2`. Sus 33 presets/7 categorías/84 definiciones/452 puertos se trasladan íntegros al apartado `presets`, sin modificar la base. PDU sigue con 9 power y UPS con 5 power; los presets que no declaran alimentación continúan sin ella. Son plantillas genéricas de referencia, no modelos comerciales certificados.

El JSON contiene 529 parejas dirigidas de tipo y 729 parejas dirigidas de estado tipo/rol para ambas políticas. Hay 27 estados:21 tipos no energéticos con `unspecified` y los dos tipos energéticos con sus tres roles. Con sistema DC declarado `dc` en ambos extremos, el resultado compuesto es 102 parejas genéricas permitidas y 32 de hardware. Sólo el predicado de conector, sin roles, permite 113 y 25 respectivamente. **Estas tablas son análisis de definición C# en JS**, contrastadas por lectura y pruebas CLR focales; no son ejecuciones de 529/729 comandos o llamadas CLR.

## Caras, roles, estados, grupos y PoE

| Área | Soporte actual | Rechazo o límite |
|---|---|---|
|Cara genérica|`auto`, `front`, `rear`; la proyección omite `rackclickFace` para auto|Valor ajeno:422 `port_face_invalid`; auto es heurística de RC9, no una segunda boca|
|Cara de hardware|La cara materializada del grupo/modelo; clasificación física adicional `front/rear/top/bottom` cuando está publicada|Cambiar la cara sellada:422 `hardware_metadata_immutable`; la clasificacióntop/bottom no crea extremos|
|RolAC `power`|`unspecified`, `inlet`, `outlet`; pares opuestos o al menos un unspecified|inlet/inlet y outlet/outlet:409 `connection_incompatible`; sólo empieza AC↔AC|
|RolDC `power_dc`|El puerto acepta los tres roles, pero conectar requiere inlet/outlet opuestos y mismo sistema `dc`, `usb-pd` o `unifi-smartpower`|DC↔datos, DC↔AC, dirección ausente/igual o sistemas diferentes:409; metadata externa inválida:422|
|Otros roles|Sólo `unspecified`|422 `power_role_invalid`|
|Hardware fijo|Estado, etiqueta y petición de la misma cara/rol; metadatos de clasificación ligados a clave+revisión+grupo+tipo+cara|Cambio de cara/rol o metadatos protegidos:422 `hardware_metadata_immutable`|
|Estados|`free`, `reserved`, `disabled`, `faulty` se documentan; un cable intacto puede conservar disabled/faulty|Crear/reconectar con disabled/faulty:409 `port_blocked`; reserved exige conjunto exacto de IDs confirmados|
|Grupos|UUID explícito de dispositivo, grupo y puerto; tipo de grupo normalizado; `gn` puede repetirse en otro grupo|Grupo/propietario/tipo/UUID no coherentes:422 `port_scope_invalid`; nunca seleccionar sólo porgn|
|PoE|Sólo familiaRJ45; cambiar ON/OFF alterna rj 45_poe/rj 45 dentro de la misma familia; no apaga por estado ni borra watts por sí mismo|Solicitud de PoE en otra familia:422 `poe_not_supported`; se separa deAC/DC|
|Watts|null o 0..90 inclusive en la regla de puerto|Fuera de rango:422 `watts_invalid`; presupuesto numérico y persistencia completa corresponden a 60/61|

`PowerSystem` prioriza `hardwarePowerSystem`, después `declaredPowerSystem` y finalmente `dc`. Valida ambos valores externos antes del par; por eso metadata no textual o fuera del enum da 422. La tabla adicional de 225 combinaciones sistema/rol describe la definición directa de `FamilyLRules.PowerPair`: allí null no se normaliza y se rechaza; en la ruta real `PowerSystem` resuelve la ausencia a `dc`. No confundir esas dos capas ni atribuir un 409 al lector de metadata inválida.

`Pair` comprueba UUID distinto, pertenencia por Systemhaus/cliente, estados, alimentación, propietario fijo y ocupación; `ConfirmReserved` exige igualdad de conjuntos. Reconectar excluye solamente el cable actual y verifica que `keepPortId` siga siendo suyo. La matriz enumera los rechazos; su inspección no se presenta como una ejecución HTTP nueva.

## Hallazgos con gravedad y límites reales

- **Limitación media L59-02: dirección DC en plantillas privadas.** Tanto `private-templates.ts.validTemplateDefinition` como `PrivateDeviceTemplates.ValidateDefinition` permiten inlet/outlet sólo para el tipo literal `power`. Una plantilla `power_dc` admite unspecified, pero rechaza ambos roles direccionales; un puerto DC recién creado así no se conecta hasta recibir un rol válido mediante `ports.update`. Se reprodujo el comportamiento del frontend en la matriz de 207 definiciones. Se conserva la diferencia entre plantilla, alta genérica y modelo fijo; no se corrige producto ni se elimina el tipo DC.
- **Limitación L59-01: datos legacy genéricos.** Los 81 pares entre tipos RC9 de datos pasan el predicado de política. No se endurece esa política por intuición ni se traslada al hardware fijo.
- **Limitación L59-03: clasificación física.** Los 52 descriptores publicados distinguen serial/IDC/IEC/NEMA/fibra/DC/etc.; no se usan como una matriz de idoneidad de extremos de cordón. Igual familia y mismo sistema DC no certifican tensión, corriente, polaridad, pinout, capacidad PoE, velocidad o transceptor. `interfaceRole` y `signalRole` describen; no prueban interoperabilidad.
- **Limitación de topología.** `declaredPassthrough` declara `tracingImplemented=false`. La matriz óptica mantiene extremos TX/RX separados. No se infiere continuidad interna óptica/pasiva, radio o circuito eléctrico ni se promueve un armario vacío a equipo con puertos.
- **Informativa L59-04: símbolo real.** No se encontró `InventoryPhysicalValidation`; el archivo actual es `InventoryInversePhysicalValidation.cs`, con `ValidateInversePhysicalAsync`, `ValidateGroupInversePhysicalAsync` y `ValidateInversePhysicalCore`. La ruta de avance es `Pair`. La inversión diferencia cable intacto de establecimiento/reconexión y sólo revalida conectores al establecer o cambiar tipo, conservando el tratamiento de estado existente.

No se demostró un defecto P1/P2 nuevo con las pruebas focales. La limitación media de plantillas DC queda declarada como soporte parcial; no se presenta como compatibilidad completa ni como decisión nueva de producto.

## Pruebas ejecutadas y reutilizadas

Se ejecutaron **21/21 casos CLR** de `PhysicalMediaRulesTests`, `HardwareFamilyRulesTests` y `FamilyLRulesTests`, con 0 fallos/0 omitidas, usando la DLL de pruebas R existente y pinada; no hubo build. Se excluyó expresamente `CurrentCatalogueStillHasTheReviewedPhysicalMediaContract`, cuya expectativa de esquema 48 es histórica frente a las fuentes 49 actuales. La ejecución comprueba exactitud de familias, aliases inválidos, política legacy, rolesAC/DC, descriptores, metadata confiable y errores de sistema DC. No ejecuta API/PG.

Se ejecutaron **14/14 tests Node** existentes de `connector-contract7.test.mjs` y `connector-family-reports.test.mjs`, con 0 fallos/0 omitidas. El auxiliar propio ejecutó predicados JS/TS actuales:1219 observaciones de descriptor (23 tipos×53 valores, incluido null no clasificado),207 definiciones de plantilla (75 admitidas),368 observaciones PoE y 7 controles de confianza en metadata. Reproduce los 160 casos PoE de RC9 y comprueba que las 13 ampliaciones no son PoE. Esto mide funciones puras; no presupuesto ni persistencia. Node emitió el aviso existente `MODULE_TYPELESS_PACKAGE_JSON`; no se cambió la configuración.

Los 21 archivos listados en elSHA256 SUMS del expediente 58 y sus dos resúmenes históricos 54/63–68 coinciden. Se verificaron además por hash cuatro recibos deL/modelo fijo enROOT. El ensayoL histórico cubría 62 modelos/1673 extremos,17 conexionesAPI+17 GUI y 45 rechazos; el resultadofresh 06 reutilizaba elupgrade delintento 03. Se conservan esa atribución y sus límites. **No se repitieron esas ejecuciones.** Las fuentesFamilyL actuales difieren de la compilaciónL inicial; las comparaciones de archivo están enREUTILIZACION.json y no permiten declarar universal suPASS.

## Archivos y símbolos consultados

Fuentes principales pinadas: `InventoryRules` (`PortTypes`, `Family`, `Status`, `Face`, `PowerRole`, `RequireConnectorPair`, `RequirePowerPair`, `Watts`), `FamilyLRules`, `PhysicalConnectors`, `InventoryConnections` (`PowerSystem`, `Pair`, `ConfirmReserved`, `Connections`, `ValidateExistingPower`), `InventoryDevices` (`AddGroup`, `AddPort`, `UpdatePorts`), `InventoryStore.Row`, `InventoryInversePhysicalValidation`, `InventoryRc9Catalog`, `PrivateDeviceTemplates.ValidateDefinition` e importación administrativa.

Frontend: `connector-contract7/family/l`, `hardware-connector-classification` (`validConnectorDescriptor`, `recordedConnectorDescriptor`, `recordedGroupClassification`), `hardware-connector-family-l`, `inventory-model` (`projectToRc9`, `batchPortIds`, `validProject`), `private-templates.validTemplateDefinition`, editor de plantillas, `poe-budget.poeEnabled`, `inventory-catalog` y anclas de `build.mjs`. No se ejecutó el build.

La lectura acotada delegada consultó también `InventoryFamilyLMounting`, `InventoryHardwareMounting`, `InventoryHardwareProfiles`, `InventoryHardwareCatalog`, SQL042/044/045 y pruebas físicas de montaje. Esa aportación fue sólo inspección/hashes, no una ejecución ni el dictamen independiente final de 59. El mapa de código informó cobertura best-effort de cuatro rutas, pero su raíz indexada difiere deR; se leyó y pinó el archivo real deR antes de atribuir comportamiento.

## Lo pendiente y lo no ejecutado

60 debe conservar UUID/grupo/gn/atributos/cable con recarga y negativos de pertenencia/roles;61 cerrará null/0/desconocidos/decimal/presupuesto/exceso y exclusiones;62 contrastará frontal/trasera, tooltips/ruta/Click-Click sobre snapshot 49 coherente;63 conciliará tabla y evidencia con revisión independiente. El JSON contiene sus lagunas concretas. No se acreditan esos pasos desde esta clasificación.

No ejecutado por esta tarea: build, PostgreSQL, HTTP, navegador, clics, servicio, instalación, VM, D o QA de Wascar. Sin cambios en producto, SQL, dependencias, referencias adoptadas, ledger, continuidad o changelog; sin commits/push. Índice de referencia anterior al cierre del coordinador:1517/42=36,12/100 del cierre restante, no porcentaje global; este autor no lo incrementa.
