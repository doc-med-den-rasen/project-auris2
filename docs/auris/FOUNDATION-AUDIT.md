# PROJECT AURIS v0.4.3 · Foundation-Audit

## Ursprung und Reproduzierbarkeit

| Ref bei Arbeitsbeginn | Commit |
|---|---|
| `timschneeb/GalaxyBudsClient:master` | `591e7243a676065677c948d85ba343ebeaeeb2a6` |
| `doc-med-den-rasen/project-auris2:master` | `591e7243a676065677c948d85ba343ebeaeeb2a6` |
| `doc-med-den-rasen/project-auris2:auris-dev` | `591e7243a676065677c948d85ba343ebeaeeb2a6` |

Repository bezogen und auf `auris-dev` geprüft. Der Fork und der Upstream sind getrennte Remotes. Git-Tree der Referenz `d64f1b9ce744e9b292da1ca4fd161d3bdd131c2e`. Keine Gitlinks/Submodule oder LFS-Regeln im geprüften Tree.

- `GalaxyBudsClient.sln`, Android-Einstieg `GalaxyBudsClient.Android/GalaxyBudsClient.Android.csproj`, UI `GalaxyBudsClient/Interface/MainView.axaml`.
- `global.json` verlangt .NET SDK 11.0.100 mit LatestPatch, ohne Prereleases. Android-Ziel `net11.0-android37.0`, minSdk 24, geplante RIDs `android-arm;android-arm64;android-x64`.
- `GalaxyBudsClient/Application.props` pinnt Avalonia 12.1.6. Android referenziert Avalonia.Android und AndroidX Core SplashScreen 1.2.0. Die gemeinsame App referenziert u. a. FluentAvaloniaUI, ReactiveUI, SkiaSharp, Serilog/Sentry und EF Core. Die NUnit-Suite liegt in `GalaxyBudsClient.Tests`, Linux-Ziel `net11.0`.
- Avalonia-.NET-Assets, DB-/Skia-Native-Bindings und Android-Runtime-Packs kommen aus den Projekt-/Workload-Abhängigkeiten. Die Desktop-Multipoint-Anbindung und plattformspezifische Libs sind getrennt zu prüfen. Planmäßige ABI-Angaben stammen aus dem Projekt; erst ein echtes APK kann deren Inhalt bestätigen.
- `GalaxyBudsClient.Android/build.sh` setzt den Entwickler-Keystore und lokale Pfade voraus. Für die eigene Referenz nutzt man `dotnet build` mit eigener Testsignatur und eingebetteten Assemblies. Die beiden Upstream-Paketkennungen sind `me.timschneeberger.galaxybudsclient.demo` und `me.timschneeberger.galaxybudsclient`. Vorgesehen ist `org.projectauris.foundation`, Versionscode 1. Classic verwendet `org.auris.explorer`.

## Vertrieb, Lizenzen und Zugriffsgrenzen

- `LICENSE` ist GPLv3. README und vorhandene Copyright-/Attributionstexte bleiben Bestandteil der Quellverteilung. Eine Binärfreigabe erfordert vollständigen entsprechenden Quellcode, reproduzierbare Skripte, Paketlizenzinventar und die mitgelieferten Lizenz-/Notice-Texte. Keine Abhängigkeit lediglich anhand ihrer Repository-Lizenz freigeben.
- README Credits nennt Flaticon/Archival für das Android-Earbud-Asset. Das ist ein eigenständiger Herkunftshinweis. Für eine Foundation-Weitergabe ist ein selbst erstelltes Launcher-Symbol der klare Pfad. Avalonia-MIT, .NET-/AndroidX-Lizenztexte sowie weitere Paketlizenzen sind am tatsächlichen Restore zu inventarisieren. Insbesondere **FluentAssertions 8.11.0** ist eine getrennt zu prüfende Testabhängigkeit mit eigenem Lizenzmodell. Keine Testbibliothek in einer produktiven APK annehmen, bevor die Assetauflösung geprüft ist.
- `NoDemo` in der Android-CSProj und `RequireFullVersion` in `GalaxyBudsClient/Utils/Interface/Dialogs.cs` sind getrennte, kritisch zu prüfende Schalter. Der Name ist irreführend: Die CSProj setzt `RequestFullVersion` im `NoDemo=true`-Zweig, und die Guard-Methode liegt im gemeinsam kompilierten Projekt. Eine APK-Freigabe setzt voraus, dass die vorhandenen Restriktionen auf Android wirksam erhalten sind. Kein Entfernen von Guards und kein Übernehmen einer Store-Identität.
- `GalaxyBudsClient/Model/Firmware/FirmwareRemoteClient.cs` konfiguriert einen fremden Firmware-Dienst. `Program.Startup` initialisiert abhängig von Einstellungen Sentry und lokalen Logpfad. Die normale RFCOMM-Verbindung benutzt den lokalen Android-Bluetooth-Stack. Vor einer Distributionsfreigabe sind Firmwarepfade, Crashübermittlung und öffentliche Paketlizenzen separat zu prüfen. Kein fremder Schlüssel wird benötigt oder übernommen.
- `.github/workflows` enthält Linux/macOS/Windows-Builds für `master` und `NET11`, entsprechende PR-Filter, dazu Release-/manuelle Workflows, Release-Uploads, Sentry und Winget. Der Übersetzungsworkflow hat einen Master-Filter. Der Tree enthält keinen regulären Android-CI-Build. Ein Dokumentationscommit auf `auris-dev` löst gemäß diesen Triggern weder Release noch Upload aus.

## Aus Sicherheitsprüfung vor einem Foundation-APK

1. Android-App-ID, Label, eigenes Icon und Signer getrennt konfigurieren, inklusive generierter Provider/Komponenten überprüfen. GPL-Attribution und Herkunft sichtbar machen. Erstbestellung im app-eigenen Speicher, keine Übernahme von Classic- oder Store-Daten.
2. Die automatische EQ-Reapplikation in `App.axaml.cs` wird beim ersten erweiterten Status und beim Pro-Moduswechsel angestoßen. In der Foundation-Variante gehört dieser Schreibpfad deaktiviert. Explizite EQ-Bedienung und reine EQ-Statusabfrage getrennt lassen. Die Reconnect- und Initialisierungswege auf weitere implizite Zustandsänderungen prüfen. `ManagerInfoEncoder` und SKU-Anfrage bei Status sind Protokollverkehr, kein Beleg für Profiländerungen.
3. `SystemPage`, `AdvancedPage` und zentrale Sendewege auf Factory Reset, Firmwaretransfer, Dump und versteckte Schreibaktionen prüfen. Zum Schutz der Hörprofile individuelle Bündelschreibvorgänge des SM-R640 in der Foundation sperren, bis Begleitwerte und unabhängiges Rücklesen belegt sind. Native Modussteuerung und klar bestätigte Feature-Gates getrennt bewerten.
4. Android-Launch mit leerer Konfiguration, Navigation und Build-Manifest auf kein automatisches Schreiben von Profilwerten prüfen. Danach erst Hardware-Sollwerte im Herstellerclient vergleichen.
