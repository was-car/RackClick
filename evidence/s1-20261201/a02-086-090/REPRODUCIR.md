# Reproducción acotada

En C:\RackClick_SVR, con Python3.12/Node24.21 fijados, candidata51-A01-01 completa y PostgreSQL17.11 disponibles. No instalar nuevas versiones ni buscar candidatos por nombre más reciente.

```powershell
$env:RACKCLICK_NODE='C:\RackClick_SVR\.local\node-v24.21.0-win-x64\node.exe'
C:/Python312/python.exe -X utf8 -B -m unittest tools.tests.test_a02_entry tools.tests.test_a02_qa_guide
C:/Python312/python.exe -X utf8 -B tools/build_a02_qa_guide.py --check
```

El runner GUI está en `development/server/tests/test_a02_admin_gui.py`; usar su `--help` para entradas explícitas DLL/frontend de la candidata y un directorio de salida **nuevo**, nunca sobrescribir esta evidencia. El runner crea/clausura sus propios laboratorios y registra hash de cada copia adaptada. Las opciones históricas de diagnóstico no sustituyen los cuatro recorridos finales. No repetir toda la regresión sin causa.

Para el recorrido humano: ABRIR-QA-A02.cmd; resultados propios por ámbito/build/instancia, guardado y exportación explícitos. DETENER-QA-A02.cmd conserva la base. No ejecutar reset/reseed ni copiar las credenciales privadas. La retirada87 se hizo por `browser-a02-access.mjs` desde un invocador privado con secretos sólo por entorno; su resultado no autoriza ejecutarlo contra una URL arbitraria.

Los snapshots, copias de referencia roja/verde, stdout/stderr completos y logs están en `.local/a02-8690-20261201` y el directorio aislado equivalente. No son material publicable. Las métricas se obtienen con progress_report y no sumando tests o variantes.
