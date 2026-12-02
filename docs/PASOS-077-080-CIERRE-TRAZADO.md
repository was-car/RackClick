# Pasos77–80 · terminales, pasos internos y trazado

1 de diciembre de2026. **Implementados datos y dependencias internas AC**, alcance1+2 confirmado por Wascar. Candidata técnica51-04, separada de D y de los instaladores publicados. La decisión sustituye la propuesta inicial de preparación que dejaba AC sólo externo. La adopción de la instalación sigue correspondiendo a Wascar.

## Qué se puede hacer

- Seguir una ruta switch → panel RJ45/IDC → cable fijo → Dose → latiguillo → equipo, distinguiendo cada cable externo de cada paso interno. Una cara o un número de puerto no crea continuidad.
- Configurar explícitamente un paso pasivo en un equipo genérico o materializar la correspondencia de una revisión sellada del catálogo. Un AP/router activo no se convierte en un puente por sus interfaces o su nombre.
- Declarar entradas/salidas AC de PDU, ATS o UPS. Se muestran dependencias y alternativas, sin unir las entradas de una ATS ni seleccionar una fuente activa. No se afirma circuito, energización, batería, bypass, fase, protección o suministro PoE medido.
- Mantener UUID de terminales, una conexión externa por terminal, estados, cables, auditoría y revisión; duplicar con identificadores nuevos y referencias remapeadas; Deshacer/Rehacer con validación del estado actual.

En la infraestructura del cliente, despliega **Pasos internos y trazado**, elige equipo y pulsa **Configurar pasos internos** o **Usar correspondencia sellada del catálogo**. La retirada requiere confirmación. Elige un terminal y la dirección de datos o AC; **Trazar ruta** lee la revisión actual. Click-Click sigue creando exclusivamente los cables externos. La interfaz mantiene EN/DE/ES y los nombres literales del usuario.

## Comprobaciones ejecutadas

- Candidata completa:79archivos, servidor y frontend construidos con SDK10.0.401/Node24.21.0 fijados, sin restaurar/cambiar dependencias. SQL051 aditiva;001–050 conservados.
- API/PostgreSQL17.11:14/14focos finales. Incluyen ruta IDC de tres cables y dos pasos en ambos sentidos,24pares sellados, AC1:N/ATS, rechazos atómicos, permisos/ámbitos/revocación, replay/conflicto, reinicio propio, duplicación y compensación nativa.
- Registro/migración/lector de backup/remapeo/límites:23/23pruebas CLR. Preflight rechaza tres clases de colisión legada sin efectos y conserva50recibos anteriores.37comprobaciones nativas, ACL del runtime sin propiedad/DDL y constraints diferidos contrastados en laboratorios nuevos.
- Backup PostgreSQL custom y restore en otra base/owner nuevos:70tablas,5010filas,132partes del diario y51recibos exactos; sólo se excluyen datos de las tres colas transitorias autorizadas. Login nuevo, replay, Deshacer/Rehacer y trazado posteriores pasan. Ensayo en el mismo clúster/host; no acredita traslado entre máquinas ni un instaladorWindows51.
- Concurrencia nativa: espera RC observada, rechazo23514 de retipo incompatible, rechazo25001 bajo RR y commit válido sin UPDATE artificial del aparato.
- Frontend:1478/1478pruebas finales. Edge real: dos guardados de mapa, lectura de alternativas, confirmación de retirada, recarga y otras cuentas; ES/DE/EN y panel a390px. No aceptación manual de Wascar. Parada/reapertura del laboratorio conserva14tablas exactamente.

No se suman ejecuciones repetidas como funciones adicionales. Los informes distinguen pruebas del implementador, del revisor y límites. Las compilaciones y los binlogs completos permanecen privados.

## Compatibilidad y límites

`rackclickInternalTopologyV1` es una propiedad reservada, validada por entrada tipada y PostgreSQL. Un patch libre o archivo legado no la activa. Import/export v2 declara `internalTopologyV1`; inventarios sin mapa conservan el formato1. Backup/restauración de inventario no transporta cuentas, MFA o configuración de seguridad. Las plantillas lógicasV1 no copian UUID ni mapas físicos de instancia.

El trazado es documental, con causas de fin, ciclos y límites256saltos/64rutas/4096expansiones. La fibra sin correspondencia adoptada termina como continuidad no documentada. No se inventan conversiones, bocas de radio o puentes entre interfaces activas. No se presenta toda familia de informeCSV/Excel/SVG como trazado completo: las nuevas lecturas y el JSON de inventario conservan el mapa; los informes directos mantienen su alcance anterior.

D, las VM, QA previa, RC9, candidatas49/50 y entregas históricas se conservan. No se instaló, publicó ni actualizó D/GitHub. La candidata51 no sustituye automáticamente a un instalador todavía fijado a otro esquema.

## Registro

[Decisión de Wascar](DECISION-I07-DATOS-Y-AC-01-12-2026.md) · [contrato](CONTRATO-I07-DATOS-Y-AC-v1.md) · [plan ejecutado](PLAN-I07-PASOS-077-080.md) · [guía local](../GUIA-QA-I07.html) · [evidencias](../evidence/s1-20261201/i07-077-080-implementacion/RESULTADOS.md).

I07 tiene peso0 en la estructura congelada. El cierre técnico de77–80 no crea puntos nuevos: **índice del cierre restante43,50/100**. No equivale a un porcentaje global nuevo ni a la aceptación de Wascar. La conciliación final registra los cuatro estados y conserva los pesos y las otras52tareas.
