# Paso 40 · F-11.02 · reautenticación por familias

16.11.2026. **Cerrado técnicamente con revisión independiente favorable.** Worktree existente de25c6226, con33–39 conservados. No se accedió a D, VM, SCM, cuentas o instalaciones. Sin commits, push, release o despliegue.

## Lo existente y la decisión previa

La revisión de lectura distinta localizó13 llamadas a `api.login`:1acceso inicial y12reautenticaciones. Todas esperaban el coordinador ya aprobado en [F11.01](../f11-01-coordinador/RESULTADOS.md); no se encontró ni se afirma un bypass por familia. Las pruebas anteriores de transporte/actor y navegadores por contraseña no demostraban todos los manejadores con202 pendiente.

Se conserva esa implementación y se añade únicamente la entrada local que faltaba en el alta de usuarios, que antes sólo indicaba volver a iniciar sesión. No se crea otro helper, framework o proveedor. Investigación: código vigente y [primer flujo MFA](../../../docs/MFA-GUI-PRIMER-FLUJO-27-10-2026.md), más [OWASP Authentication: reautenticación y sesiones](https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html). Sin biblioteca, versión, SQL o dependencia nueva; gracia45/exención global intactas.

## Cambio de producto y revisión

Único archivo de producto modificado en40: `AdminUsers.jsx`. Tras401/actor_changed aparece un formulario de contraseña del operador, separado de la contraseña del usuario nuevo. Espera `api.login` completo con MFA, exige actor original y scope vigente, relee diario/lista mediante autorización actual del servidor y conserva la intención. No envía el alta automáticamente ni guarda contraseñas en el diario. Reutiliza clases RC9 y diccionario EN/DE/ES.

Dos observaciones de revisión de esta entrada se reprodujeron antes de corregir: un callback fuera de scope podía ejecutar logout de otra identidad, y el reset de actor/API no limpiaba el nuevo campo efímero. Rojo41=39PASS/2FAIL, después41/41PASS. Se añadió la guardia inmediatamente después del await y la limpieza al reset. No se extrapolan esos hallazgos a las12entradas invariantes sin reproducción. [Diff](CAMBIOS.diff), [integridad](INTEGRIDAD.json), [matriz13familias](MATRIZ-FAMILIAS.md).

## Verificación realmente ejecutada

| Foco | Resultado y alcance |
|---|---|
|Manejadores reales extraídos + RackClickApi real, referencia|36PASS/3FAIL: sólo faltaba la entrada de alta. Pausa202, actor distinto y cancelación de12familias ya pasaban.|
|Mismos39 después del alta, más2negativos de revisión|41/41PASS. Setters, scope, diario y lecturas son seams; no montaje React ni PG por cada fila.|
|Regresión frontend final|94archivos/1129PASS/0FAIL/0omitidas; incluye41 y los24casos de onboarding/recibo con nombres no `*.test.mjs`. No se suman otra vez como resultados ni puntos.|
|BuildQuality|SDK10.0.401, Release/no-restore/BuildProjectReferences=false, binlog privado:0errores/0advertencias. Tests249cc298…; servidor768df75e… intacto. Sólo cambia el fixture C# para compartir host y añadir el Fact.|
|Frontend privado|18archivos; sóloapp.js cambia desde la variante39cf25 a9d624052…. No se sobrescribe20 ni se construye instalador.|
|Edge/PG referencia39|Fallo esperado al buscar el formulario local ausente, después de enviar la preparación y recibir401. Rojo válido por ese alcance; los intentos previos de arnés no cuentan.|
|Edge/PG final|**1Fact nuevo PASS,3comprobaciones**, clúster PG17.11 propio detenido. Enrolamiento inicial, alta expirada con MFA, preferencia expirada con MFA; actor original, sin POST duplicado, consulta/cancelación explícitas y contraseña nueva vacía.|
|Regresión GUI común reutilizada|Fact original de login/enrolamiento/siguiente verify:1PASS/6comprobaciones en un intento parcial anterior, con misma aplicación final y misma QualityDLL. Su script y código permanecen invariantes. No se presenta aquel conjunto de2Facts como totalmente verde.|

El recibo final enlaza hashes de fuentes, DLL, ejecutor y18archivos de frontend medidos **antes** de arrancar el navegador. [Ejecuciones](EJECUCIONES.json), [inputs/resultado nuevo](BROWSER-CORRECTED.json), [GUI reauth](NAVEGADOR-REAUTH.json), [regresión GUI reutilizada con su límite](NAVEGADOR-REGRESION-LOGIN.json), [frontend](FRONTEND-LABORATORIO.json).

## Intentos y errores conservados

- Primer rojo Node35/4 incluía una expectativa errónea del arnés: NameDialog transforma401 en `credentials_invalid`; cancelación no concede autoridad. Corregida la expectativa, referencia36/3. Primer verde38/1 omitía el setter `setStatus` en el seam; se añadió al arnés sin cambiar producto por ese fallo.
- La carpeta privada se intentó crear con una sobrecarga de Directory no disponible en PowerShell7; se utilizó la extensión ACL existente. No se creó un directorio abierto ni se modificaron permisos ajenos.
- Tres referencias Edge y el primer intento corregido no alcanzaban el envío del alta o encontraban el nombre vacío: el arnés escribía antes de terminar la carga inicial. Los booleanos de formulario confirmaron nombre inválido y contraseña válida. Se esperó el botón habilitado y `:disabled` real del fieldset antes de escribir. Esos intentos no son evidencia del fallo de reauth.
- Un intento posterior llegó a completar la nueva entrada y las preferencias, pero el arnés no manejaba el `window.confirm` nativo al cancelar. Se añadió aceptación CDP sólo tras la acción esperada y se exige exactamente1confirmación; los demás diálogos se rechazan.
- Otro intento no produjo la consulta/cancelación de alta tras MFA: usaba `.disabled` propio, ignorando el fieldset que se recarga al cambiar CSRF. Se esperó `:disabled` y la respuesta GET original antes de cancelar. No se modificó producto por estos errores de sincronización.
- Todos permanecen en [INTENTOS-NAVEGADOR.json](INTENTOS-NAVEGADOR.json) y registros privados. El rojo Edge válido precede al último ajuste de confirmación, que sólo se alcanza después de la ausencia de formulario; no se afirma un arnés byte a byte idéntico en rojo/verde. La sensibilidad principal tiene además los negativos Node previos y revisión distinta.

## Límites y siguiente trabajo

Edge usa proveedor sintético DI, Kestrel loopbackHTTP y rol PostgreSQL sin DDL; no TLS/DPAPI/token de servicio, New/Restore, reinicio ni adopción. El401 de preparación se provoca mediante logout real de la cookie; no se espera un vencimiento temporal por reloj. La pérdida de respuesta se provoca antes del commit. Sólo dos familias tienen recorrido GUI nuevo; las13tienen prueba de callback/coordinador, no13navegadores reales. El PASO39 conserva su dictamen y el backend no cambió.

F11.03 conserva la matriz de borradores/journal, caducidad/recarga y segunda sesión. Ahí se revisarán `userStatus` después de su espera, lifecycle de las otras entradas y edición antes de completar carga inicial. F11.04/.05 y los hitos del resultado completo permanecen pendientes. La variante no está en edición20 ni en D; QA-182planned y guía regenerada no significan disponibilidad instalada ni aceptación personal de Wascar.

Tras revisión favorable se acredita sólo F11.02 con el1/2existente:2531/84→2573/84, **30,13→30,63/100 del cierre restante**. Sin pesos, baseline o criterios nuevos y sin porcentaje global nuevo del producto.

## Sincronización conservadora de la raíz

La raíz tenía una variante anterior, sin composición Data20, distinta del before del worktree. El guard paró antes de sobrescribirla. Se preparó sólo el delta de reauth sobre esa base: conserva el resto de su composición, mismo bloque revisado,41callbacks PASS y [adenda independiente](review/ADENDA-RAIZ.md). [Hashes y límites](SINCRONIZACION-RAIZ.json), [diff](DELTA-RAIZ.diff). No se afirma GUI completa de la raíz; Edge/1129 siguen ligados al worktree y variante9d62.
