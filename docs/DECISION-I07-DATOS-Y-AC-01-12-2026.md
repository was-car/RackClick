# I-07 · inclusión de datos y alimentación AC

**Decisión de Wascar, 1 de diciembre de 2026.** A la pregunta que ofrecía incluir la ruta completa de datos, incluir también pasos internos de alimentaciónAC o aplazar rutas internas, respondió literalmente **«1 y 2»**. Respuesta recibida antes de iniciar la implementación. Registro de recepción:2026-12-01T07:37:37Z,08:37:37Europe/Berlin; la hora registra la consulta del reloj tras recibirla, no una hora de emisión acreditada del usuario.

Se incluyen en la primera entrega:

1. Ruta documental completa switch → latiguillo → patch panel → cable fijo → Dose → latiguillo → equipo, con terminales explícitos y pasos pasivos.
2. Pasos internos de alimentaciónAC como relaciones de alimentación documentadas, además de los cables externos y roles existentes.

No se elige el aplazamiento. La decisión sustituye la propuesta inicial que manteníaAC únicamente externo. Los pasos77–80 continúan como objetivo activo; su cierre requiere contrato, implementación y pruebas según cada criterio. Esta respuesta no equivale a aprobar una implementación que todavía no existe ni a aceptar QA.

## Interpretación técnica registrada por el coordinador

Datos y alimentación necesitan relaciones diferentes. Un acoplador de datos es1:1; una PDU puede relacionar una entrada con varias salidas. En una ATS con dos entradas se conservan alternativas sin unir las fuentes ni seleccionar automáticamente una. Las relaciones de una UPS no acreditan bypass, conversión, autonomía o modo de batería.

No se infiere suministro real, fase, protección, voltaje, conmutación, circuito o capacidad a partir del dibujo. PoE se documenta separadamente y los valores desconocidos siguen desconocidos. Si hiciera falta simulación/certificación eléctrica, sería otro requisito: no está expresado en las opciones elegidas.

Se conservan D, las VM, QA previa, SQL/candidatas históricas y las identidades/cables existentes. No se modifican pesos o textos congelados: I-07 mantiene peso0 y el índice43,50/100 hasta otro resultado acreditable del inventario puntuado. No se reutiliza el texto «decisión pendiente» de la preparación anterior como si fuera el estado actual.

Referencias: [propuesta inicial congelada](PROPUESTA-I07-TERMINALES-Y-PASOS-INTERNOS.md), [plan numerado](PLAN-PENDIENTES-NUMERADO.md)77–80, [contrato inventario](CONTRATO-INVENTARIO-S1.md). La propuesta y su evidencia anterior se conservan como preparación histórica; el contrato nuevo registra el alcance1+2.
