# MeltOut (refonte de ProtoSae)

Combat 2 contre 2 en manches (kills + zone à capturer) pour la table cocktail Anatidae (Unity 6000.7 LTS, URP 2D, WebGL).
Tout le monde est construit par code au lancement (`GameManager`), aucune scène à éditer.

## Déroulé

Titre → **choix des classes** (chaque joueur : Gauche/Droite = choisir, Milieu = valider) →
**vote de la carte** (même commandes ; majorité, égalité = tirage au sort) → décompte → partie.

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
| Guerrier (cornes, hache) | Coup de pied (poussée) | Bouclier avant (ralentit) | Hache 13 dégâts / 1,3 s · chargée 1 s : tourbillon autour de soi, 15 dégâts | Rage 5 s : vitesse +25 %, 18 dégâts, 1 coup/s |
| Mage (chapeau pointu) | Rafale de vent (poussée longue) | Bourrasque (bond arrière) | Boule de feu (plus grosse) · chargée 1 s : grosse boule de feu, 15 dégâts | Foudre : 0,5 s de visée (trait affiché, rotation ralentie), puis rayon qui étourdit 3 s |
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

Réglages dans `CombatSettings`, section « Ambiance lumineuse » : `conceptAmbient` (0,4), `conceptExposure` (1,45), `glowStrength`, `vignetteStrength` et `ambientMotes`.

La forêt n'a plus de couleurs d'équipe. Si une texture manque, le jeu
revient aux formes procédurales.

**But** : partie en 3 manches, la première équipe à 2 manches gagne. Une manche se gagne à **30 points** :
**éteindre la bougie ennemie** rapporte 1 point (elle se rallume au fond de son camp, loin de l'adversaire, après
4 s) ; après 1 minute, une zone s'ouvre au centre de la carte ; y rester seul la passe à sa couleur, puis elle
rapporte 1 point par seconde. Chaque manche repart de zéro sur une nouvelle carte (même type).
Égalité au vote de la carte : une roulette départage.

## Lancer / tester

- **Éditeur** : ouvrir `Assets/Scenes/SampleScene.unity` → Play. Clavier de secours (éditeur uniquement) :

  | Place | Équipe / rôle | Touches |
  |---|---|---|
  | J1 bas (B0-B2) | Rouge · Déplacement | A Z E (AZERTY) |
  | J2 haut (B6-B8) | Rouge · Attaque | U I O |
  | J3 gauche (B3-B5) | Bleu · Déplacement | Q S D (AZERTY) |
  | J4 droite (B9-B11) | Bleu · Attaque | J K L |

  Debug : `F1` = tout le monde valide (classes / carte), `F5` = nouvelle carte, `F6` = ombres 2D on/off.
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
- 60 s sans appui → `BackToMenu.jslib` (http://localhost:3000). Bouton Home non utilisé.
- Template `Assets/WebGLTemplates/Anatidae` : canvas plein écran, pas de scrollbar, `cursor: none`, chemins relatifs.
- Compression WebGL désactivée (le serveur Anatidae n'envoie pas de `Content-Encoding`).
- iGPU : pas de MSAA/HDR/post-process, ombres 2D seulement pour les 2 bougies + les grandes bougies (désactivables), bougies de décor sans ombre.
