# Regeln für Coding-Agenten

## OpenBoard: was ist zu tun, wer macht es

OpenBoard ist die zentrale Aufgabenliste. Code, Issues und PRs bleiben auf GitHub, die Karte verlinkt dorthin. Kürzel dieses Projekts: RED (im Board „Time Tracker for Redmine“). Es ist noch ein Pilot: keine Zugangsdaten, Bank-, Steuer- oder privaten Daten eintragen.

Zugriff: Agenten schreiben nur auf dem iMac, per MCP oder mit dem Befehl aus der lokalen Codex-Anleitung. Codex setzt dabei `OPENBOARD_ACTOR=codex`, Claude `OPENBOARD_ACTOR=claude`. `--store` nie weglassen, sonst landet alles in einem anderen, leeren Board. Den Server-Ordner von OpenBoard nicht anfassen, er gehört zum Sync. `help` zeigt alle Befehle. Auf anderen Rechnern nur lesen.

Ablauf:

1. Vor der Arbeit die Karte suchen und nur anlegen, wenn sie fehlt.
2. Zuständigkeit als Label setzen: `wer:claude`, `wer:codex` oder `wer:thomas`, immer genau eines. Fehlt das Label im Projekt, anlegen. Das alte Label „Claude“ zählt nicht.
3. Karten mit fremdem `wer:`-Label oder fremder Übernahme nicht anfassen. Sonst mit `claim` übernehmen und den Schlüssel bis zum Ende behalten. `--force` nur, wenn Thomas es sagt.
4. Ergebnis kurz mit `--append-notes` ergänzen, PR oder Issue als `evidence` verlinken.
5. „Done“ erst, wenn es wirklich fertig ist, bei Code nach dem Merge. Wartet es auf Thomas: Frage in die Notiz, Karte mit `release` freigeben, Label auf `wer:thomas`.
6. Nichts löschen, nur archivieren. Eine Karte ist keine Freigabe für Merge, Release oder Veröffentlichung.

Board nicht beschreibbar (Cloud, anderer Rechner, App fehlt): Normal weiterarbeiten, keinen eigenen Zugang bauen und nicht behaupten, das Board sei aktuell. Vorher offene PRs und Issues auf Doppelarbeit prüfen. Die letzte Antwort endet mit:

`Board-Nachtrag: [Karte oder „neu“, Projekt] | [Status] | [wer] | [was passiert ist] | [PR oder Issue]`

Der nächste Thread des Projekts auf dem iMac trägt offene Nachträge zuerst ein.
