# Corrección mínima del arranque051

01.12.2026. Dos reproducciones ajenas de bootstrap fallido51-01 llevaron a diagnóstico autorizado en laboratorios nuevos propios, exclusivamente dentro de R/.local. La candidata51-01 y la candidata50 fijada se conservaron; sin build, instalaciones, VM/D/QA o Git.

## Causa y diff

Antes: SQL051 SHA256`7bd9ef0e8f83599ef7695be94e53ad69229ff0c15af269485db57ec540774905`. El mínimo `IF role IS DISTINCT FROM CASE WHEN true THEN ... END THEN` reprodujo42601. El parser PL/pgSQL encontraba el THEN del CASE mientras leía la condición del IF; encerrar el CASE entre paréntesis evita esa ambigüedad. La función051 exacta reprodujo el mismo42601 y todo el DDL quedó revertido con recibo máximo50.

La primera corrección en memoria permitió instalar051, y la fixture nativa detectó otro bloqueante42703: `TG_TABLE_NAME='inventory_device' AND NEW.properties...` intenta resolver el campo de NEW también en `inventory_port_group`, que no tiene properties. Una rama IF anidada por tabla evita resolver ese campo fuera del dispositivo. No se suprime la comprobación de aislamiento.

Diff final de sólo esos dos puntos: CORRECCION-051.diff. Después: SQL051 SHA256`003cd13ae6b0422ddb263ef8ecd07dfb7a692bd45b5f5f8449c81bfb7544e42d`. El archivo de producción final coincide exactamente, en UTF8, con el texto SQL que pasó el runner. Las copias privadas creadas mediante write_text de Windows llevan CRLF; los hashes del reporte miden el texto UTF8 que utiliza la prueba y el archivo de producción usa LF.

## Ejecuciones propias

- `diagnose51.py`, primera ejecución privada R/.local/i07-dbfix51-a: PostgreSQL17.11,14,062s; mínimos rojo/verde,051 roja y rollback, instalación corregida en memoria; FAIL en fixture42703 de NEW.properties. Source/candidata50 sin cambios y lab detenido.
- `diagnose51.py`, segunda ejecución privada R/.local/i07-dbfix51-b: PostgreSQL17.11,18,172s; PASS de mínimos rojo/verde,051 exacta roja y rollback, instalación con las dos correcciones en memoria, native.sql owner, runtime-acl.sql runtime, native.sql runtime y preflight de tres colisiones/upgrade limpio/rollback exterior. Source y candidata50 sin cambios durante la prueba; lab detenido. Después se aplicó el diff a producción.

Resultados saneados: diagnose51-a-result.json y diagnose51-b-result.json. Logs/credenciales siguen exclusivamente en los directorios privados. El runner se dejó reusable con `--output` obligatorio nuevo bajo R/.local; reconstruye la versión roja mínima desde la corregida y nunca modifica producción. Ejemplo: `C:/Python312/python.exe -B evidence/s1-20261201/i07-077-080-implementacion/db51/diagnose51.py --output C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i07-dbfix51-c`.

Candidata50 base: manifest`120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7`, DLL`e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2`. El runner comprobó ambos pins antes de arrancar y el DLL al cerrar.

## Límites vigentes

Esto acredita la corrección SQL y las fixtures enumeradas, no un bootstrap HTTP de una nueva candidata compilada ni la matrizAPI completa. No se ejecutó compensación HTTP/Undo, prueba de dos sesiones, C# Apply×2, restore nativo o GUI por este agente. El coordinador publica/prueba51-02 y conserva revisión independiente. El índice43,50/100 sigue sin crédito nuevo.
