# Perspektive für eine unabhängige Audio-Engine

1. **Native Gerätesteuerung.** Avalonia-Seiten und das GalaxyBudsClient-Modell-/Nachrichten-Backend steuern und lesen die Werksfunktionen über Bluetooth. Der RFCOMM-Steuerkanal transportiert Befehle und Telemetrie. Er stellt keinen frei zugänglichen Echtzeit-Audiopfad für Mikrofon oder Wiedergabe zur Verfügung.
2. **Geräteadapter.** Modelleigenschaften, Status, bestätigte Fähigkeiten und bewusst ausgelöste Kommandos bleiben in Herstelleradaptern. Die spätere Schnittstelle soll unbekannte Werte abbilden, Timeouts und Readback melden und die Anzeige vom Codec und der Verbindung entkoppeln. GalaxyBudsClient ist der Samsung-Adapter. Q20i bleibt ein eigener späterer Adapter.
3. **Audio-Kern als eigenes Modul.** Geräteunabhängiger DSP mit definierten PCM-Formaten, Offline-Tests, messbarer Latenz und eindeutiger Aussteuerung. Eingabe und Ausgabe werden in einer späteren Android-Schicht über offizielle Android-Audio-APIs angebunden. Routing, Puffer, Abbruch, Pegelgrenzen und Nutzerrechte werden dann für Audio geregelt. Der Steuerpfad erhält dabei keine Audiodaten.
4. **EQ-Abgrenzung.** Native Presets und das Buds4-Pro-Bandprofil laufen in der Gerätefirmware. Ein späterer parametrischer DSP-EQ bearbeitet PCM im unabhängigen Audio-Kern und erhält eigene Parameter, Tests, Laufzeitgrenzen und eine Akustikvalidierung.
5. **Abfolge.** Foundation und Hardwareabnahme, danach gegebenenfalls Classic-Diagnostik als eigener Sprint. Offline-Engine-Forschung kann mit Testsignalen separat beginnen. Erst nach Laborvalidierung die Android-Audiointegration angehen.

## Stand 0.5.0: Live-Verstärkung

`Model/Auris/Live/LiveProcessor.cs` ist der geräteunabhängige Audio-Kern (48 kHz mono): Hochpass, Sprachanhebung, Absenkung in Sprechpausen, Verstärkung bis 30 dB mit Kompressor, Limiter mit 2 ms Vorausschau und fester Obergrenze in dBFS. `LiveAmplifierService` verbindet ihn auf Android mit Handy-Mikrofon und Kopfhörern. Die Ausgabe bleibt stumm, bis ein Kopfhörer als Ausgabeziel bestätigt ist, und stoppt bei jedem Wechsel auf einen Lautsprecher. Es wird nichts gespeichert. Schalldruck am Ohr und Gesamtverzögerung sind nicht gemessen.
