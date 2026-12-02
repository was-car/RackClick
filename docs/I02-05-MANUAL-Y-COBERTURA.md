## Adenda vigente · 18.11.2026

55 y56 están completados técnicamente en fuentes49 y laboratorios. El texto siguiente describe la primera tanda y conserva sus límites históricos; no es el estado actual. Ver [cierre56](PASO-056-GUI-Y-PRUEBAS.md), [manual EN/DE/ES](MANUAL-DESHACER-REHACER-49.md) y evidencia i02-05-cierre. D/VM/instalador48 se conservan;57/aceptación y Windows49 pendientes.

# Paso56 · Deshacer: manual y límites de cobertura

18.11.2026. Este suplemento documenta el recorrido v1 existente y la cobertura del componente55. No instala nuevas funciones. Las inversas v2 y Rehacer siguen pendientes de55; no usar este manual para afirmar que están disponibles en D.

## Recorrido existente en un laboratorio nuevo

Usar datos sintéticos, una cuenta con permiso de edición del cliente y otra de sólo lectura. En español: abrir **Clientes**, elegir el cliente, abrir su infraestructura y el rack; editar los grupos del equipo desde su control de edición. No cambiar D para repetir este foco. Los textos son los de la GUI española ensayada; esta tanda no acredita una ejecución en inglés o alemán.

1. Guardar una ampliación pura de grupo con un puerto nuevo. Esperar la confirmación de guardado; abrir **Deshacer** de grupos y revisar los UUID de puertos, grupos y conexiones que muestra el alcance.
2. La confirmación empieza sin marcar. Intentar confirmar así no debe escribir. Marcarla, cancelar y reabrir: revisar de nuevo el alcance antes de confirmar. Tras Deshacer, las filas originales deben conservarse; la revisión avanza como operación nueva, no retrocede.
3. Guardar una reducción pura que retire un grupo con su puerto y cable sintéticos. Revisar la previsualización del servidor y **Confirmar eliminación**. En Deshacer, comprobar los UUID originales que van a recuperarse y confirmar explícitamente.
4. La pérdida de respuesta después de un commit se ensaya sólo con el harness de red aislado. Tras recargar, **Recuperar operación pendiente** debe conservar el cuerpo y el identificador de operación originales; resolverla no debe duplicar el commit. No simular este corte sobre una instalación con datos de usuario.
5. Abrir otra sesión autorizada: debe leer los mismos datos. La cuenta lectora no debe tener una acción de Deshacer utilizable; las denegaciones reales de API se comprueban por separado, no se deducen del botón oculto.
6. El harness compara las nueve tablas de inventario y vuelve a leer el proyecto después de reiniciar su propio servidor. Es persistencia del laboratorio, no un reinicio de Windows o un ensayo del instalador.

Los casos anteriores cubren ampliación/reducción **puras v1**, no edición mixta, reservas ni una promesa de Deshacer universal. El rechazo de una variante no implementada no cuenta como éxito de su inversa.

## Qué comprueba cada nivel

| Nivel | Cobertura | Límite |
|---|---|---|
| Componente55, evidencia reutilizada | UTF8, framing/partes, contexto, corrupción, permisos de tablas, savepoint y completitud | No interpreta filas de inventario ni autoriza inversas |
| Nuevos casos de componente56 | Colisión concurrente de identidad de evidencia con commit/abort, lectura antes del manifiesto, dos identidades independientes y rollback externo de auditoría/datos | UUID de evidencia no equivale a UUID de dispositivo/puerto; no hay replay de comandos aquí |
| API v1 repetida en56 | Filas/UUID, cambios posteriores, corrupción, ámbitos, CSRF, revocación, reservas remotas, replay, concurrencia y rollback de ampliación/reducción puras | Se ejecutan los20 casos seleccionados existentes, no todos los comandos del catálogo33/8 |
| Navegador v1 repetido en56 | Confirmación explícita, cancelar/reabrir, pérdida de respuesta confirmada, recarga/replay, segunda sesión y lector | Cuatro bloques del escenario existente; no GUI v2 ni Rehacer |

Los resultados y hashes ejecutados se registran en [la evidencia de esta tanda](../evidence/s1-20261118/i02-05-pruebas/RESULTADOS.md). Los registros55 se citan como anteriores; no se vuelven a contabilizar como pruebas nuevas.

## Lo que falta para completar I-02.05

- Integración de55: productor/lector semántico, raíz de12 secciones, autoridad causal, consentimiento, migración/grants y transporte API. El SQL de componente ensayado todavía no forma parte del migrador48.
- Por cada comando/variante admitido: cambio ajeno, UUID de inventario reutilizado, corrupción de filas/contexto, dos actores concurrentes, revisión obsoleta, autorización antes del replay, cancelación/caducidad, fallo de auditoría y rollback exacto sin afectar terceros.
- Consentimiento de conjuntos reservados y grupos mixtos/reordenados/retype con alcance exacto; no liberar reservas ni desplazar cables ajenos.
- Rehacer con cadena causal y capacidad por efecto; otro actor, sesión revocada y replay no deben permitir invertir un recibo arbitrario.
- GUI integrada EN/DE/ES, mensajes de conflicto/incertidumbre, teclado/foco, guardado/recarga/otra sesión y manual completo. Actualizar el catálogo QA cuando estos recorridos sean realmente accesibles, conservando los resultados personales.
- Revisión independiente del recorrido completo y aceptación correspondiente. La revisión acotada de esta tanda sólo puede aceptar sus pruebas y límites.

Estado:56 **en progreso**, crédito0.55 también sigue en progreso; el contrato no se recorta ni se sustituye por estos cuatro casos de componente.
