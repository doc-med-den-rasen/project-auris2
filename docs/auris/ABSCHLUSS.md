# AURIS · Abschluss

Die Entwicklung ist mit Version 0.5.1 (1. Januar 2027) beendet. Der Code bleibt als Referenz erhalten und wird nicht weiter gepflegt.

## Endstand

- Eigenständiger Android-Build auf Basis von GalaxyBudsClient, siehe [FOUNDATION-BUILD.md](FOUNDATION-BUILD.md)
- Umgebungsgeräusche der Galaxy Buds4 Pro einstellbar: links und rechts, Klang, Stimmen von vorne, mit Rücklesen und Wiederherstellen der Ausgangswerte
- Lautstärkeregler mit Live-Verstärkung über das Handy-Mikrofon, siehe [AUDIO-ARCHITECTURE.md](AUDIO-ARCHITECTURE.md)
- Werksreset, Firmware, Speicherabbild, Nutzungsbericht und versteckter Modus bleiben gesperrt

0.5.1 wurde gebaut und bestand 81 Hosttests. Das Ergebnis am Gerät steht im nächsten Abschnitt.

## Warum das Projekt endet

Ziel war, Gespräche in der Nähe über die Buds deutlich lauter zu hören als mit dem eingebauten Umgebungsmodus.

- **Live-Verstärkung:** Im Gerätetest kam der Ton rund 1,5 Sekunden verzögert an (Eindruck, nicht gemessen). Woher die Verzögerung im Einzelnen stammt, wurde nicht untersucht. Auch mit kleineren Puffern wären geschätzt 0,3 bis 0,5 Sekunden geblieben, zu viel für Gespräche von Angesicht zu Angesicht.
- **Umgebungsmodus der Buds:** Die höchsten über die bekannte Schnittstelle einstellbaren Stufen waren kaum lauter. „Stimmen von vorne“ brachte keinen hörbaren Gewinn.
- **Samsungs Hörgerätefunktion:** Sie verstärkt direkt in den Ohrhörern, war Ende Dezember 2026 aber nur in den USA verfügbar. Ein gesicherter Befehl dafür ist hier nicht bekannt. Unbekannte Befehle wurden bewusst nicht an die Buds gesendet.

## Falls jemand weitermacht

1. Verzögerung zuerst messen: Aufnahmepuffer, `AudioTrack`-Puffer und Bluetooth getrennt.
2. Prüfen, ob Samsung die Hörgerätefunktion in weiteren Ländern freigegeben hat.
3. Signaturschlüssel sind nicht Teil dieses Repositorys. Ein Build mit einem anderen Schlüssel lässt sich nicht über eine vorhandene Installation installieren.
