# Guion vigente de MFA · candidata interna F12-48-01

17.11.2026. **Revisado independientemente. No ejecutar en D ni usar como instalador.** Este guion sustituye, para esta candidata, las referencias de futuro de los guiones F11. Los documentos de C/instalador10 y las ediciones20 conservan su alcance histórico.

## Qué hay disponible

El ZIP interno `RackClick-F12-48-01.zip` contiene la aplicación y material técnico de revisión. Su formato es `CANDIDATE.json`, no `bundle.json`: **no abrirlo con el instalador, OfflineBundle u Online20, ni copiar sus DLL a un servidor existente**. La versión de aplicación es esquema48; el frontend y los bytes exactos figuran en el [registro actual](F12-DISPOSICION-QA-48-01.json).

La matriz HTTP ya se ejecutó contra esta DLL y el ensayo HTTPS/proveedor Windows se hizo en un laboratorio separado de E. Se dispone de revisión de seguridad por rutas. Eso no crea una instalación soportada ni concede autoridad para cambiar D. Los casos QA181–186 siguen `planned`, y sus observaciones/resultados personales no se modifican.

## Antes de una futura prueba manual

El coordinador debe entregar una instalación de laboratorio identificada, con paquete Windows integrado y verificado, URL HTTPS y certificado correctos, cuenta de prueba y rol/ámbito definidos. Su entrega debe enlazar esta candidata por hashes y contar con la revisión de la cadena instalada. Si falta alguna condición, registrar **No disponible** y detenerse; no improvisar instalación o reparación.

En ese laboratorio, únicamente:

1. Abrir Microsoft Edge desde Inicio. Escribir la **URL HTTPS de esa instalación** indicada en su recibo; no copiar una IP histórica de C, D o E. Si hay advertencia de certificado, no omitirla: detenerse y guardar el código/hora sin secretos.
2. Consultar localmente las credenciales de aplicación de la cuenta sintética asignada. No usar la contraseña de Windows ni una cuenta personal para negativos destructivos. No enviar contraseñas, QR, semillas, cookies, TOTP o códigos de recuperación por chat o informes.
3. Abrir la guía `GUIA-QA-WASCAR.html` y **Guardar copia de mis resultados** antes de actualizarla. Ese JSON es privado. Este documento no rellena ni cambia las casillas de Wascar.
4. Elegir Español en el selector de idioma. Si se prueba EN/DE, cambiar sólo el idioma de interfaz, conservando nombres de usuarios/clientes tal como fueron escritos.

Los pasos siguientes son **expectativas de QA**, no una afirmación de haberlos ejecutado todos en una instalación nueva durante48. La cobertura ya existente se distingue en la tabla final.

## QA-181 · completar el acceso antes de abrir clientes

1. En el formulario inicial introducir **Usuario** y **Contraseña** de la cuenta asignada y pulsar el botón de inicio de sesión. Para este recorrido debe estar preparado el requisito de enrolamiento; una cuenta global exenta sin factor puede entrar sólo con contraseña por diseño.
2. Para la cuenta pendiente, comprobar el diálogo **Configura tu autenticador**: no deben aparecer clientes ni administración. Pulsar **Configurar autenticador** una vez y esperar el resultado.
3. Escanear el QR con el autenticador privado o usar **Clave de configuración manual**. Introducir un TOTP actual en **Código de autenticación de seis dígitos** y pulsar **Confirmar autenticador e iniciar sesión**. Sólo la confirmación válida debe abrir la aplicación. No registrar el QR o la clave en capturas.
4. Pulsar **Cerrar sesión** en la parte inferior de la barra lateral. Entrar de nuevo con contraseña: debe mostrarse **Verifica tu inicio de sesión**. Introducir un código nuevo y pulsar **Verificar e iniciar sesión**. No reutilizar el código que acaba de ser aceptado.
5. En una cuenta sintética aparte, un único código incorrecto debe dar rechazo sin conceder acceso. No forzar cinco fallos en la cuenta que se necesita para seguir probando. Bloqueo, rate limit, replay, concurrencia y caducidad se acreditan con los negativos automáticos de45, no con intentos repetidos sin plan.
6. Cancelar mediante **Volver al inicio de sesión** o recargar durante un desafío. Debe descartarse el formulario transitorio sin abrir clientes; el nuevo login inicia otro desafío. Una respuesta antigua no cambia la cuenta actual.

## Mi seguridad y administración de otra cuenta

1. Ya dentro, barra lateral → zona del nombre de sesión → **Mi seguridad**. Comprobar usuario, estado del factor y fecha/aviso de política. Para una cuenta ya configurada, no repetir el enrolamiento.
2. En una cuenta sintética que permita la acción, pulsar **Activar MFA**. Introducir **Tu contraseña actual**, marcar **Entiendo el efecto sobre esta cuenta y sus sesiones** y pulsar **Confirmar cambio**. Esperar confirmación del servidor. Continuar con el nuevo login/enrolamiento indicado; no asumir que enviar el formulario ya activó un factor confirmado.
3. Un administrador con `security.manage` y sesión que haya completado MFA puede abrir **Usuarios** → **Métodos de autenticación** → **Usuario seleccionado**. Confirmar la identidad objetivo antes de cualquier acción. El administrador administra requisitos/restablecimientos; nunca recibe el QR o secreto del otro usuario. Para su propia cuenta debe usar **Mi seguridad**.
4. Un administrador sólo de cliente no recibe la exención global por su etiqueta de grupo. La exención exige las capacidades **globales** `systemhaus.manage` y `security.manage`. Las cuentas ordinarias, técnicos y administradores de clientes tienen45días: nuevas desde creación, existentes desde activación persistida de la política.
5. Desactivar durante la gracia no reinicia la fecha. Vencido el plazo, contraseña sola y sesiones previas sin MFA no conceden acceso normal. El administrador global exento puede administrar su propio factor con las comprobaciones previstas. No cambiar reloj del sistema ni fechas de una DB instalada para ensayar el vencimiento; ese negativo usa un fixture automatizado aislado.

## QA-182/183/185 · reautenticación y operaciones pendientes

1. Usar una cuenta sintética con permisos de la familia que se prueba. En **Usuarios**, preparar un alta, restablecimiento de contraseña, cambio de activación o gestión de sesión; no confundir la contraseña nueva del usuario con la **Contraseña** del operador cuando se pide reautenticar.
2. Para catálogo: cliente → barra de herramientas → **Catálogo RC9 / Mis favoritos**, **Mis plantillas privadas / Crear configuración nueva** o **Plantillas compartidas**. Para preferencias: cabecera **Clientes** → **Idioma/Tema**, o **Paleta** → tipos de puerto/parejas de categorías.
3. La preparación de401 o respuesta perdida corresponde al arnés de laboratorio. No cortar el servicio, manipular cookies o caducar cuentas reales para provocarlo. Tras401 debe conservarse el actor original y aparecer la entrada local para iniciar sesión de nuevo.
4. Introducir la contraseña del **operador original** y completar el diálogo MFA. No debe enviarse una escritura automáticamente ni cambiarse el destinatario, cuerpo, revisión o UUID del pedido anterior.
5. Usar **Consultar/Comprobar resultado original** de esa familia. Si corresponde, reintentar explícitamente la misma petición; no crear otra mientras la primera siga incierta. Un cambio de cuenta o cancelación no concede autoridad a respuestas tardías.
6. Marcar sólo las interfaces realmente recorridas. El ensayo nativo de46 cubre alta de usuario y preferencias; no demuestra por sí solo todas las13interfaces. Los casos detallados y la regresión frontend de43 conservan su propio alcance.

Para **QA-183**, después de que el arnés deje una petición sintética pendiente, recargar la página. Debe conservarse su referencia/intención recuperable sin reenviarla automáticamente ni guardar la contraseña o un desafío como autoridad. Volver con el actor original y consultar el resultado antes de otra escritura. En otro perfil, usar una cuenta distinta: no debe apropiarse de aquella intención o recibo. Si el arnés no preparó esa situación, registrar **No probado**; no fabricar un recibo ni cortar el servidor para provocarla.

## Recuperación hacia un autenticador nuevo

1. Sólo en una cuenta sintética con códigos de recuperación preparados y guardados privadamente, entrar hasta el diálogo de verificación. Pulsar **Perdí mi autenticador**.
2. Introducir un código de recuperación propio. Su canje debe conducir a enrolamiento restringido, sin abrir clientes. Configurar y confirmar un **autenticador nuevo** antes del acceso completo.
3. Cerrar sesión y verificar el siguiente login con el factor nuevo. No reutilizar el código de recuperación ya consumido. No probar pérdida del último administrador sin el guion local protegido y el material de recuperación preparados por separado.
4. Un backup JSON de inventario no transporta usuarios, factores o claves. Restore PostgreSQL, sobre portable, rotación y emergencia local tienen sus propios guiones; no sustituirlos por una importación de clientes.

## QA-184 · idioma y teclado

1. Antes de entrar, usar el selector **Idioma / Language / Sprache** y revisar usuario, contraseña y botón de acceso en ES/EN/DE. Repetir el cambio en el diálogo de enrolamiento/verificación; cambiar de idioma no debe abrir clientes ni confirmar un factor.
2. En el diálogo recorrer campos y botones con **Tab** y **Mayús+Tab**. El foco debe ser visible y permanecer dentro del diálogo abierto. Pulsar **Escape** no debe saltarse el segundo factor ni conceder acceso.
3. Revisar una ventana de1280px y las estrechas de320/360/390px. Los campos/acciones deben poder alcanzarse, sin desbordamiento horizontal; el diálogo puede desplazarse verticalmente. Son expectativas del caso manual, no mediciones nuevas durante48.
4. **Perdí mi autenticador** muestra el formulario de recuperación; **Usar código del autenticador** vuelve al TOTP. Para una comprobación visual no canjear un código. El canje real y el factor nuevo se prueban en el recorrido separado de recuperación.
5. Después del acceso, comprobar que el selector cambia textos de interfaz, conservando literalmente el nombre del usuario y del Systemhaus. Registrar por separado cada idioma/tamaño realmente revisado.

## Idiomas de referencia

| Ubicación/acción | Español | English | Deutsch |
|---|---|---|---|
| Seguridad personal | Mi seguridad | My security | Meine Sicherheit |
| Administración MFA | Métodos de autenticación | Authentication methods | Authentifizierungsmethoden |
| Preparar factor | Configurar autenticador | Set up authenticator | Authenticator einrichten |
| Confirmar primer factor | Confirmar autenticador e iniciar sesión | Confirm authenticator and sign in | Authenticator bestätigen und anmelden |
| Segundo login | Verificar e iniciar sesión | Verify and sign in | Bestätigen und anmelden |
| Cancelar desafío | Volver al inicio de sesión | Back to sign in | Zurück zur Anmeldung |

Los textos proceden de `mfa-words.ts` y `mfa-account-words.ts` de la candidata. No son una propuesta de rediseño.

## Registro y parada

Anotar por recorrido: referencia de caso, rol/ámbito sintético, idioma, paso, esperado, observado, **Pass / Not Pass / No probado / No disponible**, hora aproximada y código de error. Registrar la identidad de instalación en el recibo privado del laboratorio; no incluir material de autenticación.

Ante error, confirmación incierta,401persistente, destino distinto, aviso TLS o falta de requisito: detener el recorrido y conservar el estado. No borrar DB, desactivar MFA por conjetura, repetir Execute/instalación ni reconstruir recibos. Entregar sólo el resumen sanitizado y sus hashes. Los resultados personales se exportan/importan mediante la guía con confirmación explícita; nunca se marcan por la regeneración.

## Qué se ha acreditado y qué sigue condicionado

| Referencia | Hecho ya ejecutado | Límite conservado |
|---|---|---|
|44 / F12.01 | Bytes, dependencias, operadores y separación del testhost fijados;20pruebas de distribución y controles nativos de staging. | ZIP interno, sin instalación ni nueva Release. |
|45 / F12.02 |55casos:52conHTTP+3auxiliares, incluyendo gracia45, rutas exactas, cookies, resets y Restore48→48. | TestServer/DI de laboratorio; una clase histórica usa rol administrador. No TCP/TLS/DPAPI por estos casos. |
|46 / F12.03 |3recorridos Edge/TLS/proveedor Windows normal;16bloques de enrolamiento, verificación, reautenticación y recuperación. | Arnés exit1/estadofailed y flagsfalse de restauración global de raíces conservados; CA propia retirada,17previas presentes, una raíz adicional no atribuida. No restauración global exacta. |
|47 / F12.04 | Revisión por rutas y nuevos negativos con la misma pareja;26Python,28Quality,64Node, un Edge y11denegaciones SQL. | Auditoría acotada, no todas las rutas/roles;297coincidencias del escáner clasificadas, no scanner0. |
|48 / F12.05 | Guion y conciliación actuales; revisión independiente de esta entrega. | No ejecución nueva de MFA, no habilitación de casos QA, instalación ni aceptación de Wascar. |

Ver [conciliación y evidencias](../evidence/s1-20261117/f12-05-guiones/RESULTADOS.md). El registro de48 es el estado vigente de revisión; los registros de44–47 siguen describiendo exactamente lo que se ejecutó entonces.

[Dictamen independiente](../evidence/s1-20261117/f12-05-guiones/review/DICTAMEN.md). Cierre técnico de F12.05; no habilita QA, no instala y no sustituye la aceptación de Wascar.
