# US 6 — Rechercher dans ma médiathèque

Fichiers concernés : `src/321-MediaPlayer/MainPage.cs`,
`src/321-MediaPlayer/MediaMetadata.cs`,
`src/321-MediaPlayer/MainPage.Designer.cs`

---

## Ce que demande l'US 6

L'issue #6 dit : « En tant qu'utilisateur, je veux filtrer ma bibliothèque en
tapant quelques lettres afin de retrouver rapidement un morceau. »

Quatre critères d'acceptation :

1. le champ affiche une indication « Rechercher… » qui disparaît dès la saisie
   (un vrai texte indicatif, pas un texte pré-rempli à effacer) ;
2. le filtrage est instantané, insensible à la casse et aux accents, sur le titre
   et l'artiste ;
3. vider le champ réaffiche toute la bibliothèque ;
4. une recherche sans résultat affiche « Aucun résultat ».

---

## Le point de départ

L'US 5 a construit la grille `dgvTracks` à partir de la liste complète `_library`.
La recherche ne modifie jamais cette liste : elle construit une **seconde liste**,
`_visible`, qui contient les médias qui passent le filtre. La grille n'affiche que
`_visible`. C'est le même mécanisme que `ApplyFilter` utilisait déjà pour remplir
la grille sans filtre ; l'US 6 se contente de brancher la saisie dessus.

---

## 1. Un vrai texte indicatif — critère 1

Le designer déclarait le champ avec un texte en dur :

```csharp
this.txtSearch.Text = "Rechercher…";
```

Ce texte était un vrai contenu : il fallait l'effacer à la main pour taper, et
`TextChanged` se déclenchait au démarrage avec cette valeur. Le constructeur de
`MainPage` neutralise ce contenu et pose un texte indicatif natif :

```csharp
txtSearch.Text = string.Empty;
txtSearch.PlaceholderText = "Rechercher…";
```

`PlaceholderText` (disponible depuis .NET Core 3) affiche « Rechercher… » en
gris quand le champ est vide, et le retire automatiquement dès la première
frappe. Le texte n'est jamais la valeur de `Text` : une recherche vide a bien
`txtSearch.Text == ""`, donc le filtrage ne reçoit pas « Rechercher… » comme
requête.

La ligne `txtSearch.Text = "Rechercher…";` du designer reste dans le fichier
mais n'a plus d'effet : `InitializeComponent()` s'exécute avant la ligne
`txtSearch.Text = string.Empty;` du constructeur. Le designer garde ainsi un
aperçu lisible dans Visual Studio.

---

## 2. Un filtrage instantané — critère 2

### Le branchement

Dans `WireEvents` :

```csharp
txtSearch.TextChanged += (_, _) => ApplyFilter();
```

`TextChanged` se déclenche à chaque modification du contenu, y compris une frappe
ou un collage. Il n'y a ni bouton « Rechercher », ni minuterie, ni attente :
chaque frappe relance `ApplyFilter` immédiatement sur le thread de l'interface.
La recherche est donc « instantanée » au sens du critère : le résultat est visible
avant la frappe suivante.

### Le filtrage dans `ApplyFilter`

```csharp
string query = MediaMetadata.Normalize(txtSearch.Text.Trim());
...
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

Le filtre est un simple `Contains` sur une chaîne préparée à l'avance. Il n'y a
aucune expression régulière, aucune reconstruction de la liste `_library` : on
parcourt la liste déjà triée par titre (tri fait dans `LoadLibrary`) et on ajoute
les lignes qui correspondent. L'ordre de la bibliothèque est donc conservé dans
les résultats.

`dgvTracks.SuspendLayout()` / `ResumeLayout()` encadrent `Rows.Clear()` et le
remplissage : sans eux, la grille recalculerait sa mise en page à chaque ligne
ajoutée et clignoterait à chaque frappe.

### Insensible à la casse et aux accents

La normalisation est dans `MediaMetadata` :

```csharp
public static string SearchText => MediaMetadata.Normalize(Title + " " + Artist);
```

et

```csharp
public static string Normalize(string value)
{
    if (string.IsNullOrEmpty(value))
    {
        return string.Empty;
    }

    string decomposed = value.Normalize(NormalizationForm.FormD);
    StringBuilder builder = new StringBuilder(decomposed.Length);

    foreach (char character in decomposed)
    {
        if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
        {
            builder.Append(char.ToLowerInvariant(character));
        }
    }

    return builder.ToString();
}
```

Trois étapes, appliquées **des deux côtés** (à la requête et au texte de la
piste) :

- `NormalizationForm.FormD` décompose les lettres accentuées : « É » devient
  « E » suivi d'un accent combinant ;
- les caractères de catégorie `NonSpacingMark` (ces accents combinants) sont
  supprimés : « Édith » devient « Edith » ;
- `char.ToLowerInvariant()` met en minuscules : « Edith » devient « edith ».

Comme la requête et `SearchText` passent par la même fonction, la comparaison
`Contains(..., StringComparison.Ordinal)` est à la fois exacte sur les octets
(pas de culture qui change le résultat selon la machine) et insensible à la casse
comme aux accents. Taper « edith » trouve « Édith Piaf », « DIRE » trouve
« Dire Straits », « olé » trouve « Ole ».

`SearchText` concatène `Title + " " + Artist` : la recherche porte sur le titre
**et** l'artiste, sans champ séparé. Le critère demande les deux ; un champ unique
couvre le cas où l'utilisateur ne sait pas si le mot cherché est dans le titre ou
dans le nom de l'artiste. Le titre et l'artiste sont ceux que la grille affiche
(tags pour les MP3, nom de fichier et dossier parent sinon, cf. US 5).

---

## 3. Vider le champ réaffiche tout — critère 3

Quand le champ est vide (ou ne contient que des espaces), `txtSearch.Text.Trim()`
donne une chaîne vide, `Normalize` renvoie `""`, et le test
`query.Length > 0` est faux :

```csharp
if (query.Length > 0 && !info.SearchText.Contains(query, StringComparison.Ordinal))
```

La condition est fausse pour **chaque** média : aucune ligne n'est sautée, tous
reviennent dans `_visible`. Vider le champ suffit donc à retrouver la
bibliothèque complète, dans le même ordre trié, sans bouton « Effacer ».

Le `Trim()` de la requête a un effet secondaire utile : taper un espace seul ne
filtre rien, car aucun titre ni artiste n'est supposé contenir « espace » comme
critère. En revanche un espace **à l'intérieur** d'une requête (« pink floyd »)
est conservé et sert bien à chercher la séquence complète.

---

## 4. « Aucun résultat » — critère 4

C'est `UpdateEmptyState` qui choisit le message, déjà écrit pour l'US 5, qui
distingue trois cas :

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
```

Le troisième cas est exactement le critère 4 : le dossier contient des médias
(`_library.Count > 0`) mais aucun ne passe le filtre (`_visible.Count == 0`).
Le panneau `_panelEmpty` est alors rendu visible et `dgvTracks.Visible = false` :
la grille disparaît avec son en-tête, et « Aucun résultat » s'affiche au centre.

L'ordre des tests compte : si le dossier était vide, on afficherait « Aucun média
dans ce dossier » même avec une requête en cours, car il n'y a pas de recherche à
effacer pour résoudre le problème. Et s'il n'y a pas de dossier configuré, on
renvoie vers les Paramètres.

La barre d'état suit le même mouvement dans `UpdateLibraryStatus` :

```csharp
string query = txtSearch.Text.Trim();

if (query.Length > 0)
{
    SetStatus($"{_visible.Count} résultat(s) pour « {query} ».");
    return;
}
```

Le compteur affiche zéro quand rien ne correspond, et le texte de la requête
est rappelé entre guillemets pour que l'utilisateur voie ce qui a été cherché.

---

## 5. Interaction avec la sélection et la lecture

`ApplyFilter` se termine par :

```csharp
dgvTracks.ClearSelection();

UpdateEmptyState();
UpdateLibraryStatus();

if (keepPath != null)
{
    _currentPath = keepPath;
    SelectCurrentRow();
}
```

Après chaque filtrage, la sélection est remise à zéro. `SelectCurrentRow()`
tente ensuite de retrouver la piste en cours de lecture (`_currentPath`) dans
`_visible` : si elle est encore dans les résultats, sa ligne est resélectionnée ;
si le filtre l'a masquée, `FindIndex` renvoie `-1` et `SelectCurrentRow` sort
sans erreur (la lecture continue, seule la ligne surlignée disparaît). Sans ce
`if (index < 0) return;`, un index négatif aurait levé une exception sur
`Rows[-1]`.

Deux autres points s'appuient sur `_visible`, donc sur la recherche :

- le double-clic (`OnTrackDoubleClicked`) lit `_visible[e.RowIndex]`, c'est-à-dire
  la piste de la ligne affichée après filtrage ;
- le bouton suivant/précédent (`PlayRelative`) parcourt `_visible` : quand une
  recherche est active, la navigation se fait parmi les résultats, pas parmi
  toute la bibliothèque.

`keepPath` vient de `LoadLibrary` : un clic sur « Rafraîchir » relit le dossier et
appelle `ApplyFilter(_currentPath)`, la recherche tapée reste donc appliquée
pendant l'actualisation.

---

## Ce que ce code ne fait pas

Aucune recherche par album, par année ou par durée : le critère ne demande que le
titre et l'artiste, et `SearchText` ne contient que ces deux champs. Un album
tagué n'est pas trouvable par son nom.

Aucune recherche « floue » ni tolérance aux fautes de frappe : c'est un
`Contains` sur une sous-chaîne. « edith piaf » trouve « Édith Piaf », mais
« edit piaf » ne trouve rien.

Aucun surlignage des mots trouvés dans la grille, aucun historique de recherche,
aucune croix pour effacer : vider le champ à la main suffit (critère 3).

La recherche est refaite intégralement à chaque frappe. Sur une bibliothèque de
plusieurs milliers de médias, `ApplyFilter` parcourt la liste et recrée toutes
les lignes visibles ; c'est négligeable pour un usage domestique, mais ce n'est
pas un index.

---

## Recette manuelle

1. Ouvrir l'application : le champ de recherche affiche « Rechercher… » en gris,
   et la grille montre toute la bibliothèque.
2. Cliquer dans le champ et taper une lettre : le texte indicatif disparaît, la
   grille se réduit immédiatement aux pistes qui contiennent ces lettres.
3. Effacer la lettre : « Rechercher… » revient et toute la bibliothèque est
   réaffichée.
4. Taper un titre en minuscules sans accents (ex. « edith ») pour une piste dont
   le titre est « Édith » : la piste est trouvée.
5. Taper le nom d'un artiste : les pistes de cet artiste sont trouvées.
6. Taper une suite de lettres absente de la bibliothèque : la grille laisse
   place au message « Aucun résultat », et la barre d'état indique
   « 0 résultat(s) pour « … » ».
7. Vider le champ : la bibliothèque complète revient, et la barre d'état réaffiche
   le chemin du dossier et le nombre de médias.
8. Lancer une piste, puis taper une recherche qui l'exclut : la lecture continue,
   la ligne n'est simplement plus surlignée ; effacer la recherche la resélectionne.
9. Taper une recherche, puis cliquer sur « Rafraîchir » : le filtre reste appliqué.
