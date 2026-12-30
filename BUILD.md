# Compiler et tester

## Windows 11 x64

Installer le SDK .NET 10 et le runtime Microsoft Edge WebView2. Depuis la racine du dépôt, dans PowerShell avec le cache NuGet par défaut, exécuter les commandes suivantes.

```powershell
dotnet publish PC/Helio.csproj -c Release -r win-x64 --self-contained true -o dist/windows
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME ".nuget/packages" }
Copy-Item "$packages/microsoft.web.webview2/1.0.3537.50/runtimes/win-x64/native/WebView2Loader.dll" dist/windows/
Copy-Item Licences dist/windows/ -Recurse -Force
```

Garder Helio.exe et WebView2Loader.dll ensemble. L’interface Helio.html est une ressource embarquée. Ne publiez pas le dossier de profil Windows ni les symboles de débogage.

## Android

Ouvrir le dossier Android dans Android Studio avec le SDK 35, JDK 17 et Gradle 8.11.1. Le dépôt ne contient ni clé privée ni wrapper Gradle. Avec Gradle installé, lancer depuis la racine du dépôt la commande suivante.

```sh
gradle -p Android :app:assembleDebug
```

L’APK de développement se trouve dans Android/app/build/outputs/apk/debug/. Une compilation signée avec une autre clé ne peut pas mettre à jour la distribution existante. Préférer un appareil de test. Cette procédure utilise Gradle et ne vise pas une reproduction octet pour octet de l’APK de publication.

## Tests sans bracelet

```sh
dotnet run --project Tests/Startup/Live
dotnet run --project Tests/Startup/Discovery
dotnet run --project Tests/Startup -- PC/bin/Release/net10.0-windows10.0.19041.0/win-x64/Helio.dll
```

Le troisième test requiert la compilation Release. Pour le test local de bout en bout, installer Bash, Kotlin, JDK 21 et .NET 10. Placer ZXing core 3.5.3 dans Tests/zxing.jar puis lancer `cd Tests && bash run.sh`. Le test utilise la boucle locale sur le port 47651. Fermer au préalable la réception Helio. Ne publiez ni le QR de test ni les journaux.

## Vérification manuelle avant publication

1. Tester un transfert sur réseau privé puis un second envoi des mêmes valeurs. Vérifier que les mesures ne sont pas dupliquées.
2. Couper le Bluetooth et vérifier la reprise, les quatre durées et les intervalles sans données.
3. Vérifier les clics au travers du widget sur deux écrans et plusieurs facteurs de zoom. Masquer le panneau avec le bouton de confidentialité.
4. Contrôler la synchronisation Android en arrière-plan, l’aperçu repliable et la révocation des droits.

Les essais automatisés ne remplacent pas ces vérifications sur appareils physiques.

## Composants tiers

Les versions font référence à [Helio.csproj](PC/Helio.csproj) et [build.gradle](Android/app/build.gradle). Windows utilise .NET, QRCoder et Microsoft WebView2. Android utilise Kotlin, AndroidX Health Connect, les coroutines et ZXing. Les notices disponibles sont regroupées dans [Licences](Licences/). La licence MIT du projet ne modifie pas les licences de ces composants.
