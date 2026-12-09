# US 3 — Modifier le dossier média dans les Paramètres

Fichiers concernés : `src/321-MediaPlayer/MainPage.Views.cs`,
`src/321-MediaPlayer/AppSettings.cs`,
`src/321-MediaPlayer/MainPage.cs`

---

## Ce que demande l'US 3

L'issue #3 dit : « En tant qu'utilisateur, je veux changer le dossier média
depuis l'application afin de ne pas devoir supprimer ma configuration à la
main. »

Cinq critères d'acceptation :

1. le bouton « Paramètres » de la barre latérale ouvre une page dédiée ;
2. le dossier actuellement utilisé est affiché ;
3. « Parcourir » permet d'en choisir un autre, puis « Enregistrer » le mémorise
   dans `settings.json` ;
4. la bibliothèque se met à jour immédiatement, sans redémarrage ;
5. un dossier inexistant ou non lisible est refusé avec un message explicite.

---

## Le point de départ

L'US 1 permettait de choisir un dossier une seule fois, au premier lancement.
Passé ce point, changer de dossier exigeait d'éditer `settings.json` ou de le
supprimer pour retrouver le guide. L'US 3 ajoute une page « Paramètres » dans la
fenêtre principale, avec un parcours en deux temps : choisir, puis enregistrer.

---

## 1. La page « Paramètres » — `BuildSettingsView`

La page est construite comme les autres vues de `MainPage` (réseau, distant) et
ajoutée à `panelMain` par `BuildViews()`. Elle contient :

- le libellé `_labelSettingsPath`, qui montre le dossier courant ;
- le bouton « Parcourir… » ;
- `_btnSettingsSave`, le bouton « Enregistrer » ;
- `_labelSettingsNote`, la zone de message sous les boutons.

### Afficher le dossier courant

```csharp
_labelSettingsPath = new Label
{
    AutoSize = false,
    AutoEllipsis = true,
    ...
    Text = AppSettings.MediaFolder ?? "Aucun dossier sélectionné"
};
```

Le libellé est alimenté par `AppSettings.MediaFolder`, donc par la valeur
réellement enregistrée, et non par une copie locale. Un chemin long est tronqué
avec « … » (`AutoEllipsis`) au lieu d'être coupé net ou d'élargir la fenêtre :
les chemins Windows dépassent facilement la largeur disponible, et l'utilisateur
doit pouvoir reconnaître le dossier d'un coup d'œil sans que la page se déforme.

Le cas `null` est couvert par « Aucun dossier sélectionné » : la page reste
cohérente pour un utilisateur arrivé là après avoir cliqué sur « Plus tard »
(US 2), c'est-à-dire sans dossier configuré.

### « Enregistrer » désactivé au départ

```csharp
_btnSettingsSave = CreateButton("Enregistrer", ..., DisabledColor, Color.FromArgb(120, 120, 128));
_btnSettingsSave.Enabled = false;
```

Au repos, il n'y a rien à enregistrer : le dossier affiché est déjà celui du
fichier. Le bouton n'est activé qu'après un choix dans le sélecteur. Cela évite
une écriture inutile sur le disque à chaque visite de la page et rend visible le
fait qu'un changement est en attente.

---

## 2. Le parcours en deux temps

### Choisir sans appliquer — `BrowseMediaFolder`

```csharp
_pendingFolder = dialog.SelectedPath;
_labelSettingsPath.Text = _pendingFolder;
_labelSettingsNote.Text = "Clique sur « Enregistrer » pour appliquer ce dossier.";
_labelSettingsNote.ForeColor = SoftColor;

_btnSettingsSave.Enabled = true;
_btnSettingsSave.BackColor = AccentColor;
_btnSettingsSave.ForeColor = Color.White;
```

`_pendingFolder` est une sélection **non appliquée**. Elle vit en mémoire
seulement : à ce stade, `AppSettings` et `settings.json` sont intacts. Le
parcours correspond littéralement au critère 3 (« parcourir, **puis**
enregistrer ») et apporte deux garanties :

- explorer l'arborescence puis annuler ne modifie pas la bibliothèque ; sans ce
  tampon, chaque clic dans le sélecteur aurait changé le dossier de l'application ;
- l'utilisateur voit ce qu'il est sur le point d'appliquer avant que ce soit
  appliqué, et le message sous les boutons le lui dit explicitement.

Le dialogue repart du dossier courant (`InitialDirectory`) s'il existe, ce qui
évite de reparcourir l'arborescence depuis la racine à chaque changement.

### Appliquer — `SaveMediaFolder`

```csharp
private void SaveMediaFolder()
{
    string? folder = _pendingFolder;

    if (string.IsNullOrWhiteSpace(folder))
    {
        return;
    }

    if (!Directory.Exists(folder))
    {
        _labelSettingsNote.Text = $"Dossier introuvable : {folder}";
        _labelSettingsNote.ForeColor = Color.FromArgb(240, 138, 138);
        return;
    }

    if (!CanReadFolder(folder))
    {
        _labelSettingsNote.Text = $"Dossier non lisible (droits d'accès) : {folder}";
        _labelSettingsNote.ForeColor = Color.FromArgb(240, 138, 138);
        return;
    }

    AppSettings.SaveMediaFolder(folder);
    ...
    LoadLibrary();
}
```

Les validations sont ordonnées du cas le plus simple au plus coûteux, et chaque
échec laisse la configuration intacte :

1. **chemin vide** : sortie silencieuse, le bouton n'aurait pas dû être actif ;
2. **dossier inexistant** : « Dossier introuvable : … », en rouge. Le dossier a pu
   être supprimé ou débranché entre le choix dans le sélecteur et le clic sur
   « Enregistrer » ;
3. **dossier non lisible** : « Dossier non lisible (droits d'accès) : … », en rouge.
   `Directory.Exists` peut être vrai sans que l'on ait le droit d'y entrer ; sans
   ce test, l'erreur n'apparaîtrait qu'au moment de remplir la bibliothèque, sous
   une forme moins compréhensible.

Dans ces trois cas, `AppSettings.MediaFolder` n'est pas modifié, `_pendingFolder`
est conservé et le bouton reste actif : l'utilisateur peut choisir un autre
dossier sans devoir recommencer le parcours. Les messages nomment le chemin
fautif, ce qui rend l'erreur vérifiable — le critère 5 demande un message
explicite, pas seulement un refus.

`CanReadFolder` matérialise le test de lisibilité :

```csharp
try
{
    using IEnumerator<string> entries =
        Directory.EnumerateFileSystemEntries(folder).GetEnumerator();

    entries.MoveNext();
    return true;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
{
    return false;
}
```

`EnumerateFileSystemEntries` est paresseux : l'appel seul ne prouve rien, c'est
`MoveNext()` qui tente réellement d'ouvrir le dossier et de lire une entrée. On
paie ainsi une seule entrée au lieu de lister tout le contenu, ce qui compte sur
un dossier réseau ou volumineux. `ArgumentException` couvre les chemins
malformés que `Directory.Exists` aurait laissés passer.

### Enregistrer puis relire — critère 4

```csharp
AppSettings.SaveMediaFolder(folder);

_pendingFolder = null;
_labelSettingsPath.Text = folder;
_labelSettingsNote.Text = "Dossier enregistré : la bibliothèque a été actualisée.";
_labelSettingsNote.ForeColor = MutedColor;

_btnSettingsSave.Enabled = false;
_btnSettingsSave.BackColor = DisabledColor;
_btnSettingsSave.ForeColor = Color.FromArgb(120, 120, 128);

LoadLibrary();
```

`SaveMediaFolder` écrit le dossier dans `settings.json` (même mécanisme que
l'US 1 : l'état mémoire et le disque sont mis à jour ensemble). Ensuite :

- `_pendingFolder` repasse à `null` : la sélection est devenue la configuration,
  il n'y a plus de changement en attente ;
- le libellé affiche le dossier appliqué, et le message confirme l'action ;
- le bouton redevient gris et inactif, cohérent avec l'absence de changement ;
- `LoadLibrary()` relit le nouveau dossier et reconstruit la grille.

`LoadLibrary()` est appelé directement, sans `ShowLibrary()` : l'utilisateur
reste sur la page Paramètres et voit la confirmation, mais la bibliothèque en
mémoire est déjà à jour. Revenir sur « Ma musique » montre donc le nouveau
contenu, sans redémarrage ni nouvelle action — c'est exactement ce que demande le
critère 4. La relecture passe par le même chemin qu'au démarrage, donc les règles
d'affichage (métadonnées, tri, état vide) sont identiques.

---

## 3. Revenir sur la page — `ShowSettings`

```csharp
_labelSettingsPath.Text = _pendingFolder ?? AppSettings.MediaFolder ?? "Aucun dossier sélectionné";
```

Chaque ouverture de la page recalcule le libellé. Sans cette ligne, une page
construite une seule fois au démarrage continuerait d'afficher l'ancien dossier
après un changement, ou perdrait une sélection en cours si l'utilisateur quittait
la page puis revenait. La précédence est claire : la sélection en attente
d'abord, sinon la configuration enregistrée, sinon le message d'absence. Une
sélection non enregistrée survit ainsi à un aller-retour entre les pages, mais
pas à la fermeture de l'application.

---

## Limite connue

La bibliothèque est bien relue immédiatement, mais le morceau courant n'est pas
toujours réinitialisé correctement. `LoadLibrary` mémorise le chemin courant
avant de vider la liste, puis le réapplique via `ApplyFilter(keepPath)` même si
le fichier n'existe plus dans le nouveau dossier. La piste n'est plus dans la
grille, mais `_currentPath` la désigne encore : cliquer sur « Lecture » après un
changement de dossier peut donc afficher « Ce fichier ne peut pas être lu par le
lecteur Windows ». L'affichage de la liste, lui, est correct. Cette correction
n'est pas incluse dans l'US 3, qui porte sur le choix et l'enregistrement du
dossier.

---

## Ce que ce code ne fait pas

La page Paramètres ne déplace, ne copie et ne supprime aucun fichier : elle
change le dossier que l'application lit, rien d'autre. L'import (copie vers la
médiathèque) est un parcours distinct.

Aucun historique de dossiers, aucune détection automatique de médiathèque
(Musique, Vidéos) et aucun retour en arrière n'est proposé : l'US demande de
pouvoir changer de dossier, pas de gérer plusieurs emplacements.

---

## Recette manuelle

1. Ouvrir l'application avec un dossier déjà configuré, cliquer sur
   « Paramètres » : le dossier courant est affiché et « Enregistrer » est grisé.
2. Cliquer sur « Parcourir… », choisir un autre dossier : le nouveau chemin
   s'affiche avec le message « Clique sur « Enregistrer » pour appliquer ce
   dossier. » et le bouton devient actif.
3. Ne pas cliquer sur « Enregistrer », revenir sur « Ma musique » : la
   bibliothèque n'a pas changé.
4. Revenir sur « Paramètres », cliquer sur « Enregistrer » : le message de
   confirmation s'affiche, le bouton redevient grisé.
5. Ouvrir `%APPDATA%\321-MediaPlayer\settings.json` : `mediaFolder` contient le
   nouveau chemin. Revenir sur « Ma musique » : la grille liste le contenu du
   nouveau dossier, sans redémarrage.
6. Choisir un dossier puis le supprimer avant de cliquer sur « Enregistrer » :
   le message « Dossier introuvable : … » s'affiche et l'ancien dossier reste
   configuré.
