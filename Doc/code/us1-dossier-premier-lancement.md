# US 1 — Choisir le dossier média au premier lancement

Fichiers concernés : `src/321-MediaPlayer/Program.cs`,
`src/321-MediaPlayer/FirstRunPage.cs`,
`src/321-MediaPlayer/FirstRunPage.Designer.cs`,
`src/321-MediaPlayer/AppSettings.cs`

---

## Ce que demande l'US 1

L'issue #1 dit : « En tant qu'utilisateur qui lance BitRuisseau pour la première
fois, je veux choisir le dossier qui contient mes médias afin que l'application
sache où chercher et où enregistrer mes fichiers. »

Cinq critères d'acceptation :

1. au premier démarrage (aucun dossier enregistré), l'écran de configuration
   s'ouvre avant la bibliothèque ;
2. « Parcourir » ouvre un sélecteur de dossier et le chemin choisi s'affiche ;
3. le bouton de démarrage reste désactivé tant qu'aucun dossier n'est choisi ;
4. le chemin est enregistré dans `%AppData%\321-MediaPlayer\settings.json` et
   réutilisé au démarrage suivant ;
5. si le fichier de configuration est illisible, l'application démarre quand même
   en considérant qu'aucun dossier n'est connu.

---

## Le point de départ

Le projet n'avait qu'une fenêtre, `MainPage`, qui supposait un dossier média déjà
connu. Un premier lancement sans configuration produisait donc une bibliothèque
vide sans explication, et le seul moyen de renseigner le dossier était d'éditer
`settings.json` à la main. L'US 1 ajoute la porte d'entrée qui manquait : un
écran de configuration qui précède la bibliothèque **uniquement** quand aucun
dossier utilisable n'existe.

---

## 1. La décision d'ouvrir le guide — `Program.cs`

```csharp
if (!AppSettings.HasLibrary)
{
    using FirstRunPage configuration = new FirstRunPage();
    Application.Run(configuration);

    if (!configuration.Completed)
    {
        return;
    }
}

Application.Run(new MainPage());
```

La question « faut-il afficher le guide ? » n'est pas posée par une variable
d'état séparée, mais par `AppSettings.HasLibrary`, c'est-à-dire par la seule chose
qui compte réellement : existe-t-il un dossier média utilisable ? Il n'y a donc
pas de drapeau « premier lancement » à maintenir, à remettre à zéro ou à
désynchroniser du fichier de configuration. Un utilisateur qui supprime son
`settings.json` retrouve le guide ; un utilisateur dont le dossier a été
déplacé le retrouve aussi, ce qui est le comportement souhaité — un chemin
enregistré n'est pas une garantie que le dossier existe encore.

`Application.Run(configuration)` exécute le guide comme une vraie fenêtre, avec sa
propre boucle de messages. Le code ne poursuit qu'une fois cette boucle terminée,
donc la bibliothèque ne peut pas apparaître par-dessus ou avant l'écran de
configuration. L'ordre exigé par le critère 1 est garanti par la structure du
programme, pas par un minutage.

Le test `if (!configuration.Completed) return;` couvre le cas où l'utilisateur
ferme le guide avec la croix de la fenêtre. Dans ce cas, rien n'a été enregistré :
ouvrir la bibliothèque donnerait l'impression que la configuration a été prise en
compte. Quitter est plus honnête, et le guide sera reproposé au lancement suivant
puisque `HasLibrary` est toujours faux.

Le `using` libère la fenêtre du guide dès qu'elle est fermée, avant de créer
`MainPage` : les deux fenêtres ne coexistent pas et aucune ressource graphique
n'est conservée inutilement.

---

## 2. L'écran de configuration — `FirstRunPage`

### Le dossier choisi reste local tant qu'on n'a pas validé

```csharp
private string? _mediaFolder;
```

`_mediaFolder` est la sélection **en cours**, pas la configuration enregistrée.
Tant que l'utilisateur n'a pas cliqué sur « Commencer », `AppSettings` n'est pas
touché. C'est ce qui donne un sens au bouton de validation : parcourir un dossier
puis fermer la fenêtre ne laisse aucune trace, et l'utilisateur peut changer
d'avis sans avoir modifié sa configuration. C'est aussi la base de l'US 2, où
« Plus tard » ne doit rien enregistrer.

### L'affichage et l'état du bouton sont recalculés ensemble

```csharp
private void UpdateFolderState()
{
    bool hasFolder = !string.IsNullOrWhiteSpace(_mediaFolder);

    labelFolderPath.Text = hasFolder ? _mediaFolder! : "Aucun dossier sélectionné";
    labelFolderPath.ForeColor = hasFolder ? TextColor : MutedColor;

    btnStart.Enabled = hasFolder;
    btnStart.BackColor = hasFolder ? AccentColor : DisabledColor;
    btnStart.ForeColor = hasFolder ? Color.White : Color.FromArgb(120, 120, 128);
    btnStart.Cursor = hasFolder ? Cursors.Hand : Cursors.Default;
}
```

Une seule méthode met à jour le texte du chemin, la couleur, l'activation du
bouton et son apparence. Si l'activation était gérée à un endroit et le libellé à
un autre, il suffirait d'oublier un appel pour obtenir un bouton actif avec
« Aucun dossier sélectionné » affiché, ou l'inverse. Ici les deux informations
proviennent de la même variable au même instant.

Le test `IsNullOrWhiteSpace` (et non `== null`) refuse aussi une chaîne vide ou
composée d'espaces : un tel chemin ne désigne aucun dossier et ne doit pas
activer « Commencer ». Le bouton est également désactivé dans le fichier
designer (`this.btnStart.Enabled = false;`), ce qui couvre le premier rendu de la
fenêtre avant même l'appel du constructeur ; `UpdateFolderState()` dans le
constructeur confirme ensuite cet état.

### « Parcourir »

```csharp
using FolderBrowserDialog dialog = new FolderBrowserDialog
{
    Description = "Choisis le dossier qui contient tes médias",
    UseDescriptionForTitle = true,
    ShowNewFolderButton = false
};

if (Directory.Exists(_mediaFolder))
{
    dialog.InitialDirectory = _mediaFolder!;
}

if (dialog.ShowDialog(this) == DialogResult.OK)
{
    _mediaFolder = dialog.SelectedPath;
    UpdateFolderState();
}
```

`FolderBrowserDialog` est le sélecteur natif de Windows : pas de dépendance
externe, et l'utilisateur retrouve l'arborescence et les lecteurs réseau qu'il
connaît. `UseDescriptionForTitle` place la consigne dans la barre de titre du
dialogue, ce qui évite un libellé supplémentaire dans la fenêtre.
`ShowNewFolderButton = false` est volontaire : l'US 1 demande de **choisir** un
dossier existant, pas d'en créer un ; laisser la création ouverte ajouterait un
comportement non demandé dans un écran déjà minimal.

`InitialDirectory` n'est renseigné que si le dossier déjà choisi existe encore :
sinon le dialogue s'ouvrirait sur un chemin invalide. Le résultat n'est appliqué
que si l'utilisateur valide (`DialogResult.OK`) ; une annulation laisse
`_mediaFolder` inchangé, donc l'écran ne se vide pas parce qu'on a ouvert le
sélecteur puis fermé.

Après validation, `UpdateFolderState()` affiche le chemin — c'est le critère 2 —
et active « Commencer » — c'est le critère 3.

### « Commencer »

```csharp
private void btnStart_Click(object? sender, EventArgs e)
{
    if (string.IsNullOrWhiteSpace(_mediaFolder))
    {
        return;
    }

    AppSettings.SaveMediaFolder(_mediaFolder!);
    Completed = true;
    Close();
}
```

La garde `IsNullOrWhiteSpace` est redondante avec le bouton désactivé, mais elle
protège la méthode elle-même : même si un futur appel programmatique déclenchait
le clic, aucun chemin vide ne serait écrit. C'est le seul endroit qui enregistre
la configuration ; il en fait deux choses dans l'ordre : persister le dossier,
puis marquer le guide comme terminé. Si l'écriture échoue (droits, disque plein),
`AppSettings` l'ignore silencieusement et `Completed` passe quand même à `true` :
la bibliothèque s'ouvrira sur un dossier non enregistré. Ce compromis évite de
bloquer l'utilisateur sur un écran de configuration qu'il ne peut pas résoudre,
mais il signifie que l'échec d'écriture n'est pas signalé dans l'interface — il
faut consulter `settings.json` pour le constater.

`Completed` est public et en lecture seule depuis l'extérieur : `Program` peut
savoir si le guide a été terminé, mais ne peut pas décider à sa place.

---

## 3. La persistance — `AppSettings`

### `HasLibrary` : la définition d'un dossier « connu »

```csharp
public static bool HasLibrary =>
    !string.IsNullOrWhiteSpace(MediaFolder) && Directory.Exists(MediaFolder);
```

`HasLibrary` ne se contente pas de vérifier qu'un chemin est écrit : il vérifie
qu'il désigne un dossier existant. C'est la différence entre « l'utilisateur a
déjà configuré l'application » et « l'application sait où chercher ». Un
`settings.json` qui pointe vers une clé USB débranchée ne doit pas mener à une
bibliothèque vide et silencieuse : il ramène le guide, qui permet de choisir un
autre dossier. Cette propriété est utilisée à la fois par `Program` (faut-il
afficher le guide ?) et par `MainPage` (y a-t-il une bibliothèque à lire ?), ce
qui garantit que les deux fenêtres ont la même définition de « configuré ».

### `Load()` : démarrer malgré une configuration illisible

```csharp
try
{
    if (!File.Exists(SettingsPath))
    {
        return;
    }

    SettingsData? data = JsonSerializer.Deserialize<SettingsData>(
        File.ReadAllText(SettingsPath),
        JsonOptions);

    if (data == null)
    {
        return;
    }

    MediaFolder = string.IsNullOrWhiteSpace(data.MediaFolder) ? null : data.MediaFolder;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
{
    Debug.WriteLine($"Lecture de la configuration impossible : {ex.Message}");

    MediaFolder = null;
}
```

Le `try`/`catch` est le critère 5. Trois familles d'échec sont traitées
explicitement :

- `IOException` : fichier verrouillé, disque indisponible, chemin trop long ;
- `UnauthorizedAccessException` : fichier ou dossier protégé ;
- `JsonException` : contenu tronqué ou syntaxiquement invalide.

Dans tous ces cas, `MediaFolder` reste `null`, donc `HasLibrary` est faux, donc le
guide s'ouvre : l'application démarre quand même et propose de reconfigurer,
plutôt que d'afficher une erreur fatale pour un fichier de réglages. Le message
part dans `Debug.WriteLine` et non dans une boîte de dialogue : c'est une
information de diagnostic, pas une action attendue de l'utilisateur.

L'absence pure du fichier (`!File.Exists`) n'est pas une erreur : c'est le
premier lancement normal. Elle sort par un `return` avant toute désérialisation,
ce qui laisse `MediaFolder` à `null` et `PeerName` à sa valeur par défaut (nom de
la machine, US 4).

`SettingsData` est une classe intermédiaire qui représente exactement le JSON. En
relisant dans cet objet puis en recopiant champ par champ, on peut traiter
séparément « le fichier ne mentionne pas le dossier » et « le dossier est vide » :
les deux donnent `null`, mais un futur champ (comme `peerName`) peut avoir sa
propre règle de repli sans toucher aux autres.

### `Save()` : un fichier complet à chaque fois

```csharp
Directory.CreateDirectory(SettingsDirectory);

SettingsData data = new SettingsData
{
    MediaFolder = MediaFolder,
    PeerName = PeerName,
};

File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data, JsonOptions));
```

Le dossier `%APPDATA%\321-MediaPlayer` est créé à l'écriture et non au démarrage :
l'application n'écrit rien tant que l'utilisateur n'a rien enregistré, et elle
n'échoue pas au lancement si ce dossier n'existe pas encore. Le chemin est
calculé une seule fois dans `SettingsPath`, donc l'écriture et la lecture
désignent toujours le même fichier.

Le fichier est réécrit en entier à partir de l'état mémoire. Cela évite de
manipuler du JSON existant et garantit qu'un fichier corrompu est remplacé par un
fichier valide au premier enregistrement. La contrepartie est qu'un champ ajouté
plus tard doit être alimenté dans `Save()`, sinon il sera perdu à l'écriture
suivante ; c'est visible dans le code (un objet unique construit à un seul
endroit) plutôt que réparti dans plusieurs mises à jour partielles.

Les erreurs d'écriture (`IOException`, `UnauthorizedAccessException`) sont
attrapées et journalisées sans faire planter l'application : un dossier en
lecture seule ne doit pas empêcher d'utiliser la bibliothèque pendant la session.

### `SaveMediaFolder()`

```csharp
public static void SaveMediaFolder(string folder)
{
    MediaFolder = folder;
    Save();
}
```

Comme `SavePeer` pour l'identité (US 4), c'est la seule porte d'entrée : elle met
à jour la mémoire **et** le disque dans le même appel. Le `private set` sur
`MediaFolder` interdit qu'une page modifie le dossier affiché sans l'écrire, ce
qui laisserait croire à une configuration appliquée alors que le prochain
démarrage l'aurait oubliée.

---

## Ce que ce code ne fait pas

L'US 1 ne vérifie pas les droits d'accès du dossier choisi et n'analyse pas son
contenu : `SaveMediaFolder` accepte le chemin tel quel, et c'est `MainPage` qui
lit les fichiers et signale un éventuel problème. Le refus explicite d'un dossier
invalide appartient à l'US 3, qui modifie un dossier déjà configuré et doit
expliquer pourquoi le changement n'a pas été pris en compte.

Le guide ne propose qu'un seul réglage, le dossier média. L'identité réseau
(US 4) est volontairement absente de cet écran : elle a une valeur par défaut
utilisable et ne doit pas allonger la première expérience.

---

## Recette manuelle

1. Fermer l'application, renommer `%APPDATA%\321-MediaPlayer\settings.json` (ou le
   supprimer), puis lancer : la fenêtre « BitRuisseau — Configuration » s'ouvre,
   pas la bibliothèque.
2. Constater que « Commencer » est grisé et que la carte affiche « Aucun dossier
   sélectionné ».
3. Cliquer sur « Parcourir… », choisir un dossier : le chemin s'affiche et
   « Commencer » devient violet et cliquable.
4. Cliquer sur « Commencer » : la bibliothèque s'ouvre. Vérifier que
   `settings.json` contient `"mediaFolder"` avec le chemin choisi.
5. Fermer puis relancer : la bibliothèque s'ouvre directement, sans guide.
6. Remplacer le contenu de `settings.json` par `{` (JSON invalide), relancer :
   l'application démarre, le guide s'ouvre, aucun message d'erreur bloquant.
