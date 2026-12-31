# AURIS Foundation · Android-Build

Die Foundation nutzt die vorhandene Avalonia-Oberfläche und den Samsung-Adapter. Die eigene Paket-ID ist `org.projectauris.foundation`, Versionsname `0.4.5`, Code `3`. Die Master-Referenz behält die Upstream-IDs.

Am Commit im Handover ausführen, nach [Einrichtung der Toolchain](REFERENCE-BUILD.md). Der explizite Schalter `AurisFoundation=true` wählt separate Identität, restriktive Gerätepfade, eigenes Launcher-Symbol und editionsbewusste Guards im gemeinsamen Projekt. Der Build bleibt Debug für Forschung und Hardwareabnahme.

```bash
dotnet build GalaxyBudsClient.Android/GalaxyBudsClient.Android.csproj -c Debug -m:1 \
  --disable-build-servers -p:UseSharedCompilation=false \
  -p:DirectoryBuildTargetsPath="$PWD/docs/auris/AndroidArm64.targets" \
  -p:IsAndroid=true -p:AurisFoundation=true \
  -p:AndroidPackageFormats=apk -p:EmbedAssembliesIntoApk=true \
  -p:AndroidSdkDirectory="$ANDROID_HOME" -p:JavaSdkDirectory="$JAVA_HOME"
```

Zur Verteilung ausschließlich das damit erzeugte **unsignierte** Foundation-APK als Eingabe für Android Build Tools `apksigner sign` verwenden. Signiere mit deinem eigenen persistierten PKCS12- oder JKS-Keystore. Private Schlüssel gehören in den dafür vorgesehenen Secret-Speicher. Die weitergereichte Research-APK trägt einen neu erzeugten temporären Foundation-Testsigner. Daher kann eine spätere APK mit einem selbst verwahrten Schlüssel dieses Testpaket nicht direkt aktualisieren. Paketparallelinstallation mit Classic benötigt kein gemeinsames Zertifikat.

Beispiel für die Inspektion eines signierten Buildprodukts:

```bash
apksigner verify --verbose --print-certs app.apk
zipalign -c -P 16 4 app.apk
aapt dump badging app.apk
aapt dump xmltree app.apk AndroidManifest.xml
sha256sum app.apk
```

## Geräteprofil und optionale Komponenten

Die CLI verwendet denselben offenen Quellstand wie der Referenzbuild. Die Foundation deaktiviert die automatische EQ-Reapplikation, behält explizit ausgelöste native EQ-Controls und erlaubt seit 0.4.5 die R640-Individualisierung nur als vollständigen Satz aus sechs Werten. Hintergrundreduktion wird unverändert mitgeschrieben, der erste gemeldete Stand lokal gesichert. Stufen über „Normal“ sind erst nach bestätigtem `EXTRA_HIGH_AMBIENT` möglich. Dieses Kommando ist am R640 unbestätigt und nur nach Warnhinweis auslösbar. Firmwaretransfer, Reset, Dump und verdeckte Testkommandos sind im Sendeweg gesperrt. Das Android-Manifest verzichtet auf die Internet-Berechtigung, die Startup-Konfiguration auf externe Crashübermittlung. Seit 0.4.4 zeigt die Foundation keinen Hinweis auf die kostenpflichtige Play-Version mehr (`RequestFullVersion` ist nicht gesetzt). Selbsttest, Sensortest und weitere Geräte sind damit nutzbar. Gesperrt bleiben Werksreset, Firmware, Speicherabbild, Nutzungsbericht, versteckter Modus, Umbenennen (braucht den gesperrten alternativen Kanal) und SmartThings-Find-Schlüsseldaten. Der Launcher nutzt eine eigene Vektorgrafik, die Herkunft des Projekts bleibt in den Einstellungen sichtbar.

Die optionale Avalonia-DevTools-Anbindung und der ausschließlich für externe Backend-Pfade benötigte WebApi-Client sind für die Foundation ausgeschlossen. Json.NET bleibt für bereits vorhandene gemeinsame Funktionen erhalten. Der geprüfte Desktop-Quellstand und das GPL-Lizenzdokument liegen im Git-Tree. Paketlizenzen und Notices zur konkreten Binärdatei liegen im privaten Handover.
