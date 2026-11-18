# Paso 53 · I-02.02 · Evidencia y consentimiento de grupos

17.11.2026. **I-02.02 definido y revisado independientemente; implementación pendiente.**

Se define el criterio «Definir evidencia/consentimiento nuevo para grupos mixtos/reordenados y extremos reservados hoy rechazados». No implementa todavía nuevas inversas o Rehacer. Se reutilizan el catálogo de 33 comandos/8 variantes y la prueba previa de I01; no se repiten instalaciones, PostgreSQL ni navegador por un cambio documental.

- [Contrato normativo](CONTRATO-EVIDENCIA-Y-CONSENTIMIENTO-GRUPOS-I02.md): evidencia v2 completa, identidades/deltas/orden, anclas externas y compatibilidad v1; reconoce los dos casos de reserva sin liberar puertos ni desplazar cables.
- [Perfil de diseño](PERFIL-EVIDENCIA-GRUPOS-V2-I02.json): límites por estado/unión, partes de 64 KiB sin truncamiento funcional y campos de consentimiento ligados a actor/sesión/ámbito/dirección/revisión/evidencia/impacto.
- [Plan](PLAN-I0202-EVIDENCIA-CONSENTIMIENTO.md) y [resultados](../evidence/s1-20261117/i02-02-evidencia/RESULTADOS.md): investigación primaria, contraste documental y límites.

El protocolo propuesto es preview → reconocimiento explícito → ejecución con consumo transaccional. Caduca a los 300 segundos con reloj de PostgreSQL después de las esperas; no extiende la vigencia al confirmar. La referencia UUID no es una credencial. Se conserva el cuerpo cerrado `{operationId}` de 52, y el nuevo digest versionado liga la referencia externa al cuerpo. El replay de una solicitud ya confirmada no exige un consentimiento nuevo ni repite efectos.

Se conserva el alcance válido del forward (32 grupos/3072 puertos por estado); un reordenamiento de más de 256 no queda excluido por el límite del lector puro existente. Evidencia vieja completa se conserva; un suplemento reservado se rotula como observación actual, nunca historia inventada. Evidencia incompleta sigue sin poder usarse.

D, todas las VM, aplicación, SQL, build, instaladores, catálogo QA, guías y observaciones personales permanecen intactos. No se ha habilitado ninguna función por este documento.

Crédito acreditado tras revisión: **5/12**, únicamente I-02.02; los hitos de I02 no cambian. Cierre restante previsto **706/21 → 953/28 = 33,62 → 34,04/100**; no es un porcentaje global nuevo ni cierre del resultado I02. Los demás criterios y pesos siguen congelados.

Siguiente: **54 / I-02.03**, comparación completa, identidad/revisión/autorización/locks por inversa, sin UPSERT ni desplazar cables actuales. Implementación y pruebas de estos consentimientos siguen pendientes en I-02.03–.06.

[Revisión independiente](../evidence/s1-20261117/i02-02-evidencia/review/DICTAMEN.md). Sólo definición I-02.02; no implementación, disponibilidad o aceptación de I02 completo.
