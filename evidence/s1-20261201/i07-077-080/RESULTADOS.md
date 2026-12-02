# I-07 · pasos77–80 · preparación para decidir

01.12.2026. **Diseño preparado y revisado, alcance pendiente de Wascar.** No se implementó un motor de trazado ni se cerraron los cuatro checkpoints.

Se reutilizan identidades/cables/ocupación de I06 y el catálogo de correspondencias ya existente. hardware_passthrough y los metadatos declarados no son trazado funcional. El ejemplo de un acoplador tiene dos cables externos y un paso interno; panel+toma requiere tres cables y dos pasos, sin doble ocupación externa. Una Dose sintética de dos terminales no se atribuye a un SKU comercial instalado.

Propuesta: terminal como UUID existente, paso1:1 separado con dos extremos y unicidad conjunta, matriz interna propia RJ45↔IDC sin abrir esa pareja en cables externos, autoridad de revisión sellada o declaración explícita, Click-Click conservado. Resultados de recorrido tipados con revisión, causas de fin/ciclos/límites; no representan servicio verificado ni suministro PoE. AC separado. Fibra sin mapa se detiene, sin inventar ni retirar su alcance.

Investigación en fuentes primarias NetBox/METZ y documentos/código existentes.17 referencias internas registradas:16 idénticas ROOT/R y una con sólo finales de línea históricos diferentes, sin normalizarla. No se copia código o material gráfico de terceros ni se incorporan versiones/dependencias. La primera comprobación documental exigía bytes idénticos también para esa referencia; se corrigió el comparador para registrar ambos hashes y la equivalencia de texto, sin modificar el original.

Dos diagramas escritos se comprobaron estructuralmente: identidades, ocupación y pares del dibujo coherentes. No son pruebas del producto. Revisor distinto concretó cuatro condiciones de diseño; adenda final suficiente para decidir alcance, no para afirmar implementación. No se ejecutó build, PostgreSQL, HTTP, navegador, concurrencia, migración, persistencia, servicio o instalación. D/VM/QA previa conservados.

Los pasos77 y79 requieren decisión física/alcance de Wascar. La pregunta se presentó con tres alternativas: incluir ruta pasiva completa de datos/PoE documental sin circuitosAC (recomendada); ampliar también AC; o aplazar pasos internos conservando conexiones externas. No se ha recibido respuesta. Los cuatro estados y seis hitos I07 continúan pending. Peso0, delta0 e índice43,50/100;99done/181pending. I06, otras52tareas y pesos/textos congelados conservados.

Continuidad/changelog y registros maestros actualizados como preparación, sin un Pass ficticio. QA200casos/resultados, candidatas y producto se conservan. Antes de código: decisión de alcance, contrato técnico del alcance elegido y ejecución/pruebas/revisión propias del80si incluido. Sin commits/push/publicación.

Documentos: docs/PROPUESTA-I07-TERMINALES-Y-PASOS-INTERNOS.md; docs/I07-EJEMPLOS-Y-CONTRATO-PROPUESTO.json. Revisión: review/DICTAMEN-DISENO.md y review/ADENDA-DISENO.md. Los valores/hashes del cierre pertenecen a evidencia de diseño, no a una nueva candidata de producto.
