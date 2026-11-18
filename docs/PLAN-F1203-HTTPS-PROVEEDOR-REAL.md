# Paso 46 · HTTPS y proveedor Windows real

16.11.2026. Ejecución del criterio existente F-12.03, después del cierre de45. Usar `superpowers:executing-plans` para esta tanda y revisión independiente antes de acreditar. No es una capacidad nueva ni un instalador.

**Objetivo:** comprobar la candidata44 exacta con proveedor Windows productivo, TLS validado y navegador, y repetir la regresión afectada tras completar MFA. Spec: F-12.03 de `PLAN-CIERRE-RACKCLICK.json`, `CANDIDATA-MFA-F12-48-01.md` y decisión vigente de gracia45/exención global.

**Arquitectura y herramientas:** reutilizar el arnés nativo F09.04 en una copia privada nueva, servidor768/frontendf46d/SQL48 de44, .NET10.0.12, PostgreSQL17.11 y el shim Windows existente sólo si sus fuentes y38archivos coinciden. Navegador Edge/CDP con Node ya fijado, sin dependencia nueva. No se traslada la prueba de una DLL por similitud.

## Restricciones

- Conservar D sin acceso. Usar únicamente E después de que Wascar la encienda y se confirme identidad/Tools; no encender, apagar ni revertir VM. Conservar instalaciones, servicios, cuentas y certificados anteriores de E.
- UUID, cuenta estándar, dos servicios manuales, raíces y puertos nuevos; comprobar colisiones antes de mutar y ligar cada acción al plan/pines/host. No ejecutar la parte de pérdida, rotación, custodia o Restore del arnés anterior.
- Servidor publicado exacto, sin DI o confianza de fixture: `ProcessMfaHostIdentity`, SYSTEM/Administradores fijos, SID real estándar y `--mfa-keys-init`. SQL owner/runtime separados, no DDL en ejecución. No leer ni reutilizar claves reales de instalaciones anteriores.
- CA y leaf propias, SANlocalhost; según la adenda de ejecución, CA pública pinada temporalmente en MachineRoot de E con journal/recuperación, retirada exacta y lectura fresca. No ignorar errores TLS ni usar callback permisivo. Conservar certificados ajenos y las observaciones de snapshot. PFX, passwords, semillas, cookies, perfiles y logs privados.
- Ningún cambio de producto, dependencia, versión, instalador, commit o publicación previsto. Si aparece un defecto, conservar el negativo y fijar una nueva candidata antes de acreditar.

## Tareas y comprobaciones

- [x] Capturar Git, fuentes, ledger/QA y evidencias43–45; verificar conjunto44 y el cierre45. Revisar la investigación y los guiones nativos existentes antes de adaptar nada.
- [x] Preparar fuera del árbol compartido una copia acotada del arnés: sólo Provision, StartApp, StopApp y StopOwnDatabase. Excluir creación de custodio/sobre y comandos de pérdida. Mapear los18archivos frontend exactos a `server/wwwroot`, sin reconstruirlos. Mantener guardias e identidades coordinadas y revisar el diff antes de E.
- [x] Preparar un foco de navegador reutilizando los recorridos ya comprobados: enrolamiento, siguiente login, cookies Secure/HttpOnly/Strict y rutas, rechazo antes del factor, recarga, mismo actor y regresión pertinente después de MFA. Salida sanitizada sin valores de seguridad ni imágenes del QR.
- [x] Con E disponible: preflight de sólo lectura y plan fijado; ejecutar únicamente el laboratorio nuevo. Observar composición productiva, ACL/SID y rol SQL restringido, cadena TLS/nombre y navegador sin bypass. Medir aplicación/SQL/frontend y entradas antes/después, sin inferir resultados de Running o de una URIHTTPS.
- [x] Detener sólo los servicios propios al terminar y retirar sólo la confianza de CA propia. Conservar estado/recibos para diagnosticar un fallo; no repetir una acción incierta ni borrar por nombre recursos ajenos.
- [x] Revisión independiente del código de ensayo, recibos, identidad binaria y resultados; documentar límites/reutilización y actualizar el checkpoint sólo si cumple su criterio.

## Foco de revisión

Confirmar que el servidor usa la composición productiva, que el certificado se valida realmente en Edge, que las cookies son Secure sobre transporte real, que el enrolamiento y el siguiente login conceden API sólo después del factor y que la regresión usa el frontend final. Verificar limpieza de la CA y parada propias, y conservación de E/D. TestServer/DI de45 y callbacks TLS históricos no sustituyen estos controles.

F12.03 tiene peso0: **32,13/100 del cierre restante sin incremento por esta tanda**. No cierra F12.04/.05 ni la instalación/aceptación de la entrega Windows. Mientras E esté apagada, sólo se preparan y revisan archivos locales; no se declara ensayo real.

## Adenda de ejecución y ajuste del arnés

Wascar confirmó E iniciada. Se verificó su identidad, Server2025 noDC, cuenta elevada y ausencia de colisiones. La preparación05 usa2036archivos (más plan), no los2035 de la preparación inicial conservada. Provision pasó: esquema48, cuenta estándar y dos servicios manuales propios. Se preservan el parcial04 y los intentos fallidos; no son instalaciones adoptadas.

Se corrigió en guiones privados, sin tocar el paquete ni producto: pg_ctl con salida directa a archivos para no esperar EOF heredado; Context explícito de la tarea SYSTEM; observación elevada de los metadatos que WMI oculta a la cuenta estándar. La cuenta estándar sigue comprobando SID/cadena/tiempo y ejecutando el navegador. No se confunden prefijos VoidTaskResult del padre con un fallo del hijo.

El almacén CurrentUserRoot rechaza la importación en esta sesión no interactiva (UI no permitida); ambos negativos dejaron el almacén restaurado. Se ajusta explícitamente el diseño de confianza: **CA pública propia temporal en LocalMachineRoot de E**, con DER pinado, ausencia previa, journal durable antes de importar, recuperador pinado para interrupciones y retirada exacta más snapshot final. Esto amplía temporalmente la confianza a todos los usuarios de E; no se afirmará que MachineRoot nunca cambió. No se importa PFX/clave privada, no se alteran certificados previos, no hay bypassTLS y D queda fuera.

E se apagó durante el diagnóstico y Wascar confirmó su nuevo encendido. No se operó power/snapshot desde herramientas; después del reinicio se compararán estados/modos de servicios previos, sin afirmar igualdad de sus PID. El recibo antiguo se conserva en history; el nuevo arranque fue expreso. Faltan aún el resultado de los tres recorridos, limpieza y revisión final; esta adenda no acredita el checkpoint.

Cierre técnico:3 recorridos/16 bloques funcionales PASS, proveedor Windows real y TLS validado; arnés/hijo fallan por snapshots globales distintos. CA propia retirada y17 raíces previas presentes; una raíz adicional no atribuida conservada. Parada propia y preservación contrastadas. [Dictamen](../evidence/s1-20261116/f12-03-https/review/DICTAMEN.md). No se cierra47/48 ni se habilita QA.
