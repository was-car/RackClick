# Paso 48 · F-12.05 · guiones y revisión de la candidata

17.11.2026. Criterio congelado: «Actualizar guiones/evidencias de candidata y obtener revisión independiente antes de habilitar MFA en QA».

- [x] Verificar los bytes de la candidata interna F12-48-01 y los sellos de 44–47. Reutilizar las ejecuciones existentes; separar hechos del autor, pruebas del revisor y pendientes de instalación/QA.
- [x] Escribir un guion vigente con precondiciones, ubicación/botón/campo, resultados esperados, parada y registro. Mantener EN/DE/ES, gracia de45días y exención por capacidades globales. El guion no instala ni habilita nada.
- [x] Conciliar en un registro nuevo el estado actual de la candidata, los dictámenes, límites y condiciones antes de QA. Conservar los registros y ZIP anteriores como historia inmutable.
- [x] Comprobar integridad, referencias, distinción de proveedores/entornos y coherencia de los datos; búsquedas de secretos en la selección documental. No repetir HTTP/PG/Edge o builds sin un fallo nuevo que lo justifique.
- [x] Obtener revisión independiente del conjunto; después cerrar sólo F12.05, continuidad/changelog y registros generados. Conservar D, todas las VM, binarios y resultados personales de QA.

Se reutiliza el worktree `review/f09-05-20261112`; no se crea otro. No hay cambios previstos de producto, SQL, dependencias, instaladores, servicios, cuentas o certificados. Sin commits ni publicación. No se borran espacios de trabajo o evidencia privada.

El control pesa0. Cerrarlo no autoriza el despliegue, no equivale a aceptación de Wascar ni cambia el índice32,13/100 del cierre restante. La integración en la cadena Windows y la disponibilidad real de QA se acreditan aparte.

[Dictamen independiente](../evidence/s1-20261117/f12-05-guiones/review/DICTAMEN.md). Cierre técnico de F12.05; no habilita QA, no instala y no sustituye la aceptación de Wascar.
