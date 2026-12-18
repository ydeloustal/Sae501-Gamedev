# CLAUDE.md

## Workflow Git : Gitflow

Le projet suit Gitflow :

- `main` : branche stable (versions publiées uniquement).
- `develop` : branche d'intégration.
- Branches dédiées, créées depuis la branche appropriée :
  - `feature/<nom>` pour les fonctionnalités (depuis `develop`, fusionnées dans `develop`) ;
  - `bugfix/<nom>` pour les corrections (depuis `develop`) et `hotfix/<nom>` pour les corrections urgentes en production (depuis `main`, fusionnées dans `main` et `develop`) ;
  - `release/<version>` pour préparer une version (depuis `develop`, fusionnées dans `main` et `develop`).

Ne jamais travailler directement sur `main` ni sur `develop`.

## Contrôles de la borne Anatidae (table cocktail)

La table est détectée par le navigateur comme une seule manette : `DragonRise Inc. Generic USB Joystick` (vendor `0079`, product `0006`), index `0`.

Le navigateur de la borne est Firefox ESR, avec une résolution de 1920 × 1080.

### Boutons de jeu : 12 boutons, répartis entre 4 joueurs

Les boutons se lisent ainsi :

```js
navigator.getGamepads()[0].buttons[N].pressed
```

| Joueur | Place à la table | Boutons, de gauche à droite depuis sa place | Couleur |
|---|---|---|---|
| Joueur 1 | En bas | `B0`, `B1`, `B2` | Rouge |
| Joueur 2 | En haut, face au joueur 1 | `B6`, `B7`, `B8` | Rouge |
| Joueur 3 | À gauche | `B3`, `B4`, `B5` | Bleu |
| Joueur 4 | À droite | `B9`, `B10`, `B11` | Bleu |

Il n'y a pas de joystick. N'utilise pas les axes pour déplacer un joueur.

Un jeu à un joueur doit accepter le trio du joueur 1 (`B0` à `B2`). Dans la mesure du possible, rends également les autres trios utilisables.

### Bouton Home : retour au menu

Le bouton blanc, seul sur la table, n'est pas un bouton de manette. Il est détecté comme l'axe 0 avec une valeur négative :

```js
navigator.getGamepads()[0].axes[0] < -0.5
```

Il n'a pas de numéro `B…` et ne fait partie d'aucun trio de jeu.

Anatidae injecte un retour au menu (`/anatidae-back.js`, bouton blanc maintenu 3 secondes), mais sous Firefox les coupures de l'axe pendant l'appui remettent son compteur à zéro et la redirection n'arrive pas. Meltout gère donc lui-même ce retour (doc Anatidae : appui de 1,5 s au plus) : `ArcadeMenu` appelle `BackToMenu` après 1 s d'appui, en tolérant des coupures jusqu'à 0,5 s. Le jeu ne doit pas utiliser le bouton Home pour une autre action, comme la pause.

Sous Firefox, la valeur de l'axe peut clignoter pendant l'appui. Si le jeu lit cet axe, il doit tolérer de brèves interruptions.

### Exigences pour l'acceptation sur la borne

Après 60 secondes sans aucun appui, le jeu doit revenir automatiquement au menu Anatidae avec :

```js
window.location.href = "http://localhost:3000";
```

- Avec Unity, implémente ce retour via un fichier `.jslib` (`BackToMenu`) ou utilise l'Anatidae Toolkit.
- Avec Godot, utilise :

```gdscript
JavaScriptBridge.eval("window.location.href='http://localhost:3000'")
```

Le jeu est servi par le serveur Anatidae depuis :

```text
public/<nom-du-jeu>/index.html
```

### Exemple de lecture des contrôles en JavaScript

```js
const PLAYERS = [
  [0, 1, 2],   // Joueur 1
  [6, 7, 8],   // Joueur 2
  [3, 4, 5],   // Joueur 3
  [9, 10, 11], // Joueur 4
];

const pressed = (n) => !!navigator.getGamepads()[0]?.buttons[n]?.pressed;
const homePressed = () => (navigator.getGamepads()[0]?.axes[0] ?? 0) < -0.5;

// Exemple : joueur 1 — gauche = pressed(0), action = pressed(1), droite = pressed(2)
```
