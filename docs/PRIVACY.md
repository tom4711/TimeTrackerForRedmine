# Datenschutzerklärung – Time Tracker for Redmine (iOS, macOS, Windows, Linux)

Stand: 25. Dezember 2026

Time Tracker for Redmine ist ein Werkzeug, mit dem du Zeiten in **deinem eigenen** Redmine- bzw. Easy-Redmine-Server buchst.

## Welche Daten verarbeitet die App?

- **Redmine-Adresse und API-Schlüssel**, die du selbst einträgst. Der API-Schlüssel wird auf dem iPhone im
  iOS-Schlüsselbund gespeichert (nur auf diesem Gerät, ohne iCloud-Synchronisierung), auf dem Mac im Schlüsselbund und
  unter Windows in der Anmeldeinformationsverwaltung (Desktop-App ab Version 0.18.0). Unter Linux und in älteren
  Desktop-Versionen steht er unverschlüsselt in der lokalen Einstellungsdatei.
- **Tickets, Aktivitäten und Zeitbuchungen**, die die App von deinem Redmine-Server lädt bzw. dort anlegt. Ein Teil davon
  (z. B. Favoriten und zuletzt geladene Tickets) wird lokal auf dem Gerät zwischengespeichert.

## Wohin werden Daten gesendet?

Ausschließlich an den Redmine-Server, dessen Adresse du eingetragen hast, verschlüsselt per HTTPS.
Der Entwickler erhält **keine** Daten: Es gibt keine Analyse-, Tracking- oder Werbedienste, keine Konten beim Entwickler
und keine eigenen Server.

Die Desktop-Version fragt optional bei GitHub nach, ob eine neuere Version verfügbar ist. Dabei werden keine
persönlichen Daten übertragen.

## Löschen

**API-Schlüssel:** Leere ihn in den Einstellungen und speichere, bevor du die App löschst. Damit wird er auch aus dem
Schlüsselbund bzw. der Anmeldeinformationsverwaltung entfernt; sonst kann er dort nach dem Löschen der App erhalten
bleiben. In Redmine kannst du ihn jederzeit neu erzeugen (Mein Konto → API-Zugriffsschlüssel), der alte wird dann ungültig.

**iPhone:** Mit der App werden auch ihre übrigen lokal gespeicherten Daten entfernt.

**Desktop:** Einstellungen und zwischengespeicherte Tickets bleiben nach dem Löschen der App erhalten, bis du den Ordner
`EasyRedmineTool` selbst löschst:

- macOS: `~/Library/Application Support/EasyRedmineTool`
- Windows: `%AppData%\EasyRedmineTool`
- Linux: `~/.config/EasyRedmineTool` (je nach System)

Für Daten auf deinem Redmine-Server ist dessen Betreiber verantwortlich.

## Kontakt

Thomas Menzl – Fragen und Hinweise bitte über
[GitHub Issues](https://github.com/tom4711/TimeTrackerForRedmine/issues).
