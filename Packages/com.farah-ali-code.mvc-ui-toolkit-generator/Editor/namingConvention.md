# Conventions de Nommage — Générateur UI (Unity / UXML)

> **Note d'architecture (MVC vs Controller-Model) :** Bien que l'outil soit appelé *MVC Generator*, techniquement il s'agit souvent d'un **MVC à contrôleur-modèle combiné** (le contrôleur porte ou gère directement les données/l'état, tandis que la vue gère l'UI Toolkit et que les données/états sont suffixés selon le rôle). Le terme *MVC* reste conservé pour le nom de l'outil, mais les suffixes de fichiers/classes reflètent les rôles réels (`Controller`, `View`, `Data` / `Model`).
>
> **Terme pivot — `Page` / `UxmlPage` :** On appelle **`Page`** (ou **`UxmlPage`**) une unité UXML (l'UXML principal ou une sous-page / template UXML) pour laquelle on génère un ensemble de fichiers (`Controller`, `View`, `Data` / `Model`).

---

## 1. La règle d'or : Grammaire de nommage
Chaque variable de chemin ou d'identifiant suit la structure :
`[Rôle][Nature][Ancre][Format]`

* **Rôle** : `Subject` (UXML principal analysé), `Page` (page/template UXML qui déclenche une génération de fichiers, qu'il s'agisse du sujet ou d'une page enfant), `Root` (élément racine dans la `Page` UXML), `Output` (fichier/dossier généré).
* **Nature** : `Dir` (dossier), `File` (fichier avec extension), `Name` (identifiant pur sans extension ni chemin), `Path` (chemin).
* **Ancre** : `Project` (racine du projet Unity `Assets/...`), `Subject` (dossier contenant l'UXML sujet), `Page` (dossier contenant la `Page` UXML), `System` (disque dur complet).
* **Format** : `AssetPath` (convention Unity), `FullPath` (chemin absolu OS), `RelativePath` (chemin relatif).

---

## 2. Glossaire des Chemins (`Path` & `Dir`)

| Nom de variable | Description | Exemple de valeur |
| :--- | :--- | :--- |
| **`subjectAssetPath`** | Chemin de l'UXML sujet relatif au projet Unity. | `"Assets/MainMenu/ui/MainMenu.uxml"` |
| **`subjectFullPath`** | Chemin système complet de l'UXML sujet. | `"C:/Projects/Game/Assets/MainMenu/ui/MainMenu.uxml"` |
| **`subjectDirAssetPath`** | Dossier contenant l'UXML sujet (format Unity). | `"Assets/MainMenu/ui"` |
| **`subjectDirFullPath`** | Dossier contenant l'UXML sujet (format disque). | `"C:/Projects/Game/Assets/MainMenu/ui"` |
| **`pageAssetPath`** | Chemin d'une `Page` UXML (sujet ou template/page enfant) au format Unity. | `"Assets/MainMenu/ui/pageTemplate/SectionAudio.uxml"` |
| **`pageRelativeToSubjectPath`** | Chemin d'une `Page` UXML enfant relatif au dossier du sujet (`subjectDirAssetPath`). | `"pageTemplate/SectionAudio.uxml"` |
| **`pageOutputDirAssetPath`** | Dossier de destination des fichiers générés pour cette `Page`. | `"Assets/MainMenu/ui/Generated"` *(ou `subjectDirAssetPath`)* |

---

## 3. Identifiants UXML, `Page`, Fichiers et Classes générées

Chaque `Page` UXML possède un élément racine (`VisualElement` ou template) dont le nom sert de base nominale (`pageBaseName`) pour générer ses fichiers.

### A. Extraction et traitement des noms en `Section...`
Dans l'UXML, les blocs ou templates nommés avec le préfixe **`Section`** (ex. `name="SectionRootBackground"`, `name="SectionAudio"`, `<ui:Template name="SectionVideo" .../>`) servent de repère structurel de `Page`.

* **`rawElementName`** : Nom brut lu dans l'UXML (ex. `"SectionRootBackground"`, `"SectionAudio"`, ou `"login-panel"`).
* **`strippedSectionName`** : Nom après retrait du préfixe `Section` lorsqu'il est présent au début du nom (ex. `"SectionRootBackground"` $\rightarrow$ `"RootBackground"`, `"SectionAudio"` $\rightarrow$ `"Audio"`).
* **`pageBaseName`** *(remplace `mvcBaseName` / `baseName`)* : Nom normalisé en `PascalCase` servant de racine aux fichiers et classes générés pour cette `Page` (ex. `"RootBackground"` ou `"Audio"`).
  * *Lien avec le reste de la doc :*
    * En **Section 1**, `Page` désigne l'UXML qui pilote la génération des fichiers, `Root` correspond à l'élément racine de cette `Page` (`SectionRootBackground` $\rightarrow$ `RootBackground`), et `Output` désigne les fichiers produits pour cette `Page`.
    * En **Section 2**, un template comme `SectionAudio` est une `Page` enfant (`pageAssetPath` = `"Assets/MainMenu/ui/pageTemplate/SectionAudio.uxml"`), repérée par son chemin relatif au sujet (`pageRelativeToSubjectPath` = `"pageTemplate/SectionAudio.uxml"`).

### B. Noms de classes C# (`ClassName`)
* **Formattage** : `{pageBaseName}{RoleSuffix}` en `PascalCase` (le suffixe correspond au rôle réel : `Controller`, `View`, `Data` ou `Model`).
* **`controllerClassName`** : `RootBackgroundController` *(ex. héritant de `IUISectionController` ; porte aussi la logique/état modèle quand le contrôleur fait office de modèle)*
* **`viewClassName`** : `RootBackgroundView`
* **`dataClassName`** *(ou `modelClassName`)* : `RootBackgroundData` *(ou `RootBackgroundModel`)*

### C. Noms de fichiers (`FileName`)
* **Formattage** : `{pageBaseName}.{Role}.{Modifiability}.Generated.cs` (ou `{ClassName}.cs` selon le modèle choisi).
* **`controllerFileName`** : `"RootBackground.Controller.Modifiable.Generated.cs"`
* **`viewFileName`** : `"RootBackground.View.Modifiable.Generated.cs"`
* **`dataFileName`** *(ou `modelFileName`)* : `"RootBackground.Data.Modifiable.Generated.cs"`

### D. Chemins de sortie (`OutputPath`)
* **Formattage** : Combinaison de `pageOutputDirAssetPath` et `{fileName}` avec `/` comme séparateur Unity.
* **`controllerOutputAssetPath`** : `"Assets/MainMenu/ui/RootBackground.Controller.Modifiable.Generated.cs"`
* **`viewOutputAssetPath`** : `"Assets/MainMenu/ui/RootBackground.View.Modifiable.Generated.cs"`
* **`dataOutputAssetPath`** : `"Assets/MainMenu/ui/RootBackground.Data.Modifiable.Generated.cs"`

---

## 4. Résumé des conventions de casse (Formattage)

| Type d'élément | Convention de casse | Exemple |
| :--- | :--- | :--- |
| **Variables locales / paramètres** | `camelCase` | `subjectDirAssetPath`, `strippedSectionName`, `pageBaseName` |
| **Propriétés publiques / Champs publics** | `PascalCase` | `SubjectAssetPath`, `PageBaseName` |
| **Champs privés** | `_camelCase` | `_subjectDirFullPath` |
| **Nom de `VisualElement` / `Template` (UXML)** | `PascalCase` (`Section...`) ou `kebab-case` | `name="SectionRootBackground"` $\rightarrow$ `pageBaseName` = `RootBackground` |
| **Classes C#** | `PascalCase` + rôle | `RootBackgroundController`, `RootBackgroundView`, `RootBackgroundData` |
| **Fichiers générés** | `{pageBaseName}.{Role}...Generated.cs` | `RootBackground.Controller.Modifiable.Generated.cs` |
| **Chemins Unity (`AssetPath`)** | Séparateur `/` obligatoire | `"Assets/MainMenu/ui/RootBackground.Controller.Modifiable.Generated.cs"` |