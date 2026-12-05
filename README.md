# Headset-Wachhalter

Portable Windows-App für Headsets mit einem Windows-Wiedergabegerät. Die App misst den Wiedergabepegel am ausgewählten Ausgang und gibt dort den Wachhalteton aus. Sie nimmt nichts auf und ändert die Windows-Lautstärke nicht.

## Download und Start

1. [Headset-Wachhalter.exe herunterladen](https://github.com/OG-KrizNice/Headset-Wachhalter-Codex/releases/latest/download/Headset-Wachhalter.exe) und in einem festen Ordner speichern.
2. Die EXE öffnen und das Headset unter **Wiedergabegerät** auswählen. Mit **Ton testen** die Ausgabe, Dauer und den Pegel prüfen. Die Auswahl wird gespeichert.
3. **Start** anklicken oder **Überwachung beim Öffnen starten** einschalten. **Mit Windows starten** ist davon unabhängig und öffnet die App erst bei der Windows-Anmeldung.

Geht die Verbindung verloren, stoppt die Wiedergabe. Nach dem Wiederverbinden **Start** drücken. Zum Wechseln des Geräts zuerst **Stopp** drücken.

### Modi

- **Bei Stille · begrenzt verlängern:** Standardmäßig nach 4:45 Minuten Stille einmal einen kurzen Ton abspielen, danach 5:15 Minuten ohne weitere Töne herunterzählen. Mit **Töne pro Stillephase** (1 bis 10) und **Abstand zwischen Tönen** lassen sich weitere Signale einstellen. Der Abstand zählt von Tonstart zu Tonstart. Erkannter PC-Ton verwirft den bisherigen Ablauf; erst bei neuer Stille beginnt die Wartezeit von vorn.
- **Dauerbetrieb:** Beim Start ein Signal abspielen und dann im gewählten Abstand wiederholen, bis du stoppst.

Die Tondauer ist von 0,5 bis 30 Sekunden in 0,5-Sekunden-Schritten einstellbar. Ob ein kurzer oder leiser Ton den Energiespar-Timer tatsächlich zurücksetzt, hängt vom Headset ab. Die App schaltet das Headset nicht selbst aus und kann es nach der Abschaltung nicht einschalten.

### Windows-Infobereich

Mit **In den Infobereich minimieren** verschwindet das Fenster beim Minimieren aus der Taskleiste. Die Überwachung läuft weiter. Doppelklick auf das Headset-Symbol oder Rechtsklick und **Fenster anzeigen** holt es zurück. Das Symbol kann hinter dem Pfeil **^** neben der Uhr stehen. Das Fenster-X und **Beenden** im Symbolmenü beenden die App wie gewohnt.


### Designs

Unter **Design** zwischen System, Hell und Dunkel wechseln oder über **Design laden** eine gemeinsame Theme-JSON aus dem Design-Editor importieren. Der Import wird zur lokalen Sammlung hinzugefügt. Mit **×** das gewählte importierte Design entfernen; die Auswahl fällt auf System zurück. Windows-Wechsel im Systemmodus und optionale Kopfzeilenverläufe werden direkt angezeigt.

Die lokale Design-Beta wird mit \`build.ps1 -ThemePreview -OutputDirectory dist\design-beta\` gebaut. Sie hat ein eigenes Profil, ändert den echten Windows-Autostart nicht und verwendet keine gespeicherten Einstellungen der installierten App. Die laufende stabile Version muss vor dem Start der Beta geschlossen werden. Der normale Build ohne -ThemePreview nutzt weiterhin das bestehende App-Profil.

### Sprache

Die Oberfläche ist auf Deutsch, Englisch, vereinfachtem Chinesisch, Hindi, Spanisch, Arabisch, Französisch, Bengalisch, Portugiesisch, Indonesisch und zusätzlich Russisch verfügbar. Deutsch ist voreingestellt. Arabisch spiegelt die Oberfläche. Die Sprachwahl wird gespeichert.

### Updates

**Auf Updates prüfen** fragt auf Klick den aktuellen stabilen GitHub-Release ab. Bei einer neueren Version öffnet die App den EXE-Download nach deiner Bestätigung im Browser. Beende danach die App und ersetze die alte EXE am selben Ort. Optional prüft **Beim Öffnen nach Updates suchen** beim Start und meldet neuere Versionen. Download und Installation bleiben manuell; die App installiert und startet keine Downloads automatisch. Bei einem Wechsel von der alten Version 3 auf die erste öffentliche Version **Mit Windows starten** in der neuen App erneut anhaken, falls die vorhandene Verknüpfung noch auf Version 3 zeigt. Dabei wird dieselbe Verknüpfung aktualisiert, keine zweite hinzugefügt.

### Selbst bauen

Auf Windows mit .NET Framework 4.8:

```powershell
.\build.ps1
```

Die portable EXE liegt danach unter `dist\Headset-Wachhalter.exe`. Der Selbsttest prüft Countdown, Wiederholungen und die Versionsauswertung; der optionale `--ui-check` prüft Einstellungen und verwendet einen temporären Autostart-Testordner.

## English summary

Portable Windows keep-alive for headsets with a selectable Windows playback device. The app either plays a limited number of configurable tones in response to silence or plays them at a fixed interval. It does not record audio. Two independent options control Windows login launch and automatic monitoring. The manual GitHub update check offers a download; close the app and replace the old EXE to install an update.