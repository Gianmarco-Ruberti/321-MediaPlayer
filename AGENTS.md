# AGENTS.md — Instructions pour les agents IA

Ce fichier fixe les conventions de ce dépôt (321-MediaPlayer) et la façon de
travailler attendue.

---

## 1. Périmètre du travail

- Faire **uniquement** ce qui est demandé, **pas plus, pas moins**.
- Une demande concerne **une issue / une user story** à la fois : lire l'issue, ses
  critères d'acceptation et ses commentaires, puis s'y tenir.
- Ne pas ajouter de fonctionnalité, de refactor, de fichier ou de dépendance qui
  n'est pas demandé, même « pour bien faire ».
- **Avant de supprimer des lignes** (code, documentation, corps d'issue, README),
  **demander l'accord de l'utilisateur**. Ajouter ou modifier est permis ;
  supprimer ne l'est pas sans validation.
- En cas de doute sur le périmètre, demander plutôt que deviner.

## 2. Git et branches

- **Ne jamais travailler sur `main`.**
- Toujours partir de **`develop`** (ou d'une branche dédiée créée depuis `develop`).
- Branches existantes du dépôt : `main` (stable), `develop` (intégration),
  `code-pas-compris`, `feat/UI`.
- Nommage des branches : `type/description` (ex. `feat/reseau`, `fix/lecture`,
  `docs/rapport`).
- Ne **pas pousser**, fusionner ni publier.
- **Après chaque fusion** d'une branche (PR mergée), la supprimer **en local et sur
  le distant** :

  ```bash
  git branch -d <branche>          # suppression sûre : refusée si non fusionnée
  git push origin --delete <branche>
  ```

  Ne jamais supprimer une branche qui n'est pas fusionnée; `main`
  n'est jamais supprimée.
- Ne pas laisser de travail non validé par terre : si des modifications doivent être
  mises de côté, les **stasher séparément, une stash par issue/US**
  (`git stash push -u -m "US3 lecteur local …" -- <chemins>`), pour pouvoir les
  reprendre sans refaire le travail.
- Ne pas commit sur `main` pour « ranger » : `main` reste stable.

### Commits

- Messages en **français**, format **Conventional Commits** : `<type>(<portée>): <description>`.
- Types autorisés : `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`,
  `build`, `ci`, `chore`, `revert`.
- Portées du projet : `src`, `ui`, `designer`, `doc`, `lecteur`, `reseau`,
  `gitignore`… (minuscules).
- Titre court et impératif ; corps uniquement pour expliquer le **pourquoi**.
- Suivre le style du dépôt : suffixe de temps et d'état quand il est utilisé
  (ex. `feat(designer): création des maquettes des US1 à US13 [30min] [DONE]`).
- **Jamais** de mention de l'IA, de l'assistant, de Codebuff ou de l'outil utilisé.
  Pas de co-auteur IA, pas de trailer « Generated with ».

## 3. Issues et user stories

- Les US **1 à 13** (MediaPlayer standalone) sont les issues GitHub
  [#1 à #13](https://github.com/Gianmarco-Ruberti/321-MediaPlayer/issues) ; leur
  état est suivi dans `Doc/US-restantes.md`.
- Les US **14 à 17** (MediaPlayer connecté : découverte des pairs, service du
  catalogue, consultation distante, import distant) sont décrites dans
  `Doc/US-restantes.md` et **ne sont pas encore des issues** : les ouvrir sur le
  dépôt avant de les implémenter.
- Une user story = une **issue GitHub**, avec :
  - le format « En tant qu'… je veux… afin de… » ;
  - une référence au CdC quand elle existe ;
  - des **critères d'acceptation vérifiables** (une preuve par critère) ;
  - des **scénarios de recette Gherkin** (Étant donné / Quand / Alors).
- Chaque US cite **ses maquettes** (il peut y en avoir plusieurs par US) et les
  critères décrivent ce que l'on voit sur ces maquettes, pas une intention.
- On **ajoute ou modifie** une issue uniquement pour répondre à ce que demandent
  ses commentaires, **sans plus** ; on **demande avant d'enlever** du contenu.
- Ne pas fermer ni réaffecter une issue sans demande explicite.
- Une PR qui corrige un bug référence l'issue (`Fixes #123`).


## 4. Code

- Stack : **.NET 8**, **WinForms**, **C#** (`net8.0-windows`,
  `<UseWindowsForms>true</UseWindowsForms>`, `Nullable` activé).
- Pas de bibliothèque externe pour les métadonnées : la lecture (ID3v2 pour les MP3,
  en-tête RIFF pour les WAV) est faite maison dans `MediaMetadata.cs`. Respecter
  l'existant **avant** d'ajouter une dépendance.
- **Interface, textes visibles et commentaires en français**, comme le reste du
  code existant ; **identifiants et noms de fichiers en anglais**.
- Fichiers C# en **PascalCase** (`MainPage.cs`, `FirstRunPage.cs`,
  `AppSettings.cs`, `MediaMetadata.cs`) ; identifiants (variables, fonctions,
  classes) en anglais.
- Pages WinForms : le visuel est déclaré dans le fichier designer
  (`*.Designer.cs` + `*.resx`) pour rester éditable dans Visual Studio ; la
  logique va dans `*.cs`, `*.Views.cs` et `*.Remote.cs`.
- Commentaires style « pourquoi » : pas de commentaire si le code est explicite ;
  documenter les choix, compromis et cas limites.
- Ne pas modifier ni écrire dans les données de l'utilisateur (dossier média,
  fichiers, réglages) : lecture seule.
- Configuration locale dans `%APPDATA%\321-MediaPlayer\settings.json`
  (`AppSettings.cs`) ; ne jamais versionner ce fichier.
- a chaque issue faite créé un fichier .md dans doc/code/ qui explique tout le code ajouté/changer de manière convaincante
Qu'est-ce que ça veut dire 'convaincant' ?
Exemple avec le code suivant:
pos = Math.Clamp(pos, 0, Screen.Width - ship.Width);

Une explication convaincante serait:

    On assure que le vaisseau ne sort pas de l'écran ni à gauche ni à droite. Clamp ça retourne une valeur qui est entre les deux bornes. Ici c'est entre zéro pour le bord gauche et la largeur de l'écran pour le bord droite. On enlève encore la largeur du vaisseau à droite, parce que si la coordonnée du vaisseau est tout à droite, il va être dessiné en dehors de l'écran.

Tandis qu'une explication non convaincante serait:

    On envoie les valeurs positions, largeur d'écran et largeur du vaisseau à la méthode Clamp et on stocke le résultat dans la variable pos


## 5. Tests et vérification

- Il n'y a pas encore de projet de test : la vérification minimale est la
  compilation et un lancement manuel de l'application.
- Compilation (obligatoire avant de considérer une tâche terminée) :

  ```bash
  dotnet build src/321-MediaPlayer.sln -v q --nologo
  ```

- Lancement : `dotnet run --project src/321-MediaPlayer` ou l'exécutable
  `src/321-MediaPlayer/bin/Debug/net8.0-windows/321-MediaPlayer.exe`.
- Si l'exécutable est verrouillé par une instance ouverte (`MSB3021`, `MSB3027`),
  fermer l'application avant de recompiler.
- Si des tests sont ajoutés plus tard : projet `*.Tests` avec `*.test.*`,
  `describe` / `it` en anglais, et ils doivent passer.
- Rapporter honnêtement ce qui a été vérifié et ce qui n'a pas pu l'être.

## 6. Documentation

- Cahier des charges : `Doc/cdc-bitruisseau.docx`.
- Rapport : `Doc/README.md` (présentation, objectifs produit et pédagogiques,
  analyse fonctionnelle, architecture, bilan des US, utilisation de l'IA).
- Le `Doc/README.md` reste à jour au fil du travail
  (structure, lancement, objectifs produit, état des US).
- Les documents restent dans `Doc/` ; ne pas les déplacer sans demande.

## 7. Fichiers sensibles

- Ne **jamais** versionner : `.env*`, données d'assistants (`.freebuff/`), fichiers
  locaux de Visual Studio (`.vs/`, `*.csproj.user`), artefacts compilés (`bin/`,
  `obj/`), secrets, jetons et identifiants.
- `.gitignore` existe à la racine du dépôt et doit rester à jour.
- `AGENTS.md` est **versionné** : il reste suivi par Git et ne doit pas figurer
  dans `.gitignore`, pour que ces conventions s'appliquent à tous les agents.

## 8. Résumé express

1. Je ne touche pas à `main` ; je pars de `develop` ou d'une branche `type/…`.
2. Je ne fais que ce qui est demandé, pour l'issue concernée.
3. Je demande avant de supprimer des lignes.
4. Je fournis les maquettes de chaque écran cité par une US.
5. Je mets de côté le travail non validé en stashes séparées par issue.
6. Je ne pousse rien sans demande.
7. Je vérifie avec `dotnet build src/321-MediaPlayer.sln -v q --nologo`.
8. Après une fusion, je supprime la branche en local **et** sur le distant (§2).
