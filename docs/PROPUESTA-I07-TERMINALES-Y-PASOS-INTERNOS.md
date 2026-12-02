# Propuesta I-07 · terminales y pasos internos

1 de diciembre de 2026 · **Borrador para decisión de Wascar. No implementado ni adoptado.**

Pasos77/I-07.01,78/I-07.02,79/I-07.03 y80/I-07.04. D, las VM, QA previa, SQL001–050, la candidata50 y los cables existentes se conservan. I-06 sigue cerrado para operaciones externas. I-07 tiene peso0: su preparación o cierre no suma puntos al índice43,50/100.

## Decisión concreta solicitada

**Recomendación:** incluir en la primera entrega el seguimiento documental de una ruta pasiva completa de datos: switch → latiguillo → patch panel → cable fijo → toma de pared → latiguillo → equipo/AP. Incluir acopladores1:1 explícitos RJ45–RJ45, terminación RJ45–IDC y fibra1:1 ya respaldada por una definición. PoE se documenta separadamente; no se presume suministro ni se calcula un circuito eléctrico. La alimentación AC mantiene el modelo externo actual, sin inferir pasos internos de PDU/UPS/ATS.

Esto es una propuesta de alcance, no una confirmación atribuida a Wascar. Los pasos77 y79 exigen acordar los ejemplos y decidir qué promete la primera entrega. El paso80 es condicional a esa inclusión.

## Qué existe y qué se reutiliza

- Puerto, grupo, equipo y cable tienen UUID propios y ámbito Systemhaus/cliente. Una conexión externa tiene exactamente dos extremos distintos; cada puerto admite como máximo una conexión externa.
- `face` es presentación del mismo UUID. `gn`, etiqueta, nombre, índice dibujado o parecido visual no identifican un terminal.
- El catálogo `hardware_passthrough` y las revisiones físicas ya declaran correspondencias1:1. El grupo K diferencia RJ45 frontal e IDC trasero con UUID/grupos distintos; no admite un cable externo RJ45↔IDC.
- La instancia conserva metadatos `declaredPassthrough`/`hardwareContinuities` con `tracingImplemented:false`. Esa declaración no materializa un paso funcional ni demuestra una ruta completa.
- I-06 verificó objetos de sala, AP, ocupación, traslado y rutas de los extremos externos. Dos puertos de una Dose con sendos cables no demuestran conexión interna entre ellos.

## Ejemplos físicos propuestos · paso77

| ID | Ejemplo | Terminales y enlaces explícitos | Qué se puede afirmar |
|---|---|---|---|
| E1 | StarTech C6PANELUTP241UFT: un acoplador pasivo RJ45 hembra/hembra de sus24 pares | Dos bocas con UUID distintos, un latiguillo externo por boca y un paso interno1:1 declarado | Continuidad documental de datos; no un segundo puerto por cambiar de cara |
| E2 | Panduit DP24688TGY RJ45/IDC y Dose genérica de dos terminales explícitos | Frente RJ45 del panel↔trasera IDC; cable fijo IDC↔IDC; trasera IDC de Dose↔frente RJ45; latiguillos RJ45 en los extremos | Ruta completa documental con tres cables externos y dos pasos internos; Dose sintética, sin atribuir SKU instalado; IDC no se dibuja ni trata como RJ45 |
| E3 | La misma ruta hacia un AP con PoE | Mismos terminales de datos; origenPSE/destinoPD y propiedades PoE conservados aparte | Ruta de datos y declaraciones PoE; no estado energizado, potencia disponible o certificación end-to-end |
| E4 | Control óptico sin correspondencia/SKU adoptados | No se crea un paso ni se atraviesa el aparato; para un positivo futuro harían falta dos terminales físicos compatibles y mapa respaldado | Debe detenerse como continuidad no documentada; sin deducir transceptor, polaridad, hebras, MPO/breakout o presupuesto óptico |
| E5 | UPS/PDU/ATS y dispositivo con entradaAC | Cables externos y roles inlet/outlet actuales, separados de los pasos de datos | Se conserva el inventario externo. Un dibujo o número de salida no define fase, circuito, conmutación, redundancia o protección |

E1/E2/E4 son pasos pasivos. Un switch, router o AP no conecta internamente sus interfaces sólo porque pertenezcan al mismo aparato: la ruta de cable termina en su interfaz. No se hace descubrimiento SNMP, reenvío Ethernet/IP ni simulación de red.

## Alternativas reales · paso79

1. **Incluir rutas pasivas documentales1:1 — recomendada.** Cierra el hueco físico de Dose/panel reutilizando puertos y correspondencias existentes; necesita entidad funcional, trazado, integración y pruebas propias antes de anunciarla.
2. **Mantener expresamente sólo conexiones externas en la primera entrega.** Conserva I-06; la ruta completa quedaría para una fase posterior por decisión de Wascar, sin llamarla implementada. No se elige esta alternativa por silencio.
3. **Añadir también circuitos eléctricos o mapeos múltiples.** Requiere un contrato distinto de fases/posición/polaridad/conmutación/seguridad y más datos físicos. No se deduce de los ejemplos anteriores ni se recomienda mezclarlo con el primer lote.

## Modelo propuesto antes de código · paso78

**Llamada técnica del coordinador, pendiente de revisar/aceptar:** reutilizar cada `inventory_port.id` como identidad del terminal conectable y añadir una relación interna separada. No poner dos cables externos en el mismo puerto ni redefinir `face` como identidad.

- `internalStepId`: UUID de la correspondencia física concreta de una instancia, con Systemhaus,cliente ydevice explícitos.
- `fromPortId`/`toPortId`: dos UUID distintos del mismo aparato/ámbito. Un terminal pertenece como máximo a un paso pasivo1:1. Los dos terminales pueden tener cada uno su propio cable externo.
- Tipo inicial cerrado: paso pasivo de datos. Relación distinta de `inventory_connection`; no es un cable externo de longitud cero ni tiene ocupación independiente por cara.
- Procedencia: revisión de catálogo y claves físicas exactas para hardware sellado; declaración explícita y revisada para objeto genérico. Una coincidencia de ordinal sólo se usa dentro de una correspondencia de plantilla declarada, nunca por nombres/gn sueltos.
- Terminales nuevos sólo se crean si la declaración física exige realmente dos puntos distintos. Un puerto legado de una sola ocupación no se divide automáticamente y no se remapea ningún cable existente.
- Si no hay declaración suficiente, el trazado termina con «continuidad no documentada». No utiliza un dato arbitrario de `properties` del navegador como autoridad de continuidad.

Para que la unicidad abarque ambos lados y orientaciones, se propone una cabecera de paso con dos filas de extremos, ordinal0/1 y `UNIQUE(systemhaus_id,customer_id,port_id)` en esos extremos internos, además de FK compuestas y comprobación diferida de exactamente dos terminales distintos del mismo dispositivo. Es una relación separada de los extremos de cables externos: tener un paso y un cable en un terminal es correcto; pertenecer a dos pasos1:1 no lo es. Dos columnas `fromPortId/toPortId` con UNIQUE independientes no bastan. Revisión/locks del cliente y constraints nativos deben impedir la carrera(A,B)+(B,C), no sólo ocultarla en GUI.

La compatibilidad interna tiene una matriz cerrada propia. RJ45↔RJ45 y RJ45↔IDC son posibles sólo según declaración física del paso; el primero puede normalizar el alias PoE sin cambiar UUID. La excepción RJ45↔IDC **no** se añade al validador de cables externos, que sigue rechazándola. Un equipo activo, una boca de radio, un puerto de gestión o de alimentación no se convierte en paso pasivo por compartir grupo o nombre. La correspondencia del catálogo se valida contra la revisión sellada y sus claves de grupo/puerto antes de materializar sus UUID; los campos libres del cliente no la reemplazan.

### Click-Click y ocupación

El usuario sigue seleccionando una boca externa concreta, por UUID/grupo/tipo/cara representada. Se crea o cambia únicamente el cable externo con los controles actuales de permiso, revisión, estado y ocupación. El paso interno se configura o procede de la definición del aparato; no se añade con el mismo gesto que un latiguillo.

Un puerto existente conserva una única conexión externa. Un paso interno no altera ese UNIQUE: conecta dos terminales distintos y no consume dos ocupaciones externas sobre uno. Quitar el paso no desconecta cables silenciosamente; requiere impacto, confirmación y un commit trazable.

### Recorrido y ámbitos

El trazado alterna cable externo → terminal → paso pasivo declarado → terminal → cable externo. Conserva IDs y rutas actuales de cada salto; detecta ciclos y ambigüedad y tiene límites de recorrido/paginación explícitos. No elige arbitrariamente el primer ramal. Una cuenta sin lectura de cualquier tramo no recibe nombres, IDs o longitudes que revelen ese tramo. La revocación se revalida en servidor; no borra archivos ya descargados.

El resultado incluirá revisión coherente de cliente, origen, saltos tipados por sus UUID y motivo de terminación. Vocabulario propuesto: `documented_path`, `open_end`, `continuity_not_documented`, `cycle_detected`, `ambiguous_topology` y `limit_reached`. Ninguno significa servicio verificado: siempre se distingue `serviceVerification:not_verified`. Estado reservado/deshabilitado/defectuoso se muestra como advertencia del elemento documentado y no se borra de la ruta para fingir otra topología. Sin acceso al cliente/origen se rechaza404; no se devuelve un prefijo con datos de ámbitos no autorizados. Un límite alcanzado no se anuncia como final real. Los valores de presupuesto de saltos/tiempo se fijan en la implementación con pruebas de límite, no se toma uno desde texto del navegador.

Mover una Dose o equipo sólo cambia sus rutas de ubicación: identidades y pasos se conservan. Edición/reducción/borrado de grupos o puertos incluye los pasos en el impacto y en la compensación; rechazar una intención deja inventario, revisión, operaciones y auditoría exactos.

### Datos, PoE y AC separados

El trazado inicial afirma una continuidad documental de datos. Conserva los controles PoE/roles actuales, no inventa watts ni contabiliza varias veces una demanda por cada salto. Si el cálculo actual no cubre una ruta pasante, se señala PoE no verificado: no se convierte un tramo desconocido en suministro aprobado.

No se deduce PSE/PD por el color del dibujo, por el nombre `rj45_poe` ni por ver el aparato como AP. Sólo una declaración tipada y respaldada puede documentar esos roles; su ausencia se conserva como desconocida.

AC/DC, UPS, ATS y PDU mantienen sus conectores y roles externos sin relación interna automática. No se mezclan las rutas pasivas de datos con un circuito de alimentación. Incluir circuitos AC sería una decisión adicional de producto, no una deducción del catálogo.

## Plan de implementación condicionado · paso80

No se cambia código hasta resolver el alcance y fijar el contrato. Si se incluye la propuesta:

1. Revisar el contrato con network/arquitectura; fijar relaciones, autoridad, límites de trazado y compatibilidad de tipos físicos. Comparar diagramas E1–E5 antes de modificar SQL.
2. Migración aditiva posterior a050, sin regenerarSQL histórico, con FK compuestas/UNIQUE/checks y permisos de ejecución sinDDL. No inventar pasos para objetos legados ni reescribir sus puertos/cables.
3. Comandos separados para declaración/retirada de pasos y lectura/trazado, con revisión, idempotencia, audit y confirmación de impacto. Catálogo sellado frente a configuración genérica; ninguna autoridad por campos ocultos del frontend.
4. Dos cables externos + un paso1:1: crear, consultar, recargar, segunda cuenta y reiniciar laboratorio. E2 completo exige tres cables externos + dos pasos. Rechazos por ocupación, autoría/scope, ciclo, terminal compartido o tipos ilegales sin efectos parciales.
5. Propagar a snapshot, rutas/consultas/informes/avisos, export/import, backup/restore y migración/rollback; incorporar pasos a impacto, Deshacer/Rehacer y retiro seguro de versiones. Un DTO parcial no cierra80.
6. GUI RC9 y EN/DE/ES: terminales claros, Click-Click intacto, diferencia visual entre cable y paso declarado, aviso cuando la ruta queda incompleta. Sin rediseñar la GUI aprobada.
7. Prueba real PostgreSQL17 con runtime separado y navegador; errores/reintento/concurrencia, literalidad, permisos/revocación, persistencia y compensación. Revisión independiente de la misma candidata completa y guía QA concreta. No actualizar D por completar el laboratorio.

Los instaladores/lectores aún fijados a49 y la integración técnica50 pendiente se concilian antes de presentar una nueva entrega instalable; no se promete compatibilidad sólo por compilar.

## Investigación y decisión de reutilización

Consultas01.12.2026. Reutilizar el catálogo sellado, identidades, puertos y arneses RackClick. NetBox separa puertos de paso y correspondencias front/rear; sirve como referencia conceptual, no como dependencia ni copia de código Django a ASP.NET/Npgsql. Su proyecto declara licencia Apache2.0; una reutilización de código posterior exigiría revisión de su versión/avisos concretos. Hoy no se instala o copia una biblioteca ni cambian versiones/licencias/dependencias.

- [Contrato RackClick de inventario](CONTRATO-INVENTARIO-S1.md), sección Dosen; [hardware/montaje](CONTRATO-HARDWARE-MONTAJE-v1.md); [catálogoSQL17](CONTRATO-CATALOGO-SQL17.md); [grupoK](INTEGRACION-506-GRUPO-K.md); [cierreI06](PASOS-072-076-CIERRE-OBJETOS-SALA.md).
- [NetBox: front ports](https://netboxlabs.com/docs/netbox/models/dcim/frontport/) y [rear ports](https://netboxlabs.com/docs/netbox/models/dcim/rearport/): identidades y correspondencias, con posiciones si hay mapeos múltiples. La propuesta RackClick inicial sigue1:1; no copia automáticamente esa cardinalidad mayor.
- [Repositorio original NetBox](https://github.com/netbox-community/netbox): fuente conceptual y licencia, sin adoptar el código o stack.
- [METZ E-DAT Cat6A130910-I, ficha de fabricante](https://www.metz-connect.com/externalfiles/130910-I/935942.PDF): módulo con bocaRJ45 y terminaciónIDC, no dosRJ45. [Familia E-DAT](https://www.metz-connect.com/virtuelle-welt/e-dat-modul.1cc.en.html): uso en panel/toma y declaraciones PoE.
- [METZ E-DAT coupler1309A0-I](https://www.metz-connect.com/home/products/industrial-data-and-signal-transmission/plugs-and-jacks-for-network-cabling/rj45.6f1.en.html?id=1309A0-I): acoplador diferente del móduloRJ45/IDC. No se redistribuyen fotografías/PDF del fabricante ni se afirma certificación del cable instalado.

## Estado y registro

La investigación y el diseño son preparación, no implementación ni aceptación de Wascar. Antes de decidir, los cuatro checkpoints siguen formalmente pendientes y el índice permanece43,50/100. El dictamen independiente indicará si el contrato es suficiente para implementar y señalará las decisiones que siguen reservadas a Wascar.
