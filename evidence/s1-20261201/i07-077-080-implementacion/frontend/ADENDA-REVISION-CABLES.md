# I07 · revisión independiente del validador de trazado

01.12.2026. La revisión independiente señaló que la validación del frontend ligaba un salto de cable a sus UUID reales, pero omitía comprobar su clase/dirección según el modo. El backend ya filtraba bien; no se atribuye al endpoint la creación de esas respuestas incorrectas.

Reproducción propia sobre la referencia: `review-frontend/probes.mjs`,3PASS/2FAIL; conserva `RED-review-cable-direction.txt`. Una prueba propia adicional dio12PASS/1FAIL (`RED-own-cable-direction.txt`). Casos: recorrido externo AC outlet→inlet presentado falsamente como upstream y cable power presentado como datos.

Corrección estrecha en `inventory-internal-topology.ts`: origen data no puede ser power/power_dc; origen AC debe ser power. En cada cable externo, data rechaza power y power_dc; AC exige ambos power y roles inlet→outlet para upstream / outlet→inlet para downstream. El orden almacenado de los extremos del cable no representa su dirección.

Verde posterior: **35/35 PASS**, sin omitidas (5pruebas independientes,13propias y17previas). `GREEN-review-cable-direction.txt`. Hashes de fuentes actualizados en `HASHES.json`. La GUI y los contratos compartidos no se modificaron; el nuevo frontend requiere una candidata nueva antes de ejecutar Edge. La revisión final y adopción siguen a cargo del coordinador/Wascar.
