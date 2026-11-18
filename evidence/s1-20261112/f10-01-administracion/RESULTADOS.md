# Paso34 · administración MFA existente y política45

12.11.2026. **F-10.01 cerrado técnicamente con revisión independiente favorable.** Se conservan D y las instalaciones anteriores sin acceso. Se reutiliza la implementación API/panel antes de escribir código. No fue necesario cambiar producto: sólo dos pruebas C# nuevas y corrección diagnóstica/de esperas del guion Browser existente.

## Contrato e invariancia

El criterio compatible de F10.01 ya existe: Mi seguridad y Métodos de autenticación del usuario seleccionado, activar/desactivar/reset con autoridad global vigente, reautenticación, revisión/idempotencia, auditoría y último administrador protegido. La [matriz](MATRIZ-CRITERIO.md) identifica cada parte.

Siete componentes coinciden por SHA con el manifiesto F0804: gestión/endpoints/gracia/autenticación/panel/pruebas HTTP/último administrador. El adaptador mfa-account coincide con el baseline público65156d4. ServerApp/AdminUsers cambiaron después para Datos y copias: el Browser actual contrasta ese encaje. [REUTILIZACION.json](REUTILIZACION.json) y [FUENTES.json](FUENTES.json) fijan los bytes.

Servidor de pruebas y de20: `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, frontend `03537b7f59e0d71ef83f45401a95377578f716ce26030ab9ff6086570c017ef4`, ambos sin reconstrucción/cambio. Se compiló únicamente Quality con `BuildProjectReferences=false`; tests `1a08e27c0106a3bd7c916cc228969ebf92a09b7bce045db9230c78d205ec696d`. SDK10.0.401/runtime10.0.12, PostgreSQL17.11 nuevo, owner/runtime separados, sin DDL del rol de ejecución. Binlog privado de esa compilación; VSTest directo no invoca MSBuild.

## Ejecuciones actuales

| Comprobación | Resultado | Atribución |
|---|---|---|
| Quality focal PG |24/24PASS,0omitidos |14gestión+3HTTP+5último administrador+2nuevas; no sumar las2 otra vez. |
| Node contratos/diario/textos MFA |66/66PASS,0omitidos | Adaptador y mensajes actuales, sin backend sustituido como pruebaPG. |
| Edge/Kestrel/PG actual |1/1PASS,8checks,0excepcionesJS | Gracia35, exención/idiomas, activación propia/enrolamiento/recibo histórico, administración del destino/reset y siguiente TOTP. |
| Revisor |2/2PASS PostgreSQL nuevo,0omitidos | Repite sólo los dos casos nuevos, sin build; clúster propio detenido. [Dictamen](review/DICTAMEN.md). |

Los focos nuevos verifican reset propio con rechazo de contraseña inválida sin cambios, revocación/pending, plazo intacto y login sólo enroll; y desactivación ajena dentro de gracia con autoridad MFA, plazo intacto, recibo exacto sin duplicación, revocación y una auditoría. Pasaron en la primera ejecución sobre el producto ya existente. **No hay fase roja de un bug del producto ni feature reimplementada.**

Comandos privados: `C:/Python312/python.exe -X utf8 -B C:/RackClick_SVR/.local/f1001-20261112/run.py build`, después `foci`, `node` y `browser`. Cada invocación guarda salida exclusiva. Build usa Release/no-restore/sin recompilar referencias y binlog único; foci/Browser usan VSTest sin build/restore. Cada laboratorio crea clúster propio y queda detenido; no reutiliza una base instalada. El alias de Node es una junction privada ignorada hacia la herramienta ya fijada, sólo para el runner histórico, no producto ni paquete.

## Dos fallos de guion conservados y corrección

Los primeros Browser terminaron0PASS/1FAIL, ambos después de cuatro checks y antes del POST administrativo. En el segundo se midió: botón `disabled=false` pero `matches(':disabled')=true`, fieldset de cuentas deshabilitado e inventario todavía cargando, sin intención/error. El guion sólo comprobaba la propiedad local y trataba de pulsar un control aún bloqueado por su padre; no se había producido la mutación solicitada.

Se corrigieron únicamente tres esperas a `matches(':disabled')` —selección, acción y guardar— y se añadió diagnóstico neutral sin DOM, cuerpos, QR, cookies ni credenciales. Se conservan todas las aserciones y la pausa62s del límite productivo10/minuto; no se cambia reloj, límite ni se reintenta POST. El tercer intento nuevo pasó los8checks con los mismos binarios de producto. [PRUEBAS.json](PRUEBAS.json) conserva los tres resultados y sus hashes; no se presenta una secuencia originalmente verde.

Fuente primaria del ajuste del runner: [HTML Standard, controles deshabilitados](https://html.spec.whatwg.org/multipage/form-control-infrastructure.html#enabling-and-disabling-form-controls:-the-disabled-attribute), consultado12.11.2026. Define el efecto del fieldset padre sobre sus controles. Decisión: esperar la disponibilidad efectiva, conservando la protección y sin añadir una dependencia.

## Versión de plan y límites

El [documento v4](../../../docs/CONCILIACION-F10-GRACIA45-V4.md) conserva íntegra la v3 y declara cuatro campos congelados de F10 incompatibles con la decisión confirmada: título, cierre y textos.03/.04. El rebase mantuvo pesos/IDs/estados y concedió0puntos; tras revisión se acredita únicamente F10.01 pending→done con1/2 existente:2279/84→2321/84=27,630952…,27,63/100 del cierre restante. F10.02–.05 y los hitos completos siguen pendientes.

HTTP/Browser usan un proveedor sintético sólo DI y transporte loopback; los focos de almacén usan material/flags del fixture. No se afirma una nueva lectura bajo SID de servicio real, instalación20, prueba de custodia, actualización de D o aceptación final de Wascar. Se reutilizan los resultados históricos29.10/F0804/F0805 con su atribución;378historicas no se ejecutan otra vez. No hay commits, push, cambios de política instalada ni nueva versión binaria.

## Conciliación final

Se aplicó `RC-CIERRE-20261112-v4` con fingerprint `e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`, conservando el snapshotv3 íntegro y su hash. El texto de F10.01 no cambia; los cuatro campos incompatibles del resultado y.03/.04 se alinean por la decisión confirmada, sin otra aprobación ni crédito por rebase. Sólo.01acredita1/2:57done/221pending/2in_progress,53resultados/280checkpoints/268números. Otros resultados y pesos intactos; hitos completos pendientes salvo definición ya confirmada.

La revisión se realizó sobre la propuesta y resultados previos a este cambio de estado. Se preservaron esas copias; la documentación y contabilidad se concilian después conforme al dictamen, sin atribuirlas a su autor. Las salidas JSON de pruebas y los binarios permanecen idénticos.
