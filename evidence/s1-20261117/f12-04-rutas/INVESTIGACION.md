# Investigación y reutilización antes del ensayo

17.11.2026. Se contrastaron el criterio F12.04 y la continuidad46, el contrato y las pruebas existentes. No hay necesidad de otra librería. Se reutilizan Npgsql10.0.3 directo, .NET10.0.12/SDK10.0.401, PostgreSQL17.11 y React de la candidata fijada; no actualizar por consultar documentación más reciente.

Fuentes oficiales consultadas: [parámetros Npgsql](https://www.npgsql.org/doc/basic-usage.html), [XSS ASP.NET Core10](https://learn.microsoft.com/en-us/aspnet/core/security/cross-site-scripting?view=aspnetcore-10.0), [privilegios PostgreSQL17](https://www.postgresql.org/docs/17/ddl-priv.html), [HTML peligroso en React](https://react.dev/reference/react-dom/components/common#dangerously-setting-the-inner-html). Informan la revisión; no certifican el código ni requieren instalar módulos externos. React documenta una versión más reciente que la usada aquí: se aplica la regla conceptual de escape, sin cambio de versión.

El mapa CodebaseMemory está ready en una copia diferente, con parse parcial de SQL y referencias documentales no resueltas. Sirve para orientarse; la frescura de esa copia no prueba igualdad con el worktree. La revisión usa archivos reales y hashes del worktree. No se basa la parametrización SQL en el parser del grafo.

Decisión: adaptar sólo el arnés existente para ejecutar pruebas seleccionadas contra la DLL final, congelando fuentes/entradas y usando clúster local nuevo con secretos privados. Las pruebas de46 siguen siendo la evidencia de TLS/proveedorWindows; los ensayosHTTP/DI de aquí no se presentarán como nuevas pruebas TLS/VM. Las coincidencias de SQL interpolado se revisarán siguiendo sus argumentos hasta las listas internas, y las de salida hasta escritores/escape. Ninguna búsqueda aislada cierra el criterio.

Incidencia de preparación: la primera carga de pg_support mediante importlib sin registro en sys.modules falló antes de proteger/copiar snapshots; se cambió al import normal. No fue fallo de producto ni prueba negativa de seguridad y no creó un clúster.

La comprobación de privilegios usa una consulta por privilegio: [PostgreSQL17, funciones de información](https://www.postgresql.org/docs/17/functions-info.html) describe que una lista separada por comas devuelve verdadero si se cumple alguno. La prueba antigua no se altera; se añade un ensayo privado usando los generadores productivos y comprobaciones individuales.
