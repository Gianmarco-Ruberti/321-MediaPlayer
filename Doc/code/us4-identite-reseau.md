# US 4 — Définir mon identité réseau

Fichiers modifiés : `src/321-MediaPlayer/AppSettings.cs`, `src/321-MediaPlayer/MainPage.Views.cs`

---

## Ce que demande l'US 4

L'issue #4 dit : « En tant qu'utilisateur, je veux donner un nom à mon pair afin
d'être identifiable par les autres utilisateurs du réseau. »

Trois critères d'acceptation :

1. un nom de pair est proposé par défaut (nom de la machine) et modifiable ;
2. le nom est persisté dans `settings.json` ;
3. le changement est appliqué sans quitter l'application.

Aucun port n'est demandé : l'identité réseau, ici, c'est **un nom**. Le port
relèvera des US 14 à 17, quand les pairs existeront vraiment.

---

## Le point de départ

La page « Réseau » affichait déjà un champ « Nom du pair » rempli avec
`AppSettings.PeerName`, un bouton « Enregistrer » et un libellé de statut. Le
défaut (nom de la machine) et la modification étaient donc visuellement là. Ce
qui manquait était le chemin entre les deux : que le clic sur « Enregistrer »
écrive réellement le nom dans `settings.json`.

---

## 1. `AppSettings` : le nom comme donnée persistée

### La propriété `PeerName`

```csharp
public static string PeerName { get; private set; } = Environment.MachineName;
```

L'initialiseur `Environment.MachineName` couvre le premier lancement : avant même
qu'un fichier n'existe, l'application a une identité présentable, au lieu d'un
champ vide qui obligerait l'utilisateur à en inventer une. C'est le critère
« nom proposé par défaut (nom de la machine) » — pas une valeur codée en dur, mais
le nom que Windows donne déjà à la machine, donc celui que l'utilisateur
reconnaîtra dans son réseau.

Le `private set` a un rôle précis : le nom ne peut être changé qu'en passant par
`SavePeer`, c'est-à-dire par le chemin qui écrit le fichier. Si une page pouvait
faire `AppSettings.PeerName = ...` directement, l'interface afficherait un nom que
le prochain démarrage aurait oublié. La seule façon de modifier l'identité est
donc celle qui la rend durable.

### Le champ `PeerName` de `SettingsData`

```csharp
private sealed class SettingsData
{
    public string? MediaFolder { get; set; }

    public string? PeerName { get; set; }
}
```

`SettingsData` est la forme exacte du fichier sur le disque, pas la forme utilisée
par l'application. C'est ce qui permet de relire une configuration incomplète : un
`settings.json` créé par l'US 1 ne contient que `mediaFolder`, et le champ
`PeerName` y sera simplement `null`. La séparation entre `SettingsData` et les
propriétés statiques évite de traiter « le fichier ne parle pas encore du nom »
comme « le nom est vide ».

### La lecture

```csharp
PeerName = string.IsNullOrWhiteSpace(data.PeerName) ? Environment.MachineName : data.PeerName;
```

Deux cas sont ramenés au défaut : l'absence du champ (fichier antérieur à l'US 4)
et un nom vide ou composé d'espaces. Le second compte, parce que `settings.json`
est un fichier texte que l'utilisateur peut ouvrir et éditer : un `"peerName": "   "`
ferait afficher un champ vide au lancement, et l'utilisateur croirait que son nom a
disparu. En retombant sur le nom de la machine, l'application reste toujours dans
un état valide.

Le `try`/`catch` autour de la lecture attrape `IOException`,
`UnauthorizedAccessException` et `JsonException` : fichier verrouillé, fichier
illisible, JSON cassé. Dans ces cas, l'application démarre quand même, avec le nom
de la machine, plutôt que de refuser de s'ouvrir pour un réglage facultatif.

### L'écriture

```csharp
SettingsData data = new SettingsData
{
    MediaFolder = MediaFolder,
    PeerName = PeerName,
};
```

`Save()` réécrit toujours **tous** les champs connus, même ceux que l'appelant ne
touche pas. C'est volontaire : `SavePeer` ne modifie que le nom, mais le fichier
doit conserver `mediaFolder`. Sans la ligne `MediaFolder = MediaFolder`, enregistrer
son identité aurait effacé le dossier média, et l'application serait revenue à
l'écran de premier lancement au démarrage suivant. L'écriture passe par un objet
complet plutôt que par une édition du fichier existant, pour que le contenu du
fichier soit toujours le reflet de l'état en mémoire.

```csharp
public static void SavePeer(string name)
{
    PeerName = name;
    Save();
}
```

`SavePeer` est la seule porte d'entrée : elle met à jour la mémoire **et** le
disque dans le même appel, sans possibilité d'oublier l'un des deux. Le nom reçu
est déjà validé par l'appelant (non vide, sans espaces de bord) ; `AppSettings`
n'impose pas de règle de forme, il se contente de la conserver.

---

## 2. La page « Réseau » : modifier et voir le changement

Le champ de saisie est initialisé avec l'identité courante :

```csharp
_txtPeerName = new TextBox
{
    ...
    Text = AppSettings.PeerName
};
```

`AppSettings` a lu le fichier au démarrage (constructeur statique → `Load()`), donc
la page affiche ce qui a été enregistré la dernière fois. Ouvrir la page et cliquer
« Enregistrer » sans rien changer réécrit exactement la même valeur : l'identité
existante n'est pas écrasée par un défaut.

```csharp
private void SavePeerIdentity()
{
    string name = _txtPeerName.Text.Trim();

    if (name.Length == 0)
    {
        _labelPeerStatus.Text = "Le nom du pair ne peut pas être vide.";
        return;
    }

    AppSettings.SavePeer(name);

    // Aucun socket n'est encore en place (US 14 à 17 non implémentées) :
    // l'identité enregistrée est celle que publiera le pair, sans redémarrage
    // de l'application.
    _labelPeerStatus.Text = $"Identité active : {name}.";
}
```

- Le `Trim()` évite qu'un espace tapé par erreur devienne une partie du nom
  annoncé aux autres utilisateurs ; comme le nom est ensuite réaffiché, la
  différence entre « ce que j'ai tapé » et « ce qui est enregistré » reste visible.
- Le refus d'un nom vide s'arrête **avant** `SavePeer` : rien n'est écrit, l'ancien
  nom reste valide, et l'utilisateur voit pourquoi son clic n'a pas eu d'effet au
  lieu de découvrir un champ vide au redémarrage.
- Le message « Identité active : … » est la réponse au critère « le changement est
  appliqué sans quitter l'application » : après le clic, l'identité affichée est
  celle qui vient d'être écrite sur le disque. Rien n'est en attente, il n'y a pas
  de « redémarrez pour appliquer ». Le mot « active » décrit l'état réel ; parler
  de « reconnexion » serait mensonger tant que la découverte des pairs n'existe
  pas (US 14 à 17, aujourd'hui des maquettes).

---

## Ce que ce code ne fait pas

Le nom est **défini, affiché et conservé** ; il n'est encore annoncé à personne :
aucune socket n'est ouverte, aucun pair n'est découvert. C'est le périmètre des
US 14 à 17, qui liront `AppSettings.PeerName` au moment de publier le catalogue du
pair. L'US 4 s'arrête à l'identité.

## Recette manuelle

1. Lancer l'application, ouvrir « Réseau » : le nom proposé est celui de la machine.
2. Changer le nom, cliquer sur « Enregistrer » : le message
   « Identité active : … » s'affiche, rien ne plante.
3. Ouvrir `%APPDATA%\321-MediaPlayer\settings.json` : `peerName` y est, avec le nom
   saisi, et `mediaFolder` est toujours présent.
4. Fermer et relancer, revenir sur « Réseau » : le nom saisi est toujours là.
5. Vider le champ et cliquer sur « Enregistrer » : le message « Le nom du pair ne
   peut pas être vide. » s'affiche et le nom enregistré n'a pas changé.
