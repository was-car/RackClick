# Paso47 · F-12.04 · revisión de seguridad por rutas

17.11.2026. **Completado técnicamente con revisión independiente favorable.** Se reutilizó la candidata y las evidencias existentes antes de ejecutar negativos pertinentes. D y todas las VM se conservaron sin acceso.

Se trazaron las familias de autenticación/MFA, clientes, inventario, plantillas, administración, datos y reportes desde su entrada hasta SQL, autorización y salida. Se revisaron53 sitios heurísticos de interpolación en18archivos, además de sus llamadores y escritores de HTML/SVG/Excel. Valores externos como parámetros; identificadores/fragmentos desde ramas y listas internas.

Resultados nuevos:26casos API/PostgreSQL,28Quality (10cabeceras+18integración),64Node, un recorrido Edge con tres SVG y una sonda runtime sobre53relaciones/nueve protegidas con11denegaciones42501. Las pruebas de45/46 se reutilizan por identidad y no se presentan como nuevas. El escáner produjo297coincidencias, todas clasificadas; cero secretos confirmados/pendientes. Se conservan los fallos de preparación y sus causas en el informe.

No cambió código del producto, SQL, dependencias, instaladores ni binarios. Sin commits/push, habilitación QA o adopción. La observación de certificados/exit1 del arnés46 se conserva;47 no intenta cambiarla. Las búsquedas complementan los negativos y no certifican todo el código.

[Matriz por rutas](../evidence/s1-20261117/f12-04-rutas/MATRIZ.md) · [resultados y límites](../evidence/s1-20261117/f12-04-rutas/RESULTADOS.md) · [plan](PLAN-F1204-REVISION-SEGURIDAD.md).

F12.04 pesa0: **32,13/100 del cierre restante**, sin incremento ni nuevo porcentaje global. El siguiente control es48/F-12.05; no queda cerrado por este informe.

[Dictamen independiente](../evidence/s1-20261117/f12-04-rutas/review/DICTAMEN.md). Cierre técnico de47; F12.05 y adopción siguen pendientes.
