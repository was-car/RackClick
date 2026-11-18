# Paso34 · activar, desactivar y restablecer MFA por usuario

12.11.2026 · F-10.01. **Cerrado técnicamente con revisión independiente favorable**; D y las instalaciones existentes se conservan.

Se ha contrastado el panel ya implementado: **Mi seguridad** para el factor propio y **Usuarios → Usuario seleccionado → Métodos de autenticación** para administrar a otra persona. Activar, desactivar y restablecer mantienen confirmación de servidor, revisión/idempotencia y auditoría.

- Gestionar otra cuenta exige permiso global `security.manage` y una sesión que ya completó MFA. El administrador no recibe el QR ni la semilla de otra persona.
- Gestionar el factor propio exige la contraseña actual y, cuando existe factor activo, sesión MFA. No se usa la ruta administrativa ajena para evitar esa reautenticación.
- Usuarios, técnicos y administradores de clientes disponen de45días. Desactivar durante gracia no mueve la fecha. El global exento necesita ambas capacidades globales y sólo puede usar esa exención para su propio factor.
- Restablecer exige configurar un factor nuevo. Un reenrolamiento pendiente no puede cancelarse desactivando MFA, tampoco por un global exento. Se conserva la protección de la última cuenta administradora.

No faltaba el módulo: se añadieron dos pruebas de combinaciones concretas y se corrigió una espera del guion de navegador. La aplicación y el instalador20 mantienen sus bytes.24casos PostgreSQL,66Node y un recorrido Edge de8checks pasan; los fallos previos del guion quedan documentados.

El plan todavía contenía frases de MFA inmediato universal anteriores a tu decisión. La conciliación formal v4 las alinea con45días/exención global, conservando pesos e inventario del trabajo. No pide decidir de nuevo la política ni configura ninguna instalación.

[Resultados y límites](../evidence/s1-20261112/f10-01-administracion/RESULTADOS.md) · [matriz](../evidence/s1-20261112/f10-01-administracion/MATRIZ-CRITERIO.md) · [versión explicada](CONCILIACION-F10-GRACIA45-V4.md) · [plan de ejecución](PLAN-F1001-ADMINISTRACION-MFA.md).

Acreditado tras revisión favorable: **27,13→27,63/100 del cierre restante** por el1/2ya asignado a F10.01. Los pasos35–38 y aceptación del módulo completo permanecen pendientes. Siguiente: **35 / F-10.02**, revocación, concesiones y cambios concurrentes.
