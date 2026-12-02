# Guion recomendado de ilustraciones MFA sin secretos

Recomendación de revisión, no implementación ni prueba ejecutada. La reutilización de las nueve capturas históricas verificadas ya cubre login, inicio de enrolamiento y verificación/reautenticación. **No se necesita iniciar un proveedor real ni crear material para fotografiar esas fases.** El resto de pasos puede explicarse con texto, señalando dónde aparece el QR privado sin fotografiarlo.

Si se desean ilustraciones adicionales del panel personal/administración, usar sólo un arnés documental separado con componentes reales y APIstub de laboratorio, y declararlo explícitamente en la leyenda como **estado ilustrativo con respuestas simuladas**, no operación nativa ni prueba de permisos. No añadir stubs o rutas a la aplicación publicada.

## Preparación del arnés documental

1. Abrir únicamente un origen descartable `127.0.0.1` distinto de55018. Aislar perfil/navegador; no usar cookies o credenciales de una instalación. Comprobar origen exacto antes de cualquier intervención de red.
2. Usar usuario/UUID/nombre sintéticos inequívocos; mantener los mismos actorId del API/props para no dibujar un estado internamente contradictorio. Ningún nombre debe proceder de D, cuentas personales o archivos de acceso.
3. La respuesta simulada de lectura propia/ajena debe cumplir el registro real `MfaAccountStatus`: revision positiva, disponible, estado `none` o `active`, plazo/fecha coherentes, exención propia sólo con dos capacidades globales y `sessionMfaVerified` coherente. No hacer que una cuenta sólo lectora aparezca administrando otro usuario.
4. Interceptar únicamente las lecturas MFA documentales. **Bloquear todas las mutaciones de MFA y auth/enroll/recovery en este arnés**, sin generar semilla, otpauth o códigos. No responder éxito a un POST para fingir confirmación de servidor. Guardar metadatos de escenarios, no cuerpos/red/cookies.

## Escenarios de sólo lectura

1. **Mi seguridad, gracia activa:** status con factor `none`, grace45,17días restantes y fecha futura fija coherente con `serverNowUtc`; panel propio abierto. Capturar identificación sintética, estado y aviso, sin pulsar Activar. Anclas: `[data-mfa-account=self] h2`, `[data-mfa-grace-notice]`, `[data-mfa-action=enable]`.
2. **Mi seguridad, factor activo:** status `active`, sesión MFA verificada, sin pendiente. Mostrar estado y controles propios. Si se abre el formulario de desactivar/restablecer, mantener contraseña vacía y confirmación sin marcar. Capturar sólo la preparación, no ejecutar Guardar. No llamarlo operación efectuada.
3. **Administrar otra cuenta:** actor sintético distinto del objetivo, permiso global `security.manage` y sesión MFA verificada. Status ajeno sin secretos. Capturar Usuario seleccionado/estado/acciones; no pulsar Guardar. Explicar que el usuario objetivo enrolará su propio autenticador al acceder.
4. **Administración sin MFA completado:** status de lectura con `sessionMfaVerified=false` y `canEnable/canDisable/canReset=false`. Capturar aviso `[data-mfa-admin-verification-required]`; demostrar visualmente el requisito, no afirmar que el arnés acredita el backend.
5. **Códigos de recuperación:** sólo lectura del contador sintético; no pulsar generar ni responder con array de códigos. Si hace falta el formulario, contraseña vacía, confirmación sin marcar y acción deshabilitada. La imagen enseña ubicación; la explicación describe entrega única privada.

## Guardia obligatoria antes de cada PNG

Rechazar si hay `[data-mfa-secret]`, `[data-mfa-qr]`, un URI `otpauth://`, lista/textarea de códigos o cualquier valor en `input[type=password]`, `[data-mfa-code]` o campos de recuperación. Revisar también diálogos de fondo: no basta con que estén cubiertos por otro modal. No tomar captura de fallo/DOM completo sin pasar la misma guardia.

Comprobar texto visible, anclas dentro de viewport, nombres sintéticos, controles vacíos y leyenda de simulación. Guardar SHA256, escenario, fecha, idioma, viewport y fuente/componente del arnés. Revisor distinto debe ver cada PNG antes de incorporarla. Los recortes/overlays no pueden eliminar una advertencia o presentar una simulación como servidor real. No se fotografía ni siquiera una semilla/código «sintético»: se evita crearlo.

Este arnés es opcional; reutilizar capturas seguras existentes y explicar los pasos privados sin imagen reduce trabajo y exposición. No constituye autorización para activar MFA o cambiar cuentas/instalaciones.
