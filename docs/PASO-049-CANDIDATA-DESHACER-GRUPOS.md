# Paso49 · I-01.05 · Deshacer grupos en la candidata coordinada

17.11.2026. **I-01.05 completado técnicamente con revisión independiente favorable.** La numeración correcta es49/I01.05; la referencia anterior a49/A01.01 fue un error del coordinador.

Se congeló por identidad la misma selección F12-48-01 revisada con MFA, runtime y operadores: servidor768…, frontendf46d…, SQL48. No hubo que modificar producto ni reconstruirlo. Se conservan la coordinación y los límites de la cadena Windows; no se crea un instalador nuevo.

Resultados: **20pruebas API/PostgreSQL17.11**, **54Node** y **un escenario Edge/cuatro bloques**, todosPASS. Ambas inversas puras restauran exactamente las nueve tablas de inventario, incluidos UUID, atributos, fechas y extremos de cables. Se comprueban casilla/alcance, Cancelar/reabrir, pérdida de respuesta/recarga/replay, otra sesión y Lector; persistencia tras reiniciar el proceso.

Las pruebas nuevas de grupos usan HTTP local y proveedorMFA desactivado en laboratorio. Los resultados MFA/HTTPS/Windows de F12 se reutilizan por los mismos bytes y se identifican por separado, con sus observaciones conservadas.

D y las VM se conservan sin acceso. Sin cambios de código/SQL, paquetes, QA personal, instalaciones, commits o publicación. I01.06/.07 y aceptación del resultado completo siguen pendientes.

[Resultados y límites](../evidence/s1-20261117/i01-05-candidata/RESULTADOS.md) · [matriz](../evidence/s1-20261117/i01-05-candidata/MATRIZ.md) · [plan](PLAN-I0105-CANDIDATA-DESHACER-GRUPOS.md).

Crédito acreditado tras revisión:5/14; índice del cierre restante **32,13→32,49/100**. No porcentaje global nuevo. Siguiente **50/I-01.06**.

[Revisión independiente](../evidence/s1-20261117/i01-05-candidata/review/DICTAMEN.md). Sólo I01.05; I01.06/.07, QA disponible y aceptación del resultado siguen pendientes.
