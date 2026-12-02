# Soporte de objetos de sala · I-06

La [matriz estructurada](SOPORTE-OBJETOS-SALA-I06.json) distingue el objeto lógico de una plantilla y de un perfil físico comercial. No certifica todas las combinaciones de modelos y operaciones por haber probado un AP.

| Ruta | Qué conserva o crea | Límites |
|---|---|---|
| Dose/final genérico | Sala, CRUD, metadatos, grupos/puertos, traslado y cables externos; los UUID permanecen al editar o mover | Sin rack ni U ficticia; roles de energía sólo en puertos de energía |
| BASE AP | Alta como endDevice de sala, puertos exactos de la definición en EN/DE/ES | No se convierte en Dose/equipo de rack; una radio no es una boca |
| Plantilla privada V1 | Captura/configuración de proyección lógica; instanciación con IDs nuevos, campos operativos reiniciados y sin cables | No clona el perfil comercial ni todos sus metadatos físicos sellados; L59-02 de power_dc sigue documentado |
| Plantilla compartida V1 | Mismo tipo/ubicación, otra cuenta autorizada, instanciación nueva y rechazo tras retirada | Ámbito de cliente comprobado en servidor; no equivale a copiar hardware físico |
| Hardware comercial independiente de sala | Perfil/revisión sellados, alta, editor acotado y cables externos; traslado estrecho a otra sala del mismo cliente | Puertos/grupos físicos y montaje protegidos; no habilita mover conjuntos de rack o equipos sobre soporte |

## Identidad y ocupación

Cada puerto lógico se identifica por UUID dentro de Systemhaus/cliente y admite como máximo una conexión externa. El número gn, el grupo o la cara aislados no son identidad suficiente. Cambiar frente/trasera no crea otro terminal ni libera la ocupación. Una Dose con dos UUID explícitos puede tener dos cables externos, cada uno en un puerto distinto: eso no crea continuidad interna entre ambos.

Se comprueban tanto el rechazo HTTP de ocupación como la restricción UNIQUE nativa. Se reutilizan las evidencias anteriores de edición/borrado y las carreras de conexiones, sin convertirlas en pruebas de un paso interno físico.

## Alcance y decisión

No se propone aplazar CRUD o conexiones externas de Dose/final. El texto histórico de PLAN-MFA que decía fuera no es una decisión de Wascar y no reduce el contrato. La condición I-06.05 se cumple conservando el alcance, con revisión distinta; si se propusiera retirarlo, haría falta decisión expresa.

**I-07 permanece abierto**, con sus cuatro subpasos y peso0. No se declara resuelto ni excluido de la primera entrega: faltan ejemplos físicos, identidades de terminal y decisión sobre rutas pasantes, separando datos/PoE/AC. Esta incertidumbre no bloquea automáticamente las operaciones externas ya contratadas.

## Evidencia y disponibilidad

Edición y borrado anteriores: I-06.02 conserva exactamente su acreditación y referencias originales. La tanda72–76 añade soporte/plantillas/AP, rutas actuales tras traslado/revocación y ocupación; la corrección reproducida de AP requiere candidata técnica50. [Plan y excepción](PLAN-I06-PASOS-072-076.md). La prueba local independiente no actualiza D, no equivale a un instalador50 ni atribuye aceptación a Wascar. El informe de cierre registra los resultados reales al terminar.
