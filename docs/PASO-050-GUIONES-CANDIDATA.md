# Paso50 · I-01.06 · Guiones por botón/campo y disponibilidad real

17.11.2026. **I-01.06 completado técnicamente con revisión independiente favorable.**

Se reutilizan QA112–117 y la candidata revisada49. Los guiones detallan preparación, botones/campos, recarga/segunda cuenta, rechazo, recuperación y registro. La herramienta sólo los habilita al medir manifiesto y76 archivos de la selección real, con cuentas preparadas; hashes declarados por sí solos no bastan. El resto de180 casos no cambia.

La conservación usa el formato y almacenamiento existentes, sin leer notas personales. Edge con perfil nuevo comprueba notas antiguas, exportación/importación, cambio de caso/versión/disponibilidad y separación manual/RC9. Las selecciones actuales permanecen como estaban y no habilitan estos casos.

Pruebas:53/53 Python (18nuevas/35existentes), tres mutaciones detectadas en copias privadas y una ejecución final Edge con8 bloques sin excepciones JS. Positivo adicional con copia de los76 payloads reales y cuatro negativos de archivo/configuración. La revisión reprodujo una mezcla de versiones del manifiesto; se corrigió con análisis/hash del mismo buffer y negativo propio rojo→verde. No son pruebas nuevas de PostgreSQL o producto; se reutiliza49 sin repetirlo.

D y las VM sin acceso; aplicación/SQL/paquetes/137 evidencias anteriores conservados;643/655 fuentes previas idénticas y qa_guide.py como única modificación autorizada del snapshot en ambos árboles. No instalación, nueva selección QA, commits, push o publicación. El worktree no tenía guía RC9 y se genera por primera vez, separada de la raíz y sin resultados de usuario.

[Guion](GUION-QA-I01-GRUPOS-CANDIDATA.md) · [plan](PLAN-I0106-GUIONES-CANDIDATA.md) · [resultados y límites](../evidence/s1-20261117/i01-06-guiones/RESULTADOS.md).

Crédito acreditado tras revisión:5/14 para I01.06, índice32,49→32,85/100 del cierre restante. No porcentaje global nuevo. Siguiente51/I01.07.

[Revisión independiente](../evidence/s1-20261117/i01-06-guiones/review/DICTAMEN.md). Disponibilidad condicional de guiones, no aceptación manual ni cierre de I01.07.
