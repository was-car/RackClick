# M01 · Nombre de dispositivo · resolución del implementador

18.11.2026. Revisión independiente encontró severidad media: el reconocedor aceptaba nombres que incumplían el CHECK local de inventory_device. El componente no estaba conectado a comandos; no se declara una explotación en D.

Antes de editar se conservó la fuente de referencia en `.local/i0204b-20261118/name-review-reference/`, con su hash privado. Cuatro negativos nuevos fallaron con `No exception was thrown`: vacío, espacios U+0020,101 caracteres ASCII y101 emoji. El positivo de100 emoji con espacios ya pasaba y se conserva como control, no como negativo.

La corrección comprueba de1a100 Unicode scalars después de retirar sólo U+0020 para evaluar el predicado, igual que length(btrim(name)) de PostgreSQL. El campo original conserva espacios y bytes representados por su JSON. No se añade un límite a nombres de grupo o notas que no tengan ese CHECK.

Resultado final:403unitarias y16PG17.11 PASS,0fallos/omitidas. Incluye una comparación de siete nombres con btrim/char_length en PostgreSQL. Binlogs/TRX/salidas antes/después siguen privados y sus hashes se registran en EJECUCIONES. La fase398+15 anterior no bastó para detectar la omisión; no sustituye la ejecución corregida. La reproducción del revisor permanece separada.

El hallazgo queda corregido a nivel de este componente. No completa el lector semántico, el productor, las relaciones entre filas/secciones o el paso55.
