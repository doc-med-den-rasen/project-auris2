# Android-Referenz reproduzieren

Die Referenz verwendet den unveränderten Commit `591e7243a676065677c948d85ba343ebeaeeb2a6`. Verwende dafür einen separaten Checkout dieses Commits. Dev- und Master-Refs müssen dafür nicht verschoben werden.

## Toolchain

- .NET SDK 11.0.101 linux-x64 mit Android-Workload. Der geprüfte Microsoft-Download hat SHA-512 `295c0ef8402bc44557afca3ec502aae5cff0fd3b0311e3aa617b15b04d5346bec039012c109fc27f116ab4db2b96f3af0846d72b38dfc5fd7d1aa2c0fc2d6c06`.
- Android-Workload 37.2.31 und JDK 21. Die geprüfte Toolchain enthält Temurin 21.0.13.1, Android Platform 37.0 r02, Build Tools 37.0.0. Lade die Android-Komponenten aus dem offiziellen Google SDK-Repository über dessen Installationsweg und Bedingungen.
- NuGet-Zugriff für öffentliche Paketquellen und Inventarisierung der konkreten Paketlizenzen. Default- und Workload-Manifeständerungen vor erneuter Reproduktion festhalten.
- In der Referenz ein eigenes lokales Debug-Zertifikat verwenden. Ein offizielles Store-Paket mit abweichendem Fingerprint kann durch diese APK nicht aktualisiert werden. Ein entkoppeltes Foundation-Testzertifikat erst nach freigegebener Paketidentität erzeugen und sicher verwahren.

## Befehle unter Linux

```bash
export JAVA_HOME=/absoluter/pfad/zum/jdk-21
export ANDROID_HOME=/absoluter/pfad/zum/android-sdk
dotnet --info
dotnet workload install android --skip-manifest-update
dotnet workload list
dotnet restore GalaxyBudsClient.Android/GalaxyBudsClient.Android.csproj -m:1 \
  --disable-build-servers -p:IsAndroid=true
dotnet build GalaxyBudsClient.Android/GalaxyBudsClient.Android.csproj -c Debug -m:1 \
  --no-restore --disable-build-servers -p:UseSharedCompilation=false \
  -p:IsAndroid=true -p:EmbedAssembliesIntoApk=true -p:AndroidPackageFormats=apk \
  -p:AndroidSdkDirectory="$ANDROID_HOME" -p:JavaSdkDirectory="$JAVA_HOME"
dotnet test GalaxyBudsClient.Tests/GalaxyBudsClient.Tests.csproj -m:1 --disable-build-servers
```

Die Referenz nutzt die vorhandene Standardprojektkonfiguration. Keine Editions-Switches zum Freischalten von Funktionen. Vor einer Installation muss die APK als Referenz erkannt und die Paketkennung mit den vorhandenen Apps verglichen werden. Für die Foundation erst nach erfolgreicher Referenz die App-ID, den Signer, die UI-Risikopfade, implizite EQ-Änderungen und die vollständigen Drittanbieter-Lizenzhinweise behandeln.

- [Microsoft SDK 11.0.101, Download und Hash](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/sdk-11.0.101-linux-x64-binaries-targz)
- [Microsoft · Android-Toolchain und JDK](https://learn.microsoft.com/dotnet/android/getting-started/installation/dependencies)
- [Android Developer · SDK-Tools und Plattformen](https://developer.android.com/tools)

## Geprüftes ARM64-Profil

Der unveränderte Quellcode wurde mit einem projektlokal importierten MSBuild-Profil gebaut. Es begrenzt die RIDs der Android-App auf ARM64, ohne das RID an den Quellgenerator oder die gemeinsamen Bibliotheken weiterzureichen. Zum Restore und Build den folgenden Parameter ergänzen. Die Datei liegt bei dieser Anleitung.

```bash
-p:DirectoryBuildTargetsPath=/absoluter/pfad/zu/AndroidArm64.targets
```

Die Gallery-/Paketquellen bleiben erhalten. Der Build mit allen drei RIDs war in der ausführenden Umgebung beim nativen Linken zu speicherintensiv. Verifiziertes Referenzziel ist ARM64; der Testlauf der Host-Suite verwendet unabhängig davon `dotnet test -r linux-x64`.
