# US 2 — Reporter la configuration

Fichiers concernés : `src/321-MediaPlayer/FirstRunPage.cs`,
`src/321-MediaPlayer/Program.cs`

---

## Ce que demande l'US 2

L'issue #2 dit : « En tant qu'utilisateur pressé, je veux pouvoir reporter le
choix du dossier média afin de découvrir l'application sans être bloqué. »

Trois critères d'acceptation :

1. le bouton « Plus tard » ferme le guide et ouvre la bibliothèque ;
2. aucun dossier n'est enregistré dans ce cas ;
3. le guide de configuration est reproposé au démarrage suivant.

---

## Le point de départ

L'US 1 avait rendu le guide obligatoire : `Program` ouvre `FirstRunPage` dès
qu'aucun dossier n'est connu, et le bouton « Commencer » n'est actif qu'après un
choix. Sans échappatoire, un utilisateur qui voulait seulement voir l'application
n'avait que la croix de la fenêtre, qui quittait le programme. L'US 2 ajoute une
sortie explicite qui ouvre la bibliothèque **sans** configurer de dossier.

---

## 1. Le bouton « Plus tard »

```csharp
private void btnLater_Click(object? sender, EventArgs e)
{
    // Le guide n'est pas bloquant : la bibliothèque s'ouvre, le choix sera reproposé au prochain démarrage.
    Completed = true;
    Close();
}
```

La méthode tient en deux lignes, et c'est précisément le comportement demandé :

- `Completed = true;` indique à `Program.cs` que le guide a été traité. Sans
  cela, la vérification `if (!configuration.Completed) return;` ferait quitter
  l'application : le critère 1 serait manqué, l'utilisateur serait bloqué ;
- `Close();` ferme la fenêtre, ce qui termine la boucle de messages lancée par
  `Application.Run(configuration)` et permet à `Program` d'enchaîner sur
  `MainPage`.

Il n'y a **aucun** appel à `AppSettings.SaveMediaFolder`, et c'est volontaire :
c'est le critère 2. Le dossier éventuellement sélectionné avant le clic n'est pas
enregistré non plus, puisque `_mediaFolder` reste une variable locale à la
fenêtre et que rien d'autre ne la lit.

Le choix de ne pas écrire de marqueur « guide déjà vu » est le cœur de l'US. Une
telle écriture aurait deux effets indésirables :

- elle créerait un fichier `settings.json` alors que le critère dit qu'aucun
  dossier n'est enregistré ; le fichier existerait, avec un dossier vide, et
  l'état « jamais configuré » deviendrait indiscernable d'un fichier
  partiellement écrit ;
- il faudrait ensuite gérer un drapeau supplémentaire dont la valeur pourrait
  contredire l'absence de dossier.

En ne persistant rien, l'application reste dans un état simple : « pas de dossier
enregistré » signifie à la fois « guide à afficher » et « bibliothèque vide ». Le
critère 3 en découle sans code supplémentaire.

`Completed` garde la même signification que pour « Commencer » (US 1) : le guide
a été terminé, que ce soit par un choix ou par un report. Ce qui distingue les
deux issues n'est pas l'état du guide, mais l'état de `AppSettings`, et c'est
`AppSettings` qui décide de la suite.

---

## 2. L'ouverture de la bibliothèque — `Program.cs`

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

Après « Plus tard », `Completed` vaut `true`, donc `Program` ne sort pas et
construit `MainPage`. La porte d'entrée est la même que pour « Commencer » : le
programme n'a pas besoin de savoir comment le guide s'est terminé, seulement
qu'il l'a été. C'est ce qui permet à l'US 2 de n'ajouter qu'un gestionnaire de
clic sans modifier la logique de démarrage.

`MainPage` est déjà capable de fonctionner sans dossier : son constructeur appelle
`LoadLibrary()`, qui ne lit rien quand `AppSettings.HasLibrary` est faux, et
`UpdateEmptyState()` affiche alors :

```
Aucun dossier média — choisis-le dans les Paramètres
```

La gratification est donc immédiate, sans erreur ni écran vide : l'utilisateur
découvre la bibliothèque, le lecteur et la navigation, et comprend où aller pour
configurer le dossier. `ImportFiles()` renvoie également vers les Paramètres si
l'on tente d'importer sans dossier. Aucun de ces comportements n'est ajouté par
l'US 2 ; ils existaient déjà et deviennent simplement atteignables.

---

## 3. Le guide reproposé au démarrage suivant

Le mécanisme est indirect, et c'est ce qui le rend fiable : au lancement suivant,
`Program` réévalue `AppSettings.HasLibrary`. Comme « Plus tard » n'a rien écrit,
`MediaFolder` est toujours `null` (ou absent du fichier), donc `HasLibrary` est
faux, donc le guide s'ouvre de nouveau. Le critère 3 n'est pas implémenté par un
« reset » du report ; il est la conséquence mécanique du fait qu'aucun état n'a
été enregistré.

Cela couvre aussi le cas d'un `settings.json` qui existerait déjà mais dont le
dossier aurait été supprimé entre-temps : `HasLibrary` vérifie l'existence du
dossier, donc le guide revient. Le report n'est jamais définitif tant qu'aucun
dossier valide n'est enregistré.

---

## Ce que ce code ne fait pas

Le guide n'est pas reproposé dans la même session : après avoir cliqué sur
« Plus tard », l'utilisateur reste sur la bibliothèque et doit passer par
« Paramètres » pour configurer son dossier. C'est le sens du mot « reporter » :
l'application ne harcèle pas l'utilisateur, elle lui laisse la main.

Aucun rappel, aucune bannière et aucune boîte de dialogue ne signale que la
configuration est incomplète au-delà du message de la bibliothèque vide. Une
telle insistance n'est pas demandée par l'US et a été écartée pour ne pas gêner
la découverte.

---

## Recette manuelle

1. Supprimer `%APPDATA%\321-MediaPlayer\settings.json`, lancer l'application : le
   guide s'ouvre.
2. Cliquer sur « Plus tard » : le guide se ferme et la bibliothèque s'ouvre.
3. Constater que la bibliothèque affiche « Aucun dossier média — choisis-le dans
   les Paramètres » et que `%APPDATA%\321-MediaPlayer\settings.json` n'existe
   toujours pas (ou ne contient pas de `mediaFolder`).
4. Fermer puis relancer : le guide s'ouvre de nouveau.
5. Cette fois, cliquer sur « Parcourir… », choisir un dossier et « Commencer » :
   la bibliothèque s'ouvre, puis relancer : le guide ne revient plus.
