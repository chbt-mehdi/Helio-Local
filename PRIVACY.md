# Confidentialité et circulation des données

## Du téléphone au PC

Zepp alimente Santé Connect. Glass filtre les entrées Zepp et demande des droits de lecture pour le cœur, la VFC, le pouls au repos, la respiration, la SpO₂, le sommeil, les pas, la distance, les calories actives et totales, la VO₂ max et les exercices. Vous pouvez choisir les catégories autorisées.

La caméra sert à lire le QR sur le téléphone. L’accès réseau permet de joindre le PC via Wi-Fi. L’accès en arrière-plan sert aux tâches planifiées et la permission de démarrage permet de conserver leur programmation. Les horaires dépendent d’Android. Le mode bureau interroge le PC plus fréquemment et peut consommer davantage de batterie.

Le QR contient une adresse privée, l’empreinte du certificat et un secret temporaire. Glass vérifie le certificat avant le transfert TLS 1.3 vers le port TCP 47651. La liaison enregistrée utilise une clé Android Keystore. Glass conserve des préférences et des informations de synchronisation. Les valeurs de l’aperçu restent en mémoire. Zepp et Santé Connect conservent leurs propres copies.

## Sur le PC

Les mesures, l’identité du PC et l’association sont protégées par DPAPI pour l’utilisateur Windows courant dans `%LOCALAPPDATA%\HelioLocal`. Certains réglages d’affichage sont lisibles en clair. Un programme exécuté sous votre compte pourrait accéder à vos données. Verrouillez votre session et évitez les répertoires synchronisés pour vos sauvegardes.

Le pouls Bluetooth est indépendant du transfert chiffré. Le bracelet peut être détectable à proximité pendant la diffusion. Coupez cette option dans Zepp quand elle est inutile. Le survol du widget lit localement la position du pointeur lorsque le panneau et sa courbe sont visibles et que le survol est activé. Il n’enregistre pas les positions ni les clics.

Le presse-papiers Windows peut être partagé ou synchronisé selon vos réglages. Le bilan copié peut contenir des mesures personnelles. L’icône en forme d’œil masque les mesures et le widget avant un partage d’écran.

## Garder le contrôle

Arrêtez les envois, oubliez le PC dans Glass et révoquez les autorisations de Santé Connect si nécessaire. Utilisez les réglages Windows de Helio pour effacer l’historique et retirer l’association. Les sauvegardes exportées et les données détenues par les autres applications sont à gérer séparément.

Aucune télémétrie applicative n’a été intégrée à Helio. Cette description couvre le code de Helio, pas les communications éventuelles de Windows, WebView2, Android ou Zepp. Il ne s’agit pas d’un audit indépendant.

## Pour vérifier le code

- [Lecture des mesures](Android/app/src/main/java/lan/helio/Reader.kt) et [permissions Android](Android/app/src/main/AndroidManifest.xml)
- [Planification et association](Android/app/src/main/java/lan/helio/Auto.kt) et [transfert](Android/app/src/main/java/lan/helio/Transfer.kt)
- [Réception et stockage Windows](PC/Main.cs), [protocole](PC/Protocol.cs) et [survol](PC/GlassHover.cs)
