# Deshacer y Rehacer · fuentes 49

Guía del paso 56. Sólo para una candidata coherente con backend49 y frontend de esta tanda. Windows Online20 y D conservan su versión anterior: este documento no habilita funciones instaladas ni autoriza copiar una DLL o SQL por separado. Los nombres introducidos por el usuario nunca se traducen.

## Español

1. Inicia sesión y abre **Clientes → cliente → Gestionar infraestructura**. Debajo de la barra compacta aparecen **Deshacer**, **Rehacer** y **Comprobar de nuevo**. El servidor decide qué operación propia está disponible en la revisión actual; no es un historial de todas las acciones pasadas.
2. Guarda una operación y espera **Guardado por el servidor**. Selecciona **Deshacer**. Revisa dirección, revisión, operación de origen, caducidad, registros afectados y puertos reservados. Abre un registro para ver antes/después; **Mostrar más registros** permite recorrer conjuntos extensos sin alargar la página del rack. Los valores muy extensos se identifican por longitud y SHA256.
3. Marca **Confirmo los cambios enumerados y su dirección**. Si hay reservas, marca además su confirmación específica. Se confirman todos los elementos enumerados por el servidor, no sólo la página visible. Sin ambas confirmaciones necesarias no se envía la inversa. **Cancelar** cierra sin cambiar inventario; al reabrir, las casillas empiezan desmarcadas.
4. Pulsa **Aplicar acción confirmada**. Sólo después del commit se anuncia guardado. Se crea una revisión nueva conservando identidades y conexiones según el alcance; no se restaura una revisión antigua de la base. Ahora puede aparecer **Rehacer**, que requiere una previsualización y confirmación nuevas. Tras Rehacer se puede volver a Deshacer.
5. Recarga o entra en otra sesión del mismo usuario: se consulta de nuevo al servidor. Otra persona no hereda tu operación. Si hay un cambio posterior, caduca el consentimiento o se revocan permisos, se rechaza la acción; carga los datos actuales y revisa el alcance de nuevo. Nunca se fuerza una inversa sobre el cambio de un tercero.
6. Si se pierde la respuesta, conserva la operación pendiente. **Recuperar operación pendiente → Consultar operación pendiente** determina si se confirmó. **Reintentar confirmación** conserva exactamente actor, cliente, cuerpo, revisión, UUID y consentimiento; no repite la intención con una identidad nueva. **Cancelar operación pendiente** consulta/retira esa intención exacta; una operación ya confirmada sigue confirmada y no se deshace por cancelar su espera.
7. Los permisos se aplican por efecto: deshacer una creación requiere eliminar; deshacer un borrado requiere editar; Rehacer invierte esa elección. Un lector puede consultar los datos permitidos sin recibir acceso de escritura. La API valida permisos actuales aunque un botón haya quedado visible.

Si falla la preparación del consentimiento antes de crear la intención, todavía no hay operación de inventario ni journal pendiente. La pantalla lo indica sin afirmar que se guardó. Puedes cancelar y revisar otra previsualización o reintentar explícitamente la preparación; esto es distinto de perder la respuesta de un comando ya enviado, que conserva la intención exacta.

Para cambiar el idioma, vuelve a **Todos los clientes**, usa el selector de idioma de esa pantalla y abre de nuevo el cliente. Se conservan los nombres de tus datos.

## English

1. Sign in, open **Clients → client → Manage infrastructure**. Use **Undo**, **Redo** and **Check again** below the compact toolbar. Availability comes from the server for your own current operation, not an arbitrary historical record.
2. Wait for the server to confirm an original change, then choose **Undo**. Review direction, revision, source operation, expiry, affected records and reserved ports. Expand a record for **Before/After**; **Show more records** pages through the complete scope. Large values include their size and SHA256.
3. Select **I confirm the listed changes and their direction** and the separate reserved-port checkbox when present. Confirmation covers the full server list. Unchecked confirmation cannot write. **Cancel** closes without an inventory change; reopening resets both checkboxes.
4. Choose **Apply confirmed action**. A successful commit creates a new revision and preserves identities/connections according to the reviewed scope. **Redo** needs a new preview and consent. Reload or a second session of the same user reconstructs current availability from the server.
5. Later changes, expiry, revoked permissions or another actor do not transfer ownership of the inverse. Refresh and review a new scope; do not overwrite another person's work.
6. If a response is lost, keep the pending operation. **Recover pending operation → Check pending operation** distinguishes a committed result from an unrecorded intention. Retry preserves the exact request/body/revision/consent. Cancelling a pending intention does not undo an already committed operation.
7. Authorization follows the effect: undoing creation requires delete; undoing deletion requires edit; Redo reverses that choice. A read-only account cannot write. The server checks current permissions independently of visible controls.

If consent preparation fails before an intention exists, no inventory command or pending journal has been created. The message does not claim durability. Cancel/review a new scope or explicitly retry preparation. A lost response after command dispatch follows the separate durable-pending flow.

To change language, return to **All clients**, use the language selector on that screen and reopen the client. Your data names remain unchanged.

## Deutsch

1. Anmelden und **Kunden → Kunde → Infrastruktur verwalten** öffnen. Unter der kompakten Werkzeugleiste stehen **Rückgängig**, **Wiederholen** und **Erneut prüfen**. Der Server ermittelt die eigene aktuell zulässige Operation; kein beliebiger alter Verlauf wird freigegeben.
2. Nach bestätigtem Speichern **Rückgängig** wählen. Richtung, Revision, Ausgangsvorgang, Ablaufzeit, betroffene Datensätze und reservierte Ports prüfen. Einträge zeigen **Vorher/Nachher**; **Weitere Datensätze anzeigen** blättert im vollständigen Umfang. Große Werte enthalten Länge und SHA256.
3. **Ich bestätige die aufgeführten Änderungen und ihre Richtung** sowie gegebenenfalls die gesonderte Bestätigung reservierter Ports markieren. Bestätigt wird die vollständige Serverliste. Ohne Bestätigung keine Änderung. **Abbrechen** schließt ohne Inventaränderung; beim erneuten Öffnen sind die Felder unmarkiert.
4. **Bestätigte Aktion ausführen** wählen. Erst der erfolgreiche Commit gilt als gespeichert und erzeugt eine neue Revision. **Wiederholen** benötigt eine neue Vorschau und Bestätigung. Nach Neuladen oder Anmeldung desselben Benutzers wird die Verfügbarkeit erneut vom Server ermittelt.
5. Spätere Änderungen, Ablauf, entzogene Rechte oder ein anderer Benutzer berechtigen nicht zum Überschreiben. Aktuelle Daten laden und Umfang erneut prüfen.
6. Bei verlorener Antwort den ausstehenden Vorgang behalten. **Ausstehenden Vorgang wiederherstellen → Offenen Vorgang prüfen** klärt den Zustand. Wiederholung verwendet denselben Inhalt, dieselbe Revision, Anforderungs-ID und Zustimmung. Das Abbrechen der Warteoperation macht einen bereits bestätigten Commit nicht rückgängig.
7. Rechte richten sich nach der Wirkung: Erstellung rückgängig machen erfordert Löschen, Löschung rückgängig machen erfordert Bearbeiten; beim Wiederholen umgekehrt. Leserechte erlauben keine Änderung. Der Server prüft die aktuellen Rechte unabhängig von der Anzeige.

Schlägt die Vorbereitung der Zustimmung vor dem Anlegen einer Absicht fehl, gibt es noch keinen Inventarbefehl und keinen gespeicherten offenen Vorgang. Die Meldung behauptet keine Speicherung. Abbrechen/erneut prüfen oder Vorbereitung ausdrücklich wiederholen. Eine verlorene Antwort nach dem Versand des Befehls gehört zum getrennten Ablauf für gespeicherte offene Vorgänge.

Zum Sprachwechsel **Alle Kunden** öffnen, dort die Sprache wählen und den Kunden erneut öffnen. Eigene Datennamen bleiben unverändert.

## Alcance de las comprobaciones

Las ejecuciones, idiomas, comandos/variantes, snapshots y límites se acreditan únicamente en la evidencia final del paso 56, con hashes de los artefactos usados. Este manual no acredita por sí mismo una prueba de navegador, un reinicio Windows, instalación, QA de Wascar o adopción. El criterio de aceptación global I02 corresponde al paso 57.
