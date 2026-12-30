# Helio Local

![Helio Local sur Windows et aperçu mobile simulé, données fictives](docs/images/helio-local.png)

**Le pouls en direct sur votre bureau, le sommeil et l’activité sur un même écran.** Helio Local relie un bracelet Amazfit Helio Strap, un téléphone Android et un PC Windows. Aucun compte Helio ni serveur intermédiaire n’est nécessaire pour le transfert entre vos appareils.

[Installer](#installation) · [Voir les écrans](#galerie) · [Confidentialité](PRIVACY.md) · [Compiler](BUILD.md) · [Licence MIT](LICENSE)

| Windows 11 x64 | Android 13 ou plus récent | Réseau |
| --- | --- | --- |
| Helio Local · WebView2 | Helio Glass · Zepp et Santé Connect | Wi-Fi privé pour le téléphone, Ethernet ou Wi-Fi pour le PC |

## Deux façons de suivre votre journée

**En direct.** Le PC reçoit le pouls du bracelet par Bluetooth LE. Choisissez 1, 5, 15 ou 30 minutes et survolez la courbe pour voir l’heure et les bpm. Le panneau translucide reste en arrière-plan sur l’écran choisi et laisse passer les clics. Le direct reste en mémoire et ne s’ajoute pas à l’historique Zepp.

**Dans la durée.** Le téléphone lit les mesures Zepp autorisées dans Santé Connect et les envoie au PC sur le réseau local. Comparez vos nuits, vos pas, votre fréquence cardiaque au repos et votre variabilité cardiaque. L’onglet **Habitudes** indique aussi combien de jours sont comparables. Une association observée ne prouve pas un lien de cause à effet.

## Installation

Ouvrez la [publication v1.0.1](https://github.com/chbt-mehdi/Helio-Local/releases/tag/v1.0.1). Windows reste en version 1.0. Les archives automatiques « Source code » contiennent l’ensemble du dépôt.

| Fichier de la publication | Utilisation |
| --- | --- |
| `Helio-Local-1.0-win-x64.zip` | Extraire tout le dossier, garder `WebView2Loader.dll` à côté de `Helio.exe` et lancer ce dernier. |
| `Helio-Glass-1.0.1.apk` | Installer sur Android 13 ou plus récent. Vérifier que Zepp écrit déjà des mesures dans Santé Connect. |
| `Helio-Glass-1.0.1-sources.zip` | Sources Android de Helio Glass 1.0.1. |
| `SHA256SUMS.txt` | Comparer les trois empreintes avec les fichiers téléchargés. |

Helio Glass 1.0.1 corrige les autorisations Santé Connect sur Android 13. Les autorisations et la synchronisation ont été validées sur un téléphone Android 13. L’APK utilise l’identifiant distinct `lan.helio.glass.compat` et une nouvelle signature. Il s’installe à côté de la version 1.0. Autorisez la lecture, associez le PC par QR et désactivez les tâches automatiques des autres versions avant de changer l’association du PC. Le pied de page peut encore afficher 1.0.

L’APK fourni conserve le code DEX de Glass 1.0 avec la déclaration Santé Connect restaurée dans le manifeste. Les sources fournies permettent une compilation Gradle indépendante, sans garantie d’identité octet pour octet avec cet APK.

L’exécutable Windows est sans signature d’éditeur. Gardez vos protections actives et vérifiez la provenance des fichiers. Les sources et les [instructions de compilation](BUILD.md) sont disponibles pour les deux applications.

### Premier transfert

1. Connectez les deux appareils au même réseau privé. Sur le PC, ouvrez **Réglages**, sélectionnez l’adresse de la bonne carte réseau et cliquez sur **Associer par QR**.
2. Dans Helio Glass, autorisez les catégories utiles puis scannez le QR affiché sur votre propre PC. Gardez ce code privé.
3. Touchez **Synchroniser maintenant**. Vérifiez l’heure de réception sur le PC et ouvrez **Aperçu de l’envoi** sur le téléphone.
4. Si vous souhaitez des envois réguliers, réglez la fréquence sur Android et laissez Helio ouvert ou réduit sur le PC. Commencez par 30 minutes. Android peut différer les tâches en arrière-plan. Le mode 5 minutes et la commande **Actualiser** exigent le mode bureau avec Glass affiché.

### Pouls et widget

Dans Zepp, ouvrez **Appareils → Helio Strap → Diffusion de la fréquence cardiaque**. Fermez les autres lecteurs Bluetooth. Dans Helio Local, cliquez sur **Chercher le bracelet**, sélectionnez votre capteur et activez la reconnexion si souhaité. Dans **Réglages**, choisissez votre écran puis **Afficher sur le bureau**. Réduisez la fenêtre principale.

## Galerie

Toutes les valeurs, dates et courbes illustrées sont fictives. Cliquez sur une image pour l’agrandir.

[![Aperçu du tableau Windows et infobulle Bluetooth](docs/images/apercu.png)](docs/images/apercu.png)

| Sommeil et constantes nocturnes | Habitudes sur 30 jours |
| --- | --- |
| [![Phases de sommeil et courbes alignées](docs/images/sommeil.png)](docs/images/sommeil.png) | [![Comparaison des pas de la veille et du sommeil](docs/images/habitudes.png)](docs/images/habitudes.png) |

**Helio Glass · Transfert et réglages**

<p align="center"><img src="docs/images/android.png" width="720" alt="Simulation des écrans Android de transfert et de réglages"></p>

Les captures PC proviennent de l’interface intégrée rendue dans Chromium. Les écrans Android sont des simulations réalisées à partir de l’interface Kotlin.

## Ce qui reste local

- Le transfert utilise TLS 1.3 et vérifie l’empreinte du certificat du PC. L’historique Windows est protégé via le compte utilisateur.
- Le bouton de copie du **Bilan IA** place le texte dans le presse-papiers. Helio ne l’envoie pas à une IA. Relisez le contenu avant tout partage.
- Zepp et les services du système conservent leurs propres pratiques de traitement. [Consulter les flux, les permissions et les limites](PRIVACY.md).

## Questions fréquentes

**Des statistiques manquent ?** Vérifiez la présence d’entrées récentes provenant de Zepp dans Santé Connect et les autorisations de Glass. Les scores propriétaires tels que HybridCharge, PAI, stress et score de sommeil ne sont pas importés par cette version.

**Le PC est introuvable ?** Évitez le réseau invité et vérifiez que les appareils peuvent communiquer. Autorisez Helio uniquement sur le réseau privé de confiance. Ne redirigez aucun port vers Internet. Si l’adresse du PC a changé, refaites l’association.

**Le direct est vide ?** Vérifiez la diffusion du bracelet et la disponibilité du Bluetooth LE sur le PC. Le transfert Wi-Fi de l’historique peut fonctionner indépendamment du direct.

## Participer

Les contributions sont bienvenues. Pour signaler un problème, indiquez les versions des applications, le système et les étapes de reproduction. Utilisez exclusivement des données fictives. [Règles de contribution](CONTRIBUTING.md) · [Signalement de sécurité](SECURITY.md)

Projet indépendant, sans affiliation avec Amazfit ou Zepp. Outil de visualisation personnelle, sans vocation diagnostique. Le code du projet est publié sous [licence MIT](LICENSE). Les composants tiers conservent leurs propres licences.
