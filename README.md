# MeltOut (refonte de ProtoSae)

Combat 2 contre 2 (ou 2 joueurs contre l'ordinateur) en manches (kills + zone à capturer) pour la table cocktail Anatidae (Unity 6000.7 LTS, URP 2D, WebGL).
Tout le monde est construit par code au lancement (`GameManager`), aucune scène à éditer.

## Déroulé

Titre → **mode** (4 joueurs, ou 2 joueurs contre l'IA) → **explications** (une fois par session) → **choix des classes** (chaque joueur : Gauche/Droite = choisir, Milieu = valider) →
**vote de la carte** (même commandes ; majorité, égalité = tirage au sort) → décompte → partie.

**Mode 2 joueurs contre l'IA** : les joueurs sont l'équipe qui valide ce mode (J1 + J2 ou J3 + J4, face à face). L'autre équipe a
4 secondes pour appuyer sur un bouton et passer en 2 contre 2. L'IA (`AIPlayer.cs`) presse les boutons virtuels de ses deux places :
mêmes règles, recharges et vitesses que les joueurs. Ses classes sont tirées au hasard. Sa force se règle dans `CombatSettings`,
section « Adversaire IA » : `aiReaction`, `aiDefend`, `aiAimError`, `aiAttackPause`.

**Explications** (`BriefingPanel.cs`) : trois pages par joueur. 1) Qui déplace et qui attaque, en essayant ses 3 boutons.
2) La capacité spéciale, en appuyant sur Gauche + Droite. 3) Comment gagner. Une revanche ne les remontre pas.

**Aide en jeu** : le rôle de chacun est rappelé pendant le décompte et sur son panneau. Un bandeau dit quoi faire avec la zone,
avec la jauge de capture. Avant l'ouverture, les points autour de la zone servent d'horloge ; ensuite, une flèche dorée la montre
à chaque bougie. Chaque fiche de classe contient une démonstration animée de la capacité (`SpecialDemo.cs`).
Une capacité refusée dit pourquoi (recharge, ennemi trop loin…).

## Classes

Gauche + Droite enfoncés ensemble = capacité spéciale de la classe. Attaque : maintenir Droite charge l'attaque principale
(anneau autour de la bougie), la relâcher une fois chargée déclenche l'attaque chargée. Valeurs dans `CombatSettings`.

| Déplacement | Caractéristiques | Capacité |
|---|---|---|
| Tank (armure) | 150 PV, fond jusqu'à 75, vitesse/rotation -15 % | Dash défensif immunisé, recharge 10 s (poussé : étourdi 1 s). Mur fissuré percuté : démoli d'un coup, dash rechargé. Ennemi percuté : projeté, sans étourdissement ; s'il heurte un mur pendant la projection : étourdi 2 s et -15 PV |
| Magicien (cape, étoiles) | 75 PV, fond jusqu'à 35 | Éclair sur soi (zone : étourdit 3 s), 3 s de charge, téléportation loin de l'ennemi en le gardant en vue (poussé : étourdi 1 s) |
| Bandit (bandana) | 75 PV, fond jusqu'à 30, vitesse +30 % | Après 1 s de préparation, dash dans le dos de l'ennemi à moyenne distance sans mur (poussé : étourdi 2 s) |

| Attaque | Gauche | Milieu | Droite (maintenir = charger) | Capacité |
|---|---|---|---|---|
| Guerrier (cornes, hache) | Coup de pied (poussée) | Bouclier avant (ralentit, impossible pendant une charge) | Hache 13 dégâts / 1,3 s · chargée 1 s : tourbillon autour de soi, 15 dégâts (ne fait pas tomber de cire ; aucun soin pendant la charge) | Rage 5 s : vitesse +25 %, 18 dégâts, 1 coup/s |
| Mage (chapeau pointu) | Rafale de vent (poussée longue) | Bourrasque (bond arrière) | Boule de feu (plus grosse) · chargée 1 s : grosse boule de feu, 15 dégâts | Foudre : 0,5 s de visée (trait affiché, rotation ralentie), puis rayon sans limite de distance (jusqu'au premier mur ou arbre) qui étourdit 3 s |
| Assassin (capuche, dague) | Coup bas (poussée, recharge 3 s ; dans le dos : étourdit 1 s) | Contre 0,3 s (annule une attaque, coup suivant x2, ralentit) | Dague 7 dégâts / 0,3 s, -20 % portée, +50 % dans le dos, rotation de la bougie +10 % · chargée 1,5 s : bond en avant (distance moyenne), 10 dégâts à l'ennemi touché | Marque 5 s : +50 % de dégâts reçus, vol de vie 50 % |

## Cartes

- **Labyrinthe** (12 × 7 cellules, miroir gauche/droite, aucune impasse) : ambiance tamisée éclairée par des torches
  murales, place centrale de la zone accessible par au moins deux entrées par camp, murs fissurés destructibles,
  portails posés sur des murs générés (chacun relié à son symétrique), scies qui font l'aller-retour
  d'un mur à l'autre (-12 PV).
- **Forêt** : arène avec des arbres. Boule de feu ou foudre = l'arbre prend feu. Averses en courbes de
  Bézier qui traversent la carte ; dessous, la fonte est ×6 et passe sous le minimum de PV.

**Habillage (textures V2)** : les deux cartes utilisent les textures pixel art V2 placées dans
`Assets/Resources/MapTextures/Labyrinthe` et `Assets/Resources/MapTextures/Foret`, à leur résolution d'origine
(16 px d'art = 1 tuile). `MapArt.cs` les charge et en fait des sprites ; `Assets/Editor/MapTextureImporter.cs`
règle leur import (filtre Point, sans compression ni mipmaps).
- Sols : blocs de 4 tuiles, avec un liseré d'or sur l'axe central.
- Murs du labyrinthe : un module par tuile, choisi selon les murs voisins ; murs de cire en 3 états d'usure.
- Décor : torches, bougies, végétation.
- Zone : autel éteint, puis cercle neutre ou à la couleur de l'équipe, avec la grande bougie.
- Portails et scies.
- Arbres : vivant, en feu, puis souche calcinée.

**Éclairage** : le jeu reproduit le modèle de rendu des scripts qui ont produit les concepts V2 (`maps_V2/scripts/render-*-V2.js`), sur les deux cartes.
- Normal maps : chaque texture a sa normal map dans `Resources/MapTextures/{Labyrinthe,Foret}/Normals/`.
  - Elles sont générées par `node maps_V2/scripts/generate-normal-maps.js <textures> <sortie>`, avec les mêmes règles de relief que le concept : murs biseautés et joints creusés, cire fissurée, sol aux joints creux, objets bombés.
  - `MapArt` les attache aux sprites (texture secondaire `_NormalMap`). Les copies retournées en X/Y ont leur normal map corrigée.
- Shader `Resources/ConceptLit.shader` : une copie du Sprite-Lit d'URP qui applique la formule du concept.
  - Occlusion ambiante près des murs.
  - Plafond doux de la lumière.
  - Lumière en 9 paliers avec tramage de Bayer, calé sur le pixel d'art. Le sol et les murs utilisent `MapArt.Banded`.
  - Exposition ×1,45, puis courbe de tons.
- `ConceptLighting.cs` règle chaque lumière sur les valeurs du concept, converties en unités du jeu (1 pixel d'art = 0,075 u) : couleur en espace linéaire, puissance, rayon, hauteur de la source pour le relief, atténuation (1 − d/r)^1,7.
  - Torches : #ff8a3a, puissance 1,45, rayon 78 px.
  - Bougies des joueurs : bleu #62bcff ou orange #ffb060.
  - Zone : #ff9a3a, puissance 2,9, rayon 160 px, plus une lueur rouge.
  - Portails, arbres en feu, bougies de la forêt, champignons et braises.
- Émission : les pixels vifs des textures (flammes, braises, runes rouges, fissures de cire) brillent par une couche additive (`MapArt.AddGlow`). C'est le `glow()` du concept.
- Murs du labyrinthe : une couche de lierre (côté bleu) et de taches (côté rouge) est posée au pixel d'art avec la règle de bruit du concept. De la végétation pousse au pied des murs.
- Halos additifs (`GlowAdditive.shader`), vacillement (`LightFlicker.cs`), particules (`AmbientMotes.cs`) et vignette au profil du concept.

- Lumière et murs (labyrinthe) : la lumière éclaire la moitié du mur tournée vers elle et s'arrête à son axe.
  - Lumières fixes (torches, bougies, portails, zone) : `BakedWalls.cs` calcule une seule fois, dans un masque, ce que les murs cachent. Le masque est refait quand un mur proche est détruit. Aucune ombre 2D à calculer en continu.
  - Lumières mobiles (joueurs, boules de feu, éclairs) : ombres 2D d'URP, portées par l'axe des murs (`Maze.BuildWallCores`).
  - Halos : `WallGlow.cs` les découpe pour qu'ils ne débordent pas dans le couloir voisin.
- Torches : elles sont réparties le long des murs, le plus loin possible les unes des autres (`mazeTorchesPerSide`, `mazeCandlesPerSide`).
- Sol des murs destructibles : cire coulée et gravats (`sol_cire_gravats_1..3`), générés par `maps_V2/scripts/generate-breakable-floor.js` (dossier de travail, hors dépôt).

**Effets d'action** (`Fx.cs`, réserve fixe de particules) :
- boule de feu : départ de flamme, sillage de braises et de fumée, explosion ;
- attaque chargée : étincelles aspirées pendant la charge, éclat quand elle est prête, puis clignotement du personnage ;
- coups reçus, blocage, contre, tourbillon, bourrasque, dash et bond ; éclats et poussière des murs détruits ;
- portails : poussière aspirée en spirale, gerbe et anneau au passage d'une bougie ;
- fumée légère derrière une bougie qui avance (`moveSmoke`).

**Son** (`GameAudio.cs`) : une musique pour le menu et une par carte, une ambiance par carte, des percussions en plus quand la zone est ouverte, et un
effet par action. Les fichiers sont dans `Assets/Resources/Audio/{Music,Sfx}` et sont générés par `node Tools/generate-audio.js`
(synthèse, aucun échantillon externe, donc aucun droit à demander). Pour mettre un vrai son, remplacer le fichier en gardant son nom ;
pour une musique, garder 40 s de boucle + 4 s de résonance. Volumes dans `CombatSettings` : `musicVolume`, `ambienceVolume`, `sfxVolume`.
Firefox peut bloquer le son tant que la page n'a reçu ni clic ni touche de clavier : à vérifier sur la borne
(préférence `media.autoplay.default` = 0 si besoin).

Réglages dans `CombatSettings`, section « Ambiance lumineuse » : `conceptAmbient` (0,4), `conceptExposure` (1,45), `lightPower` (1,25 : puissance des lumières), `lightSpread` (2 : portée de toutes les lumières du décor, des bougies et de la zone ; 1 = rayons du concept), `glowStrength`, `vignetteStrength` et `ambientMotes`.

La forêt n'a plus de couleurs d'équipe. Si une texture manque, le jeu
revient aux formes procédurales.

**But** : la première équipe à **3 manches** gagne (5 manches au plus). Une manche se gagne en
**éteignant la bougie ennemie** (élimination, manche gagnée aussitôt) ou à **30 points** : après 1 minute, une zone
s'ouvre au centre de la carte ; y rester seul la passe à sa couleur, puis elle rapporte 1 point par seconde. Chaque manche repart de zéro sur une nouvelle carte (même type).
Égalité au vote de la carte : une roulette départage.

## Lancer / tester

- **Éditeur** : ouvrir `Assets/Scenes/SampleScene.unity` → Play. Clavier de secours (éditeur et builds WebGL) :

  | Place | Équipe / rôle | Touches |
  |---|---|---|
  | J1 bas (B0-B2) | Rouge · Déplacement | A Z E (AZERTY) |
  | J2 haut (B6-B8) | Rouge · Attaque | U I O |
  | J3 gauche (B3-B5) | Bleu · Déplacement | Q S D (AZERTY) |
  | J4 droite (B9-B11) | Bleu · Attaque | J K L |

  Debug : `F1` = tout le monde valide (explications / classes / carte), `F2` = bougie bleue éteinte,
  `F3` = 30 points de zone au rouge, `F5` = nouvelle carte, `F6` = ombres 2D on/off, `Échap` maintenu 1 s = bouton Home.
- **Build** : menu `Anatidae > Build WebGL`, ou
  `Unity -batchmode -quit -projectPath . -executeMethod WebGLBuilder.Build`.
  Sortie dans `../anatidae/public/meltout/` (sinon `Builds/meltout/`), avec `Deploy/info.json`
  et `Deploy/thumbnail.png` (régénérable : `python3 Tools/make_thumbnail.py`).

## Réglages

Toutes les valeurs sont dans `CombatSettings` (champ `settings` du `GameManager`). Pour les modifier de façon
persistante : poser un GameObject avec le composant `GameManager` dans la scène et régler l'inspecteur
(sinon un GameManager par défaut est créé au lancement).

## Contraintes borne respectées

- Manette lue via le Gamepad API (`Assets/Plugins/AnatidaeGamepad.jslib`, DragonRise/0079 prioritaire, relue à chaque frame).
- Retour au menu Anatidae par `BackToMenu.jslib` (http://localhost:3000) : après 60 s sans appui, ou bouton blanc Home
  (axe 0 à -1, lu par `AnatidaeHome` dans `AnatidaeGamepad.jslib`) maintenu 1 s, coupures de l'axe jusqu'à 0,5 s tolérées
  (`ArcadeMenu`). Le script injecté par Anatidae (3 s, coupures de 0,3 s max) ne suffit pas sous Firefox. Éditeur : Échap = Home.
- Template `Assets/WebGLTemplates/Anatidae` : canvas plein écran, pas de scrollbar, `cursor: none`, chemins relatifs.
- Compression WebGL désactivée (le serveur Anatidae n'envoie pas de `Content-Encoding`).
- iGPU : pas de MSAA/HDR/post-process, ombres 2D seulement pour les 2 bougies + les grandes bougies (désactivables), bougies de décor sans ombre.
