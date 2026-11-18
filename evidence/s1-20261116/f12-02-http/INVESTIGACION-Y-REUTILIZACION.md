# Investigación y reutilización

Se reutilizan la investigación MFA-L1/ronda2, los contratos F07–F11, el helper de PostgreSQL `pg_support.Lab`, WebApplicationFactory/DI ya fijados y la candidata interna 44. La decisión previa a editar está en `docs/PLAN-F1202-MATRIZ-HTTP-MFA.md`. No hay dependencia, licencia o versión nueva: no se copia un módulo externo ni se altera Npgsql directo.

Durante el diagnóstico se contrastaron las fuentes primarias el 16.11.2026: [Microsoft, integración ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), sobre TestServer/WebApplicationFactory, y [PostgreSQL 17, pg_restore](https://www.postgresql.org/docs/17/app-pgrestore.html), sobre `--dbname` para restaurar directamente y `--single-transaction`. Se conserva PostgreSQL 17.11 fijado; consultar el manual 17 no cambia su versión ni aprueba una actualización.

Se añade sólo cobertura que faltaba, separando prueba HTTP en memoria de TLS real. El fallo de restore era la invocación del fixture, no el producto. Se usa `--dbname` con un nombre UUID interno y credenciales efímeras en entorno del hijo, nunca en argumentos o evidencia pública. Los secretos sólo existen en memoria o artefactos privados del laboratorio.

La prueba de 48 no cambia expectativas de ensayos históricos con esquema 13/14/45 ni les adjudica un esquema nuevo. Las evidencias de 43/44 permanecen selladas. Los 1395 Node y 5 Facts/24 bloques de navegador de 43 se reutilizan sólo como contexto funcional del frontend intacto; no son ejecuciones nuevas ni HTTPS nativo de 45.
