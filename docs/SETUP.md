# Setup

## Requirements

- Unity **6000.6.10f1** (URP, new Input System). Unity packages install themselves from `Packages/manifest.json`.
- [Git LFS](https://git-lfs.com). Run `git lfs install` once before cloning.

## First run

Open `Assets/Scenes/SampleScene` and press Play. Press `F2` for mouse mode if you have no phone connected.

## Models and sounds

Everything the scene needs is in the repository. To change the generated parts, edit the scripts and run them again:

| Script | Output |
|---|---|
| `Tools/modeller/savasci.py` | `Assets/Art/Warrior` |
| `Tools/modeller/silahlar.py` | `Assets/Art/Weapons` |
| `Tools/ses/kilic.py` | `Assets/Audio/Sword` |
| `Tools/ses/uret.py` | Music and effects in `Assets/Resources/Hud/Audio` |

The model scripts use Blender as a Python module: `pip install bpy numpy scikit-image pillow`. The sound scripts need only
`numpy`.

`.gitignore` still lists the Asset Store folders the project once used. Leave those lines in place: they keep licensed copies on
someone's computer from being pushed.

## Editor menus

| Menu | What it does |
|---|---|
| **Gyroslash → Dövüşçü Asset'lerini Sahneye Tak** | Reconnects the fighter, sword and sounds after regenerating them |
| **Gyroslash → Telefon Test Sahnesini Kur** | Adds the phone and fight systems to the open scene |
| **Gyroslash → Arena Doku ve Materyallerini Üret** | Regenerates `Assets/Resources/Arena`, overwriting manual edits |

Notes on tuning the sword and swing detection are in [`Assets/Scripts/Phone/README.md`](../Assets/Scripts/Phone/README.md) (Turkish).

## Tests

In Unity: **Window → General → Test Runner → EditMode → Run All**.

On GitHub, `.github/workflows/unity-testleri.yml` compiles the project and runs the same tests on every pull request and push to
`main` that changes more than documentation. It needs three repository secrets under **Settings → Secrets and variables →
Actions**: `UNITY_LICENSE` (the full contents of `Unity_lic.ulf`), `UNITY_EMAIL` and `UNITY_PASSWORD`. Never put these in the
repository.

`Tools/compile-check.sh` compiles the scripts with Unity's own compiler without opening the editor. It needs a project that
Unity has opened at least once.
