# I-02.04 · Tanda2: perfiles de filas y raíz documental de grupos

18.11.2026. Ejecución del plan55 ya autorizado. Esta tanda no cierra55 ni reduce su catálogo33/8.

1. Perfiles explícitos de columnas/tipos del esquema48 para grupo, puerto, conexión, endpoint y dispositivo. Reconocer las doce secciones de grupos, validar ámbito/localidad/identidades y datos pertinentes sin normalizar el original. Rechazar columnas desconocidas, duplicados, NULL ilegales, tipos/esquema/contexto incorrectos y texto mal formado. API de reconocimiento de **una fila**, no lector de un flujo completo.
2. Raíz documental determinista de las doce secciones: contexto idéntico, nombres únicos, conteos/cotas válidos, ancla local presente y snapshot defensivo de metadatos. Verificar partes de cada sección antes de devolver éxito de integridad. El hash no sustituye la semántica de filas ni su autoridad.
3. Pruebas antes del código y contraste con columnas/filas de PostgreSQL17.11 nuevo usando un rol de ejecución sin DDL. Regresión focal de las bases afectadas; revisión distinta y conservación de fuentes/evidencias/candidata/QA.

Pendiente después de esta tanda: productor en transacción y lector incremental semántico con conteo observado/conjuntos/relaciones entre secciones; raíz persistida y adaptación v1; metadatos causales, locks, consentimiento, nuevas inversas y Rehacer, transporte API/migración y regresión completa por familia. Las casillas de continuación del plan55 no se marcan completas por este avance parcial.

No modificar comportamiento visible ni habilitar casos QA, migraciones o instaladores por compilar estas clases. Mantener55 y56 en progreso, crédito0 e índice34,45/100 hasta cumplir sus criterios completos.

[Dictamen de la tanda](../evidence/s1-20261118/i02-04-semantica/review/DICTAMEN.md). No cierra el paso55 ni acredita integración del lector/productor o las inversas.
