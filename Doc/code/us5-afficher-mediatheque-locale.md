# US 5 — Afficher ma médiathèque locale

Fichiers concernés : `src/321-MediaPlayer/MediaMetadata.cs`,
`src/321-MediaPlayer/MainPage.cs`,
`src/321-MediaPlayer/MainPage.Designer.cs`

---

## Ce que demande l'US 5

L'issue #5 dit : « En tant qu'utilisateur, je veux voir la liste des médias de
mon dossier afin de choisir ce que je veux écouter. »

Quatre critères d'acceptation :

1. à l'ouverture, la grille liste tous les fichiers audio/vidéo du dossier
   média ;
2. les colonnes TITRE, ARTISTE, ANNÉE, DURÉE et TAILLE sont remplies à partir
   des métadonnées quand elles existent, sinon à partir du nom de fichier ;
3. la durée est affichée en `m:ss` et la taille dans une unité lisible
   (Ko/Mo/Go) ;
4. un dossier vide affiche un message « Aucun média dans ce dossier » plutôt
   qu'une grille vide.

---

## Le point de départ

Les US 1 à 3 ont réglé le dossier média : il existe dans `settings.json` et
l'application sait le relire à chaud. Il restait à en montrer le contenu. Rien
n'est stocké en base : la médiathèque est une lecture du disque au démarrage,
puis une relecture à la demande. Le dossier de l'utilisateur n'est jamais
modifié (lecture seule, cf. `AGENTS.md` §5).

---

## 1. Remplir la grille à l'ouverture — critère 1

Le constructeur de `MainPage` enchaîne trois appels dans cet ordre :

```csharp
LoadLibrary();   // lecture du dossier et remplissage de _library
ShowLibrary();   // affichage de la page « Ma musique »
```

`LoadLibrary` vide d'abord la liste, puis énumère le dossier enregistré :

```csharp
foreach (string file in Directory.EnumerateFiles(
             AppSettings.MediaFolder!,
             "*",
             SearchOption.AllDirectories))
{
    if (MediaMetadata.IsSupported(file))
    {
        _library.Add(MediaMetadata.Read(file));
    }
}
```

Trois choix méritent d'être explicités.

- **`AllDirectories`** : l'import range les fichiers dans
  `<dossier>/<artiste>/<album>/`. Une énumération non récursive n'aurait montré
  que les dossiers d'artistes, c'est-à-dire presque rien. La médiathèque de
  l'utilisateur est donc l'arborescence entière sous le dossier choisi.
- **`IsSupported`** filtre sur une liste fermée d'extensions (`.mp3`, `.wav`,
  `.flac`, `.m4a`, `.mp4`, `.mkv`…). Sans ce filtre, le premier `desktop.ini`,
  une pochette `.jpg` ou un fichier de sous-titres apparaîtraient comme des
  pistes. Seuls les formats que l'application prétend lire entrent dans la
  grille.
- **`EnumerateFiles` plutôt que `GetFiles`** : l'énumération est paresseuse, un
  fichier est traité quand il arrive. Sur un dossier de plusieurs milliers de
  médias, cela évite d'allouer d'un coup le tableau complet des chemins.

Les erreurs de lecture du dossier (`IOException`, `UnauthorizedAccessException`)
sont attrapées et transformées en message dans la barre d'état
(`SetStatus("Lecture du dossier impossible : …")`) : l'application démarre
quand même, avec une bibliothèque vide, au lieu de planter sur un dossier
devenu inaccessible entre deux lancements.

La liste est ensuite triée par titre, insensible à la casse et aux accents :

```csharp
_library.Sort((left, right) => string.Compare(
    left.Title,
    right.Title,
    StringComparison.CurrentCultureIgnoreCase));
```

Le tri est fait une fois sur la bibliothèque complète, pas à chaque frappe dans
la recherche : `ApplyFilter` se contente de parcourir une liste déjà ordonnée,
ce qui garde le filtrage instantané même sur un gros dossier.

Enfin, `LoadLibrary` vérifie que le morceau en cours de lecture existe toujours
dans la liste relue ; sinon il ferme la piste et remet `_currentPath` à `null`.
Un fichier supprimé hors de l'application ne laisse donc pas une piste
« fantôme » sélectionnée.

---

## 2. Une ligne de grille par fichier — `ApplyFilter`

`ApplyFilter` est le seul endroit qui écrit dans `dgvTracks` :

```csharp
foreach (MediaInfo info in _library)
{
    if (query.Length > 0 && !info.SearchText.Contains(query, StringComparison.Ordinal))
    {
        continue;
    }

    _visible.Add(info);
    dgvTracks.Rows.Add(info.Title, info.Artist, info.Year, info.DurationText, info.SizeText);
}
```

Les cinq colonnes de la grille (`TITRE`, `ARTISTE`, `ANNÉE`, `DURÉE`, `TAILLE`)
sont déclarées dans `MainPage.Designer.cs` pour rester éditables dans Visual
Studio ; leur contenu vient exclusivement de `MediaInfo`. La grille n'est qu'un
reflet de `_library` (tout) et `_visible` (ce qui passe le filtre) : c'est ce qui
permet à la lecture, à la sélection courante et à la recherche de travailler sur
des indices cohérents.

`dgvTracks.SuspendLayout()` / `ResumeLayout()` encadrent le remplissage. Sans
eux, chaque `Rows.Add` déclenche un recalcul de mise en page du contrôle et la
grille clignote pendant la construction d'une longue liste.

La recherche (`SearchText`) compare des chaînes normalisées : minuscules et sans
accents. Taper « edith » trouve « Édith Piaf ». Une recherche vide laisse tout
passer, d'où le test `query.Length > 0` avant le `Contains`.

---

## 3. D'où viennent les valeurs — critère 2

### Le repli par défaut

`MediaMetadata.Read` part systématiquement des valeurs tirées du chemin :

```csharp
string fileName = Path.GetFileNameWithoutExtension(path);
string title = fileName;
string artist = string.Empty;
string album = string.Empty;
string year = string.Empty;
long duration = 0;

SplitFileName(fileName, ref title, ref artist, ref year);

if (artist.Length == 0)
{
    artist = Directory.GetParent(path)?.Name ?? string.Empty;
}
```

L'ordre est important : ces valeurs servent de repli, puis la lecture des
métadonnées les écrase si elle trouve mieux. Un fichier sans tag reste donc
lisible et identifiable, ce qui est le cas de beaucoup de fichiers téléchargés
ou personnels.

### Le nom de fichier comme source — `SplitFileName`

```csharp
private static void SplitFileName(string fileName, ref string title, ref string artist, ref string year)
```

Le repli ne se contente pas de reprendre le nom brut. Il applique deux
conventions très répandues :

- le numéro de piste en tête (`07 - `, `07. `, `07_`) est retiré avant tout le
  reste, sans quoi il deviendrait le début du titre ;
- le premier ` - ` sépare l'artiste du titre, ce qui couvre les noms du type
  `Artiste - Titre.mp3`.

Une année à quatre chiffres entre 1900 et 2099 est ensuite cherchée dans ce qui
reste (`FindYear`), avec la contrainte d'être un nombre isolé : « 2001 : l'odyssée »
donnera bien 2001, mais un numéro de catalogue comme « 12345 » ne sera pas
découpé en « 2345 ». Quand elle est trouvée encadrée de parenthèses ou de
crochets, elle est retirée du titre pour ne pas l'afficher deux fois
(« Titre (1998) » → titre « Titre », année « 1998 »).

Si aucun ` - ` n'est présent, le titre reste le nom de fichier nettoyé du
numéro de piste et l'artiste retombe sur le dossier parent : avec
l'arborescence produite par l'import (`<artiste>/<album>/fichier.mp3`), ce
dossier porte alors une information plus utile que rien du tout.

Ce repli est calculé **avant** l'ouverture du fichier. Les tags ne remplacent
que les champs qu'ils renseignent réellement : un MP3 dont seul le titre est
tagué conserve l'artiste et l'année déduits du nom.

### Les tags MP3

Pour un `.mp3`, `ReadMp3` saute l'en-tête ID3v2 s'il existe, puis lit les
images texte qui l'intéressent :

```csharp
if (id is "TIT2" or "TPE1" or "TALB" or "TYER" or "TDRC")
```

`TIT2` = titre, `TPE1` = artiste, `TALB` = album, `TYER`/`TDRC` = année.
`DecodeId3Text` gère les quatre encodages prévus par ID3 (Latin-1, UTF-16 avec
BOM, UTF-16 big-endian, UTF-8) et coupe la valeur au premier caractère nul, car
certains encodeurs laissent le terminateur dans le champ. Les cas illisibles
sont absorbés par le `try/catch` de `Read` : on garde alors le nom de fichier.

Le flag `Tagged` retient si au moins une valeur ne vient pas du chemin :

```csharp
bool tagged = !string.Equals(title, fallbackTitle, StringComparison.Ordinal) ||
              !string.Equals(artist, fallbackArtist, StringComparison.Ordinal) ||
              album.Length > 0 ||
              year.Length > 0;
```

Il n'est pas affiché dans la grille, mais il permet à l'import de décider où
ranger le fichier (dossier d'artiste ou « Divers ») sans relire les tags.

### Une lecture volontairement partielle

Seuls les MP3 (tags + durée) et les WAV (durée, via l'en-tête RIFF) sont
analysés en profondeur. `ReadWaveDuration` parcourt les blocs RIFF jusqu'à
`fmt ` (pour le `byteRate`) et `data` (pour la taille des échantillons), puis
calcule `dataSize * 1000 / byteRate`. Le reste des formats pris en charge
(`.flac`, `.m4a`, `.mp4`…), faute d'analyseur maison, affichent le titre et le
dossier parent, une année vide et une durée « — ». C'est le compromis retenu par
`AGENTS.md` §5 : pas de bibliothèque externe pour les métadonnées, donc pas de
lecture complète de tous les conteneurs.

Aucun accès disque n'est protégé par un `try` unique : les tags d'un côté, la
taille de l'autre. Un fichier dont le tag est corrompu peut encore afficher sa
taille, et inversement.

### Ce que le repli ne peut pas deviner

Le nom de fichier ne dit rien de la durée ni de la taille : ces deux colonnes
viennent toujours du fichier lui-même (en-tête audio, taille sur disque). Un
nom sans séparateur ni année ne produit ni artiste ni année, et l'artiste
retombe alors sur le dossier parent. Rien n'est inventé : une colonne sans
information reste vide plutôt que remplie d'une valeur fausse.

---

## 4. Durée et taille lisibles — critère 3

### Durée — `FormatDuration`

```csharp
TimeSpan time = TimeSpan.FromMilliseconds(milliseconds);
return $"{(int)time.TotalMinutes}:{time.Seconds:00}";
```

Le format est `m:ss` : minutes entières sans zéro initial, secondes toujours sur
deux chiffres. Une piste de 3 min 7 s s'affiche « 3:07 », une piste de 42 s
« 0:42 ». Les secondes sont formatées avec `:00` pour que la colonne reste
alignable et lisible en colonne ; les minutes ne le sont pas pour éviter
« 03:07 » sur des durées courtes. `TotalMinutes` (et non `Minutes`) est utilisé
pour que 75 minutes donnent « 75:00 » et non « 15:00 » — un fichier de plus
d'une heure ne doit pas mentir sur sa longueur.

Une durée inconnue (0 ms, cas des formats non analysés ou d'un en-tête
illisible) n'affiche pas « 0:00 », qui se confondrait avec un vrai fichier vide,
mais « — » :

```csharp
public string DurationText =>
    DurationMilliseconds > 0 ? MediaMetadata.FormatDuration(DurationMilliseconds) : "—";
```

La même fonction sert au compteur de lecture (`labelTimeCurrent`) et à la durée
totale (`labelTimeTotal`), avec « --:-- » tant qu'aucune piste n'est ouverte.
Une seule fonction de formatage garantit que la grille et le lecteur parlent le
même langage.

### Taille — `FormatSize`

```csharp
string[] units = { "o", "Ko", "Mo", "Go" };
double value = bytes;
int unit = 0;

while (value >= 1024 && unit < units.Length - 1)
{
    value /= 1024;
    unit++;
}

return unit == 0
    ? $"{value:0} {units[unit]}"
    : $"{value:0.#} {units[unit]}";
```

Les unités sont celles du système d'exploitation francophone (« o », « Ko »,
« Mo », « Go ») et les divisions se font par 1024, comme l'explorateur Windows.
L'octet est affiché sans décimale (un fichier de 900 o ne doit pas devenir
« 0,9 Ko ») ; les autres unités gardent au maximum une décimale (`0.#`), assez
précis pour comparer deux fichiers sans saturer la colonne. Au-delà du Go,
l'unité plafonne volontairement : « 1500 Go » reste plus parlant qu'un « To »
que l'application n'utilise nulle part ailleurs.

---

## 5. Le dossier vide — critère 4

Un `Panel` superposé à la grille (`_panelEmpty`, construit dans
`BuildLibraryEmptyState`) porte le message. `UpdateEmptyState` choisit le texte
et bascule la visibilité :

```csharp
if (!AppSettings.HasLibrary)
{
    message = "Aucun dossier média — choisis-le dans les Paramètres";
}
else if (_library.Count == 0)
{
    message = "Aucun média dans ce dossier";
}
else if (_visible.Count == 0)
{
    message = "Aucun résultat";
}
else
{
    message = string.Empty;
}

_labelEmpty.Text = message;
_panelEmpty.Visible = empty;
dgvTracks.Visible = !empty;
```

Trois situations distinctes, trois messages, parce que l'action attendue de
l'utilisateur n'est pas la même : choisir un dossier, ajouter des fichiers, ou
effacer la recherche. Afficher « Aucun média dans ce dossier » alors que la
recherche ne rend rien enverrait l'utilisateur chercher un problème de dossier
qui n'existe pas. Le critère 4 correspond au deuxième cas exactement.

`dgvTracks.Visible = false` en plus du panneau : une grille vide garderait son
en-tête et ses lignes de séparation, ce qui ressemble à un chargement en cours.
Le panneau, lui, est ancré en `DockStyle.Fill` et repeint avec la couleur de
page, donc il couvre aussi la zone des colonnes.

Le même état est répercuté dans la barre d'état par `UpdateLibraryStatus`, qui
affiche le chemin et le nombre de médias :

```csharp
SetStatus(_library.Count == 0
    ? $"Dossier média : {AppSettings.MediaFolder} — aucun média trouvé."
    : $"Dossier média : {AppSettings.MediaFolder} — {_library.Count} média(s).");
```

Le compteur porte sur `_library` (le dossier) et non sur `_visible` (le filtre) :
il décrit le contenu de la médiathèque, pas le résultat d'une recherche. Quand
une recherche est active, un message dédié prend la place et donne le nombre de
résultats.

---

## 6. Après l'ouverture

Deux compléments vivent dans le même fichier et s'appuient sur cette base :

- le bouton « Rafraîchir » (`RefreshLibrary`) relit le dossier sans redémarrer,
  pour les fichiers ajoutés hors de l'application ;
- le double-clic sur une ligne (`OnTrackDoubleClicked`) lit la piste
  correspondante dans `_visible`, donc dans l'ordre affiché après filtrage.

Rien de tout cela n'écrit sur le disque : la médiathèque est reconstruite à
chaque lecture, sans cache persistant. C'est plus coûteux qu'un index, mais cela
supprime toute désynchronisation entre `settings.json`, le disque et
l'affichage — trois sources qui peuvent changer indépendamment.

---

## Ce que ce code ne fait pas

Aucun index ni cache : chaque `LoadLibrary` relit tous les fichiers. Sur un gros
dossier, l'ouverture est donc proportionnelle au nombre de médias, pas à un
temps constant.

Aucun affichage de pochette, aucun regroupement par album, aucune colonne
supplémentaire (genre, piste) : la grille s'en tient aux cinq colonnes du
critère 2.

Aucune surveillance du dossier (FileSystemWatcher) : un fichier déposé pendant
que l'application tourne n'apparaît qu'après « Rafraîchir » ou un redémarrage.

Aucun tri par clic sur un en-tête : les colonnes sont déclarées
`NotSortable`, l'ordre est celui du titre, décidé par le code.

---

## Recette manuelle

1. Configurer un dossier contenant au moins un MP3 tagué et un fichier d'un
   autre format, puis lancer l'application : les deux apparaissent
   immédiatement dans la grille, sans action.
2. Vérifier le MP3 : TITRE, ARTISTE et ANNÉE viennent des tags ; DURÉE et
   TAILLE sont remplies.
3. Vérifier un fichier non tagué nommé `07 - Artiste - Titre (1998).mp3` : le
   titre affiché est « Titre », l'artiste « Artiste », l'année « 1998 », sans
   le numéro de piste ni l'année entre parenthèses dans le titre.
4. Vérifier un fichier non tagué au nom quelconque : titre = nom de fichier,
   artiste = dossier parent, année vide, durée « — » si le format n'est pas
   analysé.
5. Comparer la durée affichée au temps réel du lecteur : même valeur en `m:ss`.
6. Vérifier la taille d'un fichier dans l'explorateur Windows : même valeur,
   même unité (Ko/Mo).
7. Configurer un dossier vide : la grille disparaît et « Aucun média dans ce
   dossier » s'affiche au centre ; la barre d'état indique « aucun média
   trouvé ».
8. Taper une recherche sans résultat : le message devient « Aucun résultat ».
9. Supprimer un fichier pendant que l'application tourne, cliquer sur
   « Rafraîchir » : la ligne disparaît.
